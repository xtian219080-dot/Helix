using System.Buffers.Binary;
using System.Text.Json;
using Helix.Core.Actions;
using Helix.Core.Blocks;
using Helix.Core.Context;
using Helix.Core.Sense;
using Helix.Core.State;
using System.Text;
using Helix.Core.Link;
using Helix.Core.Migration;
using Helix.Core.Models;
using Helix.Core.Nexus;
using Helix.Core.Prime;
using Helix.Core.Pulse;
using Helix.Core.Reach;
using Helix.Core.Storage;

int passed = 0;
int failed = 0;


{
    var task=new SynapseTask {Need="我不要打开 Antigravity"};
    Assert(!task.Change("sent","","")&&!task.Change("pass","",""),"Cannot skip review");
    Assert(task.Change("plan","保留否定约束","Codex")&&task.Status=="待接力","Plan does not dispatch");
    Assert(task.Change("sent","","")&&!task.Change("sent","",""),"Manual submission once");
    Assert(task.Change("result","初稿","")&&task.Change("retry","重测",""),"Collect and reopen");
    Assert(task.Change("plan","再测","")&&task.Change("sent","","")&&task.Change("result","证据","")&&task.Change("pass","",""),"Verified after revision");
    var restored=JsonSerializer.Deserialize<HelixState>(JsonSerializer.Serialize(new HelixState{SynapseTasks=[task]},HelixStore.JsonOptions),HelixStore.JsonOptions);
    Assert(restored!.SynapseTasks.Single().Log.Count==8,"Synapse history round trip");
}

{
    var job=new SynapseTask { Need="只拟方案" };
    Assert(job.Change("plan","测试","Agent")&&job.Change("hold","","")&&!job.Change("begin","",""),"Paused tasks cannot dispatch");
    Assert(job.Change("resume","","")&&job.Change("draft","已填入","")&&job.Status=="待接力","Filling is not execution");
    Assert(job.Change("begin","CLI","")&&!job.Change("begin","","")&&!job.Change("pass","",""),"Start once and wait for external output");
    Assert(job.Change("interrupted","timeout","")&&!job.Change("begin","",""),"Interrupted work needs reconciliation");
    Assert(job.Change("reset","","")&&job.Change("begin","","")&&job.Change("received","成果","")&&job.Status=="待验收","Result awaits user review");
    Assert(job.Change("retry","改动限制","")&&job.Packet.Contains("改动限制"),"Preserve feedback in the next packet");
}
{
    var agents=new[]{"Gemini.exe","Codex"};
    Assert(PlanDraft.Parse("直接生成头像",agents).Body=="直接生成头像","Keep one-line plan");
    Assert(PlanDraft.Parse("步骤一\n步骤二",agents).Body=="步骤一\n步骤二","Keep unknown headings");
    Assert(PlanDraft.Parse("**Codex**\r\n检查",agents)==("检查","Codex"),"Recognise a known agent header");
    Assert(PlanDraft.Parse("手动",agents).Body=="","Agent alone is not a plan");
}
void Assert(bool condition, string name)
{
    if (condition)
    {
        passed++;
        Console.WriteLine($"  [PASS] {name}");
    }
    else
    {
        failed++;
        Console.WriteLine($"  [FAIL] {name}");
    }
}

Console.WriteLine("=== Helix v0.15 Automated Verification Suite ===");

// ---------------------------------------------------------------------------
// 1. Byte-accurate v0.14.1 binary DB (HelixStrand.v09) & INI/Vault migration
// ---------------------------------------------------------------------------
Console.WriteLine("\n[1] Legacy v0.14.1 Binary Migration");
{
    byte[] rawDb = BuildMockV0141Database();
    var parsed = LegacyV0141Migrator.ParseDecryptedV09Database(rawDb);
    Assert(parsed is not null, "Parses exact v0.14.1 magic=0x38014c48 binary layout");
    Assert(parsed!.Endpoint == "https://api.deepseek.com/chat/completions", "Reads legacy endpoint");
    Assert(parsed.Model == "deepseek-chat", "Reads legacy model");
    Assert(parsed.Spaces.Count == 2, "Reads both legacy workspaces");

    // Encode legacy INI with WritePrivateProfileStructW checksum
    string glassHex = EncodeIniStruct(BitConverter.GetBytes(1)); // light glass
    byte[] appBytes = new byte[20];
    BinaryPrimitives.WriteInt32LittleEndian(appBytes.AsSpan(0, 4), 2);   // tint
    BinaryPrimitives.WriteInt32LittleEndian(appBytes.AsSpan(4, 4), 2);   // size
    BinaryPrimitives.WriteInt32LittleEndian(appBytes.AsSpan(8, 4), 1);   // speed
    BinaryPrimitives.WriteInt32LittleEndian(appBytes.AsSpan(12, 4), 1400);
    BinaryPrimitives.WriteInt32LittleEndian(appBytes.AsSpan(16, 4), 320);
    string iniText = $"[Strand]\r\nGlass={glassHex}\r\nAppearance={EncodeIniStruct(appBytes)}\r\n";
    var iniParsed = LegacyV0141Migrator.ParseLegacyIniText(iniText);
    Assert(iniParsed.Glass == 1 && iniParsed.Tint == 2 && iniParsed.AnchorX == 1400, "Decodes Win32 PrivateProfileStructW INI checksum");

    // Credential round-trip (2048 bytes)
    byte[] credBlob = LegacyV0141Migrator.EncodeLegacyApiCredential("https://api.deepseek.com/chat/completions", "sk-helix-test-123");
    var credBack = LegacyV0141Migrator.ParseLegacyApiCredential(credBlob);
    Assert(credBack is not null && credBack.Value.Key == "sk-helix-test-123", "Round-trips v0.14.1 2048-byte Credential Manager record");

    // Apply migration -> dissolve Workspaces into Link + Strand + Reach!
    var state = new HelixState();
    var summary = LegacyV0141Migrator.ApplyToState(state, parsed, iniParsed, null);
    Assert(summary.MigratedSpaces == 2, "Records migrated space count");
    Assert(state.Config.GlassPreset == "light", "Migrates glass preset");
    Assert(state.Resources.Any(r => r.Title == "QQ" && r.Path.EndsWith("QQ.exe")), "Migrates QQ into global Link catalog");
    Assert(!state.Resources.Any(r => r.Path.Contains("TextInputHost.exe")), "Filters out TextInputHost.exe system noise during migration");
    Assert(state.Resources.Count(r => r.Path == "notepad.exe") == 1, "Deduplicates shared resources across old workspaces");
    Assert(state.Messages.Count == 2, "Migrates old workspace chat into continuous Strand memory");
    Assert(state.MemoryNotes.Any(n => n.Content.Contains("费曼")), "Preserves legacy instructions as Strand preference note");
    Assert(state.SceneRules.Any(s => s.Name == "医学学习"), "Converts old workspace into dynamic Reach scene prep rule");
}

// ---------------------------------------------------------------------------
// 2. Link Global Resource Resolution & Alias Matching
// ---------------------------------------------------------------------------
Console.WriteLine("\n[2] Link Global Resource Resolution");
{
    var resources = new List<LinkResource>
    {
        new() { Title = "QQ.exe", Path = @"C:\Program Files\Tencent\QQNT\QQ.exe", Kind = "app" },
        new() { Title = "微信", Path = @"C:\Program Files\Tencent\WeChat\WeChat.exe", Kind = "app" },
        new() { Title = "NotebookLM", Path = "https://notebooklm.google.com/", Kind = "web" }
    };

    var qq = LinkCatalogService.Resolve(resources, "QQ");
    Assert(qq.Status == ResourceMatchStatus.Single && qq.Match!.Path.EndsWith("QQ.exe"), "Resolves 'QQ' -> QQ.exe");

    var wx = LinkCatalogService.Resolve(resources, "WeChat");
    Assert(wx.Status == ResourceMatchStatus.Single && wx.Match!.Path.EndsWith("WeChat.exe"), "Resolves built-in alias 'WeChat' -> 微信");

    resources.Add(new LinkResource { Title = "QQ", Path = @"D:\Portable\QQ\QQ.exe", Kind = "app" });
    var amb = LinkCatalogService.Resolve(resources, "QQ");
    Assert(amb.Status == ResourceMatchStatus.Ambiguous && amb.Candidates.Count == 2, "Detects ambiguous duplicate QQ paths");
    Assert(LinkCatalogService.IsSystemNoisePath(@"C:\Windows\SystemApps\TextInputHost.exe"), "Filters TextInputHost.exe");
}

