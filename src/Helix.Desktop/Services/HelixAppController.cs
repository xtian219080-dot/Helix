using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Helix.Core;
using Helix.Core.Actions;
using Helix.Core.Blocks;
using Helix.Core.Context;
using Helix.Core.Dispatch;
using Helix.Core.Link;
using Helix.Core.Migration;
using Helix.Core.Models;
using Helix.Core.Nexus;
using Helix.Core.Prime;
using Helix.Core.Pulse;
using Helix.Core.Reach;
using Helix.Core.Sense;
using Helix.Core.State;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Windows;
using Microsoft.Win32;
using Application = System.Windows.Application;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace Helix.Desktop.Services;

/// <summary>
/// Central coordinator bridging Helix.Core with native Windows capabilities (Sense/Pulse, Link, Reach,
/// Matter Context, Resource Dispatch &amp; Handoff, Unified Adaptive Blocks &amp; Controlled LLM Tool Execution,
/// Prime L0-L5 Adaptive Engine, RepetitionDetector, Unified Authoritative RuntimeStore, Credential Vault, v0.14.1 migration)
/// and the three Helix UI surfaces: Gate (DNA + Input + Focus Surface + Chat), Settings Center, and Proactive Hook Bubble.
/// </summary>
public sealed partial class HelixAppController : IDisposable
{
    private readonly HelixStore _store;
    private readonly PulseEngine _pulse = new();
    private readonly RepetitionDetector _repetition = new();
    private readonly NexusChatClient _chatClient = new();
    private readonly HelixRuntimeStore _runtime = new();
    private readonly WindowsActionEnvironment _actionEnv = new();
    private readonly ActionExecutor _actionExecutor;
    private readonly DispatcherTimer _pulseTimer;
    private readonly string _dataDir;

    private CancellationTokenSource? _activeChatCts;
    private CancellationTokenSource? _activeActionCts;
    private ActionRun? _lastActionRun;
    private ResourceDispatchPlan? _lastDispatchPlan;
    private PrimeDecision? _lastBubbleDecision;
    private DateTimeOffset _lastAiProactiveCheck = DateTimeOffset.MinValue;
    private string _apiKey = "";
    private bool _isStreaming;
    private bool _isGateExpanded;
    private string _lastPublishedPerceptionKey = "";
    private IntPtr _lastExternalHwnd = IntPtr.Zero;
    private string _lastExternalExePath = "";
    private string _lastExternalTitle = "";
    private DeepSenseSnapshot? _activeDeepSense;

    public HelixState State { get; private set; }
    public HelixRuntimeStore Runtime => _runtime;
    public GateWindow? GateWindow { get; set; }
    public SettingsWindow? SettingsWindow { get; private set; }
    public BubbleWindow? BubbleWindow { get; private set; }

    public HelixAppController()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _dataDir = Path.Combine(localAppData, "Helix", "v015");
        Directory.CreateDirectory(_dataDir);

        _store = new HelixStore(
            Path.Combine(_dataDir, "state.dat"),
            protect: bytes => Win32Interop.DpapiProtect(bytes) ?? bytes,
            unprotect: bytes => Win32Interop.DpapiUnprotect(bytes) ?? bytes);

        _actionExecutor = new ActionExecutor(_actionEnv, _runtime);
        _runtime.Changed += OnRuntimeStateChanged;

        State = InitializeOrMigrateState(localAppData);
        if (State.Version != "0.21.0-preview" && State.Version != "0.20.0-preview" && State.ActiveMatterId=="matter-helix-next" &&
            !State.Sessions.Any(s=>s.MatterId==State.ActiveMatterId) &&
            !State.HandoffRecords.Any(h=>h.MatterId==State.ActiveMatterId))
            State.ActiveMatterId=null;
        State.Version = "0.21.0-preview";
        MatterContextAssembler.EnsureDefaultMatters(State);
        SessionManager.EnsureSessionsInitialized(State);
        ResourceDispatchEngine.EnrichKnownResourceProfiles(State);
        LoadApiKeyFromVault();
        State.Config.AutoStart = AutoStartHelper.IsEnabled();

        InitializeAuthoritativeRuntimeState();

