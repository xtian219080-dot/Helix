using System.Buffers.Binary;
using System.Text;
using Helix.Core.Link;
using Helix.Core.Migration;
using Helix.Core.Models;
using Helix.Core.Nexus;
using Helix.Core.Pulse;
using Helix.Core.Reach;
using Helix.Core.Storage;

int passed = 0;
int failed = 0;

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