// ---------------------------------------------------------------------------
// 3. Reach Intent Routing & Axis Low-Friction Execution
// ---------------------------------------------------------------------------
Console.WriteLine("\n[3] Reach Intent Router & Axis Permissions");
{
    var state = new HelixState();
    LinkCatalogService.SeedDefaultResources(state);
    state.Resources.Add(new LinkResource { Title = "QQ", Path = @"C:\Program Files\Tencent\QQNT\QQ.exe", Kind = "app" });

    var openQq = IntentRouter.Route(state, "打开 QQ");
    Assert(openQq.Kind == IntentActionKind.DirectOpenResource, "'打开 QQ' executes directly with ZERO confirmation popup");

    var openWeb = IntentRouter.Route(state, "帮我打开 GitHub");
    Assert(openWeb.Kind == IntentActionKind.DirectOpenResource && openWeb.Resource!.Path.Contains("github.com"), "'帮我打开 GitHub' opens directly");

    var unknownExe = IntentRouter.Route(state, @"打开 D:\Downloads\unknown_tool.exe");
    Assert(unknownExe.Kind == IntentActionKind.ConfirmHighRiskOpen, "Unknown local exe requires inline Helix confirmation");

    var prepStudy = IntentRouter.Route(state, "我想学习");
    Assert(prepStudy.Kind == IntentActionKind.PrepareScene && prepStudy.Candidates!.Count >= 2, "'我想学习' triggers dynamic scene preparation");

    var studyQuestion = IntentRouter.Route(state, "我想学习医学导论的整体框架，帮我规划一下");
    Assert(studyQuestion.Kind == IntentActionKind.SendToNexus, "Complex learning question routes naturally to Nexus AI");

    var naturalActivity1 = IntentRouter.Route(state, "你知道我在干什么吗？");
    var naturalActivity2 = IntentRouter.Route(state, "我刚才在忙什么");
    var naturalResources = IntentRouter.Route(state, "我现在有哪些资源可以利用？");
    Assert(naturalActivity1.Kind == IntentActionKind.SendToNexus &&
           naturalActivity2.Kind == IntentActionKind.SendToNexus &&
           naturalResources.Kind == IntentActionKind.SendToNexus,
        "Natural activity & resource questions route cleanly to Nexus (no rigid keyword walls)");
}

// ---------------------------------------------------------------------------
// 4. Nexus Unified Identity & Automatic Context Assembly
// ---------------------------------------------------------------------------
Console.WriteLine("\n[4] Nexus Identity & Automatic Context Injection");
{
    var state = new HelixState();
    state.Config.PulseEnabled = true;
    state.Config.WindowTitleEnabled = true;
    state.Config.ShareActivityWithAi = true;
    state.Config.ShareResourcesWithAi = true;
    state.MemoryNotes.Add(new StrandMemoryNote { Category = "goal", Content = "临床医学大一：掌握系统解剖学" });
    state.Resources.Add(new LinkResource { Title = "PubMed", Path = "https://pubmed.ncbi.nlm.nih.gov/", Kind = "web", ShareWithAi = true });
    state.Resources.Add(new LinkResource { Title = "私密日记", Path = @"C:\secret.txt", Kind = "file", ShareWithAi = false });

    var now = DateTimeOffset.Now;
    var snap = new PulseSnapshot
    {
        AppPath = @"C:\Program Files\Google\Chrome\chrome.exe",
        AppName = "chrome",
        PreviousAppName = "Notion",
        WindowTitle = "医学导论 - 第四章",
        SampledAtUtc = now.ToUniversalTime().AddSeconds(-12),
        SteadySeconds = 95,
        SwitchCount = 3,
        Valid = true
    };

    string prompt = NexusPromptBuilder.BuildSystemPrompt(state, snap, now);
    Assert(prompt.Contains("数字延伸"), "Includes unified Helix digital extension identity");
    Assert(prompt.Contains("chrome") && prompt.Contains("医学导论 - 第四章"), "Automatically injects pre-wake Pulse activity & authorized title");
    Assert(prompt.Contains("PubMed") && !prompt.Contains("私密日记"), "Injects only AI-authorized Link resources");
    Assert(prompt.Contains("系统解剖学"), "Injects Strand personal memory notes");

    // Privacy gate: disabling window title hides title
    state.Config.WindowTitleEnabled = false;
    string promptNoTitle = NexusPromptBuilder.BuildSystemPrompt(state, snap, now);
    Assert(!promptNoTitle.Contains("医学导论 - 第四章"), "Respects WindowTitleEnabled=false privacy boundary");

    // Multimodal request JSON check
    string reqJson = NexusChatClient.BuildChatRequestJson(
        "gpt-4o-mini", "sys", [], "这是什么细胞？",
        [new InputAttachment { Kind = "screenshot", Label = "截图", Base64ImageData = "AAAA", MimeType = "image/png" }],
        stream: true);
    Assert(reqJson.Contains("\"image_url\"") && reqJson.Contains("data:image/png;base64,AAAA"), "Builds multimodal image_url payload for screenshots");
    Assert(NexusChatClient.ExtractSseDelta("{\"choices\":[{\"delta\":{\"content\":\"你好\"}}]}") == "你好", "Extracts SSE streaming delta");
    var aiDec = NexusChatClient.ParseProactiveJson("```json\n{\"ask\":true,\"question\":\"需要帮你整理重点吗？\",\"detail\":\"刚才看了10分钟\"}\n```");
    Assert(aiDec is not null && aiDec.ShouldAsk && aiDec.Question.Contains("整理重点"), "Parses AI proactive intervention JSON");
}

// ---------------------------------------------------------------------------
// 5. Pulse Sensing, Pre-Wake Snapshot, Learning & App-Pair Delegation
// ---------------------------------------------------------------------------
Console.WriteLine("\n[5] Pulse Engine & App-Pair Auto-Delegation");
{
    var engine = new PulseEngine();
    var cfg = new HelixConfig { PulseEnabled = true, WindowTitleEnabled = true, FocusProtection = true, FocusPauseMs = 2500 };
    var t0 = DateTimeOffset.UtcNow;

    // Repeated switching between Chrome & Notion (8 switches)
    ProactiveOffer? offer = null;
    for (int i = 0; i < 9; i++)
    {
        string app = i % 2 == 0 ? @"C:\Apps\Chrome.exe" : @"C:\Apps\Notion.exe";
        offer = engine.ObserveSample(cfg, [], app, "医学笔记", idleMs: i == 8 ? 3000u : 400u, t0.AddSeconds(i * 2));
    }
    Assert(engine.LastExternalSnapshot.Valid && engine.LastExternalSnapshot.AppName == "Chrome", "Preserves pre-wake external app snapshot");
    Assert(engine.LastExternalSnapshot.RecentTrail.Count == 2, "Tracks rolling Ambient Sense work trail across apps");
    Assert(offer is not null && offer.Kind == "app_pair", "Detects repeated app switching and proposes App Pair when user pauses");

    // Feedback learning: "never" disables that offer category
    engine.RecordFeedback(cfg, 0, "never");
    Assert((cfg.DisabledOfferMask & 1) == 1, "Records 'never ask again' preference bitmask");

    // App-Pair auto-delegation tracker (5 ticks = ~4s)
    var rule = new AppPairRule
    {
        TriggerPath = @"C:\Apps\Chrome.exe",
        TargetPath = @"C:\Apps\Notion.exe",
        Mode = "session"
    };
    AppPairRule? fired = null;
    for (int tick = 0; tick < 5; tick++)
        fired = engine.EvaluateAppPairs([rule], @"C:\Apps\Chrome.exe", 4242, _ => false);
    Assert(fired is not null && rule.LaunchedCount == 1, "App-Pair fires after 5 ticks when target window not open");
    var dedup = engine.EvaluateAppPairs([rule], @"C:\Apps\Chrome.exe", 4242, _ => false);
    Assert(dedup is null, "App-Pair deduplicates same trigger PID");
}

