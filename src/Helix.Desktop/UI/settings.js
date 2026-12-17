(() => {
  const isNative = Boolean(window.chrome && window.chrome.webview);
  const sidebar = document.getElementById("sidebar");
  const contentPane = document.getElementById("contentPane");
  const toastEl = document.getElementById("toast");

  const NAV_ITEMS = [
    { id: "general", label: "常规", icon: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09a1.65 1.65 0 0 0-1-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09a1.65 1.65 0 0 0 1.51-1 1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33h.01a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82v.01a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>' },
    { id: "appearance", label: "外观", icon: '<path d="M12 2.69l5.66 5.66a8 8 0 1 1-11.31 0z"/>' },
    { id: "intelligence", label: "智能", icon: '<path d="M12 2v4M12 18v4M4.93 4.93l2.83 2.83M16.24 16.24l2.83 2.83M2 12h4M18 12h4M4.93 19.07l2.83-2.83M16.24 7.76l2.83-2.83"/>' },
    { id: "perception", label: "感知", icon: '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7-10-7-10-7z"/><circle cx="12" cy="12" r="3"/>' },
    { id: "memory", label: "记忆", icon: '<circle cx="12" cy="12" r="9"/><polyline points="12 7 12 12 15 15"/>' },
    { id: "resources", label: "资源与 Agent", icon: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>' },
    { id: "automation", label: "自动化", icon: '<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>' },
    { id: "privacy", label: "隐私", icon: '<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>' },
    { id: "about", label: "关于", icon: '<circle cx="12" cy="12" r="10"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/>' }
  ];

  let activeTab = "general";
  let resFilter = "";
  let memFilter = "";
  let editingSessionId = null;
  let apiTestState = null;
  let toastTimer = null;

  let state = {
    version: "0.19.0",
    config: {
      autoStart: false,
      wakeHotkey: "Alt+Shift+H",
      selectionHotkey: "Alt+Shift+S",
      quickMaterialHotkey: "Alt+Shift+Q",
      fullscreenHide: true,
      clickOutsideCollapse: true,
      glassPreset: "soft",
      tintPreset: 0,
      helixSize: 1,
      helixSpeed: 1,
      animationsEnabled: true,
      endpoint: "https://api.openai.com/v1/chat/completions",
      model: "gpt-4o-mini",
      rememberKey: true,
      customGuidance: "",
      autoContextEnabled: true,
      pulseEnabled: true,
      windowTitleEnabled: true,
      deepSenseUiaEnabled: true,
      deepSenseVisionEnabled: false,
      focusProtection: true,
      focusPauseMs: 2500,
      aiProactiveEnabled: false,
      cognitiveHooksEnabled: true,
      autoIndexLocalDocs: true,
      customScanFolders: [],
      offerWeights: [0, 0, 0],
      disabledOfferMask: 0,
      excludedApps: ["TextInputHost.exe", "SearchHost.exe"],
      keepMemory: true,
      shareActivityWithAi: true,
      shareResourcesWithAi: true,
      directOpenLowRisk: true,
      autoDiscoverAppsOnStart: true
    },
    hasApiKey: false,
    apiKeyMask: "",
    apiPresets: [
      { name: "OpenAI", endpoint: "https://api.openai.com/v1/chat/completions", suggestedModel: "gpt-4o-mini" },
      { name: "DeepSeek", endpoint: "https://api.deepseek.com/chat/completions", suggestedModel: "deepseek-chat" },
      { name: "Gemini (OpenAI 兼容)", endpoint: "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions", suggestedModel: "gemini-2.5-flash" },
      { name: "MiniMax", endpoint: "https://api.minimaxi.com/v1/chat/completions", suggestedModel: "MiniMax-M1" },
      { name: "本地 Ollama", endpoint: "http://127.0.0.1:11434/v1/chat/completions", suggestedModel: "qwen2.5:7b" }
    ],
    resources: [
      { id: "r0", title: "Gemini", path: "https://gemini.google.com/", kind: "web", sourceOrigin: "preset", usageNote: "深度概念讨论与联网调研", strengths: ["深度讨论", "联网调研", "长文理解"], supportsContextHandoff: true, ownedOrAvailable: true, shareWithAi: true, tags: ["学习", "开发"], aliases: [] },
      { id: "r1", title: "NotebookLM", path: "https://notebooklm.google.com/", kind: "web", sourceOrigin: "preset", usageNote: "医学教材整理与问答", strengths: ["教材梳理", "多文档问答", "复习卡片"], supportsContextHandoff: true, ownedOrAvailable: true, shareWithAi: true, tags: ["医学学习"], aliases: [] },
      { id: "r2", title: "PubMed", path: "https://pubmed.ncbi.nlm.nih.gov/", kind: "web", sourceOrigin: "preset", usageNote: "医学文献检索", strengths: ["生物医学文献检索", "临床循证"], supportsContextHandoff: true, ownedOrAvailable: true, shareWithAi: true, tags: ["医学学习"], aliases: [] },
      { id: "r3", title: "细胞生物学_第5章_线粒体笔记.pdf", path: "C:\\Users\\Student\\Documents\\细胞生物学_第5章_线粒体笔记.pdf", kind: "file", sourceOrigin: "local_doc", lastModifiedUtc: new Date(Date.now() - 14 * 86400000).toISOString(), usageNote: "Documents · 自动索引学习文档", strengths: [], supportsContextHandoff: false, ownedOrAvailable: true, shareWithAi: true, tags: ["学习文档"], aliases: [] },
      { id: "r4", title: "QQ", path: "C:\\Program Files\\Tencent\\QQNT\\QQ.exe", kind: "app", sourceOrigin: "app_scan", usageNote: "即时通讯", strengths: [], supportsContextHandoff: false, ownedOrAvailable: true, shareWithAi: true, tags: [], aliases: ["qq"] }
    ],
    handoffRecords: [
      { id: "ho-1", matterTitle: "Helix 下一代开发", resourceTitle: "Gemini", stage: "understand", intentSummary: "讨论资源协调与上下文接力闭环", status: "distilled", distilledTakeaway: "确立出站接力 + 轻回流沉淀到 Matter + 下一步工具引导模式", clipboardVerified: true }
    ],
    sessions: [
      { id: "s1", title: "神经系统解剖复习", matterId: "m1", preview: "皮质脊髓侧束在延髓锥体交叉", messageCount: 2, updatedAtUtc: new Date().toISOString() },
      { id: "s2", title: "Helix v0.17 深度感知", matterId: "m1", preview: "Tier 1 UIA 与多会话管理", messageCount: 1, updatedAtUtc: new Date().toISOString() }
    ],
    activeSessionId: "s1",
    messages: [],
    allMessages: [
      { id: "m1", sessionId: "s1", role: "user", content: "帮我理清皮质脊髓侧束的交叉位置", contextBadge: "T1 感知" },
      { id: "m2", sessionId: "s1", role: "assistant", content: "皮质脊髓侧束（占 80%~85%）在延髓下端的锥体交叉处交叉至对侧。", contextBadge: "事情 · 解剖复习" },
      { id: "m3", sessionId: "s2", role: "user", content: "Tier 1 和 Tier 2 深度感知有什么区别？", contextBadge: "事情 · Helix" }
    ],
    memoryNotes: [
      { id: "n1", category: "preference", content: "临床医学大一学生，喜欢先看整体框架再做费曼复述", source: "user" }
    ],
    pairRules: [],
    sceneRules: [
      { id: "s1", name: "医学学习", triggers: ["学习", "医学", "看书"], resourceIds: ["r1", "r2"] }
    ],
    migration: null,
    pulseSnapshot: null,
    deepSense: null,
    dataDir: "%LOCALAPPDATA%\\Helix\\v015"
  };

  function send(payload) {
    if (isNative) window.chrome.webview.postMessage(payload);
    else handleDemoAction(payload);
  }

  function showToast(text) {
    toastEl.textContent = text;
    toastEl.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2500);
  }

  function esc(s) {
    return HelixMarkdown.escapeHtml(s ?? "");
  }

  function updateConfigPatch(patch) {
    state.config = { ...state.config, ...patch };
    send({ action: "updateConfig", config: state.config });
    renderContent();
  }

  contentPane.addEventListener("click",e=>{
    const b=e.target.closest("[data-relay]");if(!b)return;
    send({action:"relaySetup",op:b.dataset.relay,id:b.dataset.id||""});
  });
  function renderSidebar() {
    sidebar.innerHTML = NAV_ITEMS.map((item) =>
      `<button class="nav-item ${activeTab === item.id ? "active" : ""}" data-tab="${item.id}">` +
      `<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${item.icon}</svg>` +
      `<span>${item.label}</span></button>`
    ).join("");
  }

  function renderSwitch(id, checked) {
    return `<label class="switch"><input type="checkbox" data-cfg-toggle="${id}" ${checked ? "checked" : ""} /><span class="slider"></span></label>`;
  }

  function renderContent() {
    const c = state.config;
    if (activeTab === "general") {
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>常规</h2>
          <p>控制 Helix 的启动、快捷键与桌面驻留方式</p>
        </div>
        <div class="card">
          <div class="setting-row">
            <div><div class="row-label">开机自动启动</div><div class="row-desc">登录 Windows 后静默驻留为竖直双螺旋</div></div>
            ${renderSwitch("autoStart", c.autoStart)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">全屏应用自动隐藏</div><div class="row-desc">全屏看课、演示或游戏时自动退隐，不遮挡视野</div></div>
            ${renderSwitch("fullscreenHide", c.fullscreenHide)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">点击外部自动收起</div><div class="row-desc">焦点离开 Helix 时自动保留草稿并收回双螺旋</div></div>
            ${renderSwitch("clickOutsideCollapse", c.clickOutsideCollapse)}
          </div>
        </div>
        <div class="card">
          <div class="card-title">全局快捷键</div>
          <div class="setting-row">
            <div><div class="row-label">唤醒 / 收起 Helix</div><div class="row-desc">随时呼出双螺旋输入栏与连续对话</div></div>
            <span class="kbd">${esc(c.wakeHotkey)}</span>
          </div>
          <div class="setting-row">
            <div><div class="row-label">选文提问</div><div class="row-desc">选中任意应用里的文字后一键附入 Helix 输入栏</div></div>
            <span class="kbd">${esc(c.selectionHotkey)}</span>
          </div>
          <div class="setting-row">
            <div><div class="row-label">快速材料入口</div><div class="row-desc">直接唤醒输入栏准备处理文字或截图</div></div>
            <span class="kbd">${esc(c.quickMaterialHotkey)}</span>
          </div>
        </div>`;
    } else if (activeTab === "appearance") {
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>外观</h2>
          <p>调整双螺旋材质、动态节奏与深色磨砂玻璃质感</p>
        </div>
        <div class="card">
          <div class="setting-row">
            <div><div class="row-label">玻璃通透度</div><div class="row-desc">统一应用于双螺旋输入栏、对话面板与设置中心</div></div>
            <div class="seg-group">
              ${[["soft", "柔透"], ["light", "轻透"], ["solid", "实色"]].map(([v, l]) =>
                `<button class="seg-btn ${c.glassPreset === v ? "active" : ""}" data-cfg-set="glassPreset" data-val="${v}">${l}</button>`
              ).join("")}
            </div>
          </div>
          <div class="setting-row">
            <div><div class="row-label">双螺旋配色</div><div class="row-desc">Digital Strand（上链）与 Human Strand（下链）光谱</div></div>
            <div class="seg-group">
              ${[[0, "薄荷·淡紫"], [1, "冰蓝·星紫"], [2, "翡翠·晴空"], [3, "极光·柔粉"]].map(([v, l]) =>
                `<button class="seg-btn ${c.tintPreset === v ? "active" : ""}" data-cfg-num="tintPreset" data-val="${v}">${l}</button>`
              ).join("")}
            </div>
          </div>
          <div class="setting-row">
            <div><div class="row-label">待机双螺旋尺寸</div><div class="row-desc">微调桌面边缘双螺旋的视觉存在感</div></div>
            <div class="seg-group">
              ${[[0, "纤细"], [1, "标准"], [2, "饱满"]].map(([v, l]) =>
                `<button class="seg-btn ${c.helixSize === v ? "active" : ""}" data-cfg-num="helixSize" data-val="${v}">${l}</button>`
              ).join("")}
            </div>
          </div>
          <div class="setting-row">
            <div><div class="row-label">双螺旋旋转节奏</div><div class="row-desc">待机与输出时的光流速度</div></div>
            <div class="seg-group">
              ${[[0, "静止"], [1, "柔和"], [2, "灵动"]].map(([v, l]) =>
                `<button class="seg-btn ${c.helixSpeed === v ? "active" : ""}" data-cfg-num="helixSpeed" data-val="${v}">${l}</button>`
              ).join("")}
            </div>
          </div>
          <div class="setting-row">
            <div><div class="row-label">流光与展开动效</div><div class="row-desc">关闭后可进一步降低低功耗笔记本的待机开销</div></div>
            ${renderSwitch("animationsEnabled", c.animationsEnabled)}
          </div>
        </div>`;
    } else if (activeTab === "intelligence") {
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>智能 · Nexus</h2>
          <p>接入任意 OpenAI 兼容模型，共享统一的 Helix 数字延伸身份与自动上下文</p>
        </div>
        <div class="card">
          <div class="card-title">快速填充常用服务</div>
          <div class="preset-chips">
            ${(state.apiPresets || []).map((p, idx) =>
              `<button class="preset-chip" data-preset="${idx}">${esc(p.name)}</button>`
            ).join("")}
          </div>
          <div class="field">
            <label>Chat Completions 完整接口地址（HTTPS 或本机地址）</label>
            <input id="apiEndpoint" class="input" value="${esc(c.endpoint)}" placeholder="https://api.openai.com/v1/chat/completions" />
          </div>
          <div class="field">
            <label>模型 ID</label>
            <input id="apiModel" class="input" value="${esc(c.model)}" placeholder="例如 gpt-4o-mini / deepseek-chat / gemini-2.5-flash" />
          </div>
          <div class="field">
            <label>API 密钥 ${state.hasApiKey ? `<span style="color:var(--digital)">（已安全保存：${esc(state.apiKeyMask)}）</span>` : ""}</label>
            <input id="apiKey" class="input" type="password" placeholder="${state.hasApiKey ? "留空则继续使用已保存密钥，输入新密钥将覆盖" : "sk-..."}" />
          </div>
          <div class="setting-row">
            <div><div class="row-label">使用 Windows 凭据管理器加密记住密钥</div><div class="row-desc">与 v0.14.1 凭据格式完全兼容，不以明文落盘</div></div>
            <label class="switch"><input type="checkbox" id="apiRemember" ${c.rememberKey ? "checked" : ""} /><span class="slider"></span></label>
          </div>
          <div class="setting-row">
            <div><div class="row-label">每轮对话自动注入授权上下文</div><div class="row-desc">自动结合唤醒前活动、可用资源与个人记忆，无需固定关键词</div></div>
            <label class="switch"><input type="checkbox" id="apiAutoCtx" ${c.autoContextEnabled ? "checked" : ""} /><span class="slider"></span></label>
          </div>
          <div class="field" style="margin-top:12px;">
            <label>个人补充偏好（可选，替代旧版固定工作空间人设）</label>
            <textarea id="apiGuidance" class="textarea" placeholder="例如：我是临床医学大一学生，回答医学概念时先给整体框架再一步步启发我思考">${esc(c.customGuidance)}</textarea>
          </div>
          <div class="btn-row">
            <button id="btnSaveApi" class="btn primary">保存智能配置</button>
            <button id="btnTestApi" class="btn">测试连接</button>
          </div>
          ${apiTestState ? `<div class="status-banner ${apiTestState.ok ? "ok" : "err"}">${esc(apiTestState.message)}</div>` : ""}
        </div>`;
    } else if (activeTab === "perception") {
      const snap = state.pulseSnapshot;
      const offerNames = ["应用组合建议", "阅读笔记辅助", "连续专注休息提醒"];
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>感知 · Pulse</h2>
          <p>保留唤醒前的真实活动上下文，在恰当时机轻声提供主动帮助</p>
        </div>
        <div class="card">
          <div class="setting-row">
            <div><div class="row-label">开启本地环境感知与主动询问</div><div class="row-desc">仅在本机轻量观察前台应用与时长，不记录击键，不截屏</div></div>
            ${renderSwitch("pulseEnabled", c.pulseEnabled)}
          </div>
          ${[["watchSwitches","频繁切窗与分屏建议"],["watchCourses","下载目录课件提醒"],["watchMedia","反复暂停媒体时提示复述（免安装版）"],["watchCopies","复制文本提示（不读取正文）"],["learnPulse","根据拒绝和暂停调整建议"]].map(([key,label])=>`<div class="setting-row"><div class="row-label">${label}</div>${renderSwitch(key,c[key])}</div>`).join("")}
          <div class="row-desc">最近 15 分钟 · 仅保留事件类型与时间，最多 512 条。允许分享活动时，摘要可随对话发送给 AI。</div>
          <div class="row-desc">${esc(state.senseSummary || "暂无可关联的事件")}</div>
          <button class="btn" id="clearSenseWindow">清空近期感知</button>
          <div class="row-desc">同类建议拒绝两次后改为微光，并延长间隔。暂停只影响组合操作节奏。</div>
          <div class="row-desc">${Object.entries(c.pulseSkips||{}).map(([k,v])=>esc(k)+" · 拒绝净计数 "+v).join("　")}　组合暂停 ${Number(c.pulsePauses?.["资源组合"]||0)} 次</div>
          <button class="btn" id="clearPulseFeedback">清除偏好和近期操作</button>
          <details><summary>近期操作</summary>${(state.pulseHistory||[]).slice().reverse().map(x=>`<div class="row-desc">${esc(x)}</div>`).join("")}</details>
          <div class="setting-row">
            <div><div class="row-label">允许读取窗口标题</div><div class="row-desc">用于理解当前正在阅读的教材、PDF 或网页主题</div></div>
            ${renderSwitch("windowTitleEnabled", c.windowTitleEnabled)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">Tier 1 · 深度结构化感知（Windows UI Automation）</div><div class="row-desc">仅在唤醒瞬间读取当前网页地址、零剪贴板污染的选中文本与焦点段落（自动屏蔽密码框与排除应用，≤450ms）</div></div>
            ${renderSwitch("deepSenseUiaEnabled", c.deepSenseUiaEnabled !== false)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">Tier 2 · 按需单帧窗口视觉感知</div><div class="row-desc">默认关闭且永不后台轮询截屏；点击「+窗口画面」时抓取单帧目标窗口</div></div>
            ${renderSwitch("deepSenseVisionEnabled", Boolean(c.deepSenseVisionEnabled))}
          </div>
          <div class="setting-row">
            <div><div class="row-label">专注保护（操作停顿时再询问）</div><div class="row-desc">检测到连续输入或操作时静默等待，不打断心流</div></div>
            ${renderSwitch("focusProtection", c.focusProtection)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">由 AI 自主判断是否值得主动介入</div><div class="row-desc">在候选时机到来时让 Nexus 评估并生成更自然的询问</div></div>
            ${renderSwitch("aiProactiveEnabled", c.aiProactiveEnabled)}
          </div><div class="row-desc">今日后台情境分析 ${Number(state.senseCalls||0)} / 20 次，每次输出上限 256 Token。需同时允许分享活动，主动聊天单独计算。
          </div>
          <div class="setting-row">
            <div><div class="row-label">主动认知钩子（降低 0→1 启动阻力）</div><div class="row-desc">在自然停顿时用 15 秒微问题、遗忘笔记或轻启动清单轻轻钩起学习动力，并支持一键展开聚焦与双向引导</div></div>
            ${renderSwitch("cognitiveHooksEnabled", c.cognitiveHooksEnabled !== false)}
          </div>
          <div class="btn-row" style="margin-top:12px;">
            <button class="btn primary" data-preview-hook="curiosity_hook">预览：15秒细胞生物学微钩子</button>
            <button class="btn" data-preview-hook="forgotten_resource_hook">预览：遗忘资料唤醒卡</button>
            <button class="btn" data-preview-hook="study_plan_hook">预览：TodoList 轻启动方案卡</button>
            <button class="btn" data-preview-card="repetition_offer">预览：重复动作代办卡</button>
            <button id="btnResetLearning" class="btn">重置自适应学习与冷却</button>
          </div>
        </div>
        <div class="card">
          <div class="card-title">L0–L5 自适应反馈学习档案（越用越安静、越懂时机）</div>
          ${(() => {
            const ad = state.adaptation || {};
            const tolPct = Math.round((ad.interruptionTolerance ?? 0.55) * 100);
            return `<div style="display:grid;grid-template-columns:repeat(4,1fr);gap:8px;font-size:12px;">
              <div style="padding:8px;border-radius:10px;background:rgba(255,255,255,0.035);"><div style="color:var(--text-muted);font-size:11px;">打扰容忍阈值</div><div style="color:var(--digital);font-size:15px;font-weight:600;margin-top:2px;">${tolPct}%</div></div>
              <div style="padding:8px;border-radius:10px;background:rgba(255,255,255,0.035);"><div style="color:var(--text-muted);font-size:11px;">专注保护静默</div><div style="color:#eef5ff;font-size:15px;font-weight:600;margin-top:2px;">${ad.suggestionsSilencedByFocusCount || 0} 次</div></div>
              <div style="padding:8px;border-radius:10px;background:rgba(255,255,255,0.035);"><div style="color:var(--text-muted);font-size:11px;">已自动代办</div><div style="color:var(--human);font-size:15px;font-weight:600;margin-top:2px;">${ad.actionsAutomatedCount || 0} 次</div></div>
              <div style="padding:8px;border-radius:10px;background:rgba(255,255,255,0.035);"><div style="color:var(--text-muted);font-size:11px;">减少手动步骤</div><div style="color:var(--success);font-size:15px;font-weight:600;margin-top:2px;">${ad.manualStepsSavedCount || 0} 步</div></div>
            </div>`;
          })()}
        </div>
        <div class="card">
          <div class="card-title">最近一次唤醒前采样（Tier 0 / Tier 1 / Tier 2）</div>
          <div style="font-size:12.5px;color:var(--text-secondary);line-height:1.6;">
            ${state.deepSense && state.deepSense.appName
              ? `<div><span class="kind-tag" style="color:var(--digital);margin-right:6px;">Tier ${state.deepSense.tier}</span><strong style="color:#fff">${esc(state.deepSense.whisperLabel || state.deepSense.appName)}</strong></div>` +
                (state.deepSense.browserUrl ? `<div style="font-size:11.5px;color:var(--text-muted);margin-top:3px;word-break:break-all;">网址：${esc(state.deepSense.browserUrl)}</div>` : "")
              : snap && snap.valid
                ? `前台应用：<strong style="color:#fff">${esc(snap.appName)}</strong>${snap.windowTitle ? ` · 标题：${esc(snap.windowTitle)}` : ""} · 停留约 ${snap.steadySeconds}s`
                : "尚无外部应用采样记录（开启感知后切换到其他软件再返回即可看到）。"}
          </div>
        </div>
        <div class="card">
          <div class="card-title">Sense 输入能力注册表（按需低成本分级感知）</div>
          ${(state.senseCapabilities || []).length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">等待感知注册表同步…</div>`
            : (state.senseCapabilities || []).map((cap) => `
              <div class="list-item">
                <div>
                  <div style="font-size:13px;color:#edf3ff;font-weight:600;">${esc(cap.name)} <span class="kind-tag">${cap.available ? "可用" : "未授权/关闭"}</span></div>
                  <div style="font-size:11.5px;color:var(--text-secondary);margin-top:2px;">${esc(cap.informationProvided)}</div>
                </div>
                <div style="font-size:11px;color:var(--text-muted);text-align:right;white-space:nowrap;">
                  成本:${esc(cap.cost)} · 隐私:${esc(cap.privacySensitivity)} · TTL:${cap.ttlSeconds}s
                </div>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">各类主动建议频率</div>
          ${offerNames.map((name, i) => {
            const disabled = Boolean((c.disabledOfferMask || 0) & (1 << i));
            const w = (c.offerWeights || [0, 0, 0])[i] || 0;
            const status = disabled ? "已停用" : w > 0 ? "较积极" : w < 0 ? "较少" : "标准";
            return `<div class="setting-row">
              <div><div class="row-label">${name}</div><div class="row-desc">当前自适应策略：${status}</div></div>
              <button class="btn" data-toggle-offer="${i}">${disabled ? "重新启用" : "停用此类"}</button>
            </div>`;
          }).join("")}
        </div>`;
    } else if (activeTab === "memory") {
      const notes = state.memoryNotes || [];
      const matters = state.matters || [];
      const sessions = state.sessions || [];
      const sessionTitleMap = new Map(sessions.map((s) => [s.id, s.title || "未命名对话"]));
      const snapshots = state.recentContextSnapshots || [];
      const allMsgs = state.allMessages || state.messages || [];
      const msgs = allMsgs.filter((m) => !memFilter || (m.content || "").toLowerCase().includes(memFilter.toLowerCase()));
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>记忆、会话与事情 · Sessions &amp; Matter</h2>
          <p>每个独立对话单独归档、可随时改标题，并按「事情 Matter」受控隔离与按预算组装上下文</p>
        </div>
        <div class="card">
          <div class="card-title">
            <span>独立对话归档（${sessions.length} 个会话 · 标题可随时修改）</span>
            <button id="btnNewSessionSettings" class="btn primary" style="padding:4px 10px;font-size:11.5px;">+ 新建对话</button>
          </div>
          ${sessions.length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">暂无已归档对话。</div>`
            : sessions.map((s) => {
                const isActive = state.activeSessionId === s.id;
                const isEditing = editingSessionId === s.id;
                return `<div class="list-item">
                  <div style="min-width:0;flex:1;">
                    ${isEditing
                      ? `<div class="btn-row">
                          <input id="editSessTitleInput" class="input" style="flex:1;padding:4px 8px;font-size:12.5px;" value="${esc(s.title || "")}" />
                          <button class="btn primary" style="padding:3px 9px;font-size:11.5px;" data-save-sess-title="${esc(s.id)}">保存</button>
                          <button class="btn" style="padding:3px 9px;font-size:11.5px;" data-cancel-sess-title="1">取消</button>
                        </div>`
                      : `<div style="font-size:13px;color:#fff;font-weight:600;">
                          ${esc(s.title || "新对话")} ${isActive ? `<span class="kind-tag" style="color:var(--digital);border-color:rgba(117,243,219,0.4);">当前会话</span>` : `<span class="kind-tag">${s.messageCount ?? 0} 条</span>`}
                        </div>
                        <div style="font-size:11.5px;color:var(--text-secondary);margin-top:2px;">${esc(s.preview || "暂无消息预览")}</div>`}
                  </div>
                  ${isEditing ? "" : `
                    <div class="btn-row">
                      <button class="btn" style="padding:3px 9px;font-size:11.5px;" data-switch-sess="${esc(s.id)}">${isActive ? "当前" : "切换"}</button>
                      <button class="btn" style="padding:3px 9px;font-size:11.5px;" data-edit-sess="${esc(s.id)}">改名</button>
                      <button class="btn danger" style="padding:3px 9px;font-size:11.5px;" data-del-sess="${esc(s.id)}">删除</button>
                    </div>`}
                </div>`;
              }).join("")}
        </div>
        <div class="card">
          <div class="card-title">正在推进的事情（Matter · ${matters.length} 项）</div>
          <div class="btn-row" style="margin-bottom:10px;">
            <input id="newMatterTitle" class="input" style="width:180px;" placeholder="事情名称（如 解剖学复习）" />
            <input id="newMatterGoal" class="input" style="flex:1;" placeholder="目标或下一步摘要" />
            <input id="newMatterTool" class="input" style="width:120px;" placeholder="常用工具（可选）" />
            <button id="btnAddMatter" class="btn primary">新建事情</button>
          </div>
          ${matters.map((m) => `
            <div class="list-item">
              <div style="min-width:0;flex:1;">
                <div style="font-size:13px;color:#fff;font-weight:600;">
                  ${esc(m.title)} ${state.activeMatterId === m.id ? `<span class="kind-tag" style="color:var(--digital);border-color:rgba(117,243,219,0.4);">当前活跃</span>` : `<span class="kind-tag">${esc(m.status)}</span>`}
                </div>
                <div style="font-size:12px;color:var(--text-secondary);margin-top:2px;">${esc(m.summary || m.goal || "")}</div>
              </div>
              <button class="btn" style="padding:3px 9px;font-size:11.5px;" data-select-matter="${esc(m.id)}">${state.activeMatterId === m.id ? "当前" : "切换"}</button>
            </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">最近上下文 Token 预算审计（不含剪贴板正文与隐私原文）</div>
          ${snapshots.length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">尚未发生模型调用上下文组装记录。</div>`
            : snapshots.slice(-5).reverse().map((s) => `
              <div class="list-item">
                <div style="min-width:0;flex:1;">
                  <div style="font-size:12.5px;color:#eef5ff;font-weight:600;">${esc(s.matterTitle)} · ${s.usedTokens} / ${s.budgetTokens} tokens ${s.truncated ? '<span class="kind-tag">已按预算截断</span>' : ""}</div>
                  <div style="font-size:11.5px;color:var(--text-secondary);margin-top:2px;">
                    历史 ${s.historyTurnsIncluded}/${s.historyTurnsTotal} 条 · 记忆命中 ${s.memoryHitsCount} · 感知 ${s.perceptionEventsIncluded} · 来源：${esc((s.sources || []).map((x) => `${x.label}(${x.tokens}t)`).join(" / "))}
                  </div>
                </div>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">个人偏好与长期目标</div>
          <div class="btn-row" style="margin-bottom:10px;">
            <select id="noteCat" class="select" style="width:110px;">
              <option value="preference">偏好</option>
              <option value="goal">长期目标</option>
              <option value="habit">习惯</option>
              <option value="fact">背景</option>
              <option value="correction">纠正</option>
            </select>
            <input id="noteInput" class="input" style="flex:1;" placeholder="添加一条让 Helix 长期记住的理解，例如：我常用 NotebookLM 复习解剖学" />
            <button id="btnAddNote" class="btn primary">添加</button>
          </div>
          ${notes.length === 0
            ? `<div style="font-size:12.5px;color:var(--text-muted);">还没有手动添加的长期记忆笔记。</div>`
            : notes.map((n) => `
              <div class="list-item">
                <div>
                  <span class="kind-tag" style="margin-right:6px;">${esc(n.category)}</span>
                  <span style="font-size:13px;color:#edf3ff;">${esc(n.content)}</span>
                </div>
                <button class="btn danger" style="padding:3px 9px;font-size:11.5px;" data-del-note="${esc(n.id)}">删除</button>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">
            <span>全量对话检索（共 ${allMsgs.length} 条 · 按当前会话隔离进入 Prompt）</span>
            <button id="btnClearAllMsgs" class="btn danger" style="padding:4px 10px;font-size:11.5px;">清空全部对话</button>
          </div>
          <input id="memSearch" class="input" style="margin-bottom:10px;" value="${esc(memFilter)}" placeholder="跨全部会话搜索历史对话内容…" />
          ${msgs.length === 0
            ? `<div style="font-size:12.5px;color:var(--text-muted);">暂无匹配的对话记录。</div>`
            : msgs.slice(-24).reverse().map((m) => `
              <div class="list-item">
                <div style="min-width:0;flex:1;">
                  <div style="font-size:11.5px;color:${m.role === "user" ? "var(--human)" : "var(--digital)"};margin-bottom:3px;">
                    ${m.role === "user" ? "你" : "Helix"}${m.sessionId && sessionTitleMap.has(m.sessionId) ? ` · <span class="kind-tag">${esc(sessionTitleMap.get(m.sessionId))}</span>` : ""}${m.contextBadge ? ` · ${esc(m.contextBadge)}` : ""}
                  </div>
                  <div style="font-size:12.5px;color:#dbe6f8;word-break:break-word;">${esc((m.content || "").slice(0, 180))}${(m.content || "").length > 180 ? "…" : ""}</div>
                </div>
                <button class="btn" style="padding:3px 8px;font-size:11px;" data-del-msg="${esc(m.id)}">移除</button>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">资源外派接力与结论回流记录（最近 ${(state.handoffRecords || []).length} 次）</div>
          ${(state.handoffRecords || []).length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">尚未发生外部资源接力。当 Helix 建议并转交给 Gemini / NotebookLM / Antigravity 后，外派与回流沉淀记录会汇总于此。</div>`
            : (state.handoffRecords || []).slice(-8).reverse().map((h) => `
              <div class="list-item">
                <div style="min-width:0;flex:1;">
                  <div style="font-size:12.5px;color:#fff;font-weight:600;">
                    ${esc(h.matterTitle || "通用")} → ${esc(h.resourceTitle)} <span class="kind-tag">${esc(h.status === "distilled" ? "已沉淀结论" : h.status === "dispatched" ? "待回流" : "已忽略")}</span>
                  </div>
                  <div style="font-size:11.5px;color:var(--text-secondary);margin-top:2px;">
                    ${h.distilledTakeaway ? `结论：${esc(h.distilledTakeaway)}` : `主题：${esc(h.intentSummary || "")}`}
                  </div>
                </div>
              </div>`).join("")}
        </div>`;
    } else if (activeTab === "resources") {
      const filtered = (state.resources || []).filter((r) =>
        !resFilter ||
        (r.title || "").toLowerCase().includes(resFilter.toLowerCase()) ||
        (r.path || "").toLowerCase().includes(resFilter.toLowerCase()) ||
        (r.usageNote || "").toLowerCase().includes(resFilter.toLowerCase()) ||
        (r.strengths || []).join(" ").toLowerCase().includes(resFilter.toLowerCase())
      );
      const customFolders = c.customScanFolders || [];
      const nowMs = Date.now();
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>资源与 Agent</h2>
          <p>选择接力工具。修改后立即保存，启动和发送仍需确认。</p>
        </div>
        <div class="card" style="background:linear-gradient(125deg,#153d435e,#33325866);overflow-wrap:anywhere">
          <div class="row-label">本地 Agent</div>
          <div class="row-desc">${state.agentExe?"当前首选 · "+esc(state.agentExe):"未选择 · 可添加多个程序，按需切换"}</div>
          ${(state.savedAgents||[]).map(a=>`<div class="setting-row" style="gap:8px;margin-top:10px"><div style="min-width:0"><div class="row-label">${esc(a.path.split(/[\\/]/).pop())} · ${a.mode==="cli"?"后台规划":"桌面草稿"}</div><div class="row-desc">${esc(a.path)}</div></div>
          <div style="display:flex;gap:6px;flex:none">${a.active?'<span class="kind-tag">首选</span>':`<button class="btn" data-relay="activate" data-id="${esc(a.id)}">设为首选</button>`}<button class="btn" data-relay="removeAgent" data-id="${esc(a.id)}">移除</button></div></div>`).join("")}
          <div class="btn-row" style="flex-wrap:wrap;margin:12px 0">
            ${state.agentCandidate?'<button class="btn" data-relay="detected">使用检测到的 '+esc(state.agentCandidate.split(/[\\/]/).pop())+'</button>':''}
            <button class="btn primary" data-relay="desktop">添加桌面 Agent</button><button class="btn" data-relay="cli">选择 agy.exe</button>
          </div>
          <div class="row-desc">桌面程序只填写草稿。Antigravity CLI 可在后台生成规划并返回文字结果。</div>
          <div class="row-label" style="border-top:1px solid #99b9de30;padding-top:16px;margin-top:16px">接力浏览器</div>
          <div class="row-desc">${esc(state.browserExe||"未选择 · 支持 Chrome、Edge、Firefox、Brave")}</div>
          <div class="btn-row" style="margin:12px 0"><button class="btn primary" data-relay="browser">选择浏览器</button>${state.browserExe?'<button class="btn" data-relay="clearBrowser">解除绑定</button>':''}</div>
          <div class="row-desc">仅用于接力时打开指定网页。不会修改 Windows 默认浏览器。</div>
        </div>
        <div class="section-header"><h2>资源库</h2></div>
        <div class="card">
          <div class="setting-row" style="margin-bottom:10px;">
            <div><div class="row-label">自动索引本机学习文档与浏览器书签</div><div class="row-desc">仅记录文件名、路径与修改时间，不上传正文，方便 Helix 随时帮你找回遗忘的教材/PPT/笔记</div></div>
            ${renderSwitch("autoIndexLocalDocs", c.autoIndexLocalDocs !== false)}
          </div>
          <div class="btn-row" style="margin-bottom:10px;">
            <input id="resSearch" class="input" style="flex:1;" value="${esc(resFilter)}" placeholder="搜索软件、学习文档、书签、擅长能力或路径…" />
            <button id="btnScanLocalDocs" class="btn primary">一键扫描全机软件 + 文档 + 书签</button>
          </div>
          <div class="btn-row" style="margin-bottom:10px;">
            <input id="newScanFolder" class="input" style="flex:1;" placeholder="添加自定义资料文件夹（如 D:\\医学教材\\大一）" />
            <button id="btnAddScanFolder" class="btn">添加扫描目录</button>
          </div>
          ${customFolders.length > 0 ? `<div style="display:flex;flex-wrap:wrap;gap:6px;margin-bottom:10px;">${customFolders.map((f) => `<span class="kind-tag" style="display:inline-flex;align-items:center;gap:5px;">📁 ${esc(f)} <button style="border:none;background:none;color:#ffb4be;cursor:pointer;" data-rm-scan-folder="${esc(f)}">✕</button></span>`).join("")}</div>` : ""}
          <div class="btn-row" style="margin-bottom:6px;">
            <input id="newResTitle" class="input" style="width:136px;" placeholder="名称 (如 Gemini)" />
            <input id="newResPath" class="input" style="flex:1;" placeholder="应用路径、文件路径或 https:// 网址" />
            <input id="newResStrengths" class="input" style="width:176px;" placeholder="擅长 (深度讨论,调研)" />
            <button id="btnAddRes" class="btn">手动添加</button>
          </div>
        </div>
        <div class="item-grid">
          ${filtered.slice(0, 60).map((r) => {
            const daysOld = r.lastModifiedUtc ? Math.floor((nowMs - Date.parse(r.lastModifiedUtc)) / 86400000) : 0;
            const isForgotten = r.kind === "file" && daysOld >= 7;
            const originTag = r.sourceOrigin === "local_doc" ? "本机文档" : r.sourceOrigin === "bookmark" ? "浏览器书签" : "";
            return `
            <div class="res-card">
              <div class="res-card-top">
                <span class="res-name" title="${esc(r.title)}">${esc(r.title)}</span>
                <div style="display:flex;gap:4px;align-items:center;flex-wrap:wrap;">
                  ${isForgotten ? `<span class="kind-tag" style="color:#ffd894;border-color:rgba(255,200,112,0.42);">已沉淀 ${daysOld} 天</span>` : ""}
                  ${originTag ? `<span class="kind-tag">${originTag}</span>` : ""}
                  ${r.supportsContextHandoff ? `<span class="kind-tag" style="color:var(--digital);border-color:rgba(117,243,219,0.35);">可接力</span>` : ""}
                  <span class="kind-tag">${esc(r.kind === "app" ? "应用" : r.kind === "web" ? "网页" : r.kind === "folder" ? "文件夹" : "文件")}</span>
                </div>
              </div>
              <div class="res-path" title="${esc(r.path)}">${esc(r.path)}</div>
              ${(r.strengths || []).length > 0
                ? `<div style="display:flex;flex-wrap:wrap;gap:4px;margin:4px 0 6px;">${r.strengths.slice(0, 4).map((st) => `<span class="kind-tag" style="font-size:10.5px;color:#b8d7ff;">${esc(st)}</span>`).join("")}</div>`
                : ""}
              <div class="res-foot">
                <div style="display:flex;align-items:center;gap:9px;flex-wrap:wrap;font-size:11.5px;">
                  <label style="display:flex;align-items:center;gap:4px;cursor:pointer;">
                    <input type="checkbox" data-res-owned="${esc(r.id)}" ${r.ownedOrAvailable !== false ? "checked" : ""} /> 已拥有
                  </label>
                  <label style="display:flex;align-items:center;gap:4px;cursor:pointer;">
                    <input type="checkbox" data-res-handoff="${esc(r.id)}" ${r.supportsContextHandoff ? "checked" : ""} /> 可接力
                  </label>
                  <label style="display:flex;align-items:center;gap:4px;cursor:pointer;">
                    <input type="checkbox" data-res-share="${esc(r.id)}" ${r.shareWithAi ? "checked" : ""} /> AI可知
                  </label>
                </div>
                <div style="display:flex;gap:6px;">
                  <button class="btn" style="padding:2px 8px;font-size:11px;" data-open-res="${esc(r.path)}" data-open-id="${esc(r.id)}">打开</button>
                  <button class="btn danger" style="padding:2px 8px;font-size:11px;" data-del-res="${esc(r.id)}">移除</button>
                </div>
              </div>
            </div>`;
          }).join("")}
        </div>`;
    } else if (activeTab === "automation") {
      const pairs = state.pairRules || [];
      const scenes = state.sceneRules || [];
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>自动化 · Reach</h2>
          <p>管理重复动作自动代做与动态场景准备规则，减少一切准备摩擦</p>
        </div>
        <div class="card">
          <div class="card-title">应用配对自动代办（${pairs.length} 条 · 防循环、防重复、随时可撤销）</div>
          ${pairs.length === 0
            ? `<div style="font-size:12.5px;color:var(--text-secondary);">暂无自动代办规则。开启「感知」后，当系统观察到你连续 3 次按相同顺序打开两个软件时，会弹出「以后自动 / 仅这一次 / 不用」由你决定。</div>`
            : pairs.map((p) => `
              <div class="list-item">
                <div>
                  <div style="font-weight:600;color:#fff;">${esc(p.triggerName)} → ${esc(p.targetName)}</div>
                  <div style="font-size:12px;color:var(--text-secondary);margin-top:2px;">
                    状态：${p.paused ? "已暂停" : "运行中"} · 已自动启动 ${p.launchedCount} 次 · 跳过 ${p.skippedCount} 次${p.triggerReason ? ` · 依据：${esc(p.triggerReason)}` : ""}
                  </div>
                </div>
                <div class="btn-row">
                  <button class="btn" data-toggle-pair="${esc(p.id)}">${p.paused ? "恢复" : "暂停"}</button>
                  <button class="btn danger" data-del-pair="${esc(p.id)}">撤销</button>
                </div>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">自动化执行记录（最近 ${(state.automationLogs || []).length} 条）</div>
          ${(state.automationLogs || []).length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">尚未发生 L5 自动代办执行记录。</div>`
            : (state.automationLogs || []).slice(-6).reverse().map((l) => `
              <div class="list-item">
                <div style="font-size:12px;color:#dce8ff;">${esc(l.triggerName)} → ${esc(l.targetName)} <span class="kind-tag">${esc(l.outcome)}</span></div>
                <div style="font-size:11px;color:var(--text-muted);">${esc((l.timestampUtc || "").slice(0, 19).replace("T", " "))}</div>
              </div>`).join("")}
        </div>
        <div class="card">
          <div class="card-title">动态意图准备（替代旧版手动工作空间）</div>
          <p style="font-size:12px;color:var(--text-secondary);margin-bottom:10px;">
            直接在输入栏说「我想学习」「我想开发」「继续昨天的事情」，Helix 会自动匹配以下资源清单并一键准备：
          </p>
          ${scenes.map((s) => `
            <div class="list-item">
              <div>
                <div style="font-weight:600;color:#eef4ff;">${esc(s.name)}</div>
                <div style="font-size:12px;color:var(--text-secondary);">触发词：${esc((s.triggers || []).join(" / "))} · 关联 ${(s.resourceIds || []).length} 项资源</div>
              </div>
            </div>`).join("")}
        </div>`;
    } else if (activeTab === "privacy") {
      const mig = state.migration;
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>隐私与权限 · Axis</h2>
          <p>透明的执行权限分级、本地加密存储与旧版数据迁移状态</p>
        </div>
        <div class="card">
          <div class="card-title">执行权限策略</div>
          <div class="setting-row">
            <div><div class="row-label">AI 打开与接力需确认</div><div class="row-desc">提案 3 分钟内有效。拒绝、切换会话或发送新消息后失效。手动点击资源仍可直接打开。</div></div>
          </div>
          <div class="setting-row">
            <div><div class="row-label">保留连续对话记忆</div><div class="row-desc">使用 Windows DPAPI 加密存储在本地目录</div></div>
            ${renderSwitch("keepMemory", c.keepMemory)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">允许向 AI 提供唤醒前活动摘要</div><div class="row-desc">仅在「感知」开启时生效，不含屏幕截图或文档全文</div></div>
            ${renderSwitch("shareActivityWithAi", c.shareActivityWithAi)}
          </div>
          <div class="setting-row">
            <div><div class="row-label">允许向 AI 提供已授权资源目录</div><div class="row-desc">让 Helix 了解你有哪些可用软件与网页工具</div></div>
            ${renderSwitch("shareResourcesWithAi", c.shareResourcesWithAi)}
          </div>
        </div>
        <div class="card">
          <div class="card-title">本地存储与旧版升级</div>
          <div style="font-size:12.5px;color:var(--text-secondary);margin-bottom:10px;">
            数据目录：<code class="inline-code">${esc(state.dataDir)}</code>
          </div>
          ${mig ? `
            <div class="status-banner ok" style="margin-bottom:10px;">
              已从 ${esc(mig.sourceVersion)} 自动无损迁移：融合了 ${mig.migratedSpaces} 个旧工作空间、${mig.migratedResources} 项资源、${mig.migratedMessages} 条对话与 ${mig.migratedMemoryNotes} 条偏好（原旧版文件完整保留未被修改）。
            </div>` : ""}
          <div class="btn-row">
            <button id="btnOpenDataDir" class="btn">打开本地数据目录</button>
            <button id="btnClearCreds" class="btn danger">清除已保存的 API 凭据</button>
          </div>
        </div>`;
    } else if (activeTab === "about") {
      const milestones = state.startupMilestones || [];
      const runs = state.recentActionRuns || [];
      contentPane.innerHTML = `
        <div class="section-header">
          <h2>关于 Helix v0.19</h2>
          <p>按需自适应交互 · 真实动手工具 · 全机零配置资源发现 · 主动认知钩子与人机双向引导</p>
        </div>
        <div class="card">
          <div class="card-title">v0.19 核心升级</div>
          <ul style="margin-left:18px;font-size:12.5px;color:var(--text-secondary);line-height:1.8;">
            <li><strong>大模型真正拥有受控双手</strong>：支持口语化指令直达（如「对，你应该打开gemini」）以及受控工具调用（打开资源 / 上下文接力 / 检索本机文档 / 展示聚焦卡片），不再出现「没有打开工具」的割裂感</li>
            <li><strong>7 块自适应积木 &amp; 聚焦卡片模式（Focus Surface）</strong>：运行方案自动切入可勾选 TodoList、遗忘资料、对比、快测等聚焦卡片，不再挂着长串聊天框，一键在「聚焦卡片 ↔ 对话」之间切换</li>
            <li><strong>全机零配置资源发现 &amp; 遗忘资料唤醒</strong>：自动索引本机应用、Desktop/Documents/Downloads 学习文档（仅元数据，不读正文）与 Chrome/Edge 书签，主动翻出沉睡 7 天以上的有用资料并为你定制新资源</li>
            <li><strong>主动认知钩子 &amp; 人机双向引导</strong>：L3 主动气泡与聚焦卡片共用 7 块引擎，支持 15 秒微问题热身降低 0→1 启动阻力，并可通过底部双向引导筹码让用户反向牵引 AI 深度与节奏</li>
          </ul>
        </div>
        <div class="card">
          <div class="card-title">启动链路毫秒打点（本地零闪屏诊断 · logs/startup-trace.jsonl）</div>
          ${milestones.length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">当前处于演示模式或尚未记录启动打点。</div>`
            : `<div style="display:grid;grid-template-columns:repeat(2,1fr);gap:6px;font-size:11.5px;">` +
              milestones.map((m) => `<div style="padding:5px 8px;border-radius:8px;background:rgba(255,255,255,0.035);display:flex;justify-content:space-between;gap:8px;"><span style="color:#dce8ff;">${esc(m.name)}</span><span style="color:var(--digital);font-family:var(--font-mono);">${m.elapsedMs}ms</span></div>`).join("") +
              `</div>`}
        </div>
        <div class="card">
          <div class="card-title">最近受控行动与验证记录（${runs.length} 次 · 不记录剪贴板正文）</div>
          ${runs.length === 0
            ? `<div style="font-size:12px;color:var(--text-muted);">暂无行动执行记录。可在输入栏说「深入讨论一下这个」或「我要开发下一代了」触发受控接力与验证闭环。</div>`
            : runs.slice(-5).reverse().map((r) => `
              <div class="list-item">
                <div style="min-width:0;flex:1;">
                  <div style="font-size:12.5px;color:#fff;font-weight:600;">${esc(r.matterTitle)} → ${esc(r.targetToolName)} <span class="kind-tag">${esc(r.status)}</span></div>
                  <div style="font-size:11.5px;color:var(--text-secondary);margin-top:2px;">${esc(r.feedbackMessage)}${r.generatedContentSha256Prefix ? ` · 摘要:${esc(r.generatedContentSha256Prefix)}` : ""}</div>
                </div>
              </div>`).join("")}
        </div>`;
    }

    bindDynamicEvents();
  }

  function bindDynamicEvents() {
    document.getElementById("clearSenseWindow")?.addEventListener("click",()=>send({action:"clearSenseWindow"}));
    document.getElementById("clearPulseFeedback")?.addEventListener("click",()=>send({action:"clearPulseFeedback"}));
    contentPane.querySelectorAll("[data-cfg-toggle]").forEach((el) => {
      el.addEventListener("change", () => updateConfigPatch({ [el.dataset.cfgToggle]: el.checked }));
    });
    contentPane.querySelectorAll("[data-cfg-set]").forEach((el) => {
      el.addEventListener("click", () => updateConfigPatch({ [el.dataset.cfgSet]: el.dataset.val }));
    });
    contentPane.querySelectorAll("[data-cfg-num]").forEach((el) => {
      el.addEventListener("click", () => updateConfigPatch({ [el.dataset.cfgNum]: Number(el.dataset.val) }));
    });
    contentPane.querySelectorAll("[data-preset]").forEach((el) => {
      el.addEventListener("click", () => {
        const p = state.apiPresets[Number(el.dataset.preset)];
        if (!p) return;
        document.getElementById("apiEndpoint").value = p.endpoint;
        document.getElementById("apiModel").value = p.suggestedModel;
      });
    });

    const saveApi = document.getElementById("btnSaveApi");
    if (saveApi) {
      saveApi.addEventListener("click", () => {
        send({
          action: "saveApiSettings",
          endpoint: document.getElementById("apiEndpoint").value.trim(),
          model: document.getElementById("apiModel").value.trim(),
          apiKey: document.getElementById("apiKey").value.trim(),
          rememberKey: document.getElementById("apiRemember").checked,
          autoContextEnabled: document.getElementById("apiAutoCtx").checked,
          customGuidance: document.getElementById("apiGuidance").value
        });
      });
    }
    const testApi = document.getElementById("btnTestApi");
    if (testApi) {
      testApi.addEventListener("click", () => {
        apiTestState = { ok: true, message: "正在测试接口连接…" };
        renderContent();
        send({
          action: "testApiConnection",
          endpoint: document.getElementById("apiEndpoint")?.value?.trim() ?? state.config.endpoint,
          model: document.getElementById("apiModel")?.value?.trim() ?? state.config.model,
          apiKey: document.getElementById("apiKey")?.value?.trim() ?? ""
        });
      });
    }

    document.getElementById("btnPreviewOffer")?.addEventListener("click", () => send({ action: "previewOffer" }));
    contentPane.querySelectorAll("[data-preview-hook]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "previewCognitiveHook", hookKind: el.dataset.previewHook }));
    });
    contentPane.querySelectorAll("[data-preview-card]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "previewDynamicCard", cardKind: el.dataset.previewCard }));
    });
    document.getElementById("btnResetLearning")?.addEventListener("click", () => {
      send({ action: "resetProactiveLearning" });
      showToast("已重置主动询问偏好与冷却");
    });
    contentPane.querySelectorAll("[data-toggle-offer]").forEach((el) => {
      el.addEventListener("click", () => {
        const bit = 1 << Number(el.dataset.toggleOffer);
        updateConfigPatch({ disabledOfferMask: (state.config.disabledOfferMask || 0) ^ bit });
      });
    });

    document.getElementById("btnAddMatter")?.addEventListener("click", () => {
      const title = document.getElementById("newMatterTitle")?.value?.trim() || "";
      const goal = document.getElementById("newMatterGoal")?.value?.trim() || "";
      const preferredTool = document.getElementById("newMatterTool")?.value?.trim() || "";
      if (!title) return;
      send({ action: "createMatter", title, goal, preferredTool });
    });
    contentPane.querySelectorAll("[data-select-matter]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "selectMatter", id: el.dataset.selectMatter }));
    });

    document.getElementById("btnNewSessionSettings")?.addEventListener("click", () => {
      editingSessionId = null;
      send({ action: "newSession" });
    });
    contentPane.querySelectorAll("[data-switch-sess]").forEach((el) => {
      el.addEventListener("click", () => {
        editingSessionId = null;
        send({ action: "switchSession", id: el.dataset.switchSess });
      });
    });
    contentPane.querySelectorAll("[data-edit-sess]").forEach((el) => {
      el.addEventListener("click", () => {
        editingSessionId = el.dataset.editSess;
        renderContent();
        const inp = document.getElementById("editSessTitleInput");
        if (inp) { inp.focus(); inp.select(); }
      });
    });
    contentPane.querySelectorAll("[data-save-sess-title]").forEach((el) => {
      el.addEventListener("click", () => {
        const val = document.getElementById("editSessTitleInput")?.value?.trim() || "";
        const sid = el.dataset.saveSessTitle;
        editingSessionId = null;
        if (val) send({ action: "renameSession", id: sid, title: val });
        else renderContent();
      });
    });
    contentPane.querySelectorAll("[data-cancel-sess-title]").forEach((el) => {
      el.addEventListener("click", () => { editingSessionId = null; renderContent(); });
    });
    document.getElementById("editSessTitleInput")?.addEventListener("keydown", (e) => {
      if (e.isComposing) return;
      if (e.key === "Enter") {
        e.preventDefault();
        contentPane.querySelector("[data-save-sess-title]")?.click();
      } else if (e.key === "Escape") {
        e.preventDefault();
        editingSessionId = null;
        renderContent();
      }
    });
    contentPane.querySelectorAll("[data-del-sess]").forEach((el) => {
      el.addEventListener("click", () => {
        editingSessionId = null;
        send({ action: "deleteSession", id: el.dataset.delSess });
      });
    });

    document.getElementById("btnAddNote")?.addEventListener("click", () => {
      const content = document.getElementById("noteInput").value.trim();
      const category = document.getElementById("noteCat").value;
      if (!content) return;
      send({ action: "addMemoryNote", content, category });
    });
    contentPane.querySelectorAll("[data-del-note]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "deleteMemoryNote", id: el.dataset.delNote }));
    });
    contentPane.querySelectorAll("[data-del-msg]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "deleteMessage", id: el.dataset.delMsg }));
    });
    document.getElementById("btnClearAllMsgs")?.addEventListener("click", () => send({ action: "clearMessages", scope: "all" }));
    document.getElementById("memSearch")?.addEventListener("input", (e) => { memFilter = e.target.value; renderContent(); });

    document.getElementById("resSearch")?.addEventListener("input", (e) => { resFilter = e.target.value; renderContent(); });
    document.getElementById("btnScanApps")?.addEventListener("click", () => send({ action: "scanApps" }));
    document.getElementById("btnScanLocalDocs")?.addEventListener("click", () => send({ action: "scanLocalDocs" }));
    document.getElementById("btnAddScanFolder")?.addEventListener("click", () => {
      const folder = document.getElementById("newScanFolder")?.value?.trim() || "";
      if (!folder) return;
      send({ action: "addScanFolder", folder });
    });
    contentPane.querySelectorAll("[data-rm-scan-folder]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "removeScanFolder", folder: el.dataset.rmScanFolder }));
    });
    document.getElementById("btnAddRes")?.addEventListener("click", () => {
      const title = document.getElementById("newResTitle").value.trim();
      const path = document.getElementById("newResPath").value.trim();
      const strengths = document.getElementById("newResStrengths")?.value?.trim() || "";
      if (!path) return;
      send({ action: "addResource", title, path, strengths });
    });
    contentPane.querySelectorAll("[data-res-owned]").forEach((el) => {
      el.addEventListener("change", () => send({ action: "updateResource", id: el.dataset.resOwned, ownedOrAvailable: el.checked }));
    });
    contentPane.querySelectorAll("[data-res-handoff]").forEach((el) => {
      el.addEventListener("change", () => send({ action: "updateResource", id: el.dataset.resHandoff, supportsContextHandoff: el.checked }));
    });
    contentPane.querySelectorAll("[data-res-share]").forEach((el) => {
      el.addEventListener("change", () => send({ action: "updateResource", id: el.dataset.resShare, shareWithAi: el.checked }));
    });
    contentPane.querySelectorAll("[data-open-res]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "directOpenResource", path: el.dataset.openRes, id: el.dataset.openId }));
    });
    contentPane.querySelectorAll("[data-del-res]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "deleteResource", id: el.dataset.delRes }));
    });

    contentPane.querySelectorAll("[data-toggle-pair]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "togglePairRule", id: el.dataset.togglePair }));
    });
    contentPane.querySelectorAll("[data-del-pair]").forEach((el) => {
      el.addEventListener("click", () => send({ action: "deletePairRule", id: el.dataset.delPair }));
    });

    document.getElementById("btnOpenDataDir")?.addEventListener("click", () => send({ action: "openDataDir" }));
    document.getElementById("btnClearCreds")?.addEventListener("click", () => {
      send({ action: "clearCredentials" });
      showToast("已清除已保存的 API 凭据");
    });
  }

  // Sidebar & Window chrome
  sidebar.addEventListener("click", (e) => {
    const btn = e.target.closest("[data-tab]");
    if (!btn) return;
    activeTab = btn.dataset.tab;
    renderSidebar();
    renderContent();
  });
  document.getElementById("titlebar").addEventListener("mousedown", (e) => {
    if (e.target.closest("button")) return;
    send({ action: "dragSettingsWindow" });
  });
  document.getElementById("btnMin").addEventListener("click", () => send({ action: "minimizeSettings" }));
  document.getElementById("btnClose").addEventListener("click", () => send({ action: "closeSettings" }));

  let sentFirstPaint = false;
  function emitFirstPaintOnce() {
    if (sentFirstPaint || !isNative) return;
    sentFirstPaint = true;
    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        window.chrome.webview.postMessage({ action: "firstPaintReady", surface: "settings" });
      });
    });
  }

  // Incoming Host Messages
  if (isNative) {
    window.chrome.webview.addEventListener("message", (ev) => {
      const msg = ev.data;
      if (!msg) return;
      if (msg.type === "state") {
        state = { ...state, ...msg.payload };
        const ae = document.activeElement;
        const editingText = ae && (ae.tagName === "INPUT" || ae.tagName === "TEXTAREA") && ae.type !== "checkbox";
        if (!editingText) renderContent();
        emitFirstPaintOnce();
      } else if (msg.type === "selectTab") {
        activeTab = msg.tab || "general";
        renderSidebar();
        renderContent();
        emitFirstPaintOnce();
      } else if (msg.type === "apiTestResult") {
        apiTestState = { ok: msg.ok, message: msg.message };
        renderContent();
      } else if (msg.type === "toast") {
        showToast(msg.text || "");
      }
    });
  }

  function handleDemoAction(payload) {
    if (payload.action === "saveApiSettings") showToast("演示模式：配置已更新");
    else if (payload.action === "testApiConnection") {
      apiTestState = { ok: true, message: "演示模式：连接成功！模型返回 OK" };
      renderContent();
    } else if (payload.action === "previewOffer" || payload.action === "previewCognitiveHook") {
      showToast(`演示模式：已触发「${payload.hookKind || "主动钩子"}」气泡预览`);
    } else if (payload.action === "scanLocalDocs") {
      showToast("演示模式：全机扫描完成（已索引软件 + 学习文档 + 书签）");
    } else if (payload.action === "addScanFolder" && payload.folder) {
      state.config.customScanFolders = [...(state.config.customScanFolders || []), payload.folder];
      renderContent();
      showToast(`演示模式：已添加扫描目录 ${payload.folder}`);
    } else if (payload.action === "removeScanFolder" && payload.folder) {
      state.config.customScanFolders = (state.config.customScanFolders || []).filter((f) => f !== payload.folder);
      renderContent();
    } else if (payload.action === "newSession") {
      const id = "s-" + Date.now();
      state.sessions.unshift({ id, title: "新对话", matterId: state.activeMatterId, preview: "", messageCount: 0, updatedAtUtc: new Date().toISOString() });
      state.activeSessionId = id;
      renderContent();
      showToast("演示模式：已新建独立对话");
    } else if (payload.action === "switchSession") {
      state.activeSessionId = payload.id;
      renderContent();
      showToast("演示模式：已切换当前会话");
    } else if (payload.action === "renameSession") {
      const s = (state.sessions || []).find((x) => x.id === payload.id);
      if (s && payload.title) s.title = payload.title;
      renderContent();
      showToast(`演示模式：已重命名为「${payload.title}」`);
    } else if (payload.action === "deleteSession") {
      state.sessions = (state.sessions || []).filter((x) => x.id !== payload.id);
      state.allMessages = (state.allMessages || []).filter((m) => m.sessionId !== payload.id);
      if (state.sessions.length === 0) {
        const id = "s-" + Date.now();
        state.sessions.push({ id, title: "新对话", preview: "", messageCount: 0, updatedAtUtc: new Date().toISOString() });
      }
      state.activeSessionId = state.sessions[0].id;
      renderContent();
    } else if (payload.action === "addMemoryNote") {
      state.memoryNotes.push({ id: "n-" + Date.now(), category: payload.category, content: payload.content });
      renderContent();
    } else if (payload.action === "deleteMemoryNote") {
      state.memoryNotes = state.memoryNotes.filter((n) => n.id !== payload.id);
      renderContent();
    } else if (payload.action === "clearMessages") {
      state.allMessages = [];
      state.messages = [];
      renderContent();
    }
  }

  renderSidebar();
  renderContent();
  send({ action: "ready" });
})();
