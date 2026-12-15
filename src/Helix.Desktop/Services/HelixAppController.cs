using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Helix.Core.Link;
using Helix.Core.Migration;
using Helix.Core.Models;
using Helix.Core.Nexus;
using Helix.Core.Pulse;
using Helix.Core.Reach;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Windows;
using Microsoft.Win32;
using Application = System.Windows.Application;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace Helix.Desktop.Services;

/// <summary>
/// Central coordinator bridging Helix.Core with native Windows capabilities (Pulse, Link, Reach,
/// Credential Vault, v0.14.1 migration) and the three Helix v0.15 UI surfaces:
/// Gate (DNA + Input + Chat), Settings Center, and Proactive Inquiry Bubble.
/// </summary>
public sealed class HelixAppController : IDisposable
{
    private readonly HelixStore _store;
    private readonly PulseEngine _pulse = new();
    private readonly NexusChatClient _chatClient = new();
    private readonly DispatcherTimer _pulseTimer;
    private readonly string _dataDir;

    private CancellationTokenSource? _activeChatCts;
    private DateTimeOffset _lastAiProactiveCheck = DateTimeOffset.MinValue;
    private string _apiKey = "";
    private bool _isStreaming;
    private bool _isGateExpanded;

    public HelixState State { get; private set; }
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

        State = InitializeOrMigrateState(localAppData);
        LoadApiKeyFromVault();
        State.Config.AutoStart = AutoStartHelper.IsEnabled();