// ---------------------------------------------------------------------------
// 6. HelixStore Atomic Encrypted Persistence
// ---------------------------------------------------------------------------
Console.WriteLine("\n[6] HelixStore Encrypted Atomic Persistence");
{
    string tmp = Path.Combine(Path.GetTempPath(), $"helix-test-{Guid.NewGuid():N}", "state.dat");
    try
    {
        // Simple XOR test cipher standing in for Windows DPAPI
        byte[] Xor(byte[] b) => b.Select(x => (byte)(x ^ 0x5A)).ToArray();
        var store = new HelixStore(tmp, Xor, Xor);
        var s = new HelixState();
        s.Config.Model = "gemini-2.5-flash";
        s.MemoryNotes.Add(new StrandMemoryNote { Content = "测试记忆" });
        store.Save(s);

        byte[] onDisk = File.ReadAllBytes(tmp);
        Assert(onDisk[0] == (byte)'H' && onDisk[1] == (byte)'L' && onDisk[2] == (byte)'X' && onDisk[3] == (byte)'1', "Writes HLX1 encrypted envelope");

        var loaded = store.LoadOrCreate();
        Assert(loaded.Config.Model == "gemini-2.5-flash" && loaded.MemoryNotes.Count == 1, "Restores state accurately from encrypted envelope");
    }
    finally
    {
        string? dir = Path.GetDirectoryName(tmp);
        if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
    }
}

// ---------------------------------------------------------------------------
// 7. Unified Authoritative Runtime State & Pure DeriveHelixVisual Mapping
// ---------------------------------------------------------------------------
Console.WriteLine("\n[7] Unified Runtime State & Double Helix Visual Mapper");
{
    var store = new HelixRuntimeStore();
    var initial = store.GetSnapshot();
    var initialVis = HelixVisualMapper.DeriveHelixVisual(initial);
    Assert(initial.PhaseEnum == HelixPhase.Unknown && initial.Revision == 0, "RuntimeStore starts at Unknown (revision 0), never fake Success");
    Assert(initialVis.AccentMode == "neutral" && !initialVis.DataPresent && initialVis.RotationSpeed == 0.0, "Unknown phase renders neutral without fabricating activity");

    long lastRev = 0;
    int events = 0;
    store.Changed += s => { events++; lastRev = s.Revision; };

    store.TrySetPhase(HelixPhase.Idle, "test", "init");
    var idleVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(idleVis.CyanPulseMode == "none" && idleVis.PurplePulseMode == "none" && lastRev == 1, "Idle phase has calm motion and zero fake pulses");

    store.TrySetPhase(HelixPhase.Perceiving, "sense", "app switch");
    var percVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(percVis.CyanPulseMode == "input_wave" && percVis.ActiveRungs[1], "Perceiving lights input wave on Cyan strand & Sense rung");

    store.TrySetPhase(HelixPhase.Thinking, "nexus", "reasoning");
    var thinkVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(thinkVis.ActiveRungs[0] && thinkVis.ActiveRungs[2] && thinkVis.ActiveRungs[3], "Thinking illuminates Matter/Memory/Plan bridge rungs");

    store.TrySetPhase(HelixPhase.Acting, "action", "launch");
    var actVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(actVis.PurplePulseMode == "action_flow", "Acting drives directional flow on Purple strand");

    store.TrySetPhase(HelixPhase.Verifying, "action", "verify");
    var verVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(verVis.PurplePulseMode == "closing_verify" && verVis.ActiveRungs[4], "Verifying closes Action<->Verify rung");

    store.TrySetPhase(HelixPhase.Error, "action", "failed");
    var errVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(errVis.RungBroken && errVis.AccentMode == "error" && errVis.PurplePulseMode == "error_break", "Error uses broken rung shape + motion + color, never color-only");

    store.TrySetPhase(HelixPhase.Offline, "net", "offline");
    var offVis = HelixVisualMapper.DeriveHelixVisual(store.GetSnapshot());
    Assert(offVis.Saturation < 0.2 && offVis.RotationSpeed == 0.0 && offVis.CyanPulseMode == "none", "Offline desaturates and stops data pulses");

    Assert(events == 7 && store.GetTransitionHistory().Count == 7, "Records every legal phase transition with monotonic revisions");
}

// ---------------------------------------------------------------------------
// 8. Matter Isolation, Budgeted Context Assembly & Token Audit
// ---------------------------------------------------------------------------
Console.WriteLine("\n[8] Matter Isolation & Controlled Token Context Assembly");
{
    var state = new HelixState();
    state.Config.KeepMemory = true;
    state.Config.ContextBudgetTokens = 1400;
    MatterContextAssembler.EnsureDefaultMatters(state);
    var mHelix = state.Matters[0];
    var mAnatomy = MatterContextAssembler.CreateMatter(state, "系统解剖学复习", "掌握神经系统重点", ["解剖", "神经", "复习"], "NotebookLM");

    // Add 16 raw messages across BOTH matters (should NEVER all dump into a single call!)
    for (int i = 0; i < 8; i++)
    {
        state.Messages.Add(new StrandMessage { Role = "user", Content = $"Helix 下一代开发讨论第 {i} 轮：零闪屏和双螺旋状态同步细节", MatterId = mHelix.Id });
        state.Messages.Add(new StrandMessage { Role = "assistant", Content = $"解剖学神经传导通路秘密笔记第 {i} 条：皮质脊髓束交叉", MatterId = mAnatomy.Id });
    }
    state.MemoryNotes.Add(new StrandMemoryNote { Category = "fact", Content = "解剖学专属秘密：下周三解剖小测", MatterId = mAnatomy.Id });
    state.MemoryNotes.Add(new StrandMemoryNote { Category = "fact", Content = "Helix 专属约束：保留 net48 零安装包", MatterId = mHelix.Id });

    var assembledHelix = MatterContextAssembler.AssembleContext(state, "继续优化 Helix 双螺旋", null, DateTimeOffset.Now, overrideBudgetTokens: 1400);
    Assert(assembledHelix.ActiveMatter!.Id == mHelix.Id, "Resolves Helix Matter semantically");
    Assert(assembledHelix.SelectedHistory.All(m => m.MatterId == mHelix.Id), "Isolates Matter history (zero Anatomy turns leaked into Helix)");
    Assert(!assembledHelix.SystemPrompt.Contains("解剖小测") && assembledHelix.SystemPrompt.Contains("net48 零安装包"), "Isolates Matter-scoped memories across Matters");
    Assert(assembledHelix.Snapshot.UsedTokens <= assembledHelix.Snapshot.BudgetTokens, "Strictly enforces Token budget");
    Assert(assembledHelix.SelectedHistory.Count < state.Messages.Count && assembledHelix.Snapshot.Sources.Count >= 2, "Audits exact context sources without dumping full raw history");

    var caps = SenseCapabilityRegistry.EvaluateCapabilities(state.Config, false);
    Assert(caps.Count >= 5, "SenseCapabilityRegistry enumerates graded input capabilities");
}