        if (State.Config.AutoDiscoverAppsOnStart || State.Config.AutoIndexLocalDocs)
        {
            var customFolders = State.Config.CustomScanFolders.ToList();
            bool scanApps = State.Config.AutoDiscoverAppsOnStart && State.Resources.Count < 15;
            bool scanDocs = State.Config.AutoIndexLocalDocs;
            _ = Task.Run(() =>
            {
                var found = new List<LinkResource>();
                if (scanApps) found.AddRange(WindowsAppDiscovery.DiscoverAll());
                if (scanDocs) found.AddRange(WindowsLocalResourceScanner.ScanAll(customFolders));
                if (found.Count == 0) return;

                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (LinkCatalogService.MergeDiscoveredResources(State, found))
                    {
                        SaveState();
                        BroadcastState();
                    }
                });
            });
        }

        _pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _pulseTimer.Tick += (_, _) => OnPulseTick();
        _pulseTimer.Start();
        ConfigureSensors();
    }

    private void InitializeAuthoritativeRuntimeState()
    {
        // Only restore an explicitly pinned Matter — NEVER force starter dev Matter onto unrelated chats
        var activeMatter = !string.IsNullOrWhiteSpace(State.ActiveMatterId)
            ? State.Matters.FirstOrDefault(m => m.Id == State.ActiveMatterId)
            : null;

        var lastCtx = State.RecentContextSnapshots.LastOrDefault();
        bool hasApi = !string.IsNullOrWhiteSpace(State.Config.Endpoint) && !string.IsNullOrWhiteSpace(State.Config.Model);

        _runtime.Update(
            source: "controller_init",
            phase: HelixPhase.Idle,
            phaseReason: "核心子系统初始化完成",
            activeMatter: activeMatter is not null
                ? new ActiveMatterRef
                {
                    Id = activeMatter.Id,
                    Title = activeMatter.Title,
                    Status = activeMatter.Status,
                    Goal = activeMatter.Goal,
                    UpdatedAtUtc = activeMatter.UpdatedAtUtc
                }
                : null,
            context: new RuntimeContextState
            {
                UsedTokens = lastCtx?.UsedTokens ?? 0,
                BudgetTokens = State.Config.ContextBudgetTokens > 0 ? State.Config.ContextBudgetTokens : MatterContextAssembler.DefaultTokenBudget,
                MemoryCount = lastCtx?.MemoryHitsCount ?? 0,
                HistoryTurnsIncluded = lastCtx?.HistoryTurnsIncluded ?? 0,
                HistoryTurnsTotal = State.Messages.Count,
                Truncated = lastCtx?.Truncated ?? false,
                Sources = lastCtx?.Sources ?? new List<ContextSourceUsage>()
            },
            perception: new RuntimePerceptionState
            {
                Status = State.Config.PulseEnabled ? "idle" : "disabled",
                FocusState = "unknown",
                InterruptionCost = 0.5,
                Confidence = 0.0
            },
            memory: new RuntimeMemoryState
            {
                Status = State.Config.KeepMemory ? "idle" : "disabled",
                HitCount = 0,
                TotalCount = State.MemoryNotes.Count
            },
            health: hasApi
                ? new RuntimeHealthState { Status = "ok", Message = "运行正常", Code = "ok" }
                : new RuntimeHealthState { Status = "warning", Message = "未配置云端模型接口（本地准备与感知可用）", Code = "no_api" });
    }

    private void OnRuntimeStateChanged(HelixRuntimeSnapshot snapshot)
    {
        var payload = new
        {
            type = "runtimeState",
            runtime = snapshot,
            visual = HelixVisualMapper.DeriveHelixVisual(snapshot)
        };
        GateWindow?.PostToWeb(payload);
        SettingsWindow?.PostToWeb(payload);
    }

    public void FlushStartupDiagnostics()
    {
        StartupTracer.FlushToDisk(_dataDir);
    }

    private HelixState InitializeOrMigrateState(string localAppData)
    {
        if (_store.Exists)
        {
            var loaded = _store.LoadOrCreate();
            LinkCatalogService.SeedDefaultResources(loaded);
            MatterContextAssembler.EnsureDefaultMatters(loaded);
            return loaded;
        }

        var state = new HelixState();
        TryMigrateFromLegacyV0141(localAppData, state);
        LinkCatalogService.SeedDefaultResources(state);
        MatterContextAssembler.EnsureDefaultMatters(state);
        _store.Save(state);
        return state;
    }

    private static void TryMigrateFromLegacyV0141(string localAppData, HelixState state)
    {
        try
        {
            LegacyV0141Migrator.ParsedLegacyDatabase? db = null;
            string v09Path = Path.Combine(localAppData, "HelixStrand.v09");
            if (File.Exists(v09Path))
            {
                byte[] enc = File.ReadAllBytes(v09Path);
                byte[]? dec = Win32Interop.DpapiUnprotect(enc);
                if (dec is not null)
                    db = LegacyV0141Migrator.ParseDecryptedV09Database(dec);
            }

            LegacyV0141Migrator.LegacyIniSettings? ini = null;
            string iniPath = Path.Combine(localAppData, "HelixStrand.v09.ini");
            if (File.Exists(iniPath))
            {
                string text = File.ReadAllText(iniPath, Encoding.Unicode);
                if (!text.Contains('[') && !text.Contains('='))
                    text = File.ReadAllText(iniPath, Encoding.UTF8);
                ini = LegacyV0141Migrator.ParseLegacyIniText(text);
            }

            var pairRule = CredentialVault.ReadLegacyPairRule();

            if (db is not null || ini is not null || pairRule is not null)
                LegacyV0141Migrator.ApplyToState(state, db, ini, pairRule, "Helix Strand v0.14.1");
        }
        catch
        {
            // Never fail startup because of an unreadable legacy file
        }
    }

    private void LoadApiKeyFromVault()
    {
        if (!string.IsNullOrWhiteSpace(State.Config.Endpoint))
        {
            _apiKey = CredentialVault.ReadApiKeyForEndpoint(State.Config.Endpoint) ?? "";
        }
        else
        {
            var any = CredentialVault.ReadAnyStoredApiCredential();
            if (any is not null)
            {
                State.Config.Endpoint = any.Value.Address;
                _apiKey = any.Value.Key;
            }
        }
    }

    public void SaveState()
    {
        try { _store.Save(State); } catch { }
    }

    public void SetGateExpanded(bool expanded)
    {
        _isGateExpanded = expanded;
        if (expanded)
        {
            HideBubble();
            _ = CaptureDeepSenseOnWakeAsync();
        }

        var cur = _runtime.GetSnapshot().PhaseEnum;
        if (!_isStreaming && cur is not (HelixPhase.Acting or HelixPhase.Verifying or HelixPhase.Thinking))
        {
            _runtime.TrySetPhase(
                expanded ? HelixPhase.Awake : HelixPhase.Idle,
                "gate_surface",
                expanded ? "用户唤醒 Helix" : "用户收起为双螺旋");
        }
    }

    private async Task CaptureDeepSenseOnWakeAsync()
    {
        if (!State.Config.PulseEnabled || !State.Config.ShareActivityWithAi)
        {
            _activeDeepSense = null;
            return;
        }

        IntPtr hwnd = _lastExternalHwnd;
        string exe = _lastExternalExePath;
        string title = _lastExternalTitle;
        if (hwnd == IntPtr.Zero || string.IsNullOrWhiteSpace(exe))
            return;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            var snap = await DeepSenseCollector.CaptureTier1Async(hwnd, exe, title, State.Config, cts.Token);
            if (snap is null) return;

            _activeDeepSense = snap;
            GateWindow?.PostToWeb(new { type = "deepSenseUpdated", deepSense = snap.ToUiPreviewDto() });
        }
        catch { }
    }

    public void OpenSettings(string? initialTab = null)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (SettingsWindow is null || !SettingsWindow.IsLoaded)
            {
                SettingsWindow = new SettingsWindow(this, initialTab ?? "general");
                SettingsWindow.Closed += (_, _) => SettingsWindow = null;
                SettingsWindow.Show();
            }
            else
            {
                if (SettingsWindow.WindowState == WindowState.Minimized)
                    SettingsWindow.WindowState = WindowState.Normal;
                SettingsWindow.Show();
                SettingsWindow.Activate();
                if (!string.IsNullOrWhiteSpace(initialTab))
                    SettingsWindow.SelectTab(initialTab);
            }
        });
    }

    public void ShowBubble(ProactiveOffer offer)
    {
        ShowDecision(PrimeDecisionEngine.FromProactiveOffer(offer, State));
    }

    public void ShowDecision(PrimeDecision decision)
    {
        if (decision.Level == InteractionLevel.L0_Silent || decision.Decision == "silent")
            return;

        if (decision.Level == InteractionLevel.L1_VisualHint)
        {
            GateWindow?.PostToWeb(new { type = "dnaHint", level = 1, text = decision.Message });
            return;
        }

        if (decision.Level == InteractionLevel.L2_Whisper)
        {
            GateWindow?.PostToWeb(new { type = "dnaHint", level = 2, text = decision.Message });
            return;
        }

        if (decision.Level == InteractionLevel.L4_DeepCollab)
        {
            GateWindow?.WakeAndOpenChat(prefill: decision.Message);
            return;
        }

        // L3: Adaptive Proactive Inquiry / Dynamic Card / Cognitive Hook Bubble
        if(!decision.IsPreview) GateWindow?.PostToWeb(new{type="pulseOpening",text="有一项建议",visualOnly=true});
        _lastBubbleDecision = decision;
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_isGateExpanded && !decision.IsPreview) return;
            if (!decision.IsPreview)
            {
                State.Adaptation.SuggestionsShownCount++;
                SaveState();
            }
            if (BubbleWindow is null || !BubbleWindow.IsLoaded)
            {
                BubbleWindow = new BubbleWindow(this);
                BubbleWindow.Closed += (_, _) => BubbleWindow = null;
            }
            BubbleWindow.ShowDecision(decision, GateWindow);
        });
    }

    public void HideBubble()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            BubbleWindow?.HideOffer();
        });
    }

    public object BuildFullUiPayload()
    {
        var activeSession = SessionManager.EnsureSessionsInitialized(State);
        var snap = _runtime.GetSnapshot();
        var sessionDtos = State.Sessions.Select(s => new
        {
            id = s.Id,
            title = s.Title,
            titleCustomized = s.TitleCustomized,
            matterId = s.MatterId,
            preview = s.Preview,
            createdAtUtc = s.CreatedAtUtc,
            updatedAtUtc = s.UpdatedAtUtc,
            messageCount = State.Messages.Count(m => m.SessionId == s.Id)
        }).ToList();

        return new
        {
            version = State.Version,
            pulseHistory = State.PulseHistory,
            config = State.Config,
            hasApiKey = !string.IsNullOrWhiteSpace(_apiKey),
            apiKeyMask = MaskKey(_apiKey),
            apiPresets = NexusPromptBuilder.BuiltInPresets,
            resources = State.Resources,
            sessions = sessionDtos,
            activeSessionId = activeSession.Id,
            messages = SessionManager.GetMessagesForSession(State, activeSession.Id),
            allMessages = State.Messages,
            memoryNotes = State.MemoryNotes,
            pairRules = State.PairRules,
            sceneRules = State.SceneRules,
            matters = State.Matters,
            activeMatterId = State.ActiveMatterId,
            activeFocusSurface = State.ActiveFocusSurface,
            recentContextSnapshots = State.RecentContextSnapshots.TakeLastCompat(8).ToList(),
            recentActionRuns = State.RecentActionRuns.TakeLastCompat(8).ToList(),
            handoffRecords = State.HandoffRecords.TakeLastCompat(12).ToList(),
            pendingHandoffReturn = ResourceDispatchEngine.DetectPendingReturn(State, _pulse.LastExternalSnapshot, DateTimeOffset.UtcNow),
            adaptation = State.Adaptation,
            automationLogs = State.AutomationLogs.TakeLastCompat(12).ToList(),
            senseCapabilities = SenseCapabilityRegistry.EvaluateCapabilities(State.Config, _pulse.LastExternalSnapshot.Valid),
            deepSense = _activeDeepSense is not null && _activeDeepSense.IsFresh(DateTimeOffset.UtcNow)
                ? _activeDeepSense.ToUiPreviewDto()
                : null,
            startupMilestones = StartupTracer.GetSnapshot(),
            runtime = snap,
            visual = HelixVisualMapper.DeriveHelixVisual(snap),
            migration = State.Migration,
            pulseSnapshot = _pulse.LastExternalSnapshot,
            dataDir = _dataDir,
            isStreaming = _isStreaming
        };
    }

    public void BroadcastState()
    {
        var msg = new { type = "state", payload = BuildFullUiPayload() };
        RefreshPulseCard();
        GateWindow?.PostToWeb(msg);
        SettingsWindow?.PostToWeb(msg);
    }

    public async Task HandleWebMessageAsync(string rawJson, string sourceSurface)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;
        string action = root.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";

        switch (action)
        {
            case "ready":
                BroadcastState();
                break;

            case "firstPaintReady":
            {
                if (sourceSurface == "gate")
                {
                    if (root.TryGetProperty("timings", out var timingsEl) && timingsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in timingsEl.EnumerateArray())
                        {
                            string name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                            string? detail = item.TryGetProperty("detail", out var d) ? d.GetString() : null;
                            if (!string.IsNullOrWhiteSpace(name))
                                StartupTracer.Mark($"web_{name}", detail);
                        }
                    }
                    StartupTracer.Mark("first_paint_committed", "gate");
                    GateWindow?.RevealAfterFirstPaint("deterministic_first_paint");
                }
                break;
            }

            case "selectMatter":
            {
                string id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(id) && State.Matters.Any(m => m.Id == id))
                {
                    var selected = MatterContextAssembler.SetActiveMatter(State, id);
                    _runtime.Update(
                        source: "user_matter_switch",
                        activeMatter: new ActiveMatterRef
                        {
                            Id = selected.Id,
                            Title = selected.Title,
                            Status = selected.Status,
                            Goal = selected.Goal,
                            UpdatedAtUtc = selected.UpdatedAtUtc
                        });
                    SaveState();
                    BroadcastState();
                    GateWindow?.PostToWeb(new { type = "toast", text = $"已切换事情：{selected.Title}" });
                }
                break;
            }

            case "createMatter":
            {
                string title = root.TryGetProperty("title", out var tEl) ? tEl.GetString()?.Trim() ?? "" : "";
                string goal = root.TryGetProperty("goal", out var gEl) ? gEl.GetString()?.Trim() ?? "" : "";
                string tool = root.TryGetProperty("preferredTool", out var toolEl) ? toolEl.GetString()?.Trim() ?? "" : "";
                string kwRaw = root.TryGetProperty("keywords", out var kEl) ? kEl.GetString() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(title))
                {
                    var kws = kwRaw.Split([',', '，', ';', '；'], StringSplitOptions.RemoveEmptyEntries);
                    var created = MatterContextAssembler.CreateMatter(State, title, goal, kws, tool);
                    _runtime.Update(
                        source: "user_matter_create",
                        activeMatter: new ActiveMatterRef
                        {
                            Id = created.Id,
                            Title = created.Title,
                            Status = created.Status,
                            Goal = created.Goal,
                            UpdatedAtUtc = created.UpdatedAtUtc
                        });
                    SaveState();
                    BroadcastState();
                }
                break;
            }

            case "retryLastActionClipboard":
            {
                if (_lastActionRun is not null)
                {
                    var (verified, message) = await _actionExecutor.RetryClipboardWriteAsync(_lastActionRun);
                    SaveState();
                    BroadcastState();
                    GateWindow?.PostToWeb(new { type = "toast", text = message });
                    if (verified)
                        GateWindow?.PostToWeb(new { type = "actionExecuted", text = message, collapse = false });
                }
                break;
            }

            case "cancelActiveAction":
                _activeActionCts?.Cancel();
                break;

            case "requestWakeStage":
            {
                string targetMode = root.TryGetProperty("mode", out var m) ? m.GetString() ?? "input" : "input";
                GateWindow?.PrepareAwakeStage(targetMode, "");
                break;
            }

            case "finishCollapse":
                GateWindow?.ShrinkToIdleCompact();
                break;

            case "setGateMode":
            {
                string mode = root.GetProperty("mode").GetString() ?? "idle";
                int targetHeight = root.TryGetProperty("height", out var h) ? h.GetInt32() : 76;
                SetGateExpanded(mode != "idle");
                GateWindow?.ApplyGateMode(mode, targetHeight);
                break;
            }

            case "startDrag":
                GateWindow?.BeginWindowDrag();
                break;

            case "openSettings":
            {
                string tab = root.TryGetProperty("tab", out var t) ? t.GetString() ?? "general" : "general";
                OpenSettings(tab);
                break;
            }

            case "closeSettings":
                SettingsWindow?.Close();
                break;

            case "minimizeSettings":
                if (SettingsWindow is not null) SettingsWindow.WindowState = WindowState.Minimized;
                break;

            case "submitInput":
                await HandleSubmitInputAsync(root);
                break;

            case "stopStream":
                _activeChatCts?.Cancel();
                break;

            case "regenerateLast":
                await HandleRegenerateLastAsync();
                break;

            case "directOpenResource":
            {
                string path = root.TryGetProperty("path", out var p) ? p.GetString() ?? "" : "";
                string? resourceId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                ExecuteOpenPath(path, resourceId, collapseAfter: true);
                break;
            }

            case "launchScenePrep":
            {
                var paths = root.GetProperty("paths").EnumerateArray().Select(x => x.GetString() ?? "").Where(x => !string.IsNullOrEmpty(x)).ToList();
                StartBatch(paths);
                break;
            }

            case "pickFileAttachment":
                await HandlePickFileAttachmentAsync(isImage: false);
                break;

            case "pickImageAttachment":
                await HandlePickFileAttachmentAsync(isImage: true);
                break;

            case "pickFolderAttachment":
                HandlePickFolderAttachment();
                break;

            case "captureScreenshot":
                await HandleCaptureScreenshotAsync();
                break;

            case "scanApps":
                await HandleScanAppsAsync();
                break;

            case "updateConfig":
                HandleUpdateConfig(root.GetProperty("config"));
                break;

            case "saveApiSettings":
                HandleSaveApiSettings(root);
                break;

            case "testApiConnection":
                await HandleTestApiConnectionAsync(root);
                break;

            case "addResource":
                HandleAddResource(root);
                break;

            case "updateResource":
                HandleUpdateResource(root);
                break;

            case "deleteResource":
                HandleDeleteResource(root.GetProperty("id").GetString() ?? "");
                break;

            case "addMemoryNote":
                HandleAddMemoryNote(root);
                break;

            case "deleteMemoryNote":
            {
                string id = root.GetProperty("id").GetString() ?? "";
                State.MemoryNotes.RemoveAll(n => n.Id == id);
                SaveState();
                BroadcastState();
                break;
            }

            case "deleteMessage":
            {
                string id = root.GetProperty("id").GetString() ?? "";
                State.Messages.RemoveAll(m => m.Id == id);
                SaveState();
                BroadcastState();
                break;
            }

            case "newSession":
            {
                string? title = root.TryGetProperty("title", out var tEl) ? tEl.GetString() : null;
                string? matterId = root.TryGetProperty("matterId", out var mEl) ? mEl.GetString() : null;
                State.ActiveMatterId = matterId;
                State.ActiveFocusSurface = null;
                SessionManager.CreateSession(State, title, matterId, customized: !string.IsNullOrWhiteSpace(title));
                _runtime.Update(source: "new_session", activeMatter: null);
                SaveState();
                BroadcastState();
                GateWindow?.PostToWeb(new { type = "toast", text = "已开启干净新对话，旧对话已归档保留" });
                break;
            }

            case "switchSession":
            {
                string id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                var switched = SessionManager.SwitchSession(State, id);
                if (switched is not null)
                {
                    if (!string.IsNullOrWhiteSpace(switched.MatterId) && State.Matters.Any(m => m.Id == switched.MatterId))
                    {
                        var mat = MatterContextAssembler.SetActiveMatter(State, switched.MatterId);
                        _runtime.Update(
                            source: "session_switch",
                            activeMatter: new ActiveMatterRef { Id = mat.Id, Title = mat.Title, Status = mat.Status, Goal = mat.Goal, UpdatedAtUtc = mat.UpdatedAtUtc });
                    }
                    else
                    {
                        State.ActiveMatterId = null;
                        _runtime.Update(source: "session_switch", activeMatter: null);
                    }
                    SaveState();
                    BroadcastState();
                }
                break;
            }

            case "renameSession":
            {
                string id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : State.ActiveSessionId ?? "";
                string newTitle = root.TryGetProperty("title", out var tEl) ? tEl.GetString() ?? "" : "";
                var renamed = SessionManager.RenameSession(State, id, newTitle);
                if (renamed is not null)
                {
                    SaveState();
                    BroadcastState();
                    GateWindow?.PostToWeb(new { type = "toast", text = $"对话已重命名为「{renamed.Title}」" });
                }
                break;
            }

            case "deleteSession":
            {
                string id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(id))
                {
                    SessionManager.DeleteSession(State, id);
                    SaveState();
                    BroadcastState();
                }
                break;
            }

            case "captureWindowVision":
            {
                if (!State.Config.DeepSenseVisionEnabled)
                {
                    GateWindow?.PostToWeb(new { type = "toast", text = "请先在「设置中心 → 感知」开启按需单帧窗口视觉授权" });
                    break;
                }
                if (_lastExternalHwnd == IntPtr.Zero)
                {
                    GateWindow?.PostToWeb(new { type = "toast", text = "尚未检测到外部应用窗口，请先切到目标窗口再唤醒" });
                    break;
                }
                var cap = await Task.Run(() => DeepSenseCollector.CaptureSingleWindowFrame(_lastExternalHwnd));
                if (!cap.Ok)
                {
                    GateWindow?.PostToWeb(new { type = "toast", text = "抓取当前外部窗口画面失败" });
                    break;
                }
                _activeDeepSense ??= new DeepSenseSnapshot
                {
                    AppPath = _lastExternalExePath,
                    AppName = LinkCatalogService.CleanDisplayName(_lastExternalExePath),
                    WindowTitle = State.Config.WindowTitleEnabled ? _lastExternalTitle : ""
                };
                _activeDeepSense.CapturedAtUtc = DateTimeOffset.UtcNow;
                _activeDeepSense.Tier = 2;
                _activeDeepSense.HasVisualFrame = true;
                _activeDeepSense.VisualBase64 = cap.Base64;
                _activeDeepSense.VisualMimeType = cap.MimeType;
                _activeDeepSense.SourceSummary = _activeDeepSense.BuildWhisperLabel();
                GateWindow?.PostToWeb(new { type = "deepSenseUpdated", deepSense = _activeDeepSense.ToUiPreviewDto() });
                GateWindow?.PostToWeb(new { type = "toast", text = $"已附带「{_activeDeepSense.AppName}」单帧窗口画面（仅本轮有效）" });
                break;
            }

            case "executeHandoff":
                await HandleExecuteHandoffAsync(root);
                break;

            case "clearPulseFeedback":
                State.Config.PulseSkips.Clear();State.Config.PulsePauses.Clear();State.PulseHistory.Clear();
                SaveState();BroadcastState();break;
            case "showPulseCard":
                if(root.TryGetProperty("detach",out var detached) && detached.GetBoolean() && !queued && pendingBatch==null){
                    kind="";hint="";steps.Clear();offerId++;
                }
                ShowPulseCard();RefreshPulseCard();break;
            case "distillHandoff":
                await HandleDistillHandoffAsync(root);
                break;

            case "dismissHandoff":
            {
                string hid = root.TryGetProperty("id", out var hEl) ? hEl.GetString() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(hid))
                {
                    ResourceDispatchEngine.DismissHandoff(State, hid);
                    SaveState();
                    BroadcastState();
                }
                break;
            }

            case "toggleChecklistItem":
            {
                string blockId = root.TryGetProperty("blockId", out var bEl) ? bEl.GetString() ?? "" : "";
                string itemId = root.TryGetProperty("itemId", out var iEl) ? iEl.GetString() ?? "" : "";
                bool done = root.TryGetProperty("done", out var dEl) && dEl.GetBoolean();
                if (State.ActiveFocusSurface is not null)
                {
                    var item = State.ActiveFocusSurface.Blocks
                        .Where(b => string.IsNullOrEmpty(blockId) || b.Id == blockId)
                        .SelectMany(b => b.Items)
                        .FirstOrDefault(it => it.Id == itemId);
                    if (item is not null)
                    {
                        item.Done = root.TryGetProperty("done", out _) ? done : !item.Done;
                        State.ActiveFocusSurface.UpdatedAtUtc = DateTimeOffset.UtcNow;
                        SaveState();
                        BroadcastState();
                    }
                }
                break;
            }

            case "closeFocusSurface":
                State.ActiveFocusSurface = null;
                SaveState();
                BroadcastState();
                break;

            case "promoteSurface":
            {
                AdaptiveSurface? surf = null;
                if (root.TryGetProperty("surface", out var sEl) && sEl.ValueKind == JsonValueKind.Object)
                    surf = AdaptiveBlockParser.TryParseSurfaceJson(sEl.GetRawText());
                surf ??= _lastBubbleDecision?.Surface;
                if (surf is not null)
                {
                    surf.Mode = "focus";
                    if (surf.SteeringChips.Count == 0)
                        surf.SteeringChips = AdaptiveBlockParser.BuildDefaultSteeringChips(surf.Title);
                    State.ActiveFocusSurface = surf;
                    HideBubble();
                    SaveState();
                    BroadcastState();
                    GateWindow?.WakeAndOpenChat();
                    GateWindow?.PostToWeb(new { type = "focusSurfaceUpdated", surface = surf, autoFocus = true });
                }
                break;
            }

            case "executeBlockAction":
                await HandleExecuteBlockActionAsync(root);
                break;

            case "steerGuidance":
            {
                string dir = root.TryGetProperty("direction", out var dirEl) ? dirEl.GetString() ?? "" : "";
                string prompt = root.TryGetProperty("prompt", out var pEl) ? pEl.GetString()?.Trim() ?? "" : "";
                CognitiveHookEngine.RecordSteeringFeedback(State.Adaptation, dir);
                SaveState();
                if (!string.IsNullOrWhiteSpace(prompt))
                {
                    HideBubble();
                    GateWindow?.WakeAndOpenChat();
                    await RunNexusTurnAsync(prompt, null, []);
                }
                break;
            }

            case "previewCognitiveHook":
            {
                string hookKind = root.TryGetProperty("hookKind", out var hk) ? hk.GetString() ?? "curiosity_hook" : "curiosity_hook";
                ShowDecision(CognitiveHookEngine.BuildCognitiveHookDecision(State, hookKind, DateTimeOffset.UtcNow, isPreview: true));
                break;
            }

            case "scanLocalDocs":
                await HandleScanAppsAsync(includeDocs: true);
                break;

            case "addScanFolder":
            {
                string folder = root.TryGetProperty("folder", out var fEl) ? fEl.GetString()?.Trim() ?? "" : "";
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder) &&
                    !State.Config.CustomScanFolders.Any(x => x.Equals(folder, StringComparison.OrdinalIgnoreCase)))
                {
                    State.Config.CustomScanFolders.Add(folder);
                    SaveState();
                    await HandleScanAppsAsync(includeDocs: true);
                }
                break;
            }

            case "removeScanFolder":
            {
                string folder = root.TryGetProperty("folder", out var fEl) ? fEl.GetString()?.Trim() ?? "" : "";
                State.Config.CustomScanFolders.RemoveAll(x => x.Equals(folder, StringComparison.OrdinalIgnoreCase));
                SaveState();
                BroadcastState();
                break;
            }

            case "clearMessages":
            {
                string scope = root.TryGetProperty("scope", out var sc) ? sc.GetString() ?? "session" : "session";
                if (scope == "all")
                {
                    State.Messages.Clear();
                    State.Sessions.Clear();
                    SessionManager.EnsureSessionsInitialized(State);
                }
                else
                {
                    var curSess = SessionManager.EnsureSessionsInitialized(State);
                    State.Messages.RemoveAll(m => m.SessionId == curSess.Id);
                    curSess.Preview = "";
                }
                SaveState();
                BroadcastState();
                break;
            }

            case "togglePairRule":
            {
                string id = root.GetProperty("id").GetString() ?? "";
                var rule = State.PairRules.FirstOrDefault(r => r.Id == id);
                if (rule is not null) { rule.Paused = !rule.Paused; SaveState(); BroadcastState(); }
                break;
            }

            case "deletePairRule":
            {
                string id = root.GetProperty("id").GetString() ?? "";
                State.PairRules.RemoveAll(r => r.Id == id);
                SaveState();
                BroadcastState();
                break;
            }

            case "previewOffer":
                ShowDecision(PrimeDecisionEngine.CreateDynamicCardPreview("repetition_offer", State));
                break;

            case "previewDynamicCard":
            {
                string cardKind = root.TryGetProperty("cardKind", out var ck) ? ck.GetString() ?? "repetition_offer" : "repetition_offer";
                ShowDecision(PrimeDecisionEngine.CreateDynamicCardPreview(cardKind, State));
                break;
            }

            case "resetProactiveLearning":
                _pulse.ResetFeedbackLearning(State.Config);
                _repetition.Reset();
                State.Adaptation = new UserAdaptationProfile();
                SaveState();
                BroadcastState();
                break;

            case "bubbleAction":
                HandleBubbleAction(root);
                break;

            case "bubbleResponse":
                HandleBubbleResponse(root);
                break;

            case "openDataDir":
                TryLaunchSilent(_dataDir);
                break;

            case "clearCredentials":
                CredentialVault.DeleteApiKey();
                _apiKey = "";
                SaveState();
                BroadcastState();
                break;
        }
    }

    private async Task HandleSubmitInputAsync(JsonElement root)
    {
        string text = root.TryGetProperty("text", out var t) ? t.GetString() ?? "" : "";
        string? quotedText = root.TryGetProperty("quotedText", out var q) ? q.GetString() : null;
        bool forceAi = root.TryGetProperty("forceAi", out var f) && f.GetBoolean();

        var attachments = new List<InputAttachment>();
        if (root.TryGetProperty("attachments", out var attEl) && attEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in attEl.EnumerateArray())
            {
                var att = JsonSerializer.Deserialize<InputAttachment>(item.GetRawText(), HelixStore.JsonOptions);
                if (att is not null) attachments.Add(att);
            }
        }

        if (!forceAi)
        {
            // 1. Semantic Intent-to-Prep ("我要开发下一代了", "继续 Helix", "开始做下一代", "把研发提示词放进 Antigravity")
            var prep = ActionPlanner.TryPlanIntentToPrep(State, text, _pulse.LastExternalSnapshot, DateTimeOffset.UtcNow);
            if (prep.Matched && prep.Plan is not null)
            {
                await ExecuteIntentToPrepAsync(prep);
                return;
            }

            // 2. Direct low-risk resource open / scene prep / continuity
            var decision = IntentRouter.Route(State, text, attachments.Count > 0);
            switch (decision.Kind)
            {
                case IntentActionKind.DirectOpenResource when decision.Resource is not null:
                    ExecuteOpenPath(decision.Resource.Path, decision.Resource.Id, collapseAfter: true);
                    return;

                case IntentActionKind.DisambiguateResource:
                    GateWindow?.PostToWeb(new
                    {
                        type = "inlineAction",
                        kind = "disambiguate",
                        query = decision.Query,
                        reason = decision.Reason,
                        candidates = decision.Candidates
                    });
                    return;

                case IntentActionKind.ResourceNotFound:
                    GateWindow?.PostToWeb(new
                    {
                        type = "inlineAction",
                        kind = "not_found",
                        query = decision.Query,
                        reason = decision.Reason
                    });
                    return;

                case IntentActionKind.ConfirmHighRiskOpen when decision.Resource is not null:
                    GateWindow?.PostToWeb(new
                    {
                        type = "inlineAction",
                        kind = "confirm_open",
                        query = decision.Query,
                        reason = decision.Reason,
                        resource = decision.Resource
                    });
                    return;

                case IntentActionKind.PrepareScene when decision.Scene is not null:
                    GateWindow?.PostToWeb(new
                    {
                        type = "inlineAction",
                        kind = "prepare_scene",
                        sceneName = decision.Scene.Name,
                        reason = decision.Reason,
                        candidates = decision.Candidates
                    });
                    return;

                case IntentActionKind.ContinueRecentActivity:
                {
                    var recent = State.Resources
                        .Where(r => r.LastUsedUtc is not null)
                        .OrderByDescending(r => r.LastUsedUtc)
                        .Take(4)
                        .ToList();
                    if (recent.Count > 0)
                    {
                        GateWindow?.PostToWeb(new
                        {
                            type = "inlineAction",
                            kind = "prepare_scene",
                            sceneName = "继续上次活动",
                            reason = "找到你最近使用过的资源，一键恢复：",
                            candidates = recent
                        });
                        return;
                    }
                    break; // Fall through to Nexus AI to summarize Strand memory
                }
            }

            // 3. v0.18 Resource Coordinator Dispatch — guide heavy/specialist work to user's own tools (Gemini, NotebookLM, ChatGPT, etc.)
            bool excludeForDispatch = root.TryGetProperty("excludeAmbientSense", out var exd) && exd.GetBoolean();
            var activeMatter = MatterContextAssembler.ResolveMatter(State, text, _pulse.LastExternalSnapshot, DateTimeOffset.UtcNow, allowAutoSwitch: false);
            var dispatchPlan = ResourceDispatchEngine.EvaluateDispatch(
                State,
                activeMatter,
                text,
                _activeDeepSense,
                _pulse.LastExternalSnapshot,
                excludeAmbientSense: excludeForDispatch);
            if (dispatchPlan.ShouldSuggestHandoff && dispatchPlan.Recommendations.Count > 0)
            {
                _lastDispatchPlan = dispatchPlan;
                GateWindow?.PostToWeb(new
                {
                    type = "inlineAction",
                    kind = "handoff_suggest",
                    headline = dispatchPlan.Headline,
                    query = dispatchPlan.OriginalQuery,
                    stage = dispatchPlan.Stage,
                    matterTitle = dispatchPlan.MatterTitle,
                    recommendations = dispatchPlan.Recommendations.Select(r => new
                    {
                        resourceId = r.ResourceId,
                        resourceTitle = r.ResourceTitle,
                        resourcePath = r.ResourcePath,
                        resourceKind = r.ResourceKind,
                        strengths = r.Strengths,
                        stage = r.Stage,
                        stageLabel = r.StageLabel,
                        reason = r.Reason,
                        contextSummary = r.ContextSummary,
                        nextStepHint = r.NextStepHint
                    }).ToList()
                });
                return;
            }
        }

        // Send to Nexus AI!
        bool excludeSense = root.TryGetProperty("excludeAmbientSense", out var exs) && exs.GetBoolean();
        await RunNexusTurnAsync(text, quotedText, attachments, excludeSense);
    }

    private async Task HandleExecuteHandoffAsync(JsonElement root)
    {
        string resourceId = root.TryGetProperty("resourceId", out var rEl) ? rEl.GetString() ?? "" : "";
        string customQuery = root.TryGetProperty("query", out var qEl) ? qEl.GetString() ?? "" : "";
        string stage = root.TryGetProperty("stage", out var sEl) ? sEl.GetString() ?? "understand" : "understand";
        bool excludeSense = root.TryGetProperty("excludeAmbientSense", out var exEl) && exEl.GetBoolean();

        var resource = State.Resources.FirstOrDefault(r => r.Id == resourceId && r.OwnedOrAvailable);
        if (resource is null)
        {
            GateWindow?.PostToWeb(new { type = "toast", text = "未找到对应的已授权资源，请先在设置中心 → 资源确认" });
            return;
        }

        var matter = MatterContextAssembler.GetActiveMatter(State);
        var cachedRec = _lastDispatchPlan?.Recommendations.FirstOrDefault(r => r.ResourceId == resourceId);
        string intentText = !string.IsNullOrWhiteSpace(customQuery)
            ? customQuery
            : (_lastDispatchPlan?.OriginalQuery ?? $"使用 {resource.Title} 协作推进");
        string handoffPrompt = cachedRec is not null && !string.IsNullOrWhiteSpace(cachedRec.GeneratedPrompt) && string.IsNullOrWhiteSpace(customQuery)
            ? cachedRec.GeneratedPrompt
            : ResourceDispatchEngine.BuildHandoffPrompt(
                State, matter, resource, intentText, _activeDeepSense, _pulse.LastExternalSnapshot, excludeSense);

        _activeActionCts?.Cancel();
        _activeActionCts?.Dispose();
        _activeActionCts = new CancellationTokenSource();

        var (run, record) = await _actionExecutor.ExecuteHandoffAsync(
            State,
            resource,
            matter,
            cachedRec?.Stage ?? stage,
            intentText,
            handoffPrompt,
            _activeActionCts.Token);

        _lastActionRun = run;
        State.RecentActionRuns.Add(run);
        if (State.RecentActionRuns.Count > 20)
            State.RecentActionRuns.RemoveRange(0, State.RecentActionRuns.Count - 20);

        if (record is not null)
            RecordResourceUse(resource.Path, resource.Id);

        SaveState();
        BroadcastState();

        if (run.Status == "succeeded")
        {
            GateWindow?.PostToWeb(new { type = "actionExecuted", text = run.FeedbackMessage, collapse = false });
        }
        else
        {
            GateWindow?.PostToWeb(new
            {
                type = "inlineAction",
                kind = "action_result",
                status = run.Status,
                reason = run.FeedbackMessage,
                hasPreservedPrompt = !string.IsNullOrEmpty(run.PreservedClipboardContent),
                missingTool = ""
            });
        }
    }

    private async Task HandleDistillHandoffAsync(JsonElement root)
    {
        string handoffId = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
        string source = root.TryGetProperty("source", out var srcEl) ? srcEl.GetString() ?? "manual" : "manual";
        string takeaway = root.TryGetProperty("text", out var txtEl) ? txtEl.GetString()?.Trim() ?? "" : "";

        var record = !string.IsNullOrWhiteSpace(handoffId)
            ? State.HandoffRecords.FirstOrDefault(h => h.Id == handoffId)
            : State.HandoffRecords.LastOrDefault(h => h.Status == "dispatched");
        if (record is null)
        {
            GateWindow?.PostToWeb(new { type = "toast", text = "没有找到待归档的外派接力记录" });
            return;
        }

        if (source == "clipboard_or_selection" && string.IsNullOrWhiteSpace(takeaway))
        {
            // Prefer Tier 1 zero-clipboard selection if fresh, otherwise read clipboard via STA WPF Dispatcher
            if (_activeDeepSense is not null &&
                _activeDeepSense.IsFresh(DateTimeOffset.UtcNow) &&
                !string.IsNullOrWhiteSpace(_activeDeepSense.SelectedText))
            {
                takeaway = _activeDeepSense.SelectedText;
            }
            else if (Application.Current is not null)
            {
                try
                {
                    takeaway = await Application.Current.Dispatcher.InvokeAsync(() =>
                        System.Windows.Clipboard.ContainsText()
                            ? System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText)
                            : "");
                }
                catch
                {
                    takeaway = "";
                }
            }
        }

        var result = ResourceDispatchEngine.DistillReturnAndSuggestNext(State, record, takeaway, DateTimeOffset.UtcNow);
        if (!result.Ok)
        {
            GateWindow?.PostToWeb(new { type = "toast", text = result.SummaryLine });
            return;
        }

        SaveState();
        BroadcastState();

        if (result.NextRecommendation is not null)
        {
            _lastDispatchPlan = new ResourceDispatchPlan
            {
                ShouldSuggestHandoff = true,
                Stage = result.NextRecommendation.Stage,
                Headline = result.NextStepGuidance,
                OriginalQuery = result.SummaryLine,
                MatterTitle = result.MatterTitle,
                Recommendations = [result.NextRecommendation]
            };

            GateWindow?.PostToWeb(new
            {
                type = "inlineAction",
                kind = "handoff_next_step",
                summaryLine = result.SummaryLine,
                matterTitle = result.MatterTitle,
                guidance = result.NextStepGuidance,
                nextRecommendation = new
                {
                    resourceId = result.NextRecommendation.ResourceId,
                    resourceTitle = result.NextRecommendation.ResourceTitle,
                    resourcePath = result.NextRecommendation.ResourcePath,
                    stage = result.NextRecommendation.Stage,
                    stageLabel = result.NextRecommendation.StageLabel,
                    strengths = result.NextRecommendation.Strengths,
                    reason = result.NextRecommendation.Reason,
                    contextSummary = result.NextRecommendation.ContextSummary
                }
            });
        }
        else
        {
            GateWindow?.PostToWeb(new { type = "toast", text = $"已沉淀结论到「{result.MatterTitle}」" });
        }
    }

    private async Task ExecuteIntentToPrepAsync(PlannedPrepIntent prep)
    {
        _activeActionCts?.Cancel();
        _activeActionCts?.Dispose();
        _activeActionCts = new CancellationTokenSource();

        var run = await _actionExecutor.ExecutePrepRunAsync(
            State,
            prep,
            _pulse.LastExternalSnapshot,
            DateTimeOffset.Now,
            customPromptGenerator: null,
            ct: _activeActionCts.Token);

        _lastActionRun = run;
        State.RecentActionRuns.Add(run);
        if (State.RecentActionRuns.Count > 20)
            State.RecentActionRuns.RemoveRange(0, State.RecentActionRuns.Count - 20);

        if (prep.Matter is not null && run.Status == "succeeded")
        {
            MatterContextAssembler.RecordMilestone(
                prep.Matter,
                decision: null,
                nextStep: null);
            if (prep.AuthorizedResource is not null)
                RecordResourceUse(prep.AuthorizedResource.Path, prep.AuthorizedResource.Id);
        }

        SaveState();
        BroadcastState();

        if (run.Status == "succeeded")
        {
            GateWindow?.PostToWeb(new
            {
                type = "actionExecuted",
                text = run.FeedbackMessage,
                collapse = false
            });
        }
        else
        {
            GateWindow?.PostToWeb(new
            {
                type = "inlineAction",
                kind = "action_result",
                status = run.Status,
                reason = run.FeedbackMessage,
                hasPreservedPrompt = !string.IsNullOrEmpty(run.PreservedClipboardContent),
                missingTool = prep.AuthorizedResource is null ? run.TargetToolName : ""
            });
        }
    }

    private async Task RunNexusTurnAsync(string text, string? quotedText, List<InputAttachment> attachments, bool excludeAmbientSense = false)
    {
        if (_isStreaming) return;
        if (string.IsNullOrWhiteSpace(State.Config.Endpoint) || string.IsNullOrWhiteSpace(State.Config.Model))
        {
            _runtime.Update(
                source: "nexus",
                phase: HelixPhase.Offline,
                phaseReason: "尚未配置 AI 接口",
                health: new RuntimeHealthState { Status = "offline", Message = "尚未配置 AI 接口", Code = "no_api" });

            GateWindow?.PostToWeb(new
            {
                type = "inlineAction",
                kind = "need_api",
                reason = "还没有配置 AI 接口，点击前往「设置中心 → 智能」完成连接。"
            });
            return;
        }

        string userContent = NexusPromptBuilder.BuildUserContentText(text, quotedText, attachments);
        if (string.IsNullOrWhiteSpace(userContent) && attachments.Count == 0) return;

        var activeSession = SessionManager.EnsureSessionsInitialized(State);

        // Tier 2 on-demand single-frame window vision: ONLY if authorized, not excluded, and user references screen/diagram
        if (!excludeAmbientSense &&
            State.Config.PulseEnabled &&
            State.Config.ShareActivityWithAi &&
            State.Config.DeepSenseVisionEnabled &&
            _lastExternalHwnd != IntPtr.Zero &&
            (_activeDeepSense is null || !_activeDeepSense.HasVisualFrame) &&
            DeepSenseIntentDetector.ShouldRequestOnDemandVision(userContent, _activeDeepSense))
        {
            var cap = await Task.Run(() => DeepSenseCollector.CaptureSingleWindowFrame(_lastExternalHwnd));
            if (cap.Ok)
            {
                _activeDeepSense ??= new DeepSenseSnapshot
                {
                    AppPath = _lastExternalExePath,
                    AppName = LinkCatalogService.CleanDisplayName(_lastExternalExePath),
                    WindowTitle = State.Config.WindowTitleEnabled ? _lastExternalTitle : ""
                };
                _activeDeepSense.CapturedAtUtc = DateTimeOffset.UtcNow;
                _activeDeepSense.Tier = 2;
                _activeDeepSense.HasVisualFrame = true;
                _activeDeepSense.VisualBase64 = cap.Base64;
                _activeDeepSense.VisualMimeType = cap.MimeType;
                _activeDeepSense.SourceSummary = _activeDeepSense.BuildWhisperLabel();
                GateWindow?.PostToWeb(new { type = "deepSenseUpdated", deepSense = _activeDeepSense.ToUiPreviewDto() });
            }
        }

        // Build ephemeral request attachments list so transient window vision frame is NEVER persisted into state.dat
        var requestAttachments = new List<InputAttachment>(attachments);
        if (!excludeAmbientSense &&
            _activeDeepSense is not null &&
            _activeDeepSense.HasVisualFrame &&
            !string.IsNullOrEmpty(_activeDeepSense.VisualBase64))
        {
            requestAttachments.Add(new InputAttachment
            {
                Kind = "screenshot",
                Label = $"窗口画面 · {_activeDeepSense.AppName}",
                Base64ImageData = _activeDeepSense.VisualBase64,
                MimeType = _activeDeepSense.VisualMimeType ?? "image/jpeg"
            });
        }

        // Assemble budgeted, Session & Matter isolated context (NEVER dumps raw unlimited history!)
        var currentSnap = _runtime.GetSnapshot();
        var assembled = MatterContextAssembler.AssembleContext(
            State,
            userContent,
            _pulse.LastExternalSnapshot,
            DateTimeOffset.Now,
            attachments,
            currentSnap.Action,
            deepSense: _activeDeepSense,
            sessionId: activeSession.Id,
            excludeAmbientSense: excludeAmbientSense);

        State.RecentContextSnapshots.Add(assembled.Snapshot);
        if (State.RecentContextSnapshots.Count > 15)
            State.RecentContextSnapshots.RemoveRange(0, State.RecentContextSnapshots.Count - 15);

        _runtime.Update(
            source: "context_assembler",
            phase: HelixPhase.Thinking,
            phaseReason: $"已为「{assembled.Snapshot.MatterTitle}」组装受控上下文 ({assembled.Snapshot.UsedTokens}/{assembled.Snapshot.BudgetTokens} tokens)",
            activeMatter: assembled.ActiveMatter is not null
                ? new ActiveMatterRef
                {
                    Id = assembled.ActiveMatter.Id,
                    Title = assembled.ActiveMatter.Title,
                    Status = assembled.ActiveMatter.Status,
                    Goal = assembled.ActiveMatter.Goal,
                    UpdatedAtUtc = assembled.ActiveMatter.UpdatedAtUtc
                }
                : null,
            context: new RuntimeContextState
            {
                UsedTokens = assembled.Snapshot.UsedTokens,
                BudgetTokens = assembled.Snapshot.BudgetTokens,
                MemoryCount = assembled.Snapshot.MemoryHitsCount,
                HistoryTurnsIncluded = assembled.Snapshot.HistoryTurnsIncluded,
                HistoryTurnsTotal = assembled.Snapshot.HistoryTurnsTotal,
                Truncated = assembled.Snapshot.Truncated,
                Sources = assembled.Snapshot.Sources
            },
            memory: new RuntimeMemoryState
            {
                Status = assembled.RetrievedMemories.Count > 0 ? "retrieved" : "idle",
                HitCount = assembled.RetrievedMemories.Count,
                TotalCount = State.MemoryNotes.Count,
                LastRetrievedUtc = DateTimeOffset.UtcNow
            });

        var userMsg = new StrandMessage
        {
            SessionId = activeSession.Id,
            Role = "user",
            Content = userContent,
            QuotedText = quotedText,
            Attachments = attachments,
            MatterId = assembled.ActiveMatter?.Id,
            ContextBadge = BuildContextBadge(attachments, assembled, excludeAmbientSense)
        };
        var assistantMsg = new StrandMessage
        {
            SessionId = activeSession.Id,
            Role = "assistant",
            Content = "",
            MatterId = assembled.ActiveMatter?.Id
        };

        State.Messages.Add(userMsg);
        State.Messages.Add(assistantMsg);
        SessionManager.TouchSessionOnTurn(State, activeSession, userContent, null, assembled.ActiveMatter?.Id);

        _isStreaming = true;
        _activeChatCts = new CancellationTokenSource();

        GateWindow?.PostToWeb(new
        {
            type = "chatStarted",
            userMessage = userMsg,
            assistantMessage = assistantMsg,
            sessionTitle = activeSession.Title,
            sessionId = activeSession.Id
        });

        var result = await _chatClient.StreamChatAsync(
            State.Config.Endpoint,
            _apiKey,
            State.Config.Model,
            assembled.SystemPrompt,
            assembled.SelectedHistory,
            userContent,
            requestAttachments,
            delta =>
            {
                assistantMsg.Content += delta;
                GateWindow?.PostToWeb(new
                {
                    type = "chatDelta",
                    id = assistantMsg.Id,
                    delta
                });
            },
            _activeChatCts.Token,
            enableTools: true);

        _isStreaming = false;
        _activeChatCts?.Dispose();
        _activeChatCts = null;

        // Clear single-turn transient visual frame after use
        if (_activeDeepSense is not null && _activeDeepSense.HasVisualFrame)
        {
            _activeDeepSense.HasVisualFrame = false;
            _activeDeepSense.VisualBase64 = null;
            _activeDeepSense.Tier = _activeDeepSense.HasTier1Content ? 1 : 0;
            _activeDeepSense.SourceSummary = _activeDeepSense.BuildWhisperLabel();
            GateWindow?.PostToWeb(new { type = "deepSenseUpdated", deepSense = _activeDeepSense.ToUiPreviewDto() });
        }

        bool autoSwitchedToFocus = false;
        if (result.Success)
        {
            var parsed = AdaptiveBlockParser.ParseAssistantText(result.FullText, result.ToolCalls);
            assistantMsg.Content = parsed.CleanText;
            assistantMsg.Interrupted = false;

            // Attach parsed adaptive surface (and pin as Focus Surface if mode == "focus")
            if (parsed.Surface is not null)
            {
                parsed.Surface.SessionId = activeSession.Id;
                assistantMsg.Surface = parsed.Surface;
                if (parsed.Surface.Mode == "focus")
                {
                    State.ActiveFocusSurface = parsed.Surface;
                    autoSwitchedToFocus = true;
                }
            }

            // Execute controlled LLM tool calls (gives the AI brain REAL verified hands!)
            var receiptBlocks = new List<AdaptiveBlock>();
            foreach (var tc in parsed.ToolCalls.Take(3))
            {
                var execOutcome = await ExecuteAgentToolCallAsync(tc, activeSession, assembled.ActiveMatter, excludeAmbientSense);
                if (execOutcome.ReceiptBlock is not null)
                    receiptBlocks.Add(execOutcome.ReceiptBlock);
                if (execOutcome.PinnedFocusSurface is not null)
                {
                    execOutcome.PinnedFocusSurface.SessionId = activeSession.Id;
                    State.ActiveFocusSurface = execOutcome.PinnedFocusSurface;
                    assistantMsg.Surface ??= execOutcome.PinnedFocusSurface;
                    autoSwitchedToFocus = true;
                }
            }

            if (receiptBlocks.Count > 0)
            {
                assistantMsg.Surface ??= new AdaptiveSurface
                {
                    Title = "已执行行动",
                    Mode = "inline",
                    Category = "action_receipt",
                    SessionId = activeSession.Id
                };
                assistantMsg.Surface.Blocks.InsertRange(0, receiptBlocks);
                if (string.IsNullOrWhiteSpace(assistantMsg.Content))
                    assistantMsg.Content = string.Join("\n", receiptBlocks.Select(b => b.Body).Where(x => !string.IsNullOrWhiteSpace(x)));
            }

            if (string.IsNullOrWhiteSpace(assistantMsg.Content) && assistantMsg.Surface is not null)
                assistantMsg.Content = $"已为你切出专属卡片「{assistantMsg.Surface.Title}」。";

            _runtime.Update(
                source: "nexus",
                phase: HelixPhase.Success,
                phaseReason: "对话与受控行动完成",
                health: new RuntimeHealthState { Status = "ok", Message = "运行正常", Code = "ok" });
        }
        else if (result.PartialPreserved)
        {
            assistantMsg.Content = result.FullText;
            assistantMsg.Interrupted = true;
            _runtime.Update(
                source: "nexus",
                phase: HelixPhase.Waiting,
                phaseReason: "响应已中断，保留部分内容");
        }
        else
        {
            assistantMsg.Content = result.ErrorMessage ?? "请求失败，请检查接口配置。";
            assistantMsg.Interrupted = true;
            _runtime.Update(
                source: "nexus",
                phase: HelixPhase.Error,
                phaseReason: result.ErrorMessage ?? "模型调用失败",
                health: new RuntimeHealthState { Status = "error", Message = result.ErrorMessage ?? "模型调用失败", Code = "nexus_error" });
        }

        SessionManager.TouchSessionOnTurn(State, activeSession, userContent, assistantMsg.Content, assembled.ActiveMatter?.Id);

        if (State.Config.KeepMemory)
        {
            if (State.Messages.Count > 400)
                State.Messages.RemoveRange(0, State.Messages.Count - 400);
            SaveState();
        }

        GateWindow?.PostToWeb(new
        {
            type = "chatFinished",
            id = assistantMsg.Id,
            success = result.Success,
            interrupted = assistantMsg.Interrupted,
            error = result.ErrorMessage,
            fullText = assistantMsg.Content,
            surface = assistantMsg.Surface,
            autoFocusSurface = autoSwitchedToFocus ? State.ActiveFocusSurface : null
        });
        BroadcastState();
    }

    private async Task<(AdaptiveBlock? ReceiptBlock, AdaptiveSurface? PinnedFocusSurface)> ExecuteAgentToolCallAsync(
        AgentToolCall tc,
        StrandSession session,
        HelixMatter? matter,
        bool excludeAmbientSense)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(tc.ArgumentsJson) ? "{}" : tc.ArgumentsJson);
            var args = doc.RootElement;

            switch (tc.Name.ToLowerInvariant())
            {
                case "open_resource":
                {
                    string target = args.TryGetProperty("target", out var tEl) ? tEl.GetString()?.Trim() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(target)) return (null, null);

                    var resolved = LinkCatalogService.Resolve(State.Resources, target);
                    var hit = resolved.Match ?? LinkCatalogService.SearchLocalAndForgotten(State.Resources, target, DateTimeOffset.UtcNow, 1).FirstOrDefault().Resource;
                    if (hit is not null)
                    {
                        var launch = await _actionEnv.LaunchAuthorizedResourceAsync(hit, CancellationToken.None);
                        if (launch.Invoked)
                        {
                            RecordResourceUse(hit.Path, hit.Id);
                            var ver = await _actionEnv.VerifyAppRunningAsync(hit, 2200, CancellationToken.None);
                            string statusText = ver.Verified
                                ? $"✓ 已打开「{hit.Title}」并通过窗口校验"
                                : $"✓ 已发起打开「{hit.Title}」（网页/外壳需在目标窗口确认）";
                            return (new AdaptiveBlock
                            {
                                Kind = "status",
                                Heading = $"打开资源 · {hit.Title}",
                                Body = statusText,
                                Tone = "success",
                                Actions = [new BlockAction { Label = $"再次打开 {hit.Title}", Type = "open_resource", Target = hit.Path, Style = "secondary" }]
                            }, null);
                        }
                        return (new AdaptiveBlock { Kind = "status", Heading = $"打开 {hit.Title} 失败", Body = launch.Error ?? launch.Detail, Tone = "error" }, null);
                    }

                    if (LinkCatalogService.IsWebsite(target))
                    {
                        bool sentRequest=TryLaunchSilent(target);
                        return (new AdaptiveBlock { Kind = "status", Heading = "打开网页", Body = (sentRequest?"已请求打开 ":"打开失败 ")+DisplayTarget(target), Tone = sentRequest?"info":"error" }, null);
                    }
                    return (new AdaptiveBlock { Kind = "status", Heading = "未找到对应资源", Body = $"在已扫描的应用、文档和书签中未找到「{target}」。", Tone = "warning" }, null);
                }

                case "handoff_to_resource":
                {
                    string target = args.TryGetProperty("target", out var tEl) ? tEl.GetString()?.Trim() ?? "" : "";
                    string prompt = args.TryGetProperty("prompt", out var pEl) ? pEl.GetString()?.Trim() ?? "" : "";
                    var resolved = LinkCatalogService.Resolve(State.Resources, target);
                    var hit = resolved.Match ?? State.Resources.FirstOrDefault(r => r.OwnedOrAvailable && r.Title.ContainsIgnoreCase(target));
                    if (hit is null)
                        return (new AdaptiveBlock { Kind = "status", Heading = "资源未就绪", Body = $"未在你已拥有的资源中找到「{target}」。", Tone = "warning" }, null);

                    string fullPrompt = string.IsNullOrWhiteSpace(prompt)
                        ? ResourceDispatchEngine.BuildHandoffPrompt(State, matter, hit, session.Title, _activeDeepSense, _pulse.LastExternalSnapshot, excludeAmbientSense)
                        : prompt;

                    var (run, _) = await _actionExecutor.ExecuteHandoffAsync(State, hit, matter, "understand", session.Title, fullPrompt, CancellationToken.None);
                    _lastActionRun = run;
                    State.RecentActionRuns.Add(run);
                    RecordResourceUse(hit.Path, hit.Id);
                    return (new AdaptiveBlock
                    {
                        Kind = "status",
                        Heading = $"上下文接力 → {hit.Title}",
                        Body = run.FeedbackMessage,
                        Tone = run.Status == "succeeded" ? "success" : "warning"
                    }, null);
                }

                case "search_local_resources":
                {
                    string keyword = args.TryGetProperty("keyword", out var kEl) ? kEl.GetString()?.Trim() ?? "" : "";
                    var matches = LinkCatalogService.SearchLocalAndForgotten(State.Resources, keyword, DateTimeOffset.UtcNow, 6);
                    var items = matches.Select(m => new ResourceBlockItem
                    {
                        Id = m.Resource.Id,
                        Title = m.Resource.Title,
                        PathOrUrl = m.Resource.Path,
                        Kind = m.Resource.Kind,
                        Reason = m.Resource.UsageNote,
                        Badge = m.IsForgotten ? $"遗忘 {m.DaysUntouched} 天" : (m.Resource.SourceOrigin == "bookmark" ? "书签" : m.Resource.Kind),
                        IsForgotten = m.IsForgotten,
                        SupportsHandoff = m.Resource.SupportsContextHandoff,
                        PrimaryAction = new BlockAction { Label = "打开", Type = "open_resource", Target = m.Resource.Path, Style = "primary" }
                    }).ToList();

                    var surface = new AdaptiveSurface
                    {
                        Title = string.IsNullOrWhiteSpace(keyword) ? "电脑里的相关与遗忘资料" : $"与「{keyword}」相关的本机资源",
                        Subtitle = items.Count > 0 ? $"自动从本机软件、文档与书签中捞出 {items.Count} 项（无需手动登记）" : $"本地暂未索引到含「{keyword}」的文件，可在设置添加自定义目录",
                        Mode = "focus",
                        Category = "resources",
                        Blocks = [new AdaptiveBlock { Kind = "resources", Heading = "本机检索结果", Resources = items }],
                        SteeringChips = AdaptiveBlockParser.BuildDefaultSteeringChips(string.IsNullOrWhiteSpace(keyword) ? "学习资料" : keyword)
                    };
                    return (null, surface);
                }

                case "show_focus_surface":
                {
                    string rawSurf = args.TryGetProperty("surface_json", out var sEl) ? sEl.GetString() ?? "" : args.GetRawText();
                    var surf = AdaptiveBlockParser.TryParseSurfaceJson(rawSurf);
                    if (surf is not null)
                    {
                        surf.Mode = "focus";
                        return (null, surf);
                    }
                    return (null, null);
                }
            }
        }
        catch { }
        return (null, null);
    }

    private async Task HandleExecuteBlockActionAsync(JsonElement root)
    {
        string type = root.TryGetProperty("type", out var tEl) ? tEl.GetString()?.Trim().ToLowerInvariant() ?? "" : "";
        string target = root.TryGetProperty("target", out var tgEl) ? tgEl.GetString()?.Trim() ?? "" : "";
        string payload = root.TryGetProperty("payload", out var pEl) ? pEl.GetString()?.Trim() ?? "" : "";

        switch (type)
        {
            case "open_resource":
            case "open_url":
            {
                var hit = State.Resources.FirstOrDefault(r => r.Id == target || r.Path.Equals(target, StringComparison.OrdinalIgnoreCase))
                    ?? LinkCatalogService.Resolve(State.Resources, target).Match;
                if (hit is not null)
                    ExecuteOpenPath(hit.Path, hit.Id, collapseAfter: false);
                else if (LinkCatalogService.IsWebsite(target) || (LinkCatalogService.IsLocalWindowsPath(target) && File.Exists(target)))
                {
                    bool sentRequest=TryLaunchSilent(target);
                    GateWindow?.PostToWeb(new { type = "toast", text = (sentRequest?"已请求打开 ":"打开失败 ")+DisplayTarget(target) });
                }
                else
                    GateWindow?.PostToWeb(new { type = "toast", text = $"未找到资源「{target}」" });
                break;
            }

            case "handoff_resource":
            {
                var hit = State.Resources.FirstOrDefault(r => r.Id == target)
                    ?? LinkCatalogService.Resolve(State.Resources, target).Match
                    ?? State.Resources.FirstOrDefault(r => r.OwnedOrAvailable && r.Title.ContainsIgnoreCase(target));
                if (hit is null)
                {
                    GateWindow?.PostToWeb(new { type = "toast", text = $"未找到已授权资源「{target}」" });
                    return;
                }
                var matter = State.ActiveMatterId is not null ? State.Matters.FirstOrDefault(m => m.Id == State.ActiveMatterId) : null;
                string prompt = ResourceDispatchEngine.BuildHandoffPrompt(
                    State, matter, hit, string.IsNullOrWhiteSpace(payload) ? $"协作处理：{hit.Title}" : payload,
                    _activeDeepSense, _pulse.LastExternalSnapshot, excludeAmbientSense: false);
                var (run, _) = await _actionExecutor.ExecuteHandoffAsync(State, hit, matter, "understand", payload, prompt, CancellationToken.None);
                _lastActionRun = run;
                State.RecentActionRuns.Add(run);
                RecordResourceUse(hit.Path, hit.Id);
                SaveState();
                BroadcastState();
                GateWindow?.PostToWeb(new { type = "actionExecuted", text = run.FeedbackMessage, collapse = false });
                break;
            }

            case "steer":
                CognitiveHookEngine.RecordSteeringFeedback(State.Adaptation, target);
                SaveState();
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    HideBubble();
                    GateWindow?.WakeAndOpenChat();
                    await RunNexusTurnAsync(payload, null, []);
                }
                break;

            case "send_prompt":
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    HideBubble();
                    GateWindow?.WakeAndOpenChat();
                    await RunNexusTurnAsync(payload, null, []);
                }
                break;

            case "promote_focus":
                if (_lastBubbleDecision?.Surface is not null)
                {
                    var surf = _lastBubbleDecision.Surface;
                    surf.Mode = "focus";
                    State.ActiveFocusSurface = surf;
                    HideBubble();
                    SaveState();
                    BroadcastState();
                    GateWindow?.WakeAndOpenChat();
                    GateWindow?.PostToWeb(new { type = "focusSurfaceUpdated", surface = surf, autoFocus = true });
                }
                break;
        }
    }

    private async Task HandleRegenerateLastAsync()
    {
        if (_isStreaming) return;
        var activeSession = SessionManager.EnsureSessionsInitialized(State);
        var sessMsgs = SessionManager.GetMessagesForSession(State, activeSession.Id);
        if (sessMsgs.Count < 2) return;
        var last = sessMsgs[^1];
        var prevUser = sessMsgs[^2];
        if (last.Role != "assistant" || prevUser.Role != "user") return;

        State.Messages.Remove(last);
        State.Messages.Remove(prevUser);
        await RunNexusTurnAsync(prevUser.Content, prevUser.QuotedText, prevUser.Attachments);
    }

    private string? BuildContextBadge(List<InputAttachment> attachments, AssembledContextResult? assembled = null, bool excludeAmbientSense = false)
    {
        // Keep chat stream ultra-clean: hide raw developer token telemetry inside State Inspector!
        var tags = new List<string>();
        if (assembled?.ActiveMatter is not null)
            tags.Add(assembled.ActiveMatter.Title);
        if (!excludeAmbientSense && _activeDeepSense is not null && _activeDeepSense.Tier >= 1 && _activeDeepSense.IsFresh(DateTimeOffset.UtcNow))
            tags.Add($"T{_activeDeepSense.Tier} · {_activeDeepSense.AppName}");
        if (attachments.Count > 0)
            tags.Add($"附件 · {attachments.Count}");
        return tags.Count > 0 ? string.Join(" · ", tags) : null;
    }

    private void ExecuteOpenPath(string path, string? resourceId, bool collapseAfter)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        // If already running .exe, switch directly to its window!
        if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
            Win32Interop.FocusExistingWindowForExe(path))
        {
            RecordResourceUse(path, resourceId);
            string switched="已切换到 "+DisplayTarget(path);
            RecordPulse(switched);
            GateWindow?.PostToWeb(new { type = "actionExecuted", text = switched, collapse = collapseAfter });
            return;
        }

        if (TryLaunchSilent(path))
        {
            RecordResourceUse(path, resourceId);
            string feedback="已请求打开 "+DisplayTarget(path);
            RecordPulse(feedback);
            GateWindow?.PostToWeb(new { type = "actionExecuted", text = feedback, collapse = collapseAfter });
        }
        else
        {
            GateWindow?.PostToWeb(new { type = "toast", text = $"打开失败：{path}" });
        }
    }

    private void RecordResourceUse(string path, string? resourceId)
    {
        var r = State.Resources.FirstOrDefault(x =>
            (!string.IsNullOrEmpty(resourceId) && x.Id == resourceId) ||
            x.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (r is not null)
        {
            r.UsageCount++;
            r.LastUsedUtc = DateTimeOffset.UtcNow;
            SaveState();
        }
    }

    private static bool TryLaunchSilent(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }

    private async Task HandlePickFileAttachmentAsync(bool isImage)
    {
        var dlg = new OpenFileDialog
        {
            Title = isImage ? "选择图片作为输入" : "选择文件作为输入",
            Filter = isImage
                ? "图片文件|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|所有文件|*.*"
                : "所有文件|*.*",
            Multiselect = true
        };
        if (dlg.ShowDialog() != true) return;

        foreach (string file in dlg.FileNames)
        {
            var att = BuildAttachmentFromFile(file);
            if (att is not null)
                GateWindow?.PostToWeb(new { type = "attachmentAdded", attachment = att });
        }
        await Task.CompletedTask;
    }

    private void HandlePickFolderAttachment()
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "选择文件夹作为输入" };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        string dir = dlg.SelectedPath;
        var entries = Directory.EnumerateFileSystemEntries(dir).Take(25).Select(Path.GetFileName);
        var att = new InputAttachment
        {
            Kind = "folder",
            Label = Path.GetFileName(dir),
            PathOrUrl = dir,
            PreviewText = "目录内容概览：\n" + string.Join("\n", entries)
        };
        GateWindow?.PostToWeb(new { type = "attachmentAdded", attachment = att });
    }

    private async Task HandleCaptureScreenshotAsync()
    {
        GateWindow?.Hide();
        await Task.Delay(120);
        var att = await ScreenSnipOverlay.CaptureRegionAsync();
        GateWindow?.Show();
        GateWindow?.Activate();
        if (att is not null)
            GateWindow?.PostToWeb(new { type = "attachmentAdded", attachment = att });
    }

    public static InputAttachment? BuildAttachmentFromFile(string filePath)
    {
        if (!File.Exists(filePath)) return null;
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        string name = Path.GetFileName(filePath);

        if (ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".bmp")
        {
            var fi = new FileInfo(filePath);
            if (fi.Length > 8 * 1024 * 1024) return null;
            string mime = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                _ => "image/png"
            };
            return new InputAttachment
            {
                Kind = "image",
                Label = name,
                PathOrUrl = filePath,
                Base64ImageData = Convert.ToBase64String(File.ReadAllBytes(filePath)),
                MimeType = mime
            };
        }

        string preview = "";
        if (ext is ".txt" or ".md" or ".cs" or ".py" or ".js" or ".ts" or ".json" or ".xml" or ".html" or ".css" or ".c" or ".h" or ".csv" or ".yaml" or ".yml")
        {
            try
            {
                string content = File.ReadAllText(filePath, Encoding.UTF8);
                preview = content.Length > 3000 ? content[..3000] + "\n…(已截断)" : content;
            }
            catch { }
        }

        return new InputAttachment
        {
            Kind = "file",
            Label = name,
            PathOrUrl = filePath,
            PreviewText = preview
        };
    }

    private async Task HandleScanAppsAsync(bool includeDocs = false)
    {
        var discovered = await Task.Run(WindowsAppDiscovery.DiscoverAll);
        if (includeDocs || State.Config.AutoIndexLocalDocs)
        {
            var localDocs = await Task.Run(() => WindowsLocalResourceScanner.ScanAll(State.Config.CustomScanFolders));
            discovered.AddRange(localDocs);
        }
        int before = State.Resources.Count;
        LinkCatalogService.MergeDiscoveredResources(State, discovered);
        int added = State.Resources.Count - before;
        SaveState();
        BroadcastState();
        string scopeLabel = (includeDocs || State.Config.AutoIndexLocalDocs) ? "本机应用、学习文档与书签" : "本机应用";
        var toast = new { type = "toast", text = added > 0 ? $"自动发现并新增 {added} 项{scopeLabel}" : $"扫描完成，当前资源库共 {State.Resources.Count} 项" };
        GateWindow?.PostToWeb(toast);
        SettingsWindow?.PostToWeb(toast);
    }

    private void HandleUpdateConfig(JsonElement cfgEl)
    {
        var updated = JsonSerializer.Deserialize<HelixConfig>(cfgEl.GetRawText(), HelixStore.JsonOptions);
        if (updated is null) return;

        if (updated.AutoStart != State.Config.AutoStart)
            AutoStartHelper.SetEnabled(updated.AutoStart);

        if (!updated.PulseEnabled)
            _pulse.Reset();

        updated.PulseSkips=State.Config.PulseSkips;
        updated.PulsePauses=State.Config.PulsePauses;
        State.Config = updated;
        ConfigureSensors();
        SaveState();
        BroadcastState();
    }

    private void HandleSaveApiSettings(JsonElement root)
    {
        string endpoint = root.TryGetProperty("endpoint", out var e) ? e.GetString()?.Trim() ?? "" : "";
        string model = root.TryGetProperty("model", out var m) ? m.GetString()?.Trim() ?? "" : "";
        string key = root.TryGetProperty("apiKey", out var k) ? k.GetString()?.Trim() ?? "" : "";
        bool remember = root.TryGetProperty("rememberKey", out var r) && r.GetBoolean();
        string guidance = root.TryGetProperty("customGuidance", out var g) ? g.GetString() ?? "" : State.Config.CustomGuidance;
        bool autoCtx = !root.TryGetProperty("autoContextEnabled", out var ac) || ac.GetBoolean();

        State.Config.Endpoint = endpoint;
        State.Config.Model = model;
        State.Config.RememberKey = remember;
        State.Config.CustomGuidance = guidance;
        State.Config.AutoContextEnabled = autoCtx;

        if (!string.IsNullOrEmpty(key) && !key.StartsWith("••••"))
            _apiKey = key;

        if (remember && !string.IsNullOrEmpty(_apiKey))
            CredentialVault.WriteApiKey(endpoint, _apiKey);
        else if (!remember)
            CredentialVault.DeleteApiKey();

        SaveState();
        BroadcastState();
        SettingsWindow?.PostToWeb(new { type = "toast", text = "智能连接配置已保存" });
    }

    private async Task HandleTestApiConnectionAsync(JsonElement root)
    {
        string endpoint = root.TryGetProperty("endpoint", out var e) ? e.GetString()?.Trim() ?? "" : State.Config.Endpoint;
        string model = root.TryGetProperty("model", out var m) ? m.GetString()?.Trim() ?? "" : State.Config.Model;
        string key = root.TryGetProperty("apiKey", out var k) ? k.GetString()?.Trim() ?? "" : "";
        if (string.IsNullOrEmpty(key) || key.StartsWith("••••")) key = _apiKey;

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var (ok, message) = await _chatClient.TestConnectionAsync(endpoint, key, model, cts.Token);
        SettingsWindow?.PostToWeb(new { type = "apiTestResult", ok, message });
    }

    private void HandleAddResource(JsonElement root)
    {
        string title = root.TryGetProperty("title", out var t) ? t.GetString()?.Trim() ?? "" : "";
        string path = root.TryGetProperty("path", out var p) ? p.GetString()?.Trim() ?? "" : "";
        string note = root.TryGetProperty("usageNote", out var n) ? n.GetString()?.Trim() ?? "" : "";
        if (string.IsNullOrWhiteSpace(path)) return;

        var res = new LinkResource
        {
            Title = string.IsNullOrWhiteSpace(title) ? LinkCatalogService.CleanDisplayName(path) : title,
            Path = path,
            Kind = LinkCatalogService.InferKind(path),
            UsageNote = note,
            ShareWithAi = true
        };
        if (root.TryGetProperty("aliases", out var al) && al.ValueKind == JsonValueKind.String)
        {
            res.Aliases = (al.GetString() ?? "").Split([',', '，', ';', '；'], StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }
        if (root.TryGetProperty("strengths", out var st) && st.ValueKind == JsonValueKind.String)
        {
            res.Strengths = (st.GetString() ?? "").Split([',', '，', ';', '；', '/'], StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }
        ResourceDispatchEngine.EnrichResourceProfile(res);
        State.Resources.Insert(0, res);
        SaveState();
        BroadcastState();
    }

    private void HandleUpdateResource(JsonElement root)
    {
        string id = root.GetProperty("id").GetString() ?? "";
        var res = State.Resources.FirstOrDefault(r => r.Id == id);
        if (res is null) return;
        if (root.TryGetProperty("title", out var t)) res.Title = t.GetString()?.Trim() ?? res.Title;
        if (root.TryGetProperty("usageNote", out var n)) res.UsageNote = n.GetString()?.Trim() ?? res.UsageNote;
        if (root.TryGetProperty("shareWithAi", out var s)) res.ShareWithAi = s.GetBoolean();
        if (root.TryGetProperty("ownedOrAvailable", out var ow)) res.OwnedOrAvailable = ow.GetBoolean();
        if (root.TryGetProperty("supportsContextHandoff", out var ho)) res.SupportsContextHandoff = ho.GetBoolean();
        if (root.TryGetProperty("strengths", out var st) && st.ValueKind == JsonValueKind.String)
            res.Strengths = (st.GetString() ?? "").Split([',', '，', ';', '；', '/'], StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        if (root.TryGetProperty("aliases", out var a) && a.ValueKind == JsonValueKind.String)
            res.Aliases = (a.GetString() ?? "").Split([',', '，'], StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
        SaveState();
        BroadcastState();
    }

    private void HandleDeleteResource(string id)
    {
        State.Resources.RemoveAll(r => r.Id == id);
        SaveState();
        BroadcastState();
    }

    private void HandleAddMemoryNote(JsonElement root)
    {
        string content = root.TryGetProperty("content", out var c) ? c.GetString()?.Trim() ?? "" : "";
        string category = root.TryGetProperty("category", out var cat) ? cat.GetString() ?? "preference" : "preference";
        if (string.IsNullOrWhiteSpace(content)) return;
        State.MemoryNotes.Add(new StrandMemoryNote { Category = category, Content = content, Source = "user" });
        SaveState();
        BroadcastState();
    }

    private void HandleBubbleAction(JsonElement root)
    {
        string choice = root.TryGetProperty("choice", out var c) ? c.GetString() ?? "ignore" : "ignore";
        string actionType = root.TryGetProperty("actionType", out var at) ? at.GetString() ?? "" : "";
        string category = root.TryGetProperty("category", out var cat) ? cat.GetString() ?? "general" : "general";
        int kindIndex = root.TryGetProperty("kindIndex", out var k) ? k.GetInt32() : 0;
        bool isPreview = root.TryGetProperty("isPreview", out var p) && p.GetBoolean();
        string triggerApp = root.TryGetProperty("triggerApp", out var ta) ? ta.GetString() ?? "" : "";
        string targetApp = root.TryGetProperty("targetApp", out var tb) ? tb.GetString() ?? "" : "";
        string payload = root.TryGetProperty("payload", out var pl) ? pl.GetString() ?? "" : "";
        string reason = root.TryGetProperty("reason", out var rs) ? rs.GetString() ?? "" : "";

        HideBubble();

        if (!isPreview)
        {
            _pulse.RecordFeedback(State.Config, kindIndex, choice == "auto_always" || choice == "once" ? "accept" : choice);
            PrimeDecisionEngine.ApplyFeedback(State.Adaptation, category, choice, DateTimeOffset.UtcNow);
            SaveState();
            BroadcastState();
        }

        if (actionType == "open_bundle" && root.TryGetProperty("paths", out var pathsEl) && pathsEl.ValueKind == JsonValueKind.Array)
        {
            var paths = pathsEl.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            StartBatch(paths);
            return;
        }

        if (actionType == "open_resource")
        {
            string resPath = root.TryGetProperty("resourcePath", out var rp) ? rp.GetString() ?? "" : "";
            string resId = root.TryGetProperty("resourceId", out var rid) ? rid.GetString() ?? "" : "";
            var authorized = State.Resources.FirstOrDefault(r =>
                (!string.IsNullOrEmpty(resId) && r.Id == resId) ||
                (!string.IsNullOrEmpty(resPath) && r.Path.Equals(resPath, StringComparison.OrdinalIgnoreCase)));
            if (authorized is not null)
                ExecuteOpenPath(authorized.Path, authorized.Id, collapseAfter: false);
            return;
        }

        if (actionType == "auto_pair_always")
        {
            if (isPreview)
            {
                GateWindow?.PostToWeb(new { type = "dnaHint", level = 2, text = "预览：正式场景下点击「以后自动」才会建立可控自动化规则" });
                return;
            }
            if (!string.IsNullOrEmpty(triggerApp) && !string.IsNullOrEmpty(targetApp))
            {
                if (RepetitionDetector.WouldCreateCycle(State.PairRules, triggerApp, targetApp))
                {
                    GateWindow?.PostToWeb(new { type = "dnaHint", level = 2, text = "检测到规则会形成循环触发，已拦截建立" });
                    return;
                }
                State.PairRules.Add(new AppPairRule
                {
                    TriggerPath = triggerApp,
                    TargetPath = targetApp,
                    TriggerName = LinkCatalogService.CleanDisplayName(triggerApp),
                    TargetName = LinkCatalogService.CleanDisplayName(targetApp),
                    Mode = "persistent",
                    TriggerReason = string.IsNullOrWhiteSpace(reason) ? "用户明确授权重复动作代办" : reason
                });
                SaveState();
                BroadcastState();
                GateWindow?.PostToWeb(new { type = "dnaHint", level = 2, text = "已建立自动代办规则，可在设置中心 → 自动化随时暂停或撤销" });
            }
            return;
        }

        if (actionType == "auto_pair_once")
        {
            // Explicit single-run: NEVER becomes permanent automation!
            bool sentOnce=!isPreview && !string.IsNullOrEmpty(targetApp) && TryLaunchSilent(targetApp);
            GateWindow?.PostToWeb(new { type = "dnaHint", level = 2, text = isPreview ? "预览：「仅这一次」不会建立永久自动规则" : (sentOnce?"已请求打开 ":"未能打开 ")+DisplayTarget(targetApp) });
            return;
        }

        if (actionType == "promote_focus")
        {
            if (_lastBubbleDecision?.Surface is not null)
            {
                var surf = _lastBubbleDecision.Surface;
                surf.Mode = "focus";
                State.ActiveFocusSurface = surf;
                SaveState();
                BroadcastState();
                GateWindow?.WakeAndOpenChat();
                GateWindow?.PostToWeb(new { type = "focusSurfaceUpdated", surface = surf, autoFocus = true });
            }
            return;
        }

        if (actionType is "handoff_resource" or "open_url" or "steer" or "send_prompt")
        {
            string target = root.TryGetProperty("target", out var tg) ? tg.GetString()?.Trim() ?? "" : "";
            string actPayload = string.IsNullOrWhiteSpace(payload) && root.TryGetProperty("text", out var tx) ? tx.GetString()?.Trim() ?? "" : payload;
            var syntheticJson = JsonSerializer.Serialize(new { type = actionType, target, payload = actPayload });
            _ = HandleExecuteBlockActionAsync(JsonDocument.Parse(syntheticJson).RootElement);
            return;
        }

        if (actionType == "expand_chat" || choice == "reply")
        {
            GateWindow?.WakeAndOpenChat(prefill: payload);
        }
    }

    private void HandleBubbleResponse(JsonElement root) => HandleBubbleAction(root);

    private void OnPulseTick()
    {
        IntPtr fg = Win32Interop.GetForegroundWindow();
        if (fg == IntPtr.Zero) return;

        Win32Interop.GetWindowThreadProcessId(fg, out uint pid);
        if (pid == (uint)Process.GetCurrentProcess().Id) return; // NEVER overwrite pre-wake context with Helix itself!

        bool isFull = Win32Interop.IsWindowFullscreen(fg);
        if (State.Config.FullscreenHide && !_isGateExpanded)
            GateWindow?.SetFullscreenHidden(isFull);

        ObservePulse(fg, isFull);
        if (!State.Config.PulseEnabled || isFull) return;

        string? exe = Win32Interop.GetProcessImagePath(pid);
        if (string.IsNullOrWhiteSpace(exe)) return;

        string title = State.Config.WindowTitleEnabled ? Win32Interop.GetWindowTitle(fg) : "";
        _lastExternalHwnd = fg;
        _lastExternalExePath = exe;
        _lastExternalTitle = title;
        uint idle = Win32Interop.GetIdleMilliseconds();
        var nowUtc = DateTimeOffset.UtcNow;

        // 1. L5 Silent Authorized Execution: Evaluate active App-Pair auto-delegation rules
        var triggeredRule = _pulse.EvaluateAppPairs(
            State.PairRules, exe, pid, Win32Interop.HasVisibleWindowForExe);
        if (triggeredRule is not null)
        {
            bool launched = TryLaunchSilent(triggeredRule.TargetPath);
            var report=(launched?"自动代办 · 已请求打开 ":"自动代办 · 打开失败 ")+triggeredRule.TargetName;
            RecordPulse(report);
            GateWindow?.PostToWeb(new {type="dnaHint",level=2,text=report});
            triggeredRule.LastTriggeredUtc = nowUtc;
            State.AutomationLogs.Add(new AutomationExecutionLog
            {
                TimestampUtc = nowUtc,
                RuleId = triggeredRule.Id,
                TriggerName = triggeredRule.TriggerName,
                TargetName = triggeredRule.TargetName,
                Outcome = launched ? "launched" : "failed",
                Reason = triggeredRule.TriggerReason
            });
            if (State.AutomationLogs.Count > 30)
                State.AutomationLogs.RemoveRange(0, State.AutomationLogs.Count - 30);

            if (launched)
            {
                State.Adaptation.ActionsAutomatedCount++;
                State.Adaptation.ManualStepsSavedCount++;
            }
            if (triggeredRule.Mode == "once")
                State.PairRules.Remove(triggeredRule);
            SaveState();
        }

        // 2. Observe activity & update pre-wake snapshot + candidate offers
        var offer = _pulse.ObserveSample(
            State.Config, State.PairRules, exe, title, idle, nowUtc, isFull);

        // 3. Observe ordered repetition patterns (3+ distinct episodes -> explicit 3-choice authorization)
        var repetitionDecision = _repetition.ObserveAppTransition(State, exe, nowUtc);

        // 4. Compute focus state & interruption cost and publish to authoritative RuntimeStore on real changes
        var snap = _pulse.LastExternalSnapshot;
        string focusState = "unknown";
        double interruptionCost = 0.5;
        if (snap.Valid)
        {
            focusState = idle >= (uint)Math.Max(1500, State.Config.FocusPauseMs)
                ? "idle"
                : (snap.SteadySeconds >= 20 ? "focused" : "transitioning");
            interruptionCost = focusState == "focused" ? 0.82 : (focusState == "transitioning" ? 0.45 : 0.18);
            string pKey = $"{snap.AppName}|{focusState}";
            if (pKey != _lastPublishedPerceptionKey)
            {
                _lastPublishedPerceptionKey = pKey;
                var curPhase = _runtime.GetSnapshot().PhaseEnum;
                bool canPulsePerceive = !_isGateExpanded && !_isStreaming && curPhase == HelixPhase.Idle;
                _runtime.Update(
                    source: "sense_pulse",
                    phase: canPulsePerceive ? HelixPhase.Perceiving : null,
                    phaseReason: $"感知到前台应用：{snap.AppName}",
                    perception: new RuntimePerceptionState
                    {
                        Status = "active",
                        ActiveApp = snap.AppName,
                        FocusState = focusState,
                        InterruptionCost = interruptionCost,
                        Confidence = 1.0,
                        LastEventUtc = snap.SampledAtUtc
                    });
                if (canPulsePerceive)
                {
                    _runtime.TrySetPhase(HelixPhase.Idle, "sense_pulse", "感知事件记录完成");
                }
            }
        }

        // 5. Route candidate decision through L0–L5 PrimeDecisionEngine (focus + cost + cooldown gated!)
        PrimeDecision? candidate = repetitionDecision
            ?? (offer is not null ? PrimeDecisionEngine.FromProactiveOffer(offer, State) : null);

        if (candidate is null && State.Config.CognitiveHooksEnabled && focusState == "idle" && idle >= 45_000 && snap.Valid)
        {
            bool hasForgottenDoc = State.Resources.Any(r =>
                r.Kind == "file" && r.LastModifiedUtc is not null && (nowUtc - r.LastModifiedUtc.Value).TotalDays >= 7);
            if (hasForgottenDoc)
                candidate = CognitiveHookEngine.BuildCognitiveHookDecision(State, "forgotten_resource_hook", nowUtc, isPreview: false);
        }

        if (candidate is not null && !_isGateExpanded && BubbleWindow is null)
        {
            if(card!=null || queued || kind.Length>0)return;
            var gated = PrimeDecisionEngine.EvaluateAndGate(State, candidate, focusState, interruptionCost, nowUtc);
            if (gated.Level == InteractionLevel.L0_Silent)
                return;

            if (State.Config.AiProactiveEnabled && !string.IsNullOrEmpty(_apiKey) &&
                gated.Level == InteractionLevel.L3_ActionBubble &&
                (nowUtc - _lastAiProactiveCheck).TotalMinutes >= 10)
            {
                _lastAiProactiveCheck = nowUtc;
                _ = AssessAndShowDecisionAsync(gated, focusState, interruptionCost);
            }
            else
            {
                ShowDecision(gated);
            }
        }
    }

    private async Task AssessAndShowDecisionAsync(PrimeDecision candidate, string focusState, double interruptionCost)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var ai = await _chatClient.AssessPrimeDecisionAsync(
                State.Config.Endpoint,
                _apiKey,
                State.Config.Model,
                State,
                candidate.Reason,
                focusState,
                interruptionCost,
                cts.Token);

            if (ai is not null)
            {
                if (ai.Level == InteractionLevel.L0_Silent || ai.Decision == "silent") return;
                if (!string.IsNullOrWhiteSpace(ai.Message)) candidate.Message = ai.Message;
                if (!string.IsNullOrWhiteSpace(ai.Detail)) candidate.Detail = ai.Detail;
                if (ai.Level < candidate.Level) candidate.Level = ai.Level;
            }
        }
        catch { }
        ShowDecision(candidate);
    }

    private static string MaskKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "";
        if (key.Length <= 8) return "••••••••";
        return $"{key[..4]}••••{key[^4..]}";
    }

    public void Dispose()
    {
        _pulseTimer.Stop();
        StopPreview();
        _activeChatCts?.Cancel();
        _activeActionCts?.Cancel();
        _chatClient.Dispose();
    }
}
