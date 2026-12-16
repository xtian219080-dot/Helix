using System.Security.Cryptography;
using System.Text;
using Helix.Core.Context;
using Helix.Core.Models;
using Helix.Core.State;

namespace Helix.Core.Actions;

/// <summary>
/// Controlled Action Execution &amp; Verification Engine.
/// Executes structured ActionRun plans step-by-step against IActionEnvironment, updates the single
/// authoritative HelixRuntimeStore on every transition, verifies real OS app state &amp; clipboard hash
/// read-back (NEVER logging clipboard bodies), and synthesizes strictly truthful feedback.
/// </summary>
public sealed class ActionExecutor
{
    private readonly IActionEnvironment _env;
    private readonly HelixRuntimeStore _runtime;

    public ActionExecutor(IActionEnvironment env, HelixRuntimeStore runtime)
    {
        _env = env;
        _runtime = runtime;
    }

    public async Task<ActionRun> ExecutePrepRunAsync(
        HelixState state,
        PlannedPrepIntent planned,
        PulseSnapshot? perception,
        DateTimeOffset nowLocal,
        Func<HelixMatter, AssembledContextResult, CancellationToken, Task<string?>>? customPromptGenerator = null,
        CancellationToken ct = default)
    {
        var run = planned.Plan ?? throw new ArgumentException("Planned intent has no ActionRun plan.", nameof(planned));
        var matter = planned.Matter ?? throw new ArgumentException("Planned intent has no Matter.", nameof(planned));
        run.Status = "running";

        PublishActionRuntime(run, HelixPhase.Thinking, "开始执行意图准备计划", 0);

        AssembledContextResult? assembled = null;
        string generatedPrompt = "";
        bool appVerified = false;
        bool appUnverified = false;
        bool clipboardVerified = false;
        bool clipboardUnverified = false;

        try
        {
            for (int i = 0; i < run.Steps.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var step = run.Steps[i];
                step.StartedAtUtc = DateTimeOffset.UtcNow;
                step.AttemptCount++;

                switch (step.Kind)
                {
                    case ActionStepKind.IdentifyMatter:
                        step.Status = ActionStepStatus.Running;
                        PublishActionRuntime(run, HelixPhase.Perceiving, step.Label, i);
                        state.ActiveMatterId = matter.Id;
                        _runtime.Update(
                            source: "action_executor",
                            activeMatter: new ActiveMatterRef
                            {
                                Id = matter.Id,
                                Title = matter.Title,
                                Status = matter.Status,
                                Goal = matter.Goal,
                                UpdatedAtUtc = matter.UpdatedAtUtc
                            });
                        step.Status = ActionStepStatus.Succeeded;
                        step.VerificationDetail = $"已定位事情：{matter.Title} ({matter.Id})";
                        step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        break;

                    case ActionStepKind.AssembleContext:
                        step.Status = ActionStepStatus.Running;
                        PublishActionRuntime(run, HelixPhase.Thinking, step.Label, i);
                        assembled = MatterContextAssembler.AssembleContext(
                            state, run.IntentText, perception, nowLocal, forcedMatter: matter);
                        _runtime.Update(
                            source: "context_assembler",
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
                                TotalCount = state.MemoryNotes.Count,
                                LastRetrievedUtc = DateTimeOffset.UtcNow
                            });
                        step.Status = ActionStepStatus.Succeeded;
                        step.VerificationDetail = $"已组装上下文：{assembled.Snapshot.UsedTokens}/{assembled.Snapshot.BudgetTokens} tokens（{assembled.Snapshot.Sources.Count} 个来源）";
                        step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        break;

                    case ActionStepKind.GenerateBriefPrompt:
                        step.Status = ActionStepStatus.Running;
                        PublishActionRuntime(run, HelixPhase.Thinking, step.Label, i);
                        string? custom = null;
                        if (customPromptGenerator is not null && assembled is not null)
                        {
                            try
                            {
                                using var genCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                                genCts.CancelAfter(step.TimeoutMs);
                                custom = await customPromptGenerator(matter, assembled, genCts.Token);
                            }
                            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                            {
                                // Fallback to deterministic handoff prompt on generator timeout
                            }
                        }

                        generatedPrompt = !string.IsNullOrWhiteSpace(custom)
                            ? custom!.Trim()
                            : ActionPlanner.BuildDeterministicHandoffPrompt(
                                matter,
                                run.TargetToolName,
                                assembled?.SelectedHistory ?? []);

                        if (string.IsNullOrWhiteSpace(generatedPrompt))
                        {
                            step.Status = ActionStepStatus.Failed;
                            step.ErrorMessage = "未能生成有效研发提示词";
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                            SkipRemaining(run, i + 1);
                            return FinalizeRun(run, "failed", "研发提示词生成失败，未执行后续操作。", step.ErrorMessage, HelixPhase.Error);
                        }

                        // Record ONLY length and short SHA-256 prefix — NEVER store clipboard body in logs!
                        string hashHex = ComputeSha256Hex(generatedPrompt);
                        run.GeneratedContentLength = generatedPrompt.Length;
                        run.GeneratedContentSha256Prefix = hashHex[..12];
                        run.PreservedClipboardContent = generatedPrompt;

                        step.Status = ActionStepStatus.Succeeded;
                        step.VerificationDetail = $"已生成提示词（{generatedPrompt.Length} 字符，SHA256:{hashHex[..8]}）";
                        step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        break;

                    case ActionStepKind.LaunchAuthorizedApp:
                        step.Status = ActionStepStatus.Running;
                        PublishActionRuntime(run, HelixPhase.Acting, step.Label, i);
                        if (planned.AuthorizedResource is null)
                        {
                            step.Status = ActionStepStatus.Failed;
                            step.ErrorMessage = $"未在已授权资源目录中找到「{run.TargetToolName}」";
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                            SkipRemaining(run, i + 1);
                            return FinalizeRun(
                                run,
                                "failed",
                                $"未在已授权资源目录中找到 {run.TargetToolName}，无法自动启动；研发提示词已保留，请先登记资源或手动复制。",
                                step.ErrorMessage,
                                HelixPhase.Error);
                        }

                        using (var launchCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            launchCts.CancelAfter(step.TimeoutMs);
                            var launchRes = await _env.LaunchAuthorizedResourceAsync(planned.AuthorizedResource, launchCts.Token);
                            if (!launchRes.Invoked)
                            {
                                step.Status = ActionStepStatus.Failed;
                                step.ErrorMessage = launchRes.Error ?? launchRes.Detail;
                                step.FinishedAtUtc = DateTimeOffset.UtcNow;
                                SkipRemaining(run, i + 1);
                                return FinalizeRun(
                                    run,
                                    "failed",
                                    $"{run.TargetToolName} 启动失败（{step.ErrorMessage}）；研发提示词已保留，未假装复制成功。",
                                    step.ErrorMessage,
                                    HelixPhase.Error);
                            }

                            step.Status = ActionStepStatus.Succeeded;
                            step.VerificationDetail = launchRes.AlreadyRunning
                                ? $"检测到 {run.TargetToolName} 已运行，已幂等切换窗口（不重复启动）"
                                : launchRes.Detail;
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        }
                        break;

                    case ActionStepKind.VerifyAppRunning:
                        step.Status = ActionStepStatus.Verifying;
                        PublishActionRuntime(run, HelixPhase.Verifying, step.Label, i);
                        if (planned.AuthorizedResource is null)
                        {
                            step.Status = ActionStepStatus.Failed;
                            step.ErrorMessage = "缺少已授权资源对象";
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                            SkipRemaining(run, i + 1);
                            return FinalizeRun(run, "failed", $"{run.TargetToolName} 状态未通过验证。", step.ErrorMessage, HelixPhase.Error);
                        }

                        using (var verCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            verCts.CancelAfter(step.TimeoutMs + 500);
                            var ver = await _env.VerifyAppRunningAsync(planned.AuthorizedResource, step.TimeoutMs, verCts.Token);
                            if (ver.Verified)
                            {
                                appVerified = true;
                                step.Status = ActionStepStatus.Succeeded;
                                step.VerificationDetail = ver.Detail;
                            }
                            else if (ver.Unverified)
                            {
                                appUnverified = true;
                                step.Status = ActionStepStatus.Unverified;
                                step.VerificationDetail = ver.Detail;
                            }
                            else
                            {
                                step.Status = ActionStepStatus.Failed;
                                step.ErrorMessage = ver.Detail;
                                step.FinishedAtUtc = DateTimeOffset.UtcNow;
                                SkipRemaining(run, i + 1);
                                return FinalizeRun(
                                    run,
                                    "failed",
                                    $"{run.TargetToolName} 启动后未检测到存活进程/窗口（{ver.Detail}）；提示词已保留，未继续写入剪贴板。",
                                    ver.Detail,
                                    HelixPhase.Error);
                            }
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        }
                        break;

                    case ActionStepKind.WriteClipboard:
                        step.Status = ActionStepStatus.Running;
                        PublishActionRuntime(run, HelixPhase.Acting, step.Label, i);
                        var clipWrite = await _env.WriteClipboardTextAsync(generatedPrompt, ct);
                        if (!clipWrite.Written)
                        {
                            step.Status = ActionStepStatus.Failed;
                            step.ErrorMessage = clipWrite.Error ?? "剪贴板写入返回失败";
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                            SkipRemaining(run, i + 1);
                            return FinalizeRun(
                                run,
                                "partial",
                                $"{run.TargetToolName} 已打开，但剪贴板写入失败（{step.ErrorMessage}）；提示词已保留，可重试。",
                                step.ErrorMessage,
                                HelixPhase.Error);
                        }
                        step.Status = ActionStepStatus.Succeeded;
                        step.VerificationDetail = $"已请求写入 {generatedPrompt.Length} 字符到系统剪贴板";
                        step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        break;

                    case ActionStepKind.VerifyClipboard:
                        step.Status = ActionStepStatus.Verifying;
                        PublishActionRuntime(run, HelixPhase.Verifying, step.Label, i);
                        var expectedHash = ComputeSha256Hex(generatedPrompt);
                        var readBack = await _env.ReadBackClipboardHashAsync(ct);
                        if (!readBack.Supported)
                        {
                            clipboardUnverified = true;
                            step.Status = ActionStepStatus.Unverified;
                            step.VerificationDetail = $"平台不支持剪贴板读回校验（unverified）：{readBack.Detail}";
                        }
                        else if (readBack.HasText &&
                                 readBack.Length == generatedPrompt.Length &&
                                 string.Equals(readBack.Sha256Hex, expectedHash, StringComparison.OrdinalIgnoreCase))
                        {
                            clipboardVerified = true;
                            step.Status = ActionStepStatus.Succeeded;
                            step.VerificationDetail = $"剪贴板读回校验通过（长度 {readBack.Length}，SHA256:{expectedHash[..8]} 一致）";
                        }
                        else
                        {
                            step.Status = ActionStepStatus.Failed;
                            step.ErrorMessage = $"剪贴板读回不匹配（期望长度 {generatedPrompt.Length}，实际 {readBack.Length}）";
                            step.FinishedAtUtc = DateTimeOffset.UtcNow;
                            return FinalizeRun(
                                run,
                                "partial",
                                $"{run.TargetToolName} 已打开，但剪贴板写入未通过验证；提示词已保留，可重试。",
                                step.ErrorMessage,
                                HelixPhase.Error);
                        }
                        step.FinishedAtUtc = DateTimeOffset.UtcNow;
                        break;
                }
            }

            // Synthesize strictly truthful final feedback ONLY from real verification outcomes!
            if (appVerified && clipboardVerified)
            {
                return FinalizeRun(
                    run,
                    "succeeded",
                    $"已打开 {run.TargetToolName}，研发提示词已复制并验证。",
                    "",
                    HelixPhase.Success);
            }

            if ((appVerified || appUnverified) && clipboardUnverified)
            {
                string appPart = appVerified ? $"已打开 {run.TargetToolName}" : $"已请求打开 {run.TargetToolName}（窗口状态待确认）";
                return FinalizeRun(
                    run,
                    "partial",
                    $"{appPart}，研发提示词已写入剪贴板，但平台未允许读回校验（unverified）；提示词已保留，可重试。",
                    "clipboard_unverified",
                    HelixPhase.Waiting);
            }

            return FinalizeRun(
                run,
                "partial",
                $"已请求打开 {run.TargetToolName}（未完全验证），研发提示词已复制并验证。",
                "app_unverified",
                HelixPhase.Waiting);
        }
        catch (OperationCanceledException)
        {
            return FinalizeRun(run, "cancelled", "已取消本次环境准备操作。", "cancelled", HelixPhase.Awake);
        }
        catch (Exception ex)
        {
            return FinalizeRun(run, "failed", $"执行过程发生异常：{ex.Message}；提示词已保留。", ex.Message, HelixPhase.Error);
        }
    }

    public async Task<(bool Verified, string Message)> RetryClipboardWriteAsync(ActionRun run, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(run.PreservedClipboardContent))
            return (false, "没有可重试的保留提示词。");

        string text = run.PreservedClipboardContent;
        string expectedHash = ComputeSha256Hex(text);

        var write = await _env.WriteClipboardTextAsync(text, ct);
        if (!write.Written)
            return (false, $"剪贴板重试写入失败：{write.Error ?? "未知错误"}");

        var readBack = await _env.ReadBackClipboardHashAsync(ct);
        if (!readBack.Supported)
            return (false, "已重试写入剪贴板，但平台不支持读回校验（unverified）。");

        if (readBack.HasText && readBack.Length == text.Length &&
            string.Equals(readBack.Sha256Hex, expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            run.Status = "succeeded";
            run.FeedbackMessage = $"已打开 {run.TargetToolName}，研发提示词已重试复制并验证。";
            _runtime.Update(
                source: "action_executor",
                phase: HelixPhase.Success,
                phaseReason: "剪贴板重试校验通过",
                action: BuildActionState(run, run.Steps.Count, "剪贴板重试校验通过"));
            return (true, "研发提示词已重新复制并通过校验。");
        }

        return (false, "剪贴板重试后仍未通过校验，提示词已保留。");
    }

    /// <summary>
    /// Universal verified handoff for ANY authorized LinkResource (e.g. Gemini, NotebookLM, ChatGPT, Antigravity, PubMed).
    /// Copies the tailored context prompt with SHA-256 read-back verification, launches the authorized resource,
    /// verifies process/browser honestly, and records a HandoffRecord for later Return-to-Matter distillation.
    /// </summary>
    public async Task<(ActionRun Run, Helix.Core.Dispatch.HandoffRecord? Record)> ExecuteHandoffAsync(
        HelixState state,
        LinkResource resource,
        HelixMatter? matter,
        string stage,
        string intentSummary,
        string handoffPrompt,
        CancellationToken ct = default)
    {
        var run = new ActionRun
        {
            IntentText = intentSummary,
            MatterId = matter?.Id ?? "",
            MatterTitle = matter?.Title ?? "通用协作",
            TargetToolName = resource.Title,
            TargetResourceId = resource.Id,
            Status = "running",
            Steps =
            [
                new ActionStep { Kind = ActionStepKind.WriteClipboard, Label = "写入上下文接力提示词到剪贴板", RiskLevel = ActionRiskLevel.Low, TimeoutMs = 2000 },
                new ActionStep { Kind = ActionStepKind.VerifyClipboard, Label = "读回校验剪贴板 SHA-256 摘要", RiskLevel = ActionRiskLevel.Low, TimeoutMs = 1500 },
                new ActionStep { Kind = ActionStepKind.LaunchAuthorizedApp, Label = $"从已授权目录打开 {resource.Title}", RiskLevel = ActionRiskLevel.Low, TimeoutMs = 4500 },
                new ActionStep { Kind = ActionStepKind.VerifyAppRunning, Label = $"校验 {resource.Title} 打开状态", RiskLevel = ActionRiskLevel.Low, TimeoutMs = 4000 }
            ]
        };

        string hashHex = ComputeSha256Hex(handoffPrompt);
        run.GeneratedContentLength = handoffPrompt.Length;
        run.GeneratedContentSha256Prefix = hashHex[..12];
        run.PreservedClipboardContent = handoffPrompt;

        bool clipVerified = false;
        bool clipUnverified = false;
        bool appVerified = false;
        bool appUnverified = false;

        try
        {
            // Step 1: Write clipboard
            var s0 = run.Steps[0];
            s0.StartedAtUtc = DateTimeOffset.UtcNow;
            s0.Status = ActionStepStatus.Running;
            PublishActionRuntime(run, HelixPhase.Acting, s0.Label, 0);
            var w = await _env.WriteClipboardTextAsync(handoffPrompt, ct);
            s0.FinishedAtUtc = DateTimeOffset.UtcNow;
            if (!w.Written)
            {
                s0.Status = ActionStepStatus.Failed;
                s0.ErrorMessage = w.Error ?? "剪贴板写入失败";
                SkipRemaining(run, 1);
                return (FinalizeRun(run, "failed", $"上下文提示词写入剪贴板失败（{s0.ErrorMessage}），提示词已保留可重试。", s0.ErrorMessage, HelixPhase.Error), null);
            }
            s0.Status = ActionStepStatus.Succeeded;
            s0.VerificationDetail = $"已写入 {handoffPrompt.Length} 字符";

            // Step 2: Verify clipboard read-back SHA-256
            var s1 = run.Steps[1];
            s1.StartedAtUtc = DateTimeOffset.UtcNow;
            s1.Status = ActionStepStatus.Verifying;
            PublishActionRuntime(run, HelixPhase.Verifying, s1.Label, 1);
            var rb = await _env.ReadBackClipboardHashAsync(ct);
            s1.FinishedAtUtc = DateTimeOffset.UtcNow;
            if (!rb.Supported)
            {
                clipUnverified = true;
                s1.Status = ActionStepStatus.Unverified;
                s1.VerificationDetail = rb.Detail;
            }
            else if (rb.HasText && rb.Length == handoffPrompt.Length &&
                     string.Equals(rb.Sha256Hex, hashHex, StringComparison.OrdinalIgnoreCase))
            {
                clipVerified = true;
                s1.Status = ActionStepStatus.Succeeded;
                s1.VerificationDetail = $"剪贴板 SHA256:{hashHex[..8]} 校验通过";
            }
            else
            {
                s1.Status = ActionStepStatus.Failed;
                s1.ErrorMessage = "剪贴板读回与目标提示词不一致";
                SkipRemaining(run, 2);
                return (FinalizeRun(run, "partial", "剪贴板写入未通过校验，提示词已保留可重试。", s1.ErrorMessage, HelixPhase.Error), null);
            }

            // Step 3: Launch authorized resource
            var s2 = run.Steps[2];
            s2.StartedAtUtc = DateTimeOffset.UtcNow;
            s2.Status = ActionStepStatus.Running;
            PublishActionRuntime(run, HelixPhase.Acting, s2.Label, 2);
            var launch = await _env.LaunchAuthorizedResourceAsync(resource, ct);
            s2.FinishedAtUtc = DateTimeOffset.UtcNow;
            if (!launch.Invoked)
            {
                s2.Status = ActionStepStatus.Failed;
                s2.ErrorMessage = launch.Error ?? launch.Detail;
                SkipRemaining(run, 3);
                return (FinalizeRun(run, "partial", $"上下文提示词已复制，但 {resource.Title} 打开失败（{s2.ErrorMessage}）。", s2.ErrorMessage, HelixPhase.Error), null);
            }
            s2.Status = ActionStepStatus.Succeeded;
            s2.VerificationDetail = launch.Detail;

            // Step 4: Verify launch honestly
            var s3 = run.Steps[3];
            s3.StartedAtUtc = DateTimeOffset.UtcNow;
            s3.Status = ActionStepStatus.Verifying;
            PublishActionRuntime(run, HelixPhase.Verifying, s3.Label, 3);
            var ver = await _env.VerifyAppRunningAsync(resource, s3.TimeoutMs, ct);
            s3.FinishedAtUtc = DateTimeOffset.UtcNow;
            if (ver.Verified)
            {
                appVerified = true;
                s3.Status = ActionStepStatus.Succeeded;
                s3.VerificationDetail = ver.Detail;
            }
            else if (ver.Unverified)
            {
                appUnverified = true;
                s3.Status = ActionStepStatus.Unverified;
                s3.VerificationDetail = ver.Detail;
            }
            else
            {
                s3.Status = ActionStepStatus.Failed;
                s3.ErrorMessage = ver.Detail;
                return (FinalizeRun(run, "partial", $"提示词已复制并校验，但未检测到 {resource.Title} 窗口（{ver.Detail}）。", ver.Detail, HelixPhase.Error), null);
            }

            var record = new Helix.Core.Dispatch.HandoffRecord
            {
                MatterId = matter?.Id ?? "",
                MatterTitle = matter?.Title ?? "通用协作",
                ResourceId = resource.Id,
                ResourceTitle = System.Text.RegularExpressions.Regex.Replace(resource.Title, @"(?i)\.exe$", ""),
                ResourcePath = resource.Path,
                Stage = stage,
                IntentSummary = intentSummary.Length > 60 ? intentSummary[..60] + "…" : intentSummary,
                DispatchedAtUtc = DateTimeOffset.UtcNow,
                Status = "dispatched",
                ClipboardVerified = clipVerified,
                OutboundDigest = ComputeSha256Hex(handoffPrompt.Trim()),
                PromptSha256Prefix = hashHex[..12]
            };

            state.HandoffRecords.Add(record);
            if (state.HandoffRecords.Count > 30)
                state.HandoffRecords.RemoveRange(0, state.HandoffRecords.Count - 30);

            string clipLabel = clipVerified ? "上下文提示词已复制并校验（切过去 Ctrl+V 即可）" : "上下文提示词已写入（剪贴板未读回校验）";
            string feedback = appVerified
                ? $"已打开 {resource.Title}，{clipLabel}。"
                : $"已发起打开 {resource.Title}（网页/外壳需在浏览器确认），{clipLabel}。";
            string finalStatus = (appVerified || appUnverified) && (clipVerified || clipUnverified) ? "succeeded" : "partial";
            var endPhase = clipVerified ? HelixPhase.Success : HelixPhase.Waiting;

            return (FinalizeRun(run, finalStatus, feedback, "", endPhase), record);
        }
        catch (OperationCanceledException)
        {
            return (FinalizeRun(run, "cancelled", "已取消本次资源接力。", "cancelled", HelixPhase.Awake), null);
        }
        catch (Exception ex)
        {
            return (FinalizeRun(run, "failed", $"资源接力发生异常：{ex.Message}", ex.Message, HelixPhase.Error), null);
        }
    }

    public static string ComputeSha256Hex(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        using var sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(bytes);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (byte b in hash) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    private static void SkipRemaining(ActionRun run, int startIndex)
    {
        for (int j = startIndex; j < run.Steps.Count; j++)
        {
            if (run.Steps[j].Status == ActionStepStatus.Pending)
                run.Steps[j].Status = ActionStepStatus.Skipped;
        }
    }

    private ActionRun FinalizeRun(ActionRun run, string status, string feedback, string error, HelixPhase endPhase)
    {
        run.Status = status;
        run.FeedbackMessage = feedback;
        run.ErrorSummary = error;
        run.FinishedAtUtc = DateTimeOffset.UtcNow;

        _runtime.Update(
            source: "action_executor",
            phase: endPhase,
            phaseReason: feedback,
            action: BuildActionState(run, run.Steps.Count(s => s.Status is ActionStepStatus.Succeeded or ActionStepStatus.Unverified), feedback),
            health: endPhase == HelixPhase.Error
                ? new RuntimeHealthState { Status = "warning", Message = error, Code = "action_error" }
                : new RuntimeHealthState { Status = "ok", Message = "运行正常", Code = "ok" });

        return run;
    }

    private void PublishActionRuntime(ActionRun run, HelixPhase phase, string stepLabel, int stepIndex)
    {
        _runtime.Update(
            source: "action_executor",
            phase: phase,
            phaseReason: stepLabel,
            action: BuildActionState(run, stepIndex + 1, stepLabel));
    }

    private static RuntimeActionState BuildActionState(ActionRun run, int currentStep, string stepLabel) => new()
    {
        RunId = run.Id,
        Label = $"准备 {run.MatterTitle}",
        CurrentStep = currentStep,
        TotalSteps = run.Steps.Count,
        CurrentStepLabel = stepLabel,
        Progress = run.Steps.Count > 0 ? Math.Min(1.0, (double)currentStep / run.Steps.Count) : 0,
        Status = run.Status,
        VerificationSummary = run.FeedbackMessage,
        ErrorMessage = run.ErrorSummary
    };
}