// ---------------------------------------------------------------------------
// 9. Semantic Intent-to-Prep Action Planner & Real Verification Loop
// ---------------------------------------------------------------------------
Console.WriteLine("\n[9] Semantic Intent-to-Prep & Action Verification Loop");
{
    var state = new HelixState();
    MatterContextAssembler.EnsureDefaultMatters(state);
    state.Resources.Add(new LinkResource
    {
        Title = "Antigravity",
        Path = @"C:\Users\dev\AppData\Local\Programs\Antigravity\Antigravity.exe",
        Kind = "app",
        ShareWithAi = true
    });

    string[] semanticPhrases =
    [
        "我要开发下一代了",
        "继续 Helix",
        "开始做下一代",
        "把研发提示词放进 Antigravity"
    ];
    foreach (string phrase in semanticPhrases)
    {
        var planned = ActionPlanner.TryPlanIntentToPrep(state, phrase, null, DateTimeOffset.UtcNow);
        Assert(planned.Matched && planned.Plan is not null && planned.AuthorizedResource?.Title == "Antigravity",
            $"Semantic intent matched: '{phrase}' -> Helix Matter + authorized Antigravity plan");
    }

    var questionNotHijacked = ActionPlanner.TryPlanIntentToPrep(state, "下一代架构应该怎么设计？", null, DateTimeOffset.UtcNow);
    Assert(!questionNotHijacked.Matched, "Analytical question is NOT hijacked as an immediate launch action");

    // 9a. Full verified success
    var runtimeOk = new HelixRuntimeStore();
    var envOk = new MockActionEnvironment { AppVerified = true, ClipboardReadBackSupported = true, ClipboardTamper = false };
    var execOk = new ActionExecutor(envOk, runtimeOk);
    var planOk = ActionPlanner.TryPlanIntentToPrep(state, "我要开发下一代了", null, DateTimeOffset.UtcNow);
    var runOk = execOk.ExecutePrepRunAsync(state, planOk, null, DateTimeOffset.Now).GetAwaiter().GetResult();
    Assert(runOk.Status == "succeeded" && runOk.FeedbackMessage.Contains("已打开 Antigravity") && runOk.FeedbackMessage.Contains("已复制并验证"),
        "Full verified run reports exact truthful verified success");
    string serializedRun = JsonSerializer.Serialize(runOk, HelixStore.JsonOptions);
    Assert(!serializedRun.Contains("# 继续推进："), "Serialized ActionRun NEVER leaks clipboard body text into logs/state");

    // 9b. Partial failure (app verified, clipboard mismatch -> preserves prompt & supports retry)
    var runtimePartial = new HelixRuntimeStore();
    var envPartial = new MockActionEnvironment { AppVerified = true, ClipboardReadBackSupported = true, ClipboardTamper = true };
    var execPartial = new ActionExecutor(envPartial, runtimePartial);
    var planPartial = ActionPlanner.TryPlanIntentToPrep(state, "继续 Helix", null, DateTimeOffset.UtcNow);
    var runPartial = execPartial.ExecutePrepRunAsync(state, planPartial, null, DateTimeOffset.Now).GetAwaiter().GetResult();
    Assert(runPartial.Status == "partial" && runPartial.FeedbackMessage.Contains("未通过验证") && !string.IsNullOrEmpty(runPartial.PreservedClipboardContent),
        "Partial failure honestly reports clipboard verification failure and preserves prompt for retry");

    envPartial.ClipboardTamper = false;
    var retryRes = execPartial.RetryClipboardWriteAsync(runPartial).GetAwaiter().GetResult();
    Assert(retryRes.Verified && runPartial.Status == "succeeded", "RetryClipboardWriteAsync succeeds and verifies SHA-256 digest");

    // 9c. Platform disallows clipboard read-back -> MUST mark unverified, never claim verified!
    var envNoRead = new MockActionEnvironment { AppVerified = true, ClipboardReadBackSupported = false };
    var execNoRead = new ActionExecutor(envNoRead, new HelixRuntimeStore());
    var runNoRead = execNoRead.ExecutePrepRunAsync(state, ActionPlanner.TryPlanIntentToPrep(state, "开始做下一代", null, DateTimeOffset.UtcNow), null, DateTimeOffset.Now).GetAwaiter().GetResult();
    Assert(runNoRead.Status == "partial" && runNoRead.Steps.Any(s => s.Kind == ActionStepKind.VerifyClipboard && s.Status == ActionStepStatus.Unverified) && !runNoRead.FeedbackMessage.Contains("已验证"),
        "Unreadable clipboard marks step Unverified and refuses to claim verified");

    // 9d. App launch failure -> MUST NOT continue to pretend clipboard succeeded!
    var envFailApp = new MockActionEnvironment { LaunchOk = false };
    var execFailApp = new ActionExecutor(envFailApp, new HelixRuntimeStore());
    var runFailApp = execFailApp.ExecutePrepRunAsync(state, ActionPlanner.TryPlanIntentToPrep(state, "我要开发下一代了", null, DateTimeOffset.UtcNow), null, DateTimeOffset.Now).GetAwaiter().GetResult();
    Assert(runFailApp.Status == "failed" && !envFailApp.ClipboardWriteCalled && runFailApp.Steps.First(s => s.Kind == ActionStepKind.WriteClipboard).Status == ActionStepStatus.Skipped,
        "App launch failure halts before writing clipboard and skips remaining steps");
}

// ---------------------------------------------------------------------------
// 10. L0-L5 PrimeDecision Engine, RepetitionDetector & Feedback Adaptation
// ---------------------------------------------------------------------------
Console.WriteLine("\n[10] L0-L5 PrimeDecision, RepetitionDetector & Feedback Learning");
{
    var state = new HelixState();
    state.Resources.Add(new LinkResource { Id = "res-nlm", Title = "NotebookLM", Path = "https://notebooklm.google.com/", Kind = "web", ShareWithAi = true });
    var t0 = DateTimeOffset.UtcNow;

    // 10a. Focus protection downgrades high-value L3 to L1 visual hint and silences low-value L3 to L0
    var highVal = new PrimeDecision { Category = "app_pair", Level = InteractionLevel.L3_ActionBubble, Decision = "suggest", ExpectedValue = 0.86, InterruptionCost = 0.2 };
    var gatedHigh = PrimeDecisionEngine.EvaluateAndGate(state, highVal, "focused", 0.82, t0);
    Assert(gatedHigh.Level == InteractionLevel.L1_VisualHint && gatedHigh.OutputType == "dna_hint",
        "Focused user downgrades high-value L3 bubble to non-intrusive L1 DNA hint");

    var lowVal = new PrimeDecision { Category = "rest_nudge", Level = InteractionLevel.L3_ActionBubble, Decision = "suggest", ExpectedValue = 0.55, InterruptionCost = 0.2 };
    var gatedLow = PrimeDecisionEngine.EvaluateAndGate(state, lowVal, "focused", 0.82, t0);
    Assert(gatedLow.Level == InteractionLevel.L0_Silent && state.Adaptation.SuggestionsSilencedByFocusCount >= 2,
        "Focused user silences lower-value L3 bubble to L0 and tracks focus silence count");

    // 10b. Unauthorized L5 is strictly downgraded to L3
    var unauthL5 = new PrimeDecision { Category = "app_pair", Level = InteractionLevel.L5_SilentExecute, Decision = "execute_authorized", ExpectedValue = 0.9, InterruptionCost = 0.1 };
    var gatedL5 = PrimeDecisionEngine.EvaluateAndGate(state, unauthL5, "idle", 0.18, t0, hasExplicitAutomationAuthorization: false);
    Assert(gatedL5.Level == InteractionLevel.L3_ActionBubble, "Unauthorized L5 silent execution downgrades safely to L3 suggestion");

    // 10c. Malformed JSON degrades safely to L0 silent; valid JSON strips unauthorized resources
    var badJson = PrimeDecisionEngine.ParseAndValidateDecisionJson("not valid json at all", state, t0);
    Assert(badJson.Level == InteractionLevel.L0_Silent, "Malformed AI decision JSON degrades safely to L0 silent");

    string aiJson = """
    {"observations":["打开教材"],"inferred_intent":"复习","confidence":0.85,"decision":"suggest","interaction_level":3,"interruption_cost":0.15,"expected_value":0.85,"message":"要打开笔记吗？","actions":[{"label":"打开 NotebookLM","type":"open_resource","resource_id":"res-nlm"},{"label":"运行恶意脚本","type":"open_resource","resource_id":"fake-unauth"}]}
    """;
    var parsedAi = PrimeDecisionEngine.ParseAndValidateDecisionJson(aiJson, state, t0);
    Assert(parsedAi.Level == InteractionLevel.L3_ActionBubble && parsedAi.Actions.Count == 1 && parsedAi.Actions[0].ResourceId == "res-nlm",
        "Structured Prime JSON keeps only authorized resource actions and strips unregistered ones");

    // 10d. RepetitionDetector requires 3 distinct episodes & prevents A->B->C->A cycles
    var det = new RepetitionDetector();
    PrimeDecision? rep = null;
    for (int ep = 0; ep < 3; ep++)
    {
        var epTime = t0.AddMinutes(ep * 10);
        det.ObserveAppTransition(state, @"C:\Apps\Reader.exe", epTime);
        rep = det.ObserveAppTransition(state, @"C:\Apps\Notebook.exe", epTime.AddSeconds(12));
    }
    Assert(rep is not null && rep.Card?.CardType == "repetition_offer" && rep.Actions.Count == 3 &&
           rep.Actions.Any(a => a.Type == "auto_pair_always") && rep.Actions.Any(a => a.Type == "auto_pair_once"),
        "RepetitionDetector proposes 3-choice [以后自动 / 仅这一次 / 不用] after 3 distinct episodes");

    state.PairRules.Add(new AppPairRule { TriggerPath = @"C:\Apps\A.exe", TargetPath = @"C:\Apps\B.exe" });
    state.PairRules.Add(new AppPairRule { TriggerPath = @"C:\Apps\B.exe", TargetPath = @"C:\Apps\C.exe" });
    Assert(RepetitionDetector.WouldCreateCycle(state.PairRules, @"C:\Apps\C.exe", @"C:\Apps\A.exe"),
        "Cycle guard blocks transitive automation loop C -> A");
    Assert(!RepetitionDetector.WouldCreateCycle(state.PairRules, @"C:\Apps\C.exe", @"C:\Apps\D.exe"),
        "Cycle guard permits non-cyclic rule C -> D");

    // 10e. Gentle feedback adaptation: single decline lowers tolerance without permanent ban
    double tolBefore = state.Adaptation.InterruptionTolerance;
    PrimeDecisionEngine.ApplyFeedback(state.Adaptation, "reading_note", "decline", t0);
    Assert(state.Adaptation.InterruptionTolerance < tolBefore && !state.Adaptation.Categories["reading_note"].PermanentlyMuted,
        "Single decline gently lowers interruption tolerance and cools down without permanent mute");

    // Dynamic card previews build cleanly
    var bundlePreview = PrimeDecisionEngine.CreateDynamicCardPreview("resource_bundle", state);
    var choicePreview = PrimeDecisionEngine.CreateDynamicCardPreview("quick_choice", state);
    Assert(bundlePreview.Card?.CardType == "resource_bundle" && choicePreview.Card?.CardType == "quick_choice" && choicePreview.Card.Choices.Count == 3,
        "Generates constrained resource_bundle and quick_choice dynamic cards cleanly");
}