        if (State.Config.AutoDiscoverAppsOnStart && State.Resources.Count < 15)
        {
            _ = Task.Run(() =>
            {
                var found = WindowsAppDiscovery.DiscoverAll();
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
    }

    private HelixState InitializeOrMigrateState(string localAppData)
    {
        if (_store.Exists)
        {
            var loaded = _store.LoadOrCreate();
            LinkCatalogService.SeedDefaultResources(loaded);
            return loaded;
        }

        var state = new HelixState();
        TryMigrateFromLegacyV0141(localAppData, state);
        LinkCatalogService.SeedDefaultResources(state);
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
        if (expanded) HideBubble();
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
        Application.Current.Dispatcher.Invoke(() =>
        {
            if (_isGateExpanded && !offer.IsPreview) return;
            if (BubbleWindow is null || !BubbleWindow.IsLoaded)
            {
                BubbleWindow = new BubbleWindow(this);
                BubbleWindow.Closed += (_, _) => BubbleWindow = null;
            }
            BubbleWindow.ShowOffer(offer, GateWindow);
        });
    }

    public void HideBubble()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            BubbleWindow?.HideOffer();
        });
    }

    public object BuildFullUiPayload() => new
    {
        version = State.Version,
        config = State.Config,
        hasApiKey = !string.IsNullOrWhiteSpace(_apiKey),
        apiKeyMask = MaskKey(_apiKey),
        apiPresets = NexusPromptBuilder.BuiltInPresets,
        resources = State.Resources,
        messages = State.Messages,
        memoryNotes = State.MemoryNotes,
        pairRules = State.PairRules,
        sceneRules = State.SceneRules,
        migration = State.Migration,
        pulseSnapshot = _pulse.LastExternalSnapshot,
        dataDir = _dataDir,
        isStreaming = _isStreaming
    };

    public void BroadcastState()
    {
        var msg = new { type = "state", payload = BuildFullUiPayload() };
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
                int okCount = 0;
                foreach (string p in paths)
                {
                    if (TryLaunchSilent(p)) okCount++;
                }
                GateWindow?.PostToWeb(new { type = "toast", text = $"已为你准备好 {okCount}/{paths.Count} 项资源" });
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

            case "clearMessages":
                State.Messages.Clear();
                SaveState();
                BroadcastState();
                break;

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
                ShowBubble(PulseEngine.CreatePreviewOffer());
                break;

            case "resetProactiveLearning":
                _pulse.ResetFeedbackLearning(State.Config);
                SaveState();
                BroadcastState();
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
        }

        // Send to Nexus AI!
        await RunNexusTurnAsync(text, quotedText, attachments);
    }

    private async Task RunNexusTurnAsync(string text, string? quotedText, List<InputAttachment> attachments)
    {
        if (_isStreaming) return;
        if (string.IsNullOrWhiteSpace(State.Config.Endpoint) || string.IsNullOrWhiteSpace(State.Config.Model))
        {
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

        var userMsg = new StrandMessage
        {
            Role = "user",
            Content = userContent,
            QuotedText = quotedText,
            Attachments = attachments,
            ContextBadge = BuildContextBadge(attachments)
        };
        var assistantMsg = new StrandMessage
        {
            Role = "assistant",
            Content = ""
        };

        var historyBefore = State.Messages.ToList();
        State.Messages.Add(userMsg);
        State.Messages.Add(assistantMsg);
        _isStreaming = true;
        _activeChatCts = new CancellationTokenSource();

        GateWindow?.PostToWeb(new
        {
            type = "chatStarted",
            userMessage = userMsg,
            assistantMessage = assistantMsg
        });

        string sysPrompt = NexusPromptBuilder.BuildSystemPrompt(
            State,
            _pulse.LastExternalSnapshot,
            DateTimeOffset.Now,
            attachments);

        var result = await _chatClient.StreamChatAsync(
            State.Config.Endpoint,
            _apiKey,
            State.Config.Model,
            sysPrompt,
            historyBefore,
            userContent,
            attachments,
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
            _activeChatCts.Token);

        _isStreaming = false;
        _activeChatCts?.Dispose();
        _activeChatCts = null;

        if (result.Success)
        {
            assistantMsg.Content = result.FullText;
            assistantMsg.Interrupted = false;
        }
        else if (result.PartialPreserved)
        {
            assistantMsg.Content = result.FullText;
            assistantMsg.Interrupted = true;
        }
        else
        {
            assistantMsg.Content = result.ErrorMessage ?? "请求失败，请检查接口配置。";
            assistantMsg.Interrupted = true;
        }

        if (State.Config.KeepMemory)
        {
            // Keep up to 120 recent messages in continuous Strand memory
            if (State.Messages.Count > 120)
                State.Messages.RemoveRange(0, State.Messages.Count - 120);
            SaveState();
        }

        GateWindow?.PostToWeb(new
        {
            type = "chatFinished",
            id = assistantMsg.Id,
            success = result.Success,
            interrupted = assistantMsg.Interrupted,
            error = result.ErrorMessage,
            fullText = assistantMsg.Content
        });
        SettingsWindow?.PostToWeb(new { type = "state", payload = BuildFullUiPayload() });
    }

    private async Task HandleRegenerateLastAsync()
    {
        if (_isStreaming || State.Messages.Count < 2) return;
        var last = State.Messages[^1];
        if (last.Role != "assistant") return;
        var prevUser = State.Messages[^2];
        if (prevUser.Role != "user") return;

        State.Messages.RemoveAt(State.Messages.Count - 1);
        State.Messages.RemoveAt(State.Messages.Count - 1);
        await RunNexusTurnAsync(prevUser.Content, prevUser.QuotedText, prevUser.Attachments);
    }

    private string? BuildContextBadge(List<InputAttachment> attachments)
    {
        var tags = new List<string>();
        if (State.Config.PulseEnabled && State.Config.ShareActivityWithAi &&
            _pulse.LastExternalSnapshot.IsFresh(DateTimeOffset.UtcNow, 300))
        {
            tags.Add($"感知 · {_pulse.LastExternalSnapshot.AppName}");
        }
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
            if (collapseAfter) GateWindow?.PostToWeb(new { type = "actionExecuted", text = $"已切换到 {LinkCatalogService.CleanDisplayName(path)}", collapse = true });
            return;
        }

        if (TryLaunchSilent(path))
        {
            RecordResourceUse(path, resourceId);
            if (collapseAfter) GateWindow?.PostToWeb(new { type = "actionExecuted", text = $"已打开 {LinkCatalogService.CleanDisplayName(path)}", collapse = true });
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

    private async Task HandleScanAppsAsync()
    {
        var discovered = await Task.Run(WindowsAppDiscovery.DiscoverAll);
        int before = State.Resources.Count;
        LinkCatalogService.MergeDiscoveredResources(State, discovered);
        int added = State.Resources.Count - before;
        SaveState();
        BroadcastState();
        var toast = new { type = "toast", text = added > 0 ? $"自动发现并新增 {added} 个本机应用" : $"扫描完成，当前资源库共 {State.Resources.Count} 项" };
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

        State.Config = updated;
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

    private void HandleBubbleResponse(JsonElement root)
    {
        string choice = root.TryGetProperty("choice", out var c) ? c.GetString() ?? "ignore" : "ignore";
        int kindIndex = root.TryGetProperty("kindIndex", out var k) ? k.GetInt32() : 0;
        bool isPreview = root.TryGetProperty("isPreview", out var p) && p.GetBoolean();
        string triggerApp = root.TryGetProperty("triggerApp", out var ta) ? ta.GetString() ?? "" : "";
        string targetApp = root.TryGetProperty("targetApp", out var tb) ? tb.GetString() ?? "" : "";
        string title = root.TryGetProperty("title", out var ti) ? ti.GetString() ?? "" : "";

        HideBubble();
        if (!isPreview)
        {
            _pulse.RecordFeedback(State.Config, kindIndex, choice);
            SaveState();
        }

        if (choice == "accept")
        {
            if (isPreview || kindIndex == 1 || kindIndex == 3)
            {
                GateWindow?.WakeAndOpenChat(prefill: isPreview ? "帮我梳理刚才正在看的资料重点" : $"关于「{title}」，帮我整理一下");
            }
            else if (kindIndex == 0 && !string.IsNullOrEmpty(triggerApp) && !string.IsNullOrEmpty(targetApp))
            {
                State.PairRules.Add(new AppPairRule
                {
                    TriggerPath = triggerApp,
                    TargetPath = targetApp,
                    TriggerName = LinkCatalogService.CleanDisplayName(triggerApp),
                    TargetName = LinkCatalogService.CleanDisplayName(targetApp),
                    Mode = "persistent"
                });
                SaveState();
                BroadcastState();
                GateWindow?.PostToWeb(new { type = "toast", text = "已建立自动配对规则，可在设置中心 → 自动化随时暂停或撤销" });
            }
        }
        else if (choice == "reply")
        {
            GateWindow?.WakeAndOpenChat(prefill: "");
        }
    }

    private void OnPulseTick()
    {
        IntPtr fg = Win32Interop.GetForegroundWindow();
        if (fg == IntPtr.Zero) return;

        Win32Interop.GetWindowThreadProcessId(fg, out uint pid);
        if (pid == (uint)Process.GetCurrentProcess().Id) return; // NEVER overwrite pre-wake context with Helix itself!

        bool isFull = Win32Interop.IsWindowFullscreen(fg);
        if (State.Config.FullscreenHide && !_isGateExpanded)
            GateWindow?.SetFullscreenHidden(isFull);

        if (!State.Config.PulseEnabled || isFull) return;

        string? exe = Win32Interop.GetProcessImagePath(pid);
        if (string.IsNullOrWhiteSpace(exe)) return;

        string title = State.Config.WindowTitleEnabled ? Win32Interop.GetWindowTitle(fg) : "";
        uint idle = Win32Interop.GetIdleMilliseconds();

        // 1. Evaluate active App-Pair auto-delegation rules
        var triggeredRule = _pulse.EvaluateAppPairs(
            State.PairRules, exe, pid, Win32Interop.HasVisibleWindowForExe);
        if (triggeredRule is not null)
        {
            TryLaunchSilent(triggeredRule.TargetPath);
            if (triggeredRule.Mode == "once")
                State.PairRules.Remove(triggeredRule);
            SaveState();
        }

        // 2. Observe activity & update pre-wake snapshot + proactive candidate
        var offer = _pulse.ObserveSample(
            State.Config, State.PairRules, exe, title, idle, DateTimeOffset.UtcNow, isFull);

        if (offer is not null && !_isGateExpanded && BubbleWindow is null)
        {
            if (State.Config.AiProactiveEnabled && !string.IsNullOrEmpty(_apiKey) &&
                (DateTimeOffset.UtcNow - _lastAiProactiveCheck).TotalMinutes >= 10)
            {
                _lastAiProactiveCheck = DateTimeOffset.UtcNow;
                _ = AssessAndShowOfferAsync(offer);
            }
            else
            {
                ShowBubble(offer);
            }
        }
    }

    private async Task AssessAndShowOfferAsync(ProactiveOffer candidate)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var ai = await _chatClient.AssessProactiveAsync(
                State.Config.Endpoint,
                _apiKey,
                State.Config.Model,
                candidate.Kind,
                candidate.Reason,
                cts.Token);

            if (ai is not null)
            {
                if (!ai.ShouldAsk) return;
                if (!string.IsNullOrWhiteSpace(ai.Question)) candidate.Title = ai.Question;
                if (!string.IsNullOrWhiteSpace(ai.Detail)) candidate.Detail = ai.Detail;
            }
        }
        catch { }
        ShowBubble(candidate);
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
        _activeChatCts?.Cancel();
        _chatClient.Dispose();
    }
}