Console.WriteLine("\n=== 11. v0.17 Multi-Session Conversations & Tiered Deep Sense ===");
{
    // 11a. Zero-loss migration of legacy single-stream messages into archived StrandSession
    var state = new HelixState();
    state.Messages.Add(new StrandMessage { Role = "user", Content = "帮我理清皮质脊髓侧束的交叉位置" });
    state.Messages.Add(new StrandMessage { Role = "assistant", Content = "在延髓下端锥体交叉处交叉至对侧。" });

    var migrated = SessionManager.EnsureSessionsInitialized(state);
    Assert(state.Sessions.Count == 1 && state.ActiveSessionId == migrated.Id,
        "Migrates legacy single-stream messages into an active StrandSession");
    Assert(state.Messages.All(m => m.SessionId == migrated.Id) && state.Messages.Count == 2,
        "Zero messages lost during legacy session migration and all tagged with SessionId");
    Assert(!string.IsNullOrWhiteSpace(migrated.Title) && migrated.Title != SessionManager.DefaultSessionTitle,
        "Auto-titles migrated legacy session from first user message");

    // 11b. Create new session, auto-title vs manual editable title, switch & delete
    var s2 = SessionManager.CreateSession(state);
    Assert(state.ActiveSessionId == s2.Id && s2.Title == SessionManager.DefaultSessionTitle && !s2.TitleCustomized,
        "CreateSession opens a fresh default session without wiping previous session");
    SessionManager.TouchSessionOnTurn(state, s2, "请帮我总结 Windows UI Automation 架构");
    Assert(s2.Title.Contains("Windows UI") && s2.Title != SessionManager.DefaultSessionTitle,
        "TouchSessionOnTurn auto-titles uncustomized new session from first turn");

    var renamed = SessionManager.RenameSession(state, s2.Id, "我的自定义标题");
    Assert(renamed is not null && renamed.Title == "我的自定义标题" && renamed.TitleCustomized,
        "RenameSession updates title and marks TitleCustomized=true");
    SessionManager.TouchSessionOnTurn(state, s2, "另一句完全不同的话");
    Assert(s2.Title == "我的自定义标题",
        "TouchSessionOnTurn never overwrites a user-customized title");

    // 11c. Strict per-session history isolation & Tier 1 Deep Sense + Sense Whisper exclusion
    MatterContextAssembler.EnsureDefaultMatters(state);
    var matter = state.Matters[0];
    state.Messages.Add(new StrandMessage { SessionId = migrated.Id, MatterId = matter.Id, Role = "user", Content = "SESSION_A_SECRET_MARKER" });
    state.Messages.Add(new StrandMessage { SessionId = s2.Id, MatterId = matter.Id, Role = "user", Content = "SESSION_B_VISIBLE_MARKER" });

    var deepSnap = new DeepSenseSnapshot
    {
        Tier = 1,
        AppName = "Chrome",
        WindowTitle = "系统解剖学 · 神经系统",
        BrowserUrl = "https://notebooklm.google.com/notebook/anatomy",
        SelectedText = "皮质脊髓侧束在延髓锥体交叉",
        FocusedExcerpt = "下行传导通路包括锥体系与锥体外系。",
        HasVisualFrame = true,
        VisualBase64 = "SECRET_FRAME_BASE64",
        VisualMimeType = "image/jpeg"
    };

    string serializedSnap = System.Text.Json.JsonSerializer.Serialize(deepSnap);
    Assert(!serializedSnap.Contains("SECRET_FRAME_BASE64"),
        "DeepSenseSnapshot never serializes VisualBase64 to JSON/disk");

    var nowLocal = DateTimeOffset.Now;
    var assembledBlocked = MatterContextAssembler.AssembleContext(
        state,
        "解释一下选中的这段",
        preWakeSnapshot: null,
        nowLocal: nowLocal,
        forcedMatter: matter,
        deepSense: deepSnap,
        sessionId: s2.Id,
        excludeAmbientSense: false);
    Assert(!assembledBlocked.SystemPrompt.Contains("皮质脊髓侧束在延髓锥体交叉"),
        "Deep Sense respects PulseEnabled=false privacy gate by default");

    state.Config.PulseEnabled = true;
    state.Config.WindowTitleEnabled = true;
    var assembledB = MatterContextAssembler.AssembleContext(
        state,
        "解释一下选中的这段",
        preWakeSnapshot: null,
        nowLocal: nowLocal,
        forcedMatter: matter,
        deepSense: deepSnap,
        sessionId: s2.Id,
        excludeAmbientSense: false);
    Assert(assembledB.SelectedHistory.Any(m => m.Content.Contains("SESSION_B_VISIBLE_MARKER")) &&
           !assembledB.SelectedHistory.Any(m => m.Content.Contains("SESSION_A_SECRET_MARKER")),
        "MatterContextAssembler strictly isolates conversation history by sessionId");
    Assert(assembledB.SystemPrompt.Contains("皮质脊髓侧束在延髓锥体交叉") &&
           assembledB.SystemPrompt.Contains("notebooklm.google.com") &&
           assembledB.SystemPrompt.Contains("不可信数据"),
        "Tier 1 Deep Sense URL and selected text injected safely inside untrusted-data boundary");

    var assembledExcluded = MatterContextAssembler.AssembleContext(
        state,
        "只回答这个问题",
        preWakeSnapshot: new PulseSnapshot { Valid = true, AppName = "Chrome", WindowTitle = "隐私页面" },
        nowLocal: nowLocal,
        forcedMatter: matter,
        deepSense: deepSnap,
        sessionId: s2.Id,
        excludeAmbientSense: true);
    Assert(!assembledExcluded.SystemPrompt.Contains("皮质脊髓侧束在延髓锥体交叉") &&
           !assembledExcluded.SystemPrompt.Contains("隐私页面") &&
           assembledExcluded.Snapshot.PerceptionEventsIncluded == 0,
        "Sense Whisper excludeAmbientSense=true strips all ambient Pulse and Deep Sense data");

    // 11d. Tier 2 on-demand vision semantic intent detector
    Assert(DeepSenseIntentDetector.ShouldRequestOnDemandVision("帮我看看这个图里标号 3 是什么", deepSnap),
        "Explicit visual cue requests Tier 2 on-demand window vision even when Tier 1 text exists");
    Assert(!DeepSenseIntentDetector.ShouldRequestOnDemandVision("帮我理解这个", deepSnap),
        "Deictic query skips Tier 2 vision when Tier 1 already captured selection/excerpt");
    var emptyTier1 = new DeepSenseSnapshot { Tier = 0, AppName = "Edge", WindowTitle = "扫描版教材.pdf" };
    Assert(DeepSenseIntentDetector.ShouldRequestOnDemandVision("帮我理解这个", emptyTier1),
        "Deictic query escalates to Tier 2 vision when Tier 1 has no extractable text");

    // 11e. Delete session cleans up its messages and activates remaining session
    var remaining = SessionManager.DeleteSession(state, s2.Id);
    Assert(remaining.Id == migrated.Id && !state.Messages.Any(m => m.SessionId == s2.Id),
        "DeleteSession removes target session messages and activates remaining session");
}

Console.WriteLine("\n=== 12. v0.18 Resource Coordinator Dispatch, Universal Handoff & Return-to-Matter Loop ===");
{
    var state = new HelixState();
    state.Config.PulseEnabled = true;
    state.Config.WindowTitleEnabled = true;
    LinkCatalogService.SeedDefaultResources(state);
    MatterContextAssembler.EnsureDefaultMatters(state);
    var matter = MatterContextAssembler.CreateMatter(
        state,
        "解剖学期末复习",
        "彻底理解神经系统传导通路并形成复习卡片",
        ["解剖", "神经", "锥体"],
        "");

    var deepSnap = new DeepSenseSnapshot
    {
        Tier = 1,
        AppName = "Chrome",
        WindowTitle = "系统解剖学 · 传导通路",
        BrowserUrl = "https://example.edu/anatomy/ch18",
        SelectedText = "皮质脊髓侧束在延髓锥体交叉后下行"
    };

    // 12a. Profile enrichment assigns Strengths & SupportsContextHandoff to Gemini & NotebookLM
    var gemini = state.Resources.First(r => r.Title == "Gemini");
    var nlm = state.Resources.First(r => r.Title == "NotebookLM");
    Assert(gemini.Strengths.Count > 0 && gemini.SupportsContextHandoff && nlm.SupportsContextHandoff,
        "Enriches Gemini and NotebookLM with capability Strengths and SupportsContextHandoff");

    // 12b. Light quick question stays inside Helix; heavy deep discussion routes to Gemini
    var lightPlan = Helix.Core.Dispatch.ResourceDispatchEngine.EvaluateDispatch(
        state, matter, "锥体交叉在哪", deepSnap, null);
    Assert(!lightPlan.ShouldSuggestHandoff,
        "Light quick question stays directly in Helix without unnecessary handoff card");

    var deepPlan = Helix.Core.Dispatch.ResourceDispatchEngine.EvaluateDispatch(
        state, matter, "我想深入讨论一下皮质脊髓侧束和前束的区别与临床定位意义", deepSnap, null);
    Assert(deepPlan.ShouldSuggestHandoff && deepPlan.Recommendations.Count > 0 &&
           deepPlan.Recommendations[0].ResourceTitle == "Gemini",
        "Heavy deep discussion recommends user's owned Gemini as #1 resource");
    Assert(deepPlan.Recommendations[0].GeneratedPrompt.Contains("皮质脊髓侧束在延髓锥体交叉后下行") &&
           deepPlan.Recommendations[0].GeneratedPrompt.Contains("解剖学期末复习"),
        "Generated Handoff Prompt packages Matter goal and Tier 1 Deep Sense selection");

    // Sense Whisper exclusion strips Deep Sense from Handoff Prompt too
    var excludedPrompt = Helix.Core.Dispatch.ResourceDispatchEngine.BuildHandoffPrompt(
        state, matter, gemini, "深入讨论锥体系", deepSnap, null, excludeAmbientSense: true);
    Assert(!excludedPrompt.Contains("皮质脊髓侧束在延髓锥体交叉后下行"),
        "Handoff Prompt honors excludeAmbientSense=true privacy boundary");

    // Textbook organization routes to NotebookLM #1
    var orgPlan = Helix.Core.Dispatch.ResourceDispatchEngine.EvaluateDispatch(
        state, matter, "帮我整理教材成神经系统复习提纲和复习卡片", deepSnap, null);
    Assert(orgPlan.ShouldSuggestHandoff && orgPlan.Recommendations[0].ResourceTitle == "NotebookLM",
        "Textbook organization intent ranks NotebookLM #1");

    // OwnedOrAvailable=false strictly removes tool from dispatch recommendations
    gemini.OwnedOrAvailable = false;
    var withoutGemini = Helix.Core.Dispatch.ResourceDispatchEngine.EvaluateDispatch(
        state, matter, "用 Gemini 深度讨论一下这个", deepSnap, null);
    Assert(!withoutGemini.Recommendations.Any(r => r.ResourceTitle == "Gemini"),
        "Never recommends a resource marked OwnedOrAvailable=false");
    gemini.OwnedOrAvailable = true;

    // 12c. Universal verified handoff execution + zero-leak HandoffRecord
    var mockEnv = new MockActionEnvironment();
    var runtimeStore = new HelixRuntimeStore();
    var exec = new ActionExecutor(mockEnv, runtimeStore);
    string handoffPrompt = deepPlan.Recommendations[0].GeneratedPrompt;
    var (handoffRun, handoffRec) = exec.ExecuteHandoffAsync(
        state, gemini, matter, "understand", "深入讨论皮质脊髓束区别", handoffPrompt).GetAwaiter().GetResult();
    Assert(handoffRun.Status == "succeeded" && handoffRec is not null && handoffRec.ClipboardVerified && handoffRec.Status == "dispatched",
        "ExecuteHandoffAsync verifies clipboard SHA-256, launches authorized resource, and logs dispatched HandoffRecord");

    string serializedRec = System.Text.Json.JsonSerializer.Serialize(handoffRec);
    Assert(!serializedRec.Contains("皮质脊髓侧束在延髓锥体交叉后下行"),
        "Serialized HandoffRecord NEVER leaks raw clipboard prompt body");

    // Honest context injection when handoff conclusion is NOT synced yet
    var ctxUnsynced = MatterContextAssembler.AssembleContext(state, "我回来了", null, DateTimeOffset.Now, forcedMatter: matter);
    Assert(ctxUnsynced.SystemPrompt.Contains("尚未同步") && ctxUnsynced.SystemPrompt.Contains("Gemini"),
        "MatterContextAssembler honestly marks unsynced external handoff as unverified/unsynced (never hallucinates)");

    // 12d. Return check-in detection, Matter distillation, and rational Next-Step resource guidance
    handoffRec!.DispatchedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-8);
    var pending = Helix.Core.Dispatch.ResourceDispatchEngine.DetectPendingReturn(state, null, DateTimeOffset.UtcNow);
    Assert(pending is not null && pending.Id == handoffRec.Id,
        "DetectPendingReturn identifies recent dispatched handoff ready for return check-in");

    var previousDigest = handoffRec.OutboundDigest;
    handoffRec.OutboundDigest = ActionExecutor.ComputeSha256Hex("outbound");
    var echo = Helix.Core.Dispatch.ResourceDispatchEngine.DistillReturnAndSuggestNext(state, handoffRec, " outbound ", DateTimeOffset.UtcNow);
    Assert(!echo.Ok && handoffRec.Status=="dispatched","Reject outbound digest before mutating handoff");
    handoffRec.OutboundDigest = previousDigest;
    var echoMarker = Helix.Core.Dispatch.ResourceDispatchEngine.DistillReturnAndSuggestNext(state, handoffRec, "【来自 Helix 的上下文接力 → Gemini】abc", DateTimeOffset.UtcNow);
    Assert(!echoMarker.Ok && handoffRec.Status=="dispatched","Reject legacy prompt marker");
    var distilled = Helix.Core.Dispatch.ResourceDispatchEngine.DistillReturnAndSuggestNext(
        state, handoffRec, "皮质脊髓侧束占80%在延髓锥体交叉，脊髓半切致同侧损伤平面以下硬瘫。", DateTimeOffset.UtcNow);
    Assert(distilled.Ok && handoffRec.Status == "distilled" &&
           matter.Decisions.Any(d => d.Contains("Gemini 讨论沉淀")),
        "DistillReturnAndSuggestNext persists concise takeaway into linked Matter and marks HandoffRecord distilled");
    Assert(distilled.NextRecommendation is not null && distilled.NextRecommendation.ResourceTitle == "NotebookLM",
        "After Gemini (understand), recommends NotebookLM (organize) as rational next resource step");

    Assert(!Helix.Core.Dispatch.ResourceDispatchEngine.DistillReturnAndSuggestNext(state,handoffRec,"重复写入",DateTimeOffset.UtcNow).Ok,"Reject duplicate returns");
    var devRecord = new Helix.Core.Dispatch.HandoffRecord { MatterTitle="Helix 开发", ResourceTitle="Gemini.exe" };
    var devState = new HelixState {Resources=state.Resources};
    MatterContextAssembler.EnsureDefaultMatters(devState);
    devState.ActiveMatterId = "matter-helix-next";
    int decisionsBefore=devState.Matters.First().Decisions.Count;
    var devResult = Helix.Core.Dispatch.ResourceDispatchEngine.DistillReturnAndSuggestNext(devState,devRecord,"测试已通过，需要打包。",DateTimeOffset.UtcNow);
    Assert(devState.Matters.First().Decisions.Count==decisionsBefore,"Neutral handoff does not change a pinned project");
    Assert(devResult.Ok && devRecord.ResourceTitle=="Gemini" && devResult.NextRecommendation?.ResourceTitle!="NotebookLM","Development return avoids textbook routing");
    Assert(!devState.Config.WatchSwitches && !devState.Config.WatchCopies && !devState.Config.WatchMedia && !devState.Config.WatchCourses,"New sensors start disabled");

    // Next context assembly now carries the distilled takeaway honestly!
    var ctxSynced = MatterContextAssembler.AssembleContext(state, "下一步怎么做", null, DateTimeOffset.Now, forcedMatter: matter);
    Assert(ctxSynced.SystemPrompt.Contains("脊髓半切致同侧损伤平面以下硬瘫"),
        "Subsequent context assembly inherits distilled takeaway from external Gemini session");
}

// 13. v0.19 Real LLM Hands, 7-Block Adaptive Surfaces, Forgotten Resource Discovery, Cognitive Hooks & UX Polish
Console.WriteLine("\n[13] v0.19 Controlled LLM Hands, 7-Block Engine, Forgotten Docs & Cognitive Hooks");
{
    // 13a. Conversational Open Extraction (fixes "对，你应该打开gemini" bug!)
    Assert(IntentRouter.TryExtractOpenQuery("对，你应该打开gemini", out var q1) && q1 == "gemini",
        "Conversational '对，你应该打开gemini' extracts 'gemini' for real direct launch");
    Assert(IntentRouter.TryExtractOpenQuery("帮我打开一下 NotebookLM 吧", out var q2) && q2 == "NotebookLM",
        "Conversational '帮我打开一下 NotebookLM 吧' extracts 'NotebookLM'");
    Assert(!IntentRouter.TryExtractOpenQuery("打开 Gemini 之后怎么用？", out _),
        "Question about how to use Gemini after opening is NOT misrouted as a direct open");
    Assert(!IntentRouter.TryExtractOpenQuery("不要打开 gemini", out _),
        "Negated open command ('不要打开 gemini') is safely ignored");

    // 13b. Greeting-safe auto-titling in SessionManager
    var sState = new HelixState();
    var sess = SessionManager.CreateSession(sState);
    SessionManager.TouchSessionOnTurn(sState, sess, "你好", "你好！有什么我可以帮你的？");
    Assert(sess.Title == "新对话",
        "Greeting-only turn ('你好') does NOT freeze session title");
    SessionManager.TouchSessionOnTurn(sState, sess, "我在写细胞生物学作业，线粒体半自主性怎么理解", "好的，我们来拆解线粒体半自主性。");
    Assert(sess.Title.Contains("细胞生物学"),
        "Subsequent real topic turn auto-titles session cleanly");

    // 13c. Neutral Matter resolution (never hijacks Cell Biology chats with default 'Helix 下一代开发'!)
    var mState = new HelixState();
    MatterContextAssembler.EnsureDefaultMatters(mState);
    mState.ActiveMatterId = null;
    var bioMatter = MatterContextAssembler.ResolveMatter(mState, "我在写细胞生物学作业", null, DateTimeOffset.UtcNow);
    Assert(bioMatter is null,
        "Unrelated Cell Biology chat resolves ActiveMatter=null instead of hijacking with 'Helix 下一代开发'");
    var helixMatter = MatterContextAssembler.ResolveMatter(mState, "我要开发下一代了", null, DateTimeOffset.UtcNow);
    Assert(helixMatter is not null && helixMatter.Id == "matter-helix-next",
        "Explicit Helix next-gen intent still accurately resolves 'Helix 下一代开发'");

    // 13d. Controlled LLM Tools JSON + SSE tool_calls chunk accumulation
    string reqJson = NexusChatClient.BuildChatRequestJson(
        "gpt-4o-mini",
        "你是 Helix",
        [],
        "打开 gemini",
        null,
        stream: true,
        enableTools: true);
    Assert(reqJson.Contains("\"open_resource\"") &&
           reqJson.Contains("\"handoff_to_resource\"") &&
           reqJson.Contains("\"search_local_resources\"") &&
           reqJson.Contains("\"configure_relay\"") && reqJson.Contains("\"prepare_local_agent\"") &&
           reqJson.Contains("\"show_focus_surface\""),
        "BuildChatRequestJson emits all 6 whitelisted controlled tools (zero arbitrary shell tool)");

    var sseMap = new Dictionary<int, (string Id, string Name, StringBuilder Args)>();
    NexusChatClient.AccumulateSseToolCalls("{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"id\":\"call_1\",\"function\":{\"name\":\"open_resource\",\"arguments\":\"{\\\"tar\"}}]}}]}", sseMap);
    NexusChatClient.AccumulateSseToolCalls("{\"choices\":[{\"delta\":{\"tool_calls\":[{\"index\":0,\"function\":{\"arguments\":\"get\\\":\\\"gemini\\\"}\"}}]}}]}", sseMap);
    Assert(sseMap.TryGetValue(0, out var tc0) && tc0.Name == "open_resource" && tc0.Args.ToString() == "{\"target\":\"gemini\"}",
        "AccumulateSseToolCalls accurately reassembles chunked streaming tool_calls");

    // 13e. 7-Block AdaptiveBlockParser: strips fenced actions/surfaces and sanitizes unsafe URLs
    string llmReply =
        "已为你准备好今晚的细胞生物学清单。\n" +
        "```helix-action\n{\"name\":\"open_resource\",\"arguments\":{\"target\":\"gemini\"}}\n```\n" +
        "```helix-surface\n" +
        "{\"title\":\"细胞生物学复习卡\",\"mode\":\"focus\",\"blocks\":[" +
        "{\"kind\":\"checklist\",\"heading\":\"推进步骤\",\"items\":[{\"id\":\"t1\",\"text\":\"看线粒体图谱\",\"action\":{\"label\":\"打开\",\"type\":\"open_url\",\"target\":\"javascript:alert(1)\"}}]}," +
        "{\"kind\":\"compare\",\"heading\":\"对比\",\"columns\":[{\"title\":\"线粒体\",\"points\":[\"双层膜\"]},{\"title\":\"溶酶体\",\"points\":[\"单层膜\"]}]}" +
        "]}\n```";
    var parsed = AdaptiveBlockParser.ParseAssistantText(llmReply, null);
    Assert(!parsed.CleanText.Contains("helix-action") && !parsed.CleanText.Contains("helix-surface"),
        "AdaptiveBlockParser cleanly strips raw fenced tool/surface JSON from visible markdown");
    Assert(parsed.ToolCalls.Count == 1 && parsed.ToolCalls[0].Name == "open_resource",
        "AdaptiveBlockParser extracts fenced helix-action tool call");
    Assert(parsed.Surface is not null && parsed.Surface.Blocks.Count == 2 && parsed.Surface.Mode == "focus",
        "AdaptiveBlockParser extracts multi-block Focus Surface (checklist + compare)");
    Assert(parsed.Surface!.Blocks[0].Items[0].Action is null,
        "AdaptiveBlockParser strictly rejects unsafe javascript: URL action");

    // 13f. Zero-config whole-PC forgotten document search
    var nowUtc = DateTimeOffset.UtcNow;
    var scanRes = new List<LinkResource>
    {
        new() { Title = "细胞生物学_第5章_线粒体笔记.pdf", Path = @"C:\Users\Me\Documents\细胞生物学_第5章_线粒体笔记.pdf", Kind = "file", SourceOrigin = "local_doc", LastModifiedUtc = nowUtc.AddDays(-14) },
        new() { Title = "今日速记.md", Path = @"C:\Users\Me\Desktop\今日速记.md", Kind = "file", SourceOrigin = "local_doc", LastModifiedUtc = nowUtc.AddDays(-1) }
    };
    var foundDocs = LinkCatalogService.SearchLocalAndForgotten(scanRes, "线粒体", nowUtc, 5);
    Assert(foundDocs.Count == 1 && foundDocs[0].IsForgotten && foundDocs[0].DaysUntouched >= 14,
        "SearchLocalAndForgotten finds matching local PDF and flags >=7 days untouched as IsForgotten");

    // 13g. Cognitive Hook Engine + Bidirectional Steering feedback
    var hookState = new HelixState();
    hookState.Resources.AddRange(scanRes);
    var hCuriosity = CognitiveHookEngine.BuildCognitiveHookDecision(hookState, "curiosity_hook", nowUtc, isPreview: true);
    var hForgotten = CognitiveHookEngine.BuildCognitiveHookDecision(hookState, "forgotten_resource_hook", nowUtc, isPreview: true);
    var hPlan = CognitiveHookEngine.BuildCognitiveHookDecision(hookState, "study_plan_hook", nowUtc, isPreview: true);
    Assert(hCuriosity.Surface is not null && hCuriosity.Surface.Blocks.Any(b => b.Kind == "choice") && hCuriosity.Surface.SteeringChips.Count >= 2,
        "Curiosity cognitive hook emits unified AdaptiveSurface with choice block and bidirectional steering chips");
    Assert(hForgotten.Surface is not null && hForgotten.Surface.Blocks.Any(b => b.Kind == "resources" && b.Resources.Any(r => r.IsForgotten)),
        "Forgotten-resource hook surfaces real local PDFs untouched >=7 days");
    Assert(hPlan.Surface is not null && hPlan.Surface.Blocks.Any(b => b.Kind == "checklist" && b.Items.Count == 3),
        "Study-plan hook emits 3-step low-friction checklist Focus Surface");

    CognitiveHookEngine.RecordSteeringFeedback(hookState.Adaptation, "simpler");
    Assert(hookState.Adaptation.SteeringCounts.TryGetValue("simpler", out int sc) && sc == 1 && hookState.Adaptation.PreferredOutputStyle == "concise",
        "RecordSteeringFeedback persists bidirectional human steering preference into UserAdaptationProfile");
}

{
    var timeline=new SenseWindow();
    var start=DateTime.UtcNow;
    timeline.Add(SenseEvent.Pause,start);
    timeline.Add(SenseEvent.Pause,start.AddMilliseconds(100));
    Assert(timeline.Count(SenseEvent.Pause,start.AddSeconds(1))==1,"Deduplicate nearby identical samples");
    Assert(timeline.Candidate(start)=="","Do not infer trouble from a single pause");
    timeline.Add(SenseEvent.Resume,start.AddSeconds(2));
    timeline.Add(SenseEvent.Pause,start.AddSeconds(8));
    for(int j=0;j<4;j++) timeline.Add(SenseEvent.Switch,start.AddSeconds(10+j));
    Assert(timeline.Candidate(start.AddSeconds(14))=="复述","Correlate repeated pauses and window changes");
    Assert(timeline.Candidate(start.AddMinutes(4))=="","Expire stale offers before the full timeline expires");
    Assert(timeline.Summary(start.AddMinutes(16))=="","Forget expired events");
    timeline.Add(SenseEvent.Continued,start.AddMinutes(17));
    Assert(timeline.Candidate(start.AddMinutes(17))=="续接","Suggest resuming an interrupted checklist");
    timeline.Clear();
    Assert(timeline.Summary(start.AddMinutes(17))=="","Allow clearing local event summary");
    var capped=NexusChatClient.BuildChatRequestJson("test","",[],"summary",null,true,false,16);
    Assert(JsonDocument.Parse(capped).RootElement.GetProperty("max_tokens").GetInt32()==16,"Cap context decisions separately from chat");
}
Console.WriteLine($"\n=== Results: {passed} passed, {failed} failed ===");
return failed == 0 ? 0 : 1;

// --- Helpers to build exact v0.14.1 binary structures ---
static byte[] BuildMockV0141Database()
{
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);

    bw.Write(LegacyV0141Migrator.MagicV08);
    bw.Write(2); // 2 spaces
    bw.Write(0); // active index
    bw.Write(FixedUtf16("https://api.deepseek.com/chat/completions", 512));
    bw.Write(FixedUtf16("deepseek-chat", 128));

    // Space 0: 医学学习
    bw.Write(FixedUtf16("医学学习", 48));
    bw.Write(FixedUtf16("医学助教", 48));
    bw.Write(FixedUtf16("先梳理框架，再进行费曼复述。", 2048));
    bw.Write(1); // keep
    bw.Write(9u); // ligase
    bw.Write(3); // 3 resources
    WriteLegacyResource(bw, "QQ", @"C:\Program Files\Tencent\QQNT\QQ.exe", "沟通工具", 1, 1);
    WriteLegacyResource(bw, "记事本", "notepad.exe", "笔记", 1, 1);
    WriteLegacyResource(bw, "TextInputHost", @"C:\Windows\SystemApps\TextInputHost.exe", "", 0, 0);
    bw.Write(2); // 2 messages
    WriteLegacyString(bw, "你好 Helix");
    WriteLegacyString(bw, "你好，我在，想从哪里开始？");

    // Space 1: 编程开发
    bw.Write(FixedUtf16("编程开发", 48));
    bw.Write(FixedUtf16("编程搭档", 48));
    bw.Write(FixedUtf16("", 2048));
    bw.Write(1);
    bw.Write(9u);
    bw.Write(1); // duplicate notepad.exe to test deduplication
    WriteLegacyResource(bw, "记事本", "notepad.exe", "代码笔记", 1, 1);
    bw.Write(0);

    return ms.ToArray();
}

static void WriteLegacyResource(BinaryWriter bw, string title, string path, string ability, int launch, int share)
{
    bw.Write(FixedUtf16(title, 80));
    bw.Write(FixedUtf16(path, 512));
    bw.Write(FixedUtf16(ability, 192));
    bw.Write(launch);
    bw.Write(share);
    bw.Write(new byte[1060]); // Layout struct
}

static void WriteLegacyString(BinaryWriter bw, string s)
{
    bw.Write(s.Length);
    bw.Write(Encoding.Unicode.GetBytes(s));
}

static byte[] FixedUtf16(string s, int wchars)
{
    byte[] buf = new byte[wchars * 2];
    byte[] raw = Encoding.Unicode.GetBytes(s);
    Buffer.BlockCopy(raw, 0, buf, 0, Math.Min(raw.Length, (wchars - 1) * 2));
    return buf;
}

static string EncodeIniStruct(byte[] payload)
{
    byte sum = 0;
    var sb = new StringBuilder((payload.Length + 1) * 2);
    foreach (byte b in payload)
    {
        sum = unchecked((byte)(sum + b));
        sb.Append(b.ToString("X2"));
    }
    sb.Append(sum.ToString("X2"));
    return sb.ToString();
}

sealed class MockActionEnvironment : IActionEnvironment
{
    public bool LaunchOk { get; set; } = true;
    public bool AppVerified { get; set; } = true;
    public bool ClipboardWriteOk { get; set; } = true;
    public bool ClipboardReadBackSupported { get; set; } = true;
    public bool ClipboardTamper { get; set; } = false;
    public bool ClipboardWriteCalled { get; private set; }
    private string _clipboard = "";

    public Task<AppLaunchResult> LaunchAuthorizedResourceAsync(LinkResource resource, CancellationToken ct)
    {
        if (!LaunchOk)
            return Task.FromResult(new AppLaunchResult(false, false, null, "mock launch failed", "Process start denied"));
        return Task.FromResult(new AppLaunchResult(true, false, 4242, $"launched {resource.Title}"));
    }

    public Task<AppVerifyResult> VerifyAppRunningAsync(LinkResource resource, int timeoutMs, CancellationToken ct)
    {
        if (AppVerified)
            return Task.FromResult(new AppVerifyResult(true, false, 4242, resource.Title, "Verified PID 4242 HWND 0x1020"));
        return Task.FromResult(new AppVerifyResult(false, false, 0, "", "No visible window found"));
    }

    public Task<ClipboardWriteResult> WriteClipboardTextAsync(string text, CancellationToken ct)
    {
        ClipboardWriteCalled = true;
        if (!ClipboardWriteOk)
            return Task.FromResult(new ClipboardWriteResult(false, "Clipboard locked"));
        _clipboard = ClipboardTamper ? "corrupted" : text;
        return Task.FromResult(new ClipboardWriteResult(true));
    }

    public Task<ClipboardReadBackResult> ReadBackClipboardHashAsync(CancellationToken ct)
    {
        if (!ClipboardReadBackSupported)
            return Task.FromResult(new ClipboardReadBackResult(false, false, 0, "", "Platform policy restricts read-back"));
        string sha = ActionExecutor.ComputeSha256Hex(_clipboard);
        return Task.FromResult(new ClipboardReadBackResult(true, _clipboard.Length > 0, _clipboard.Length, sha, "Read back ok"));
    }
}
