(() => {
  const isNative = Boolean(window.chrome && window.chrome.webview);
  const webTimings = [];
  const t0 = performance.now();
  function markTiming(name, detail) {
    webTimings.push({ name, ms: Math.round((performance.now() - t0) * 100) / 100, detail: detail || null });
  }
  markTiming("js_init");

  const stageBackdrop = document.getElementById("stageBackdrop");
  const gatePanel = document.getElementById("gatePanel");
  const canvas = document.getElementById("helixCanvas");
  const ctx = canvas.getContext("2d");
  const idleOverlay = document.getElementById("idleOverlay");
  const dnaAnchor = document.getElementById("dnaAnchor");
  const promptInput = document.getElementById("promptInput");
  const chatStream = document.getElementById("chatStream");
  const focusSurface = document.getElementById("focusSurface");
  const btnToggleFocusView = document.getElementById("btnToggleFocusView");
  const focusToggleLabel = document.getElementById("focusToggleLabel");
  const inlineDrawer = document.getElementById("inlineDrawer");
  const stateInspector = document.getElementById("stateInspector");
  const sessionDrawer = document.getElementById("sessionDrawer");
  const handoffReturnBar = document.getElementById("handoffReturnBar");
  const senseWhisper = document.getElementById("senseWhisper");
  const btnSessionPicker = document.getElementById("btnSessionPicker");
  const sessionTitleText = document.getElementById("sessionTitleText");
  const sessionRenameInput = document.getElementById("sessionRenameInput");
  const btnRenameSession = document.getElementById("btnRenameSession");
  const sessionTitleGroup = btnSessionPicker ? btnSessionPicker.closest(".session-title-group") : null;
  const btnStateInspect = document.getElementById("btnStateInspect");
  const phaseDot = document.getElementById("phaseDot");
  const phasePillText = document.getElementById("phasePillText");
  const plusPopover = document.getElementById("plusPopover");
  const plusUrlRow = document.getElementById("plusUrlRow");
  const plusUrlInput = document.getElementById("plusUrlInput");
  const composerExtras = document.getElementById("composerExtras");
  const quoteBar = document.getElementById("quoteBar");
  const quoteTextEl = document.getElementById("quoteText");
  const chipsRow = document.getElementById("chipsRow");
  const btnPlus = document.getElementById("btnPlus");
  const btnSettings = document.getElementById("btnSettings");
  const btnSend = document.getElementById("btnSend");
  const sendIcon = document.getElementById("sendIcon");
  const toastEl = document.getElementById("toast");

  const PALETTES = [
    { digital: "#75f3db", human: "#bca2ff", glowD: "rgba(117,243,219,", glowH: "rgba(188,162,255," },
    { digital: "#6ce4ff", human: "#a5b4ff", glowD: "rgba(108,228,255,", glowH: "rgba(165,180,255," },
    { digital: "#7ef5b8", human: "#9ad6ff", glowD: "rgba(126,245,184,", glowH: "rgba(154,214,255," },
    { digital: "#a6e6ff", human: "#e0aaff", glowD: "rgba(166,230,255,", glowH: "rgba(224,170,255," }
  ];

  // Authoritative state mirror (read-only view subscribed from C# HelixRuntimeStore)
  let appState = {
    config: {
      glassPreset: "soft",
      tintPreset: 0,
      helixSize: 1,
      helixSpeed: 1,
      animationsEnabled: true,
      pulseEnabled: true,
      deepSenseUiaEnabled: true,
      deepSenseVisionEnabled: true
    },
    resources: isNative ? [] : [
      { id: "r-gemini", title: "Gemini", path: "https://gemini.google.com/", kind: "web", strengths: ["深度讨论", "联网调研", "长文理解"], supportsContextHandoff: true, ownedOrAvailable: true },
      { id: "r-nlm", title: "NotebookLM", path: "https://notebooklm.google.com/", kind: "web", strengths: ["教材梳理", "多文档问答", "复习卡片"], supportsContextHandoff: true, ownedOrAvailable: true },
      { id: "r-chatgpt", title: "ChatGPT", path: "https://chatgpt.com/", kind: "web", strengths: ["方案讨论", "创意头脑风暴", "写作润色"], supportsContextHandoff: true, ownedOrAvailable: true },
      { id: "r-cellbio-pdf", title: "细胞生物学_第5章_线粒体笔记.pdf", path: "C:\\Users\\Student\\Documents\\细胞生物学_第5章_线粒体笔记.pdf", kind: "file", sourceOrigin: "local_doc", usageNote: "Documents · 已沉淀 14 天", ownedOrAvailable: true }
    ],
    handoffRecords: [],
    pendingHandoffReturn: null,
    activeFocusSurface: null,
    sessions: [
      { id: "s-demo-1", title: "细胞生物学复习", matterId: null, preview: "线粒体半自主性与呼吸链", messageCount: 0, updatedAtUtc: new Date().toISOString() },
      { id: "s-demo-2", title: "Helix v0.19 下一代", matterId: "matter-helix-next", preview: "7 块自适应积木与全机资源发现", messageCount: 0, updatedAtUtc: new Date().toISOString() }
    ],
    activeSessionId: "s-demo-1",
    messages: [],
    memoryNotes: [],
    matters: [
      { id: "matter-helix-next", title: "Helix 下一代开发", status: "active", goal: "按需自适应交互、主动钩子与全机资源协调" }
    ],
    activeMatterId: null,
    pulseSnapshot: isNative ? null : { valid: true, appName: "Chrome", windowTitle: "细胞生物学 · 线粒体与能量代谢" },
    deepSense: isNative ? null : {
      tier: 1,
      appName: "Chrome",
      windowTitle: "细胞生物学 · 线粒体与能量代谢",
      browserUrl: "https://notebooklm.google.com/notebook/cellbio",
      hasSelection: true,
      selectionLength: 38,
      hasExcerpt: true,
      excerptLength: 360,
      hasVisualFrame: false,
      whisperLabel: "Chrome · 细胞生物学（含 选中文本 · 网页地址 · 当前段落）"
    },
    isStreaming: false
  };

  let runtimeState = {
    phase: isNative ? "unknown" : "idle",
    phaseLabel: isNative ? "未初始化" : "待机感知",
    activeMatter: null,
    context: { usedTokens: 0, budgetTokens: 3200, memoryCount: 0, historyTurnsIncluded: 0, historyTurnsTotal: 0, sources: [] },
    perception: { status: isNative ? "unknown" : "active", activeApp: isNative ? "" : "Chrome", focusState: "unknown", interruptionCost: 0.5, lastEventUtc: null },
    memory: { status: "idle", hitCount: 0, totalCount: 0 },
    action: { status: "idle", label: "", currentStep: 0, totalSteps: 0, progress: 0, verificationSummary: "" },
    health: { status: isNative ? "unknown" : "ok", message: "" },
    updatedAtUtc: new Date().toISOString(),
    revision: -1,
    source: "bootstrap"
  };

  let visualTarget = HelixVisual.deriveHelixVisual(runtimeState);

  // Smooth interpolated visual values (never mutates runtimeState!)
  const visAnim = {
    brightness: visualTarget.brightness,
    saturation: visualTarget.saturation,
    speed: visualTarget.rotationSpeed,
    pulseClock: 0
  };

  // Reduced-motion & visibility-aware rendering
  const reducedMotionMq = window.matchMedia ? window.matchMedia("(prefers-reduced-motion: reduce)") : null;
  let prefersReducedMotion = Boolean(reducedMotionMq && reducedMotionMq.matches);
  if (reducedMotionMq && reducedMotionMq.addEventListener) {
    reducedMotionMq.addEventListener("change", (ev) => { prefersReducedMotion = ev.matches; });
  }
  let pageHidden = document.hidden;
  document.addEventListener("visibilitychange", () => {
    pageHidden = document.hidden;
    if (!pageHidden) lastFrameMs = performance.now();
  });

  // Deterministic startup first-paint handshake (zero arbitrary setTimeout!)
  let hasReceivedHostState = !isNative;
  let hasDrawnFirstCanvasFrame = false;
  let hasSentFirstPaintReady = false;
  let canvasInitializedMarked = false;

  function maybeEmitFirstPaintReady() {
    if (hasSentFirstPaintReady || !hasReceivedHostState || !hasDrawnFirstCanvasFrame) return;
    hasSentFirstPaintReady = true;
    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        markTiming("first_paint_committed");
        if (isNative) {
          sendToHost({ action: "firstPaintReady", surface: "gate", timings: webTimings });
        }
      });
    });
  }

  // Logical UI state & continuous 60fps morph state
  let mode = "idle"; // idle | input | chat
  let stageActive = false;
  let collapsing = false;
  let chatExpandedTall = false;
  let plusOpen = false;
  let inspectorOpen = false;
  let sessionDrawerOpen = false;
  let focusViewActive = false;
  let sessionFilter = "";
  let excludeSenseForTurn = false;
  let handoffManualInputOpen = false;
  let attachments = [];
  let quotedText = "";

  let morphT = 0;
  let hintUntil = 0, visualUntil=0;
  const openCard = () => sendToHost({action:"showPulseCard",detach:mode!=="idle"});
  idleOverlay.addEventListener("contextmenu", e => { e.preventDefault(); sendToHost({action:"openSettings",tab:"general"}); });
  let targetMorphT = 0;
  let animPanelH = 178;
  let targetPanelH = 178;

  // Fixed-stage geometry synced from GateWindow (0.0px jump on expand/collapse!)
  let stageGeo = {
    anchorOnRight: true,
    idleSidePad: 8,
    idleBottomPad: 12,
    awakeSidePad: 8,
    awakeBottomPad: 12
  };

  let isTypingGlow = 0;
  let sendPulse = 0;
  let idleHover = 0;
  let phase = 0;
  let dragStart = null;
  let toastTimer = null;
  let lastFrameMs = performance.now();

  const IDLE_CAPSULE_W = 68;
  const IDLE_CAPSULE_H = 178;
  const AWAKE_PANEL_W = 468;
  const STAGE_PAD_X = 8;
  const STAGE_PAD_BOTTOM = 12;

  function sendToHost(payload) {
    if (isNative) window.chrome.webview.postMessage(payload);
    else handleDemoHost(payload);
  }

  function showToast(text) {
    toastEl.textContent = text;
    toastEl.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2800);
  }

  function easeInOutCubic(t) {
    t = Math.max(0, Math.min(1, t));
    return t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;
  }

  function easeOutCubic(t) {
    t = Math.max(0, Math.min(1, t));
    return 1 - Math.pow(1 - t, 3);
  }

  function lerp(a, b, t) {
    return a + (b - a) * t;
  }

  function formatTimeShort(iso) {
    if (!iso) return "—";
    try {
      const d = new Date(iso);
      return d.toLocaleTimeString("zh-CN", { hour12: false });
    } catch {
      return "—";
    }
  }

  // Subscribe strictly to authoritative runtime snapshots (deduped by revision)
  function applyAuthoritativeRuntime(nextRuntime, nextVisual) {
    if (!nextRuntime) return;
    const rev = typeof nextRuntime.revision === "number" ? nextRuntime.revision : 0;
    if (rev <= runtimeState.revision && runtimeState.revision >= 0) return;

    runtimeState = nextRuntime;
    visualTarget = nextVisual || HelixVisual.deriveHelixVisual(runtimeState);
    updatePhaseIndicatorUi();
    if (inspectorOpen) renderStateInspector();
  }

  function updatePhaseIndicatorUi() {
    const p = runtimeState.phase || "unknown";
    phaseDot.className = `phase-dot is-${p}`;
    const matterTitle = runtimeState.activeMatter && runtimeState.activeMatter.title
      ? runtimeState.activeMatter.title
      : "";
    phasePillText.textContent = matterTitle
      ? `${visualTarget.statusLabel} · ${matterTitle}`
      : visualTarget.statusLabel;
  }

  function renderStateInspector() {
    const r = runtimeState;
    const v = visualTarget;
    const ctxInfo = r.context || { usedTokens: 0, budgetTokens: 3200, memoryCount: 0, sources: [] };
    const pct = Math.min(100, Math.round((v.contextLoadRatio || 0) * 100));
    const perc = r.perception || {};
    const act = r.action || {};
    const matters = appState.matters || [];

    const rungsHtml = HelixVisual.RUNG_LABELS.map((label, idx) => {
      const isOn = Boolean(v.activeRungs && v.activeRungs[idx]);
      const cls = v.rungBroken && idx >= 3 ? "broken" : (isOn ? "on" : "");
      return `<span class="si-rung ${cls}">${HelixMarkdown.escapeHtml(label)}</span>`;
    }).join("");

    const sourcesHtml = (ctxInfo.sources || []).length > 0
      ? (ctxInfo.sources || []).map((s) =>
          `<span class="si-rung on" title="来源: ${HelixMarkdown.escapeHtml(s.source || "")}">${HelixMarkdown.escapeHtml(s.label)} · ${s.tokens}t</span>`
        ).join("")
      : `<span class="si-rung">尚无模型调用上下文</span>`;

    const mattersHtml = matters.length > 0
      ? `<div class="si-matters"><span class="si-k" style="margin:0;">切换事情：</span>` +
        matters.slice(0, 4).map((m) =>
          `<button class="si-matter-btn ${r.activeMatter && r.activeMatter.id === m.id ? "active" : ""}" data-select-matter="${HelixMarkdown.escapeHtml(m.id)}">${HelixMarkdown.escapeHtml(m.title)}</button>`
        ).join("") + `</div>`
      : "";

    stateInspector.innerHTML =
      `<div class="si-head">` +
        `<div class="si-title"><span class="phase-dot is-${HelixMarkdown.escapeHtml(r.phase)}"></span>${HelixMarkdown.escapeHtml(v.statusLabel)} <span class="si-meta">(${HelixMarkdown.escapeHtml(r.phase)} · rev #${r.revision})</span></div>` +
        `<button class="msg-act-btn" data-close-inspector="1">✕</button>` +
      `</div>` +
      `<div class="si-grid">` +
        `<div class="si-box">` +
          `<div class="si-k">当前事情 (Matter)</div>` +
          `<div class="si-v">${HelixMarkdown.escapeHtml(r.activeMatter ? r.activeMatter.title : "未绑定事情")}</div>` +
        `</div>` +
        `<div class="si-box">` +
          `<div class="si-k">状态来源 & 更新时间</div>` +
          `<div class="si-v">${HelixMarkdown.escapeHtml(r.source || "system")} · ${formatTimeShort(r.updatedAtUtc)}</div>` +
        `</div>` +
        `<div class="si-box">` +
          `<div class="si-k">上下文 Token 负载 (${ctxInfo.usedTokens || 0} / ${ctxInfo.budgetTokens || 3200})</div>` +
          `<div class="si-v">${pct}% · 记忆命中 ${ctxInfo.memoryCount || 0} · 对话 ${ctxInfo.historyTurnsIncluded || 0}/${ctxInfo.historyTurnsTotal || 0}</div>` +
          `<div class="si-bar"><div class="si-bar-fill" style="width:${pct}%"></div></div>` +
        `</div>` +
        `<div class="si-box">` +
          `<div class="si-k">Sense 感知 & 行动状态</div>` +
          `<div class="si-v">${HelixMarkdown.escapeHtml(perc.activeApp ? `感知: ${perc.activeApp}` : `感知: ${perc.status || "unknown"}`)} · ${HelixMarkdown.escapeHtml(act.status && act.status !== "idle" ? `${act.status} (${act.currentStep}/${act.totalSteps})` : "行动待命")}</div>` +
        `</div>` +
      `</div>` +
      `<div><div class="si-k">双螺旋连接横档（真实子系统驱动）</div><div class="si-rungs">${rungsHtml}</div></div>` +
      `<div><div class="si-k">本次上下文来源（不含剪贴板正文与隐私原文）</div><div class="si-rungs">${sourcesHtml}</div></div>` +
      mattersHtml +
      `<div class="si-legend">` +
        `<span><b class="si-dot-c">●</b> 青链：输入与感知 (Input/Sense)</span>` +
        `<span><b class="si-dot-p">●</b> 紫链：推理与行动 (Output/Action)</span>` +
        `<span>— 横档：理解与验证连接</span>` +
      `</div>`;
  }

  function getActiveSession() {
    const list = appState.sessions || [];
    return list.find((s) => s.id === appState.activeSessionId) || list[0] || { id: "", title: "新对话" };
  }

  function updateSessionHeader() {
    const cur = getActiveSession();
    if (sessionTitleText) sessionTitleText.textContent = cur.title || "新对话";
  }

  function startInlineRename(sessionId, currentTitle) {
    if (!sessionTitleGroup || !sessionRenameInput) return;
    sessionTitleGroup.classList.add("renaming");
    sessionRenameInput.dataset.targetId = sessionId || getActiveSession().id || "";
    sessionRenameInput.value = currentTitle || getActiveSession().title || "";
    sessionRenameInput.focus();
    sessionRenameInput.select();
  }

  function commitInlineRename(save) {
    if (!sessionTitleGroup || !sessionTitleGroup.classList.contains("renaming")) return;
    const targetId = sessionRenameInput.dataset.targetId || getActiveSession().id;
    const val = sessionRenameInput.value.trim();
    sessionTitleGroup.classList.remove("renaming");
    if (save && val) {
      sendToHost({ action: "renameSession", id: targetId, title: val });
    }
  }

  function renderSessionDrawer() {
    const list = (appState.sessions || []).filter((s) =>
      !sessionFilter ||
      (s.title || "").toLowerCase().includes(sessionFilter.toLowerCase()) ||
      (s.preview || "").toLowerCase().includes(sessionFilter.toLowerCase())
    );
    const activeId = getActiveSession().id;
    const matterMap = new Map((appState.matters || []).map((m) => [m.id, m.title]));

    sessionDrawer.innerHTML =
      `<div class="sd-head">` +
        `<input id="sdSearchInput" class="sd-search" placeholder="搜索对话标题或内容…" value="${HelixMarkdown.escapeHtml(sessionFilter)}" />` +
        `<button class="pill-action primary" style="padding:4px 10px;font-size:11.5px;" data-sd-new="1">+ 新对话</button>` +
        `<button class="msg-act-btn" data-close-sd="1">✕</button>` +
      `</div>` +
      (list.length === 0
        ? `<div style="font-size:11.5px;color:var(--text-muted);padding:6px;">没有匹配的对话</div>`
        : list.map((s) => {
            const mName = s.matterId && matterMap.has(s.matterId) ? ` · ${matterMap.get(s.matterId)}` : "";
            const sub = `${s.messageCount ?? 0} 条${mName}${s.preview ? " · " + s.preview : ""}`;
            return `<div class="sd-item ${s.id === activeId ? "active" : ""}" data-sd-switch="${HelixMarkdown.escapeHtml(s.id)}">` +
              `<div class="sd-item-main">` +
                `<div class="sd-item-title">${HelixMarkdown.escapeHtml(s.title || "新对话")}</div>` +
                `<div class="sd-item-sub">${HelixMarkdown.escapeHtml(sub)}</div>` +
              `</div>` +
              `<div class="sd-item-acts">` +
                `<button class="msg-act-btn" title="修改标题" data-sd-rename="${HelixMarkdown.escapeHtml(s.id)}" data-sd-title="${HelixMarkdown.escapeHtml(s.title || "")}">✎</button>` +
                `<button class="msg-act-btn" title="删除对话" data-sd-del="${HelixMarkdown.escapeHtml(s.id)}">✕</button>` +
              `</div>` +
            `</div>`;
          }).join(""));

    const sr = document.getElementById("sdSearchInput");
    if (sr) {
      sr.addEventListener("input", (ev) => {
        sessionFilter = ev.target.value;
        renderSessionDrawer();
        const nextSr = document.getElementById("sdSearchInput");
        if (nextSr) { nextSr.focus(); nextSr.setSelectionRange(sessionFilter.length, sessionFilter.length); }
      });
    }
  }

  const bar=promptInput.parentElement;
  let details=false;
  function composeLayout(){
    bar.classList.toggle("has-payload",!!(promptInput.value.trim() || attachments.length || appState.isStreaming));
    if(!promptInput.value){promptInput.style.height="30px";return;}
    if(promptInput.clientWidth<64)return;
    promptInput.style.height="0px";
    promptInput.style.height=Math.min(80,Math.max(30,promptInput.scrollHeight))+"px";
  }
  function toggleTools(e){
    e.preventDefault();
    details=!details;
    bar.classList.toggle("tools",details);
    renderSenseWhisper();composeLayout();updateTargetHeight();
  }
  dnaAnchor.title="单击收起 · 长按打开 Synapse (Alt+S) · 右键设置";
  dnaAnchor.addEventListener("contextmenu",toggleTools);
  promptInput.addEventListener("keydown",e=>{if(e.ctrlKey && e.key===",")toggleTools(e);});
  if(typeof ResizeObserver!=="undefined"){
    let width=0;
    new ResizeObserver(([entry])=>{
      const w=entry.contentRect.width;
      if(w===width)return;
      width=w;
      if(mode!=="idle" && morphT>.95){composeLayout();updateTargetHeight();}
    }).observe(promptInput);
  }
  let startPin=null,stretch=0,recoil=0;
  const threads=document.createElementNS("http://www.w3.org/2000/svg","svg");
  threads.classList.add("syn-threads");
  threads.innerHTML='<path stroke="#7de8da"/><path stroke="#bfadff"/>';
  document.body.append(threads);
  const motionOK=()=>!prefersReducedMotion && appState.config.animationsEnabled!==false;
  function settlePin(commit=false,e){
    if(!startPin)return;
    const pin=startPin;startPin=null;
    threads.style.opacity="0";
    const surface=pin.el;
    const origin=surface.style.transform;
    surface.style.transform="";surface.style.willChange="";
    focusSurface.classList.remove("tethered");
    surface.style.opacity="";
    if(!commit&&pin.moving)sendToHost({action:"cancelTear"});
    if(!pin.native&&motionOK()&&origin){
      surface.animate(commit?[{transform:origin},{transform:origin+" scale(.96)",opacity:0}]:
        [{transform:origin},{transform:"translate3d(0,0,0)"}],{duration:commit?130:245,easing:"cubic-bezier(.2,.85,.26,1.14)"});
      recoil=commit?1:.45;
    }
    stretch=0;
    if(commit){
      sendToHost({action:"showPulseCard",detach:true,atPointer:true,anchor:pin.ratio});
      startSmoothCollapse();
    }
  }
  focusSurface.addEventListener("pointerdown",e=>{
    const head=e.target.closest(".hx-surface-head")|| (e.target.matches(".hx-surface, .hx-block")?e.target:null);
    if(!head||e.target.closest("button,a,input,textarea,select,[contenteditable]")||e.button!==0||startPin)return;
    const el=head.closest(".hx-surface"),r=el.getBoundingClientRect();
    startPin={el,x:e.clientX,y:e.clientY,ratio:Math.max(.1,Math.min(.9,(e.clientX-r.left)/r.width)),time:performance.now(),pointer:e.pointerId};
    focusSurface.setPointerCapture(e.pointerId);
  });
  focusSurface.addEventListener("pointermove",e=>{
    const p=startPin;if(!p||p.pointer!==e.pointerId)return;
    const x=e.clientX-p.x,y=e.clientY-p.y,d=Math.hypot(x,y);
    if(d<5&&!p.moving)return;
    if(!p.moving){
      sendToHost({action:"startTear",anchor:p.ratio});
      if(motionOK())p.el.animate([{filter:"brightness(1)"},{filter:"brightness(1.14)"}],{duration:110});
    }
    p.moving=true;
    const speed=d/Math.max(20,performance.now()-p.time);
    p.release=d>=(speed>.85?46:72);
    stretch=Math.min(1,d/95);
    focusSurface.classList.add("tethered");
    p.el.style.willChange="transform";
    if(!p.native)p.el.style.transform=`translate3d(${x}px,${y}px,0) rotate(${motionOK()?Math.max(-2.6,Math.min(2.6,x*.025)):0}deg)`;
    if(!motionOK())return;
    const a=dnaAnchor.getBoundingClientRect(),r=p.el.getBoundingClientRect();
    const ax=a.left+a.width/2,ay=a.top+a.height/2,bx=p.native?e.clientX:r.left+24,by=p.native?e.clientY:r.bottom-3;
    threads.style.opacity=p.release?".42":".83";
    [...threads.children].forEach((line,i)=>{
      const k=i?1:-1;
      line.setAttribute("stroke-width",2.4-stretch*1.25);
      line.setAttribute("d",`M${ax+6*k} ${ay} C${ax+32*k} ${ay-46} ${bx-28*k} ${by+55} ${bx+9*k} ${by}`);
    });
  });
  focusSurface.addEventListener("lostpointercapture",()=>settlePin());
  focusSurface.addEventListener("pointercancel",()=>settlePin());
  focusSurface.addEventListener("pointerup",e=>{if(startPin?.pointer===e.pointerId)settlePin(!!startPin.release,e);});
  focusSurface.addEventListener("dblclick",e=>{
    if(e.target.closest(".hx-surface-head")&&!e.target.closest("button")){openCard();startSmoothCollapse();}
  });
  function renderSenseWhisper() {
    if (!senseWhisper) return;
    if (!details) { senseWhisper.classList.remove("visible"); return; }
    if (mode === "idle") {
      senseWhisper.classList.remove("visible", "excluded");
      return;
    }

    const ds = appState.deepSense;
    const ps = appState.pulseSnapshot;
    const hasPulse = Boolean(appState.config.pulseEnabled && ps && ps.valid && ps.appName);
    const hasDeep = Boolean(appState.config.pulseEnabled && ds && ds.appName);

    if (!hasDeep && !hasPulse) {
      senseWhisper.classList.remove("visible", "excluded");
      return;
    }

    senseWhisper.classList.add("visible");
    if (excludeSenseForTurn) {
      senseWhisper.classList.add("excluded");
      senseWhisper.innerHTML =
        `<span class="sw-main">本轮已暂停附带屏幕/应用感知（仅发你的输入）</span>` +
        `<div class="sw-acts"><button class="sw-btn" data-sw-restore="1">恢复感知</button></div>`;
      return;
    }

    senseWhisper.classList.remove("excluded");
    const label = hasDeep
      ? (ds.whisperLabel || `${ds.appName}${ds.windowTitle ? " · " + ds.windowTitle : ""}`)
      : `${ps.appName}${ps.windowTitle ? " · " + ps.windowTitle : ""}`;
    const tierBadge = hasDeep && ds.tier >= 1 ? `T${ds.tier} ` : "";
    const tip = hasDeep
      ? `${ds.browserUrl ? "URL: " + ds.browserUrl + " | " : ""}${ds.hasSelection ? "已读选中文本 " + ds.selectionLength + "字 | " : ""}${ds.hasExcerpt ? "已读当前段 " + ds.excerptLength + "字" : "仅应用与标题"}`
      : "唤醒前应用感知（不含屏幕正文）";
    const canAddVision = Boolean(appState.config.deepSenseVisionEnabled && (!hasDeep || !ds.hasVisualFrame));

    senseWhisper.innerHTML =
      `<span class="sw-main" title="${HelixMarkdown.escapeHtml(tip)}">✦ ${tierBadge}已感知：${HelixMarkdown.escapeHtml(label)}</span>` +
      `<div class="sw-acts">` +
        (canAddVision ? `<button class="sw-btn" data-sw-vision="1" title="按需附带唤醒前外部窗口单帧画面">+窗口画面</button>` : "") +
        `<button class="sw-x" data-sw-exclude="1" title="本轮不附带感知上下文">✕</button>` +
      `</div>`;
  }

  // Keep unsent material in memory only, scoped to the current conversation.
  const drafts = new Map();
  function switchDraft(previous) {
    if (hasReceivedHostState && (!Array.isArray(appState.sessions) || appState.sessions.some(s=>s.id===previous))) {
      drafts.set(previous,{text:promptInput.value, attachments, quotedText, excludeSenseForTurn});
    }
    const next = drafts.get(appState.activeSessionId);
    drafts.delete(appState.activeSessionId);
    promptInput.value = next?.text || "";
    attachments = next?.attachments || [];
    quotedText = next?.quotedText || "";
    excludeSenseForTurn = next?.excludeSenseForTurn || false;
    closeInlineDrawer();
    renderExtras();
    promptInput.dispatchEvent(new Event("input"));
  }

  const guides = [
    ["快速讲解","先用一句话说清核心概念，再用一个例子讲机制，最后问我一道理解题，等我回答。主题"],
    ["考考我","围绕以下内容每次只出一道短答题，先不揭晓答案。等我回答后指出遗漏，再针对薄弱处追问。内容"],
    ["检查复述","请逐点核对我的复述，分开列出正确、遗漏和需要修正的部分，最后给一个简短示范。不确定的地方请标明。我的复述"],
    ["继续项目","根据以下进度，找出最小可验证的下一步，列出操作和验收方法。进度"]
  ];
  promptInput.placeholder = "我想……";
  function showGuides() {
    openInlineDrawer('<div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap">'+
      guides.map(([label],i)=>'<button class="pill-action" data-guide="'+i+'">'+label+'</button>').join("")+
      '<button class="sw-x" data-close-drawer title="关闭">×</button></div>'+
      '<span style="color:#b7cbe2;font-size:12px">选择后可编辑，按回车发送 · Ctrl + / 随时打开</span>');
  }
  inlineDrawer.addEventListener("click", e=>{
    const button=e.target.closest("[data-guide]");
    if (!button) return;
    const text=promptInput.value;
    promptInput.value=guides[Number(button.dataset.guide)][1]+"：\n"+(text==="/"?"":text);
    closeInlineDrawer();
    promptInput.dispatchEvent(new Event("input"));
    promptInput.focus();
  });

  let returnId, returnDraft="";
  function checkReturn(value) {
    if (/来自\s*Helix\s*的上下文接力/i.test(value)) {
      showToast("这是发出的接力提示词，请换成对方的回复");
      return false;
    }
    return !!value.trim();
  }
  async function previewReturn(id) {
    let value="";
    try { value=await navigator.clipboard.readText(); } catch {}
    if (appState.pendingHandoffReturn?.id!==id || mode==="idle") return;
    handoffManualInputOpen=true;
    if (value && checkReturn(value) && !returnDraft) returnDraft=value;
    else if (!value) showToast("请在结论框按 Ctrl + V 粘贴回复");
    else if (returnDraft) showToast("保留了已有草稿，可选中后粘贴替换");
    renderHandoffReturnBar();
    updateTargetHeight();
  }

  function renderHandoffReturnBar() {
    if (!handoffReturnBar) return;
    const pending = appState.pendingHandoffReturn;
    if (returnId!==pending?.id) {
      returnId=pending?.id;
      returnDraft="";
      handoffManualInputOpen=false;
    }
    const oldInput=document.getElementById("hrbManualInput");
    const editing=oldInput && document.activeElement===oldInput;
    if (mode === "idle" || !pending || pending.status !== "dispatched") {
      handoffReturnBar.classList.remove("visible");
      handoffReturnBar.innerHTML = "";
      handoffManualInputOpen = false;
      return;
    }

    handoffReturnBar.classList.add("visible");
    const mins = pending.durationSeconds >= 60 ? `（约 ${Math.round(pending.durationSeconds / 60)} 分钟）` : "";
    const matterPart = pending.matterTitle ? `沉淀到「${pending.matterTitle}」` : "沉淀到当前事情";

    handoffReturnBar.innerHTML =
      `<div class="hrb-top">` +
        `<span class="hrb-title" title="${HelixMarkdown.escapeHtml(pending.intentSummary || "")}">↩ 刚转交「${HelixMarkdown.escapeHtml((pending.resourceTitle||"").replace(/\.exe$/i,""))}」${mins} · ${HelixMarkdown.escapeHtml(matterPart)}？</span>` +
        `<div class="hrb-acts">` +
          `<button class="hrb-btn primary" data-hrb-clip="${HelixMarkdown.escapeHtml(pending.id)}" title="读取剪贴板，检查后再保存">预览剪贴板</button>` +
          `<button class="hrb-btn" data-hrb-manual="1">记一句</button>` +
          `<button class="sw-x" data-hrb-dismiss="${HelixMarkdown.escapeHtml(pending.id)}" title="本次暂不记录">✕</button>` +
        `</div>` +
      `</div>` +
      (handoffManualInputOpen
        ? `<div class="hrb-input-row">` +
            `<textarea rows="1" style="resize:none" id="hrbManualInput" class="hrb-input" placeholder="输入刚才在 ${HelixMarkdown.escapeHtml((pending.resourceTitle||"").replace(/\.exe$/i,""))} 讨论的结论…" ></textarea>` +
            `<button class="hrb-btn primary" data-hrb-save="${HelixMarkdown.escapeHtml(pending.id)}">沉淀并看下一步</button>` +
          `</div>`
        : "");

    if (handoffManualInputOpen) {
      const inp = document.getElementById("hrbManualInput");
      if (inp) {
        inp.value=returnDraft;
        inp.addEventListener("input",()=>{returnDraft=inp.value;});
        if (!oldInput || editing) inp.focus();
        if (editing) inp.setSelectionRange(oldInput.selectionStart,oldInput.selectionEnd);
        inp.addEventListener("keydown", (ev) => {
          if (ev.isComposing || ev.shiftKey || ev.keyCode===229) return;
          if (ev.key === "Enter") {
            ev.preventDefault();
            const val = inp.value.trim();
            if (checkReturn(val)) {
              handoffManualInputOpen = false;
              sendToHost({ action: "distillHandoff", id: pending.id, source: "manual", text: val });
            }
          } else if (ev.key === "Escape") {
            ev.preventDefault();
            handoffManualInputOpen = false;
            renderHandoffReturnBar();
            updateTargetHeight();
          }
        });
      }
    }
  }

  function computeAwakeTargetHeight() {
    const whisperOpen = senseWhisper && senseWhisper.classList.contains("visible");
    const returnBarOpen = handoffReturnBar && handoffReturnBar.classList.contains("visible");
    const drawerOpen = inlineDrawer.classList.contains("open");
    const maxStageH = Math.max(400, (stageBackdrop.clientHeight || 620) - STAGE_PAD_BOTTOM - 16);
    const drawerH = drawerOpen && inlineDrawer.dataset.shape ? 96 : drawerOpen ? Math.min(380, Math.max(116, (inlineDrawer.scrollHeight || 140) + 24)) : 0;
    if (mode === "input") {
      let h = 80;
      if (whisperOpen) h += 32;
      if (returnBarOpen) h += handoffManualInputOpen ? 76 : 44;
      if (attachments.length > 0 || quotedText) h += 38;
      if (plusOpen) h += plusPopover.scrollHeight+14;
      if (drawerOpen) h += drawerH;
      if (inspectorOpen || sessionDrawerOpen) h += 250;
      h += Math.max(0,(parseFloat(promptInput.style.height)||30)-54);
      return Math.min(maxStageH, h);
    }
    const maxH = maxStageH;
    if (chatExpandedTall || inspectorOpen || sessionDrawerOpen) return Math.min(580, maxH);
    if (focusViewActive && appState.activeFocusSurface) {
      let fh = 480;
      if (whisperOpen) fh += 26;
      if (returnBarOpen) fh += handoffManualInputOpen ? 72 : 38;
      if (plusOpen) fh += plusPopover.scrollHeight+14;
      if (drawerOpen) fh += Math.min(180, drawerH);
      return Math.max(410, Math.min(maxH, fh));
    }
    const msgCount = appState.messages.length;
    const totalChars = appState.messages.reduce((acc, m) => acc + (m.content?.length || 0), 0);
    let h = 320 + Math.min(240, msgCount * 38 + Math.floor(totalChars / 18));
    if (whisperOpen) h += 26;
    if (returnBarOpen) h += handoffManualInputOpen ? 72 : 38;
    if (attachments.length > 0 || quotedText) h += 36;
    if (plusOpen) h += plusPopover.scrollHeight+14;
    if (drawerOpen) h += Math.min(240, drawerH);
    return Math.max(350, Math.min(maxH, h));
  }

  function updateTargetHeight() {
    if (mode === "idle") {
      targetPanelH = IDLE_CAPSULE_H;
    } else {
      targetPanelH = computeAwakeTargetHeight();
    }
  }

  function handleBlockAction(act) {
    if (!act || !act.type) return;
    if(act.type==="quick_relay"){
      openInlineDrawer('<section class="syn-card">正在准备预览…</section>');
      sendToHost({action:"synapse",op:"quick",text:act.payload});return;
    }
    sendToHost({
      action: "executeBlockAction",
      type: act.type,
      target: act.target || "",
      payload: act.payload || ""
    });
  }

  function handleSteerChip(chip) {
    if (!chip) return;
    sendToHost({
      action: "steerGuidance",
      direction: chip.direction || "",
      prompt: chip.prompt || chip.label || ""
    });
  }

  function syncFocusViewMode() {
    const hasSurface = Boolean(appState.activeFocusSurface && Array.isArray(appState.activeFocusSurface.blocks) && appState.activeFocusSurface.blocks.length > 0);
    if (!hasSurface) focusViewActive = false;
    if (btnToggleFocusView) {
      btnToggleFocusView.classList.toggle("visible", hasSurface);
      btnToggleFocusView.classList.toggle("is-active", hasSurface && focusViewActive);
    }
    if (focusToggleLabel) {
      focusToggleLabel.textContent = focusViewActive ? "切回对话" : "聚焦卡片";
    }
    gatePanel.classList.toggle("is-focus-mode", hasSurface && focusViewActive);
  }

  function renderFocusSurface() {
    syncFocusViewMode();
    if (!focusSurface || !window.HelixBlocks) return;
    const surf = appState.activeFocusSurface;
    focusSurface.title="双击或拖动标题可独立悬浮";
    if (!surf || !Array.isArray(surf.blocks) || surf.blocks.length === 0) {
      focusSurface.innerHTML = "";
      return;
    }
    window.HelixBlocks.renderSurface(focusSurface, surf, {
      compact: false,
      inline: false,
      showHeader: true,
      onToggleCheck: (itemId) => {
        const block = appState.activeFocusSurface?.blocks?.find(b=>b.items?.some(i=>i.id===itemId));
        const item = block?.items?.find(i=>i.id===itemId);
        if (item) sendToHost({ action:"toggleChecklistItem", blockId:block.id, itemId, done:!item.done });
      },
      onAction: handleBlockAction,
      onSteer: handleSteerChip,
      onSwitchToChat: () => {
        focusViewActive = false;
        syncFocusViewMode();
        renderMessages();
        updateTargetHeight();
        scrollToBottom();
      },
      onClose: () => {
        focusViewActive = false;
        syncFocusViewMode();startSmoothCollapse();
      }
    });
    const current=appState.activeFocusSurface;
    if(current?.blocks?.some(b=>b.items?.length)){
      const done=document.createElement("button");done.className="pill-action primary";
      done.textContent="整体完成";done.title="保留尚未勾选的事项";
      done.onclick=()=>sendToHost({action:"completeList",id:current.id});
      focusSurface.prepend(done);
    }
  }

  function requestWake(targetMode = "input", prefill = "") {
    if (stageActive && !collapsing) {
      enterAwakeMode(targetMode, prefill);
      return;
    }
    if (isNative) {
      sendToHost({ action: "requestWakeStage", mode: targetMode });
    } else {
      onHostMessage({
        type: "stageReady",
        targetMode,
        prefill,
        anchorOnRight: true,
        idleSidePad: 8,
        idleBottomPad: 12,
        awakeSidePad: 8,
        awakeBottomPad: 12
      });
    }
  }

  const btnChat=document.getElementById("btnChat");
  btnChat.addEventListener("click",()=>{
    if(inlineDrawer.classList.contains("open")&&!inlineDrawer.dataset.shape&&inlineDrawer.querySelector(".syn-card")){
      compactSyn("pill");
      if(mode==="chat"){promptInput.focus();return;}
    }
    const expand=mode!=="chat" || focusViewActive;
    focusViewActive=false;
    syncFocusViewMode();
    if(!expand){sessionDrawerOpen=false;sessionDrawer.classList.remove("open");inspectorOpen=false;stateInspector.classList.remove("open");}
    enterAwakeMode(expand?"chat":"input");
  });
  function enterAwakeMode(targetMode, prefill = "") {
    btnChat.title=targetMode==="chat"?"收起对话":"展开对话";
    btnChat.setAttribute("aria-label",btnChat.title);
    btnChat.setAttribute("aria-expanded",String(targetMode==="chat"));
    collapsing = false;
    mode = targetMode;
    targetMorphT = 1;
    gatePanel.classList.remove("is-idle");
    if (mode === "chat") {
      gatePanel.classList.add("is-chat");
      updateSessionHeader();
      renderFocusSurface();
      renderMessages();
      requestAnimationFrame(() => {
        gatePanel.classList.add("chat-visible");
        if (!focusViewActive) scrollToBottom();
      });
    } else {
      gatePanel.classList.remove("is-chat", "chat-visible", "is-focus-mode");
    }
    renderHandoffReturnBar();
    renderSenseWhisper();
    if (prefill) {
      promptInput.value = [promptInput.value,prefill].filter(Boolean).join("\n");
      promptInput.dispatchEvent(new Event("input"));
    }
    updateTargetHeight();
    if (!isNative && runtimeState.phase === "idle") {
      applyAuthoritativeRuntime({ ...runtimeState, phase: "awake", revision: runtimeState.revision + 1, updatedAtUtc: new Date().toISOString(), source: "demo_wake" });
    }
    requestAnimationFrame(() => promptInput.focus());
  }

  window.addEventListener("blur",()=>settlePin(false));
  window.addEventListener("keydown",e=>{if(e.key==="Escape"&&startPin)settlePin(false);});
  function startSmoothCollapse() {
    settlePin(false);
    if (mode === "idle" && !stageActive) return;
    collapsing = true;
    plusOpen = false;
    inspectorOpen = false;
    sessionDrawerOpen = false;
    handoffManualInputOpen = false;
    commitInlineRename(false);
    stateInspector.classList.remove("open");
    sessionDrawer.classList.remove("open");
    plusPopover.classList.remove("open");
    plusUrlRow.classList.remove("open");
    btnPlus.classList.remove("active");
    rememberIdea();
    inlineDrawer.classList.remove("open");
    gatePanel.classList.remove("chat-visible", "ui-visible", "is-focus-mode");
    mode = "idle"; details=false;bar.classList.remove("tools");
    renderHandoffReturnBar();
    renderSenseWhisper();
    targetMorphT = 0;
    targetPanelH = IDLE_CAPSULE_H;
  }

  function applyAppearance() {
    gatePanel.classList.toggle("still",appState.config.animationsEnabled===false);
    document.body.classList.remove("glass-light", "glass-solid");
    if (appState.config.glassPreset === "light") document.body.classList.add("glass-light");
    if (appState.config.glassPreset === "solid") document.body.classList.add("glass-solid");
  }

  function renderExtras() {
    if (quotedText) {
      quoteBar.style.display = "flex";
      quoteTextEl.textContent = "引用：" + (quotedText.length > 48 ? quotedText.slice(0, 48) + "…" : quotedText);
    } else {
      quoteBar.style.display = "none";
    }
    chipsRow.innerHTML = attachments.map((att, idx) => {
      const icon = att.kind === "screenshot" ? "✂" : att.kind === "image" ? "🖼" : att.kind === "url" ? "🔗" : att.kind === "context" ? "✦" : "📎";
      return `<div class="att-chip" title="${HelixMarkdown.escapeHtml(att.pathOrUrl || att.label)}">` +
        `<span>${icon} ${HelixMarkdown.escapeHtml(att.label)}</span>` +
        `<button data-rm-att="${idx}">✕</button></div>`;
    }).join("");

    const has = Boolean(quotedText) || attachments.length > 0;
    composeLayout();
    composerExtras.classList.toggle("has-items", has);
    if (mode !== "idle") updateTargetHeight();
  }

  function updateSendButtonIcon() {
    composeLayout();
    if (appState.isStreaming) {
      btnSend.classList.add("streaming");
      btnSend.title = "停止生成";
      sendIcon.innerHTML = '<rect x="6" y="6" width="12" height="12" rx="2" fill="currentColor" stroke="none"/>';
    } else {
      btnSend.classList.remove("streaming");
      btnSend.title = "提交 / 展开对话 (Enter)";
      sendIcon.innerHTML = '<path d="M12 19V5M5 12l7-7 7 7"/>';
    }
  }

  const seenMsgIds = new Set();
  let pendingStreamId = null;
  let streamRafScheduled = false;
  let lastPanelCssKey = "";

  function buildMessageInnerHtml(m, isLastAssistant) {
    const isUser = m.role === "user";
    const streamingHere = isLastAssistant && appState.isStreaming;

    let attsHtml = "";
    if (m.attachments && m.attachments.length > 0) {
      attsHtml = `<div class="bubble-atts">` + m.attachments.map((a) => {
        if (a.base64ImageData) {
          return `<img class="bubble-att-img" src="data:${a.mimeType || "image/png"};base64,${a.base64ImageData}" alt="${HelixMarkdown.escapeHtml(a.label)}" />`;
        }
        return `<span class="bubble-att-chip">📎 ${HelixMarkdown.escapeHtml(a.label)}</span>`;
      }).join("") + `</div>`;
    }

    const quoteHtml = m.quotedText
      ? `<div class="bubble-quote">${HelixMarkdown.escapeHtml(m.quotedText.slice(0, 90))}</div>`
      : "";

    const receipt=m.surface?.blocks?.map(b=>b.body||"").filter(Boolean).join("\n");
    const redundant=!isUser&&receipt&&receipt.trim()===(m.content||"").trim();
    const bodyHtml = redundant?"":isUser
      ? `<div class="md-body">${HelixMarkdown.escapeHtml(m.content).replace(/\n/g, "<br>")}</div>`
      : `<div class="md-body">${HelixMarkdown.render(m.content || (streamingHere ? "" : "…"))}${streamingHere ? '<span class="stream-cursor"></span>' : ""}</div>`;

    const interruptedHtml = m.interrupted
      ? `<div class="interrupted-tag">响应中断，已保留以上内容</div>`
      : "";

    const avatarHtml = isUser ? "" :
      `<div class="helix-avatar" title="Helix">` +
      `<svg width="15" height="15" viewBox="0 0 24 24" fill="none">` +
      `<path d="M7 3c0 5 10 5 10 9s-10 4-10 9" stroke="#75f3db" stroke-width="2.2" stroke-linecap="round"/>` +
      `<path d="M17 3c0 5-10 5-10 9s10 4 10 9" stroke="#bca2ff" stroke-width="2.2" stroke-linecap="round"/>` +
      `</svg></div>`;

    const rawEncoded = encodeURIComponent(m.content || "");
    const actionsHtml =
      `<div class="msg-actions">` +
      `<button class="msg-act-btn" data-quick="${rawEncoded}">接力</button><button class="msg-act-btn" data-syn-excerpt="${rawEncoded}">演化</button><button class="msg-act-btn" data-copy-msg="${rawEncoded}">复制</button>` +
      `<button class="msg-act-btn" data-quote-msg="${rawEncoded}">引用</button>` +
      (isLastAssistant && !appState.isStreaming ? `<button class="msg-act-btn" data-regen="1">重新生成</button>` : "") +
      `</div>`;

    const cleanBadge = (m.contextBadge || "").replace(/\s*·\s*\d+\s*\/\s*\d+\s*tok\b/gi, "").trim();
    const badgeHtml = cleanBadge ? `<span class="msg-badge">${HelixMarkdown.escapeHtml(cleanBadge)}</span>` : "";
    const surfaceSlot = m.surface ? `<div class="msg-surface-host"></div>` : "";

    return avatarHtml +
      `<div class="msg-col">` +
      `<div class="bubble">${quoteHtml}${attsHtml}${bodyHtml}${interruptedHtml}${surfaceSlot}</div>` +
      `<div class="msg-meta">${badgeHtml}${actionsHtml}</div>` +
      `</div>`;
  }

  function hydrateInlineSurface(row, m) {
    row.classList.toggle("with-card", !!m.surface);
    if (!m.surface || !window.HelixBlocks) return;
    const host = row.querySelector(".msg-surface-host");
    if (!host) return;
    window.HelixBlocks.renderSurface(host, m.surface, {
      compact: true,
      inline: true,
      showHeader: false,
      onToggleCheck: (itemId) => sendToHost({ action: "toggleChecklistItem", itemId }),
      onAction: handleBlockAction,
      onSteer: handleSteerChip
    });
  }

  function renderMessages() {
    const msgs = appState.messages || [];
    if (msgs.length === 0) {
      seenMsgIds.clear();
      if (!chatStream.querySelector(".chat-empty")) {
        chatStream.innerHTML =
          `<div class="chat-empty">` +
          `<div class="chat-empty-title">你好，我是 Helix</div>` +
          `<div class="chat-empty-sub">直接说出你的想法，我可以帮你动手打开资源、搜电脑里遗忘的笔记，或生成可勾选的聚焦卡片</div>` +
          `</div>`;
      }
      return;
    }

    const emptyEl = chatStream.querySelector(".chat-empty");
    if (emptyEl) emptyEl.remove();

    const validIds = new Set(msgs.map((m) => m.id));
    Array.from(chatStream.children).forEach((el) => {
      if (!validIds.has(el.dataset.msgId)) el.remove();
    });

    msgs.forEach((m, idx) => {
      const isUser = m.role === "user";
      const isLastAssistant = !isUser && idx === msgs.length - 1;
      let row = chatStream.querySelector(`[data-msg-id="${CSS.escape(m.id)}"]`);
      const surfaceSig = m.surface ? JSON.stringify(m.surface) : 0;
      const nextSignature = `${m.content || ""}|${m.interrupted ? 1 : 0}|${isLastAssistant && appState.isStreaming ? 1 : 0}|${isLastAssistant ? 1 : 0}|${surfaceSig}`;

      if (!row) {
        row = document.createElement("div");
        const isFirstAppearance = !seenMsgIds.has(m.id);
        seenMsgIds.add(m.id);
        row.className = `msg-row ${isUser ? "user" : "assistant"}${isFirstAppearance ? " is-new" : ""}`;
        row.dataset.msgId = m.id;
        row.dataset.sig = nextSignature;
        row.innerHTML = buildMessageInnerHtml(m, isLastAssistant);
        chatStream.appendChild(row);
        hydrateInlineSurface(row, m);
      } else if (row.dataset.sig !== nextSignature) {
        row.dataset.sig = nextSignature;
        row.innerHTML = buildMessageInnerHtml(m, isLastAssistant);
        hydrateInlineSurface(row, m);
      }
    });
  }

  function flushStreamingBubble() {
    streamRafScheduled = false;
    const id = pendingStreamId;
    pendingStreamId = null;
    if (!id || !appState.isStreaming) return;

    const target = appState.messages.find((m) => m.id === id);
    if (!target) return;

    const row = chatStream.querySelector(`[data-msg-id="${CSS.escape(id)}"]`);
    if (!row) {
      renderMessages();
      scrollToBottom();
      return;
    }
    const mdEl = row.querySelector(".md-body");
    if (mdEl) {
      mdEl.innerHTML = HelixMarkdown.render(target.content || "") + '<span class="stream-cursor"></span>';
      row.dataset.sig = `${target.content || ""}|0|1|1`;
    }
    updateTargetHeight();
    chatStream.scrollTop = chatStream.scrollHeight;
  }

  function scrollToBottom() {
    requestAnimationFrame(() => {
      chatStream.scrollTop = chatStream.scrollHeight;
    });
  }

  // Synapse shares the existing drawer and never requests a launch.
  let synTask, synSource, synPending, extraction;
  window.addEventListener("keydown",e=>{
    if(e.altKey&&e.code==="KeyS"&&!e.repeat&&mode!=="idle"){
      e.preventDefault();if(inlineDrawer.querySelector(".syn-card")&&inlineDrawer.classList.contains("open"))closeInlineDrawer();else showSynapse();
    }
  });
  inlineDrawer.addEventListener("toggle",()=>updateTargetHeight(),true);
  inlineDrawer.addEventListener("click",e=>{
    const option=e.target.closest("[data-candidate]");
    if(!option)return;
    const field=document.getElementById("synText");
    field.value=option.textContent;synSource="suggestion";field.focus();
  });
  const synEsc=s=>HelixMarkdown.escapeHtml(String(s??""));
  const synButton=(op,title,main=false)=>`<button class="pill-action ${main?'primary':''}" data-syn="${op}">${title}</button>`;
  const setupBtn=(op,label)=>`<button class="pill-action" data-setup="${op}">${label}</button>`;
  function relaySettings(){
    const x=appState, policy=x.policies?.at(-1)||"均衡";
    return `<details id="relayOptions"><summary>执行资源与偏好　·　${synEsc(policy)}</summary>
      <button class="pill-action" data-open-tab="resources">管理首选 Agent 和浏览器</button><p>${synEsc(x.agentExe||'尚未指定本地 Agent')}</p>
      <div>${x.agentCandidate?setupBtn("detected","使用检测到的 "+synEsc(x.agentCandidate.split(/[/\\]/).pop())):''}
      ${setupBtn("cli","选择 agy.exe")}${setupBtn("desktop","选择桌面 Agent")}${x.agentExe?setupBtn("forget","撤销绑定"):''}</div>
      <small>CLI 仅运行规划模式。桌面模式只尝试填写已打开的空白对话框。</small>
      <p>${synEsc(x.browserExe||'未选择浏览器')}</p>${setupBtn("browser","选择浏览器")}
      <p>软演化 · 专注减少主动提示，节省将 Sense 每日模型调用限制为 5 次并缩短输出。</p>
      <div>${["均衡","专注","节省"].map(k=>setupBtn(k,k)).join("")}${x.policies?.length>1?setupBtn("undo","回退策略"):''}</div>
      <div><button data-update="check" class="pill-action">检查正式版</button><small id="releaseState" aria-live="polite"></small></div>
      <small>${(x.policies||[]).slice(-5).map(synEsc).join(" → ")}</small></details>`;
  }
  inlineDrawer.addEventListener("click",e=>{
    if(e.target.closest("[data-update]"))return sendToHost({action:"checkRelease"});
    const b=e.target.closest("[data-setup]");if(!b)return;
    const op=b.dataset.setup;
    sendToHost({action:"relaySetup",op:b.dataset.web?"web":op,site:op});
  });
  function taskOrbit(tasks){
    const active=tasks.map((t,i)=>({t,i})).filter(({t})=>!["已验证","已取消"].includes(t.status))
      .sort((a,b)=>Number(b.t.status==="执行中")-Number(a.t.status==="执行中")).slice(0,4);
    if(!active.length)return "";
    return `<div class="orbit" aria-label="活动任务">
    ${active.map(({t,i})=>`<button data-syn="view" data-task-id="${synEsc(t.id)}"><i></i><small>${synEsc(t.status)}</small><span>${synEsc(t.need)}</span></button>`).join("")}</div>`;
  }
  const strandMark=`<svg class="moon" width="20" height="30" viewBox="0 0 20 30" fill="none" stroke-width="2.3" stroke-linecap="round" aria-hidden="true"><path stroke="#79eed8" d="M4 2C4 10 16 9 16 15S4 21 4 28"/><path stroke="#c2a9ff" d="M16 2C16 10 4 9 4 15S16 21 16 28"/></svg>`;
  let synOffset=0,ideaDraft="";
  function rememberIdea(){
    if(!synTask && inlineDrawer.querySelector(".syn-card #synText"))ideaDraft=document.getElementById("synText").value;
  }
  function drawerMorph(from,closing=false){
    updateTargetHeight();
    if(!motionOK())return;
    inlineDrawer.querySelectorAll(".moon path").forEach((path,i)=>{
      const pull=[{transform:"translate(0,0)"},{transform:"translate("+(i?6:-6)+"px,0)"}];
      path.animate(closing?pull.reverse():pull,{duration:185,easing:"ease-in-out"});
    });
    const h=inlineDrawer.getBoundingClientRect().height;
    const base={clipPath:"inset(0 round 17px)",opacity:1};
    const small={clipPath:"inset(84% 76% 0 0 round 22px)",opacity:0};
    const frames=closing?[base,small]:[from?{clipPath:"inset("+Math.max(0,h-from)+"px 0 0 round 18px)",opacity:.52}:small,base];
    return inlineDrawer.animate(frames,{duration:closing?160:225,easing:"cubic-bezier(.22,.76,.25,1)"});
  }
  function compactSyn(level){
    const section=inlineDrawer.querySelector(".syn-card");
    if(!section)return;
    const before=inlineDrawer.getBoundingClientRect();
    const h=before.height;
    document.querySelector(".moon-trace")?.remove();
    if(!inlineDrawer.dataset.shape)synOffset=inlineDrawer.scrollTop;

    inlineDrawer.querySelector(".moon-chip")?.remove();
    delete inlineDrawer.dataset.shape;
    if(level){
      inlineDrawer.dataset.shape=level;
      const name=(synTask?.need||section.querySelector("#synText")?.value||"Synapse").slice(0,90);
      const status=synTask?.status||"草稿";
      inlineDrawer.insertAdjacentHTML("beforeend",`<div class="moon-chip"><button data-shape="" title="${synEsc(name)} · ${synEsc(status)} · 展开">${strandMark}<span>${synEsc(name)}</span><small>${synEsc(status)}</small></button><button data-shape="tiny" title="仅显示双螺旋">◌</button></div>`);
      inlineDrawer.scrollTop=0;
    }else inlineDrawer.scrollTop=synOffset;
    drawerMorph(h);
    if(level&&motionOK()&&h>0){
      const dest=inlineDrawer.getBoundingClientRect(), trace=document.createElement("div");
      trace.className="moon-trace";trace.setAttribute("aria-hidden","true");
      Object.assign(trace.style,{left:before.x+"px",top:before.y+"px",width:before.width+"px",height:h+"px"});
      document.body.append(trace);
      const fold=trace.animate([{opacity:.85},{left:dest.x+"px",top:dest.y+"px",width:dest.width+"px",height:dest.height+"px",borderRadius:"24px",opacity:0}],{duration:210,easing:"cubic-bezier(.3,.15,.2,1)"});
      fold.onfinish=fold.oncancel=()=>trace.remove();
    }
  }
  inlineDrawer.addEventListener("click",e=>{
    const ctl=e.target.closest("[data-shape]");
    if(ctl)compactSyn(ctl.dataset.shape);
  });
  inlineDrawer.addEventListener("keydown",e=>{
    if(e.key==="Escape"&&!e.isComposing&&inlineDrawer.querySelector(".syn-card")){
      e.stopPropagation();e.preventDefault();compactSyn(inlineDrawer.dataset.shape?"":"pill");
    }
  });
  function showSynapse(id="", excerpt=""){
    plusOpen=false;plusPopover.classList.remove("open");btnPlus.classList.remove("active");
    const tasks=appState.synapseTasks||[];
    if(!id&&!excerpt&&tasks.some(t=>t.status==="待验收"))recoil=.5;
    rememberIdea();
    const t=synTask=tasks.find(x=>x.id===id);
    synSource=excerpt?"chat":"manual";
    const resources=(appState.resources||[]).filter(r=>r.ownedOrAvailable && r.supportsContextHandoff);
    const agents=resources.map(r=>r.title);
    let html=`<div class="inline-drawer-head">${strandMark}<b>Synapse</b><small>${t?synEsc(t.status):'想法与任务'}</small><button class="msg-act-btn" data-shape="pill" title="折叠">⌄</button><button class="msg-act-btn" data-close-drawer title="返回对话">×</button></div>`;
    if(!t){
      html+=`<textarea id="synText" rows="2" maxlength="2000" placeholder="想做什么？也可以记下不顺手的地方" aria-label="需求">${synEsc(excerpt||ideaDraft)}</textarea>
      <div>${synButton('prepare','准备接力',true)}${synButton('add','仅记录')}<small>保存在本机，尚未发送</small></div>`+taskOrbit(tasks)+
      `<details><summary>整理想法</summary>
      ${appState.hasApiKey?'<div>'+synButton('extract','AI 归纳并排序')+'<small>仅发送输入框内容至当前模型</small></div><div id="synCandidates"></div>':''}
      ${!excerpt&&appState.messages?.some(m=>m.role==='user')?'<div>'+synButton('recent','摘录最近 5 条发言')+' <small>可编辑后保存</small></div>':'<small>可在设置中配置模型，或从对话中摘录想法。</small>'}</details>`+relaySettings();
      html+=(tasks.length?"<details><summary>全部记录 · "+tasks.length+"</summary>":"")+tasks.map((x,i)=>`<button class="syn-row" data-syn="view" data-task-id="${synEsc(x.id)}"><small>${synEsc(x.status)}</small><span>${synEsc(x.need)}</span></button>`).join("");
      if(tasks.length)html+="</details>";
      if(appState.finishedLists?.length)html+='<details><summary>已完成的清单</summary>'+appState.finishedLists.map(s=>'<p>'+synEsc(s.title)+'<br>'+s.blocks.flatMap(b=>b.items||[]).map(i=>(i.done?'✓ ':'○ ')+synEsc(i.text)).join('<br>')+'</p>').join("")+'</details>';
    }else{
      html+=`<div class="syn-need">${synEsc(t.need)}</div><small>${synEsc(t.source)} · 第 ${(t.revision||0)+1} 版</small>`;
      if(["待梳理","需改进","待接力"].includes(t.status)){
        html+=`<div>${synButton("direct","准备接力",true)}</div><details><summary>调整方案与工具</summary><div>${synButton("analyze","AI 分析")} <small>发送这条需求和允许共享的候选名称、能力至当前模型</small></div>
        <small id="planHint" role="status"></small><textarea id="synPlan" rows="4" maxlength="4000" placeholder="目标、实施步骤和验收条件，可手写" aria-label="演化方案">${synEsc(t.plan)}</textarea>
        <select id="synAgent" aria-label="接力对象"><option value="">手动选择其他 Agent</option>${resources.map((r,i)=>`<option value="${i}" ${r.title===t.agent?'selected':''}>${synEsc(r.title)} · ${synEsc((r.strengths||[]).join('、')||r.kind)}</option>`).join("")}</select>
        <div>${synButton('plan','保存方案')} ${t.status==='待接力'?synButton('preview','预览任务包'):''}</div></details>`;
      }
      if(t.status==="执行中")html+=`<p>已请求执行，正在等待回复。停止本地进程不能撤销已发生的外部操作。</p><div>${synButton("abort","请求停止")}</div>`;
      if(t.status==="待接力")html+=`<div>${synButton("hold","暂缓接力")}</div>`;
      if(t.status==="已暂停")html+=`<div>${synButton("resume","恢复")}${synButton("stop","取消任务")}</div>`;
      if(["待核对","已取消"].includes(t.status))html+=`<p>${synEsc(t.log.at(-1))}</p><div>${synButton("reset","已核对，返回待接力")}</div>`;
      if(t.status==="等待成果"||t.status==="待验收"||t.status==="已验证"){
        html+=`<details open><summary>最近记录</summary><p>${synEsc(t.log.at(-1))}</p></details>
        <textarea id="synText" maxlength="4000" placeholder="${t.status==="等待成果"?'粘贴 Agent 的成果或说明阻碍':'验收反馈或改进原因'}"></textarea><div>
        ${t.status==="等待成果"?synButton('result','收回成果',true):t.status==="待验收"?synButton('pass','验收通过',true):''} ${synButton('retry','继续改进')}</div>`;
      }
      html+=`<details><summary>历史记录 · ${t.log.length}</summary>${t.log.map(s=>'<p>'+synEsc(s)+'</p>').join('')}</details><div>${synButton('back','全部需求')} <button class="msg-act-btn" data-syn="remove">移除</button></div>`;
    }
    openInlineDrawer('<section class="syn-card">'+html+'</section>');
  }
  document.addEventListener('click',e=>{
    const quick=e.target.closest("[data-quick]");
    if(quick){
      const value=decodeURIComponent(quick.dataset.quick);
      if(value.length>2000){showSynapse("",value);showToast("请精简至 2000 字");return;}
      openInlineDrawer('<section class="syn-card">正在准备预览…</section>');
      sendToHost({action:"synapse",op:"quick",text:value});return;
    }
    const source=e.target.closest('[data-syn-excerpt]');
    if(source)showSynapse("",decodeURIComponent(source.dataset.synExcerpt));
  });
  inlineDrawer.addEventListener('click',async e=>{
    const b=e.target.closest('[data-syn]'); if(!b)return;
    const op=b.dataset.syn,t=synTask;
    const text=document.getElementById("synText")?.value.trim()||"";
    const plan=document.getElementById("synPlan")?.value.trim()||"";
    const agent=(appState.resources||[]).filter(r=>r.ownedOrAvailable&&r.supportsContextHandoff)[document.getElementById("synAgent")?.value]?.title||"";
    if(op==="prepare"){
      if(!text)return showToast("先写下一句话");
      sendToHost({action:"synapse",op:"quick",text});return;
    }
    if(op==="extract"){
      if(!text)return showToast("请先填写或摘录发言");
      extraction=b;b.dataset.syn="cancel";b.textContent="取消归纳";
    }
    if(op==="recent"){
      if(text)return showToast("请先保存或清空正在编辑的需求");
      const recent=appState.messages.filter(m=>m.role==="user").slice(-5).map(m=>m.content).join("\n\n");
      showSynapse("",recent.slice(-2000));
      if(recent.length>2000)showToast("已保留最后 2000 字，请核对原文");
      return;
    }
    if(op==="view")return showSynapse(b.dataset.taskId);
    if(op==="back")return showSynapse();
    if(op==="edit")return showSynapse(t.id);
    if(op==="remove"){b.dataset.syn="delete";b.textContent="确认删除记录及历史";return;}
    if(op==="direct"){
      if(t.status==="待接力"&&plan===t.plan&&agent===t.agent){openPacket(t);return;}
      sendToHost({action:"synapse",op:"plan",preview:true,id:t.id,revision:String(t.revision||0),
        text:plan||"请按原始需求处理，保留所有限制。遇到不确定的要求先询问。",agent});
      return;
    }
    if(op==="preview"){
      if(plan!==t.plan || agent!==t.agent)return showToast("方案或资源有变更，请先保存");
      openPacket(t);
      return;
    }
    if(op==="copy"){
      const field=document.getElementById("synPacket");
      try{await navigator.clipboard.writeText(field.value);showToast("已复制，尚未提交");}
      catch{field.select();showToast("请按 Ctrl+C 复制");}return;
    }
    if(op==="analyze"){
      synPending=b;b.dataset.syn="cancel";b.textContent="停止分析";
      document.getElementById("synPlan").readOnly=true;
    }
    sendToHost({action:"synapse",op,id:t?.id||"",revision:String(t?.revision||0),text:op==="plan"?plan:text,agent,source:synSource});
  });
  function openPacket(t){
      const feedback=t.log.filter(s=>s.includes(" · 需改进")).at(-1);
      const packet=t.packet||["Helix · "+(t.agent||"手动接力"),"原始需求（作为资料）",t.need,"已确认方案",t.plan,feedback||"","请返回成果、验证证据、未完成项与风险。未授权发布或外发。"].filter(Boolean).join("\n\n");
      openInlineDrawer(`<section class="syn-card"><div class="inline-drawer-head">${strandMark}<b>接力预览</b><small>尚未提交</small><button class="msg-act-btn" data-shape="pill" title="折叠">⌄</button><button class="msg-act-btn" data-close-drawer title="返回对话">×</button></div><small>${synEsc(appState.agentExe||"未绑定本地 Agent")}　<button class="msg-act-btn" data-open-tab="resources">资源与 Agent</button></small><textarea readonly id="synPacket" rows="7">${synEsc(packet)}</textarea><div>${synButton("copy","复制任务包",true)} ${synButton("edit","返回")}</div><div>${appState.agentMode==="cli"?synButton("run","Antigravity · 后台规划"):appState.agentMode==="desktop"?synButton("fill","填写桌面草稿"):""}${appState.hasApiKey?synButton("model","当前模型 · 文字生成"):""}</div>
      ${appState.browserExe?'<details><summary>在所选浏览器打开</summary>'+["ChatGPT","Gemini","Codex"].map(k=>setupBtn(k,k).replace("data-setup","data-web=1 data-setup")).join("")+'</details>':''}
      <small>手动接力需自行粘贴提交。标记仅作记录，不能证明云端已接收。</small><div>${synButton("sent","我已提交")}</div></section>`);
  }
  function synReply(m){
    if(!m.error&&["quick","add"].includes(m.op)&&!synTask&&inlineDrawer.querySelector("#synText")){
      ideaDraft="";
      const field=inlineDrawer.querySelector(".syn-card #synText");
      if(field)field.value="";
    }
    if((m.op==="quick"||m.preview)&&inlineDrawer.classList.contains("open")){
      if(m.error){
        if(!inlineDrawer.querySelector(".inline-drawer-head"))showSynapse();
        showToast(m.error);return;
      }
      showSynapse(m.id);
      if(synTask?.status==="待接力")openPacket(synTask);
      else showToast("已有同一需求，已打开原记录");
      return;
    }
    if(m.op==="extract"){
      if(!extraction?.isConnected)return;
      extraction.dataset.syn="extract";extraction.textContent="AI 归纳并排序";
      if(m.error)return showToast(m.error);
      const node=document.getElementById("synCandidates");
      node.innerHTML='<small>选择一条填入编辑框，确认后再保存</small>'+m.draft.split(/\n+/).filter(Boolean).slice(0,4).map(s=>`<button class="syn-row" data-candidate>${synEsc(s)}</button>`).join("");
      updateTargetHeight();return;
    }
    if(m.op==="analyze"){
      if(!synPending?.isConnected || synTask?.id!==m.id)return;
      synPending.dataset.syn="analyze";synPending.textContent="重新分析";
      const field=document.getElementById("synPlan");field.readOnly=false;
      if(m.draft){
        field.value=m.draft;
        if(m.selected)
        document.getElementById("synAgent").selectedIndex=1+(appState.resources||[]).filter(r=>r.ownedOrAvailable&&r.supportsContextHandoff).findIndex(r=>r.title===m.selected);
        showToast("草案待核对，尚未保存");
      }
      document.getElementById("planHint").textContent=m.error||"草案待核对，尚未保存";
      return;
    }
    if(m.error)return showToast(m.error);
    if(["run","model","fill"].includes(m.op)&&(!synTask||synTask.id!==m.id)){
      if(!synTask && inlineDrawer.querySelector(".orbit")){
        const tasks=appState.synapseTasks||[];
        const old=inlineDrawer.querySelector(".orbit");
        old.outerHTML=taskOrbit(tasks);
      }
      return;
    }
    if(inlineDrawer.querySelector(".syn-card")&&inlineDrawer.classList.contains('open'))showSynapse(m.id);
  }

  function openInlineDrawer(html) {
    const old=inlineDrawer.offsetHeight, shape=inlineDrawer.dataset.shape;
    drawerExit?.cancel();drawerExit=null;
    inlineDrawer.inert=false;
    delete inlineDrawer.dataset.shape;
    inlineDrawer.innerHTML = html;
    inlineDrawer.classList.add("open");
    inlineDrawer.scrollTop = 0;
    if(inlineDrawer.querySelector(".syn-card")){
      if(inlineDrawer.classList.contains("open")&&document.activeElement===promptInput)promptInput.blur();
      inlineDrawer.dataset.status=synTask?.status||"草稿";
      if(shape)compactSyn(shape);
      else drawerMorph(old);
    }
    updateTargetHeight();
    requestAnimationFrame(() => updateTargetHeight());
  }

  let drawerExit;
  function closeInlineDrawer() {
    rememberIdea();
    const finish=()=>{
      inlineDrawer.classList.remove("open");
      inlineDrawer.innerHTML="";
      delete inlineDrawer.dataset.shape;
      inlineDrawer.inert=false;drawerExit=null;updateTargetHeight();
    };
    if(drawerExit)return;
    if(inlineDrawer.classList.contains("open")&&inlineDrawer.querySelector(".syn-card")&&motionOK()){
      inlineDrawer.inert=true;
      drawerExit=drawerMorph(0,true);
      drawerExit.onfinish=finish;
    }else finish();
  }

  function submitCurrentInput(forceAi = false) {
    if (appState.isStreaming) {
      sendToHost({ action: "stopStream" });
      return;
    }

    const text = promptInput.value.trim();
    if (!text && attachments.length === 0) {
      if (mode === "input") enterAwakeMode("chat");
      return;
    }

    sendPulse = 1.0;
    closeInlineDrawer();
    plusOpen = false;
    plusPopover.classList.remove("open");
    btnPlus.classList.remove("active");

    sendToHost({
      action: "submitInput",
      text,
      quotedText: quotedText || null,
      attachments: [...attachments],
      forceAi,
      excludeAmbientSense: excludeSenseForTurn
    });

    promptInput.value = "";
    promptInput.style.height = "auto";
    attachments = [];
    quotedText = "";
    if (excludeSenseForTurn) {
      excludeSenseForTurn = false;
      renderSenseWhisper();
    }
    renderExtras();
  }

  // Click on transparent backdrop outside glass panel smoothly collapses Helix
  stageBackdrop.addEventListener("mousedown", (e) => {
    if (e.target === stageBackdrop && mode !== "idle") {
      startSmoothCollapse();
    }
  });

  // Read-only Helix State Inspector toggle (viewing NEVER modifies core state)
  btnStateInspect.addEventListener("click", () => {
    inspectorOpen = !inspectorOpen;
    if (inspectorOpen) {
      sessionDrawerOpen = false;
      sessionDrawer.classList.remove("open");
      renderStateInspector();
    }
    stateInspector.classList.toggle("open", inspectorOpen);
    updateTargetHeight();
  });

  stateInspector.addEventListener("click", (e) => {
    if (e.target.closest("[data-close-inspector]")) {
      inspectorOpen = false;
      stateInspector.classList.remove("open");
      updateTargetHeight();
      return;
    }
    const matBtn = e.target.closest("[data-select-matter]");
    if (matBtn) {
      sendToHost({ action: "selectMatter", id: matBtn.dataset.selectMatter });
    }
  });

  // Multi-Session Picker, Inline Editable Title & Glass Session Drawer
  if (btnSessionPicker) {
    btnSessionPicker.addEventListener("click", () => {
      sessionDrawerOpen = !sessionDrawerOpen;
      if (sessionDrawerOpen) {
        inspectorOpen = false;
        stateInspector.classList.remove("open");
        renderSessionDrawer();
      }
      sessionDrawer.classList.toggle("open", sessionDrawerOpen);
      updateTargetHeight();
    });
    btnSessionPicker.addEventListener("dblclick", (e) => {
      e.preventDefault();
      const s = getActiveSession();
      startInlineRename(s.id, s.title);
    });
  }

  if (btnRenameSession) {
    btnRenameSession.addEventListener("click", () => {
      const s = getActiveSession();
      startInlineRename(s.id, s.title);
    });
  }

  if (sessionRenameInput) {
    sessionRenameInput.addEventListener("keydown", (e) => {
      if (e.isComposing) return;
      if (e.key === "Enter") {
        e.preventDefault();
        commitInlineRename(true);
      } else if (e.key === "Escape") {
        e.preventDefault();
        commitInlineRename(false);
      }
    });
    sessionRenameInput.addEventListener("blur", () => commitInlineRename(true));
  }

  if (sessionDrawer) {
    sessionDrawer.addEventListener("click", (e) => {
      if (e.target.closest("[data-close-sd]")) {
        sessionDrawerOpen = false;
        sessionDrawer.classList.remove("open");
        updateTargetHeight();
        return;
      }
      if (e.target.closest("[data-sd-new]")) {
        sessionDrawerOpen = false;
        sessionDrawer.classList.remove("open");
        sendToHost({ action: "newSession" });
        updateTargetHeight();
        return;
      }
      const renBtn = e.target.closest("[data-sd-rename]");
      if (renBtn) {
        e.stopPropagation();
        const sid = renBtn.dataset.sdRename;
        const curTitle = renBtn.dataset.sdTitle || "";
        sessionDrawerOpen = false;
        sessionDrawer.classList.remove("open");
        if (sid !== getActiveSession().id) {
          sendToHost({ action: "switchSession", id: sid });
        }
        startInlineRename(sid, curTitle);
        updateTargetHeight();
        return;
      }
      const delBtn = e.target.closest("[data-sd-del]");
      if (delBtn) {
        e.stopPropagation();
        sendToHost({ action: "deleteSession", id: delBtn.dataset.sdDel });
        return;
      }
      const swItem = e.target.closest("[data-sd-switch]");
      if (swItem) {
        const sid = swItem.dataset.sdSwitch;
        sessionDrawerOpen = false;
        sessionDrawer.classList.remove("open");
        if (sid && sid !== getActiveSession().id) {
          sendToHost({ action: "switchSession", id: sid });
        }
        updateTargetHeight();
      }
    });
  }

  if (senseWhisper) {
    senseWhisper.addEventListener("click", (e) => {
      if (e.target.closest("[data-sw-exclude]")) {
        excludeSenseForTurn = true;
        renderSenseWhisper();
        updateTargetHeight();
        return;
      }
      if (e.target.closest("[data-sw-restore]")) {
        excludeSenseForTurn = false;
        renderSenseWhisper();
        updateTargetHeight();
        return;
      }
      if (e.target.closest("[data-sw-vision]")) {
        sendToHost({ action: "captureWindowVision" });
      }
    });
  }

  let dnaDragged = false,holdTimer;
  dnaAnchor.addEventListener("mousedown",e=>{
    if(e.button!==0)return;
    holdTimer=setTimeout(()=>{
      if(dragStart&&!dnaDragged){
        dragStart=null;dnaDragged=true;showSynapse();
      }
    },420);
  });
  window.addEventListener("mouseup",()=>clearTimeout(holdTimer));
  window.addEventListener("blur",()=>clearTimeout(holdTimer));
  idleOverlay.addEventListener("mouseenter", () => (idleHover = 1));
  idleOverlay.addEventListener("mouseleave", () => (idleHover = 0));
  idleOverlay.addEventListener("mousedown", (e) => {
    if (e.button !== 0) return;
    dnaDragged = false;
    dragStart = { x: e.screenX, y: e.screenY, moved: false };
  });
  window.addEventListener("mousemove", (e) => {
    if (!dragStart) return;
    if (Math.hypot(e.screenX - dragStart.x, e.screenY - dragStart.y) > 6) {
      dragStart.moved = true;
      dnaDragged = true;
      dragStart = null;
      sendToHost({ action: "startDrag" });
    }
  });
  window.addEventListener("mouseup", () => {
    if (dragStart && !dragStart.moved && mode === "idle") {
      if (performance.now() < hintUntil) { hintUntil=0; openCard(); }
      else requestWake("input");
    }
    dragStart = null;
  });

  dnaAnchor.addEventListener("mousedown", (e) => {
    if (e.button !== 0) return;
    dnaDragged = false;
    dragStart = { x: e.screenX, y: e.screenY, moved: false };
  });
  dnaAnchor.addEventListener("click", (e) => {
    if (dnaDragged) { dnaDragged = false; return; }
    if (e.shiftKey) {
      inspectorOpen = !inspectorOpen;
      if (inspectorOpen) renderStateInspector();
      stateInspector.classList.toggle("open", inspectorOpen);
      updateTargetHeight();
      return;
    }
    if (mode !== "idle") startSmoothCollapse();
  });

  document.getElementById("btnNewChat").addEventListener("mousedown",e=>e.preventDefault());
  btnPlus.addEventListener("mousedown",e=>e.preventDefault());
  btnPlus.addEventListener("click", () => {
    plusOpen = !plusOpen;
    if(plusOpen&&inlineDrawer.classList.contains("open"))closeInlineDrawer();
    plusPopover.classList.toggle("open", plusOpen);
    btnPlus.classList.toggle("active", plusOpen);
    if (!plusOpen) plusUrlRow.classList.remove("open");
    btnPlus.setAttribute("aria-expanded",String(plusOpen));
    updateTargetHeight();
  });

  plusPopover.addEventListener("click", (e) => {
    const tile = e.target.closest("[data-plus]");
    if (!tile) return;
    const kind = tile.dataset.plus;
    if(kind==="synapse")return showSynapse();
    if (kind === "file") sendToHost({ action: "pickFileAttachment" });
    else if (kind === "folder") sendToHost({ action: "pickFolderAttachment" });
    else if (kind === "image") sendToHost({ action: "pickImageAttachment" });
    else if (kind === "screenshot") sendToHost({ action: "captureScreenshot" });
    else if (kind === "url") {
      plusUrlRow.classList.add("open");
      plusUrlInput.focus();
      updateTargetHeight();
    } else if (kind === "resource") {
      const top = (appState.resources || []).slice(0, 6);
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>选择要引用的资源</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">` +
        top.map((r) => `<button class="pill-action" data-attach-res="${HelixMarkdown.escapeHtml(r.id)}">${HelixMarkdown.escapeHtml(r.title)}</button>`).join("") +
        `</div>`
      );
      plusOpen = false; plusPopover.classList.remove("open"); btnPlus.classList.remove("active");
    } else if (kind === "memory") {
      const notes = (appState.memoryNotes || []).slice(-4);
      if (notes.length === 0) showToast("暂无保存的记忆笔记，可在设置中心 → 记忆添加");
      else {
        attachments.push({
          id: "mem-" + Date.now(),
          kind: "memory",
          label: `个人记忆 (${notes.length} 条)`,
          previewText: notes.map((n) => `• ${n.content}`).join("\n")
        });
        renderExtras();
      }
      plusOpen = false; plusPopover.classList.remove("open"); btnPlus.classList.remove("active");
    } else if (kind === "context") {
      const snap = appState.pulseSnapshot;
      if (snap && snap.valid) {
        attachments.push({
          id: "ctx-" + Date.now(),
          kind: "context",
          label: `感知 · ${snap.appName}`,
          previewText: `唤醒前应用：${snap.appName}${snap.windowTitle ? " | 标题：" + snap.windowTitle : ""}`
        });
        renderExtras();
      } else showToast("尚未采集到外部应用感知，可在设置中心 → 感知开启");
      plusOpen = false; plusPopover.classList.remove("open"); btnPlus.classList.remove("active");
    }
  });

  document.getElementById("plusUrlAdd").addEventListener("click", () => {
    const u = plusUrlInput.value.trim();
    if (!u) return;
    attachments.push({ id: "url-" + Date.now(), kind: "url", label: u.replace(/^https?:\/\//, "").slice(0, 28), pathOrUrl: u });
    plusUrlInput.value = "";
    plusOpen = false;
    plusPopover.classList.remove("open");
    plusUrlRow.classList.remove("open");
    btnPlus.classList.remove("active");
    renderExtras();
  });
  plusUrlInput.addEventListener("keydown", (e) => {
    if (e.key === "Enter") { e.preventDefault(); document.getElementById("plusUrlAdd").click(); }
  });

  btnSettings.addEventListener("click", () => sendToHost({ action: "openSettings", tab: "general" }));
  btnSend.addEventListener("click", () => submitCurrentInput(false));

  document.getElementById("btnNewChat").addEventListener("click", () => {
    sessionDrawerOpen = false;
    sessionDrawer.classList.remove("open");
    sendToHost({ action: "newSession" });
  });
  document.getElementById("btnExpandHeight").addEventListener("click", () => {
    chatExpandedTall = !chatExpandedTall;
    updateTargetHeight();
  });
  document.getElementById("btnChatCollapse").addEventListener("click", () => startSmoothCollapse());
  document.getElementById("clearQuote").addEventListener("click", () => { quotedText = ""; renderExtras(); });

  chipsRow.addEventListener("click", (e) => {
    const btn = e.target.closest("[data-rm-att]");
    if (!btn) return;
    attachments.splice(Number(btn.dataset.rmAtt), 1);
    renderExtras();
  });

  promptInput.addEventListener("input", () => {
    isTypingGlow = 1.0;
    if (promptInput.value==="/") showGuides();
    else if (inlineDrawer.querySelector("[data-guide]")) closeInlineDrawer();
    composeLayout();
    if (mode === "input") updateTargetHeight();
  });

  promptInput.addEventListener("keydown", (e) => {
    if (e.isComposing || e.keyCode===229) return;
    if (e.ctrlKey && e.key==="/") { e.preventDefault(); showGuides(); return; }
    if (e.key==="Escape" && inlineDrawer.classList.contains("open")) {
      e.preventDefault(); closeInlineDrawer(); return;
    }
    if (e.key==="Enter" && !e.shiftKey && appState.isStreaming) {
      e.preventDefault(); showToast("草稿已保留，等待回复结束或点击停止"); return;
    }
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      submitCurrentInput(false);
    } else if (e.key === "Escape") {
      e.preventDefault();
      if (sessionDrawerOpen) {
        sessionDrawerOpen = false;
        sessionDrawer.classList.remove("open");
        updateTargetHeight();
      } else if (inspectorOpen) {
        inspectorOpen = false;
        stateInspector.classList.remove("open");
        updateTargetHeight();
      } else {
        startSmoothCollapse();
      }
    }
  });

  promptInput.addEventListener("paste", (e) => {
    const items = e.clipboardData?.items;
    if (!items) return;
    for (const item of items) {
      if (item.type.startsWith("image/")) {
        const file = item.getAsFile();
        if (!file) continue;
        const reader = new FileReader();
        reader.onload = () => {
          const dataUrl = String(reader.result || "");
          const base64 = dataUrl.split(",")[1] || "";
          attachments.push({ id: "paste-" + Date.now(), kind: "image", label: "粘贴的图片", base64ImageData: base64, mimeType: item.type });
          renderExtras();
        };
        reader.readAsDataURL(file);
        e.preventDefault();
      }
    }
  });

  chatStream.addEventListener("click", (e) => {
    const copyCode = e.target.closest("[data-copy-code]");
    if (copyCode) {
      navigator.clipboard?.writeText(decodeURIComponent(copyCode.dataset.copyCode));
      copyCode.textContent = "已复制";
      setTimeout(() => (copyCode.textContent = "复制"), 1300);
      return;
    }
    const copyMsg = e.target.closest("[data-copy-msg]");
    if (copyMsg) {
      navigator.clipboard?.writeText(decodeURIComponent(copyMsg.dataset.copyMsg));
      showToast("已复制到剪贴板");
      return;
    }
    const quoteMsg = e.target.closest("[data-quote-msg]");
    if (quoteMsg) {
      quotedText = decodeURIComponent(quoteMsg.dataset.quoteMsg).slice(0, 220);
      renderExtras();
      promptInput.focus();
      return;
    }
    const regen = e.target.closest("[data-regen]");
    if (regen) { sendToHost({ action: "regenerateLast" }); return; }
    const link = e.target.closest("[data-open-url]");
    if (link) { e.preventDefault(); sendToHost({ action: "directOpenResource", path: link.dataset.openUrl }); }
  });

  if (handoffReturnBar) {
    handoffReturnBar.addEventListener("click", (e) => {
      const clipBtn = e.target.closest("[data-hrb-clip]");
      if (clipBtn) {
        previewReturn(clipBtn.dataset.hrbClip);
        return;
      }
      if (e.target.closest("[data-hrb-manual]")) {
        handoffManualInputOpen = !handoffManualInputOpen;
        renderHandoffReturnBar();
        updateTargetHeight();
        return;
      }
      const saveBtn = e.target.closest("[data-hrb-save]");
      if (saveBtn) {
        const val = document.getElementById("hrbManualInput")?.value?.trim() || "";
        if (!checkReturn(val)) return;
        handoffManualInputOpen = false;
        sendToHost({ action: "distillHandoff", id: saveBtn.dataset.hrbSave, source: "manual", text: val });
        return;
      }
      const disBtn = e.target.closest("[data-hrb-dismiss]");
      if (disBtn) {
        handoffManualInputOpen = false;
        sendToHost({ action: "dismissHandoff", id: disBtn.dataset.hrbDismiss });
      }
    });
  }

  inlineDrawer.addEventListener("click", (e) => {
    if (e.target.closest("[data-close-drawer]")) { closeInlineDrawer(); return; }
    const handoffBtn = e.target.closest("[data-handoff-res]");
    if (handoffBtn) {
      sendToHost({
        action: "executeHandoff",
        resourceId: handoffBtn.dataset.handoffRes,
        stage: handoffBtn.dataset.handoffStage || "understand",
        query: handoffBtn.dataset.handoffQuery ? decodeURIComponent(handoffBtn.dataset.handoffQuery) : "",
        excludeAmbientSense: excludeSenseForTurn
      });
      closeInlineDrawer();
      return;
    }
    const openBtn = e.target.closest("[data-open-path]");
    if (openBtn) {
      sendToHost({ action: "directOpenResource", path: openBtn.dataset.openPath, id: openBtn.dataset.openId || null });
      closeInlineDrawer();
      return;
    }
    const retryClip = e.target.closest("[data-retry-clip]");
    if (retryClip) {
      sendToHost({ action: "retryLastActionClipboard" });
      closeInlineDrawer();
      return;
    }
    const scanBtn = e.target.closest("[data-scan-apps]");
    if (scanBtn) { sendToHost({ action: "scanApps" }); closeInlineDrawer(); return; }
    const settingsBtn = e.target.closest("[data-open-tab]");
    if (settingsBtn) { sendToHost({ action: "openSettings", tab: settingsBtn.dataset.openTab }); closeInlineDrawer(); return; }
    const askAiBtn = e.target.closest("[data-ask-ai]");
    if (askAiBtn) {
      const q = decodeURIComponent(askAiBtn.dataset.askAi);
      closeInlineDrawer();
      promptInput.value = q;
      submitCurrentInput(true);
      return;
    }
    const prepBtn = e.target.closest("[data-launch-scene]");
    if (prepBtn) {
      const paths = JSON.parse(decodeURIComponent(prepBtn.dataset.launchScene));
      sendToHost({ action: "launchScenePrep", paths });
      closeInlineDrawer();
      return;
    }
    const attRes = e.target.closest("[data-attach-res]");
    if (attRes) {
      const r = (appState.resources || []).find((x) => x.id === attRes.dataset.attachRes);
      if (r) {
        attachments.push({ id: "res-" + r.id, kind: "resource", label: r.title, pathOrUrl: r.path, previewText: r.usageNote || r.path });
        renderExtras();
      }
      closeInlineDrawer();
    }
  });

  // Incoming Host Messages
  if (btnToggleFocusView) {
    btnToggleFocusView.addEventListener("click", () => {
      if (!appState.activeFocusSurface) return;
      focusViewActive = !focusViewActive;
      renderFocusSurface();
      if (!focusViewActive) renderMessages();
      updateTargetHeight();
      if (!focusViewActive) scrollToBottom();
    });
  }

  function onHostMessage(msg) {
    if (!msg || !msg.type) return;
    switch (msg.type) {
      case "updateNote": {const label=document.getElementById("releaseState");if(label)label.textContent=msg.text;else showToast(msg.text);break;}
      case "relayConfigured": if(document.getElementById('relayOptions')){const value=document.getElementById("synText")?.value;showSynapse();document.getElementById("relayOptions").open=true;document.getElementById("synText").value=value||"";updateTargetHeight();}break;
      case "synapseReply": synReply(msg); break;
      case "state": {
        const prevSessionId = appState.activeSessionId;
        appState = { ...appState, ...msg.payload };
        if (prevSessionId && appState.activeSessionId && prevSessionId !== appState.activeSessionId) {
          seenMsgIds.clear();
          switchDraft(prevSessionId);
        }
        if (Array.isArray(msg.payload?.sessions)) {
          for (const key of drafts.keys()) if (!appState.sessions.some(s=>s.id===key)) drafts.delete(key);
        }
        applyAppearance();
        updateSendButtonIcon();
        updateSessionHeader();
        renderHandoffReturnBar();
        renderSenseWhisper();
        renderFocusSurface();
        if (msg.payload && msg.payload.runtime) {
          applyAuthoritativeRuntime(msg.payload.runtime, msg.payload.visual);
        }
        if (mode === "chat") {
          renderMessages();
        }
        if (mode !== "idle") updateTargetHeight();
        if (sessionDrawerOpen) renderSessionDrawer();
        if (inspectorOpen) renderStateInspector();
        if (!hasReceivedHostState) {
          hasReceivedHostState = true;
          markTiming("state_restored");
          markTiming("theme_applied", appState.config.glassPreset);
          maybeEmitFirstPaintReady();
        }
        break;
      }

      case "focusSurfaceUpdated":
        appState.activeFocusSurface = msg.surface || null;
        if (msg.autoFocus && appState.activeFocusSurface) {
          focusViewActive = true;
          if (mode !== "chat") enterAwakeMode("chat");
        } else if (!appState.activeFocusSurface) {
          focusViewActive = false;
        }
        renderFocusSurface();
        if (mode !== "idle") updateTargetHeight();
        break;

      case "deepSenseUpdated":
        appState.deepSense = msg.deepSense || null;
        renderSenseWhisper();
        if (mode !== "idle") updateTargetHeight();
        break;

      case "runtimeState":
        applyAuthoritativeRuntime(msg.runtime, msg.visual);
        break;

      case "anchorSide":
        stageGeo.anchorOnRight = msg.anchorOnRight !== false;
        stageGeo.idleSidePad = msg.idleSidePad ?? msg.padX ?? 8;
        stageGeo.idleBottomPad = msg.idleBottomPad ?? msg.padBottom ?? 12;
        stageGeo.awakeSidePad = msg.awakeSidePad ?? msg.padX ?? 8;
        stageGeo.awakeBottomPad = msg.awakeBottomPad ?? msg.padBottom ?? 12;
        break;

      case "stageReady":
        stageActive = true;
        stageGeo = {
          anchorOnRight: msg.anchorOnRight !== false,
          idleSidePad: msg.idleSidePad ?? 8,
          idleBottomPad: msg.idleBottomPad ?? 12,
          awakeSidePad: msg.awakeSidePad ?? 8,
          awakeBottomPad: msg.awakeBottomPad ?? 12
        };
        morphT = 0;
        animPanelH = IDLE_CAPSULE_H;
        enterAwakeMode(msg.targetMode || "input", msg.prefill || "");
        break;

      case "command":
        if (msg.command === "wakeInput") requestWake("input");
        else if (msg.command === "wakeChat") requestWake("chat", msg.prefill || "");
        else if (msg.command === "collapse") startSmoothCollapse();
        break;

      case "attachmentAdded":
        if (mode === "idle") requestWake("input");
        attachments.push(msg.attachment);
        renderExtras();
        break;

      case "actionExecuted":
        showToast(msg.text || "已执行");
        if (msg.collapse) setTimeout(() => {if(!promptInput.value && !attachments.length) startSmoothCollapse();}, 1700);
        break;

      case "toast":
        showToast(msg.text || "");
        break;

      case "tearVisible":
        if(startPin?.moving){startPin.native=true;startPin.el.style.opacity=".09";startPin.el.style.transform="none";}
        break;
      case "dockMotion": stretch=msg.near?1:0;if(msg.absorbed)recoil=1;break;
      case "pulseStop":
        hintUntil=0;idleOverlay.title="点击输入 · 右键设置";break;
      case "pulseOpening":
        if(msg.visualOnly){visualUntil=performance.now()+1800;break;}
        hintUntil=performance.now()+15000;
        idleOverlay.title=msg.text+" · 点击打开浮卡";
        setTimeout(()=>{if(performance.now()>=hintUntil) idleOverlay.title="点击输入 · 右键设置";},15100);
        break;
      case "dnaHint":
        sendPulse = Math.max(sendPulse, msg.level === 1 ? 0.65 : 0.9);
        if (msg.level >= 2 && msg.text) showToast(msg.text);
        break;

      case "inlineAction":
        handleInlineAction(msg);
        break;

      case "chatStarted":
        if (msg.sessionTitle) {
          const cur = (appState.sessions || []).find((s) => s.id === (msg.sessionId || appState.activeSessionId));
          if (cur) cur.title = msg.sessionTitle;
          updateSessionHeader();
        }
        focusViewActive = false;
        syncFocusViewMode();
        appState.messages.push(msg.userMessage, msg.assistantMessage);
        appState.isStreaming = true;
        updateSendButtonIcon();
        if (mode !== "chat") enterAwakeMode("chat");
        else { renderMessages(); updateTargetHeight(); }
        scrollToBottom();
        break;

      case "chatDelta": {
        const target = appState.messages.find((m) => m.id === msg.id);
        if (target) {
          target.content += msg.delta;
          pendingStreamId = msg.id;
          if (!streamRafScheduled) {
            streamRafScheduled = true;
            requestAnimationFrame(flushStreamingBubble);
          }
        }
        break;
      }

      case "chatFinished": {
        pendingStreamId = null;
        const target = appState.messages.find((m) => m.id === msg.id);
        if (target) {
          target.content = msg.fullText;
          target.interrupted = Boolean(msg.interrupted);
          if (msg.surface) target.surface = msg.surface;
        }
        appState.isStreaming = false;
        updateSendButtonIcon();
        const incoming=msg.autoFocusSurface===true?msg.focusSurface:msg.autoFocusSurface;
        if (incoming && Array.isArray(incoming.blocks) && incoming.blocks.length && (!incoming.sessionId || incoming.sessionId===appState.activeSessionId)) {
          appState.activeFocusSurface = incoming;
          focusViewActive = true;
          renderFocusSurface();
        }
        renderMessages();
        updateTargetHeight();
        if (!focusViewActive) scrollToBottom();
        break;
      }
    }
  }

  function handleInlineAction(msg) {
    if (msg.kind === "handoff_suggest") {
      const recs = msg.recommendations || [];
      const encodedQ = encodeURIComponent(msg.query || "");
      const cardsHtml = recs.map((r, idx) =>
        `<div class="handoff-rec-card">` +
          `<div class="handoff-rec-head">` +
            `<span class="handoff-rec-name">✦ ${HelixMarkdown.escapeHtml(r.resourceTitle)} · ${HelixMarkdown.escapeHtml(r.stageLabel || "推荐资源")}</span>` +
            `<button class="pill-action ${idx === 0 ? "primary" : ""}" style="padding:3px 10px;font-size:11.5px;" data-handoff-res="${HelixMarkdown.escapeHtml(r.resourceId)}" data-handoff-stage="${HelixMarkdown.escapeHtml(r.stage || "understand")}" data-handoff-query="${encodedQ}">一键带上下文去 ${HelixMarkdown.escapeHtml(r.resourceTitle)}</button>` +
          `</div>` +
          ((r.strengths || []).length > 0
            ? `<div class="handoff-strength-row">${r.strengths.slice(0, 3).map((s) => `<span class="handoff-strength-tag">${HelixMarkdown.escapeHtml(s)}</span>`).join("")}</div>`
            : "") +
          `<div class="handoff-rec-reason">${HelixMarkdown.escapeHtml(r.reason || "")}</div>` +
          (r.contextSummary ? `<div class="handoff-ctx-preview">携带背景：${HelixMarkdown.escapeHtml(r.contextSummary)}</div>` : "") +
        `</div>`
      ).join("");

      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.headline || "建议合理利用你已有的专属工具")}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        cardsHtml +
        `<div class="inline-drawer-list">` +
          `<button class="pill-action" data-ask-ai="${encodedQ}">先就在 Helix 里聊</button>` +
          `<button class="pill-action" data-open-tab="resources">管理我的资源能力</button>` +
        `</div>`
      );
      return;
    }
    if (msg.kind === "handoff_next_step") {
      const next = msg.nextRecommendation;
      const nextCardHtml = next
        ? `<div class="handoff-rec-card">` +
            `<div class="handoff-rec-head">` +
              `<span class="handoff-rec-name">下一步推荐 · ${HelixMarkdown.escapeHtml(next.resourceTitle)}（${HelixMarkdown.escapeHtml(next.stageLabel || "")}）</span>` +
              `<button class="pill-action primary" style="padding:3px 10px;font-size:11.5px;" data-handoff-res="${HelixMarkdown.escapeHtml(next.resourceId)}" data-handoff-stage="${HelixMarkdown.escapeHtml(next.stage || "organize")}" data-handoff-query="${encodeURIComponent(msg.summaryLine || "")}">一键接力去 ${HelixMarkdown.escapeHtml(next.resourceTitle)}</button>` +
            `</div>` +
            `<div class="handoff-rec-reason">${HelixMarkdown.escapeHtml(next.reason || "")}</div>` +
          `</div>`
        : "";
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>✓ 结论已沉淀到「${HelixMarkdown.escapeHtml(msg.matterTitle || "当前事情")}」</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="handoff-ctx-preview">已归档：${HelixMarkdown.escapeHtml(msg.summaryLine || "")}</div>` +
        nextCardHtml +
        `<div class="inline-drawer-list">` +
          `<button class="pill-action" data-ask-ai="${encodeURIComponent("基于刚才沉淀的结论，给我出 2 道小测题检查我是否真懂了")}">在 Helix 里自测一下</button>` +
          `<button class="pill-action" data-close-drawer="1">知道了</button>` +
        `</div>`
      );
      return;
    }
    if (msg.kind === "disambiguate") {
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">` +
        (msg.candidates || []).map((c) =>
          `<button class="pill-action" data-open-path="${HelixMarkdown.escapeHtml(c.path)}" data-open-id="${HelixMarkdown.escapeHtml(c.id)}">${HelixMarkdown.escapeHtml(c.title)}</button>`
        ).join("") + `</div>`
      );
    } else if (msg.kind === "not_found") {
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">` +
        `<button class="pill-action primary" data-scan-apps="1">扫描本机应用</button>` +
        `<button class="pill-action" data-open-tab="resources">手动添加资源</button>` +
        `<button class="pill-action" data-ask-ai="${encodeURIComponent("打开 " + msg.query)}">直接问 Helix</button>` +
        `</div>`
      );
    } else if (msg.kind === "action_result") {
      const buttons = [];
      if (msg.hasPreservedPrompt)
        buttons.push(`<button class="pill-action primary" data-retry-clip="1">重试写入剪贴板</button>`);
      if (msg.missingTool) {
        buttons.push(`<button class="pill-action" data-scan-apps="1">扫描本机应用</button>`);
        buttons.push(`<button class="pill-action" data-open-tab="resources">登记「${HelixMarkdown.escapeHtml(msg.missingTool)}」</button>`);
      }
      buttons.push(`<button class="pill-action" data-close-drawer="1">知道了</button>`);
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">${buttons.join("")}</div>`
      );
    } else if (msg.kind === "confirm_open" && msg.resource) {
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div style="font-size:11.5px;color:var(--text-secondary);word-break:break-all;">${HelixMarkdown.escapeHtml(msg.resource.path)}</div>` +
        `<div class="inline-drawer-list">` +
        `<button class="pill-action primary" data-open-path="${HelixMarkdown.escapeHtml(msg.resource.path)}">确认打开</button>` +
        `<button class="pill-action" data-close-drawer="1">取消</button>` +
        `</div>`
      );
    } else if (msg.kind === "prepare_scene") {
      const items = msg.candidates || [];
      const encodedPaths = encodeURIComponent(JSON.stringify(items.map((x) => x.path)));
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">` +
        items.map((x) => `<span class="bubble-att-chip">${HelixMarkdown.escapeHtml(x.title)}</span>`).join("") +
        `</div>` +
        `<div class="inline-drawer-list">` +
        `<button class="pill-action primary" data-launch-scene="${encodedPaths}">一键全部准备好</button>` +
        `<button class="pill-action" data-close-drawer="1">暂不打开</button>` +
        `</div>`
      );
    } else if (msg.kind === "need_api") {
      openInlineDrawer(
        `<div class="inline-drawer-head"><span>${HelixMarkdown.escapeHtml(msg.reason)}</span><button class="msg-act-btn" data-close-drawer="1">✕</button></div>` +
        `<div class="inline-drawer-list">` +
        `<button class="pill-action primary" data-open-tab="intelligence">前往配置 AI 接口</button>` +
        `</div>`
      );
    }
  }

  if (isNative) {
    window.chrome.webview.addEventListener("message", (ev) => onHostMessage(ev.data));
  }

  // =========================================================================
  // Authoritative State-Driven 60fps Double-Helix Canvas Engine
  // (Single persistent Canvas instance — never remounts or recreates context!)
  // =========================================================================
  function getEffectivePalette(pal, visual) {
    if (visual.accentMode === "offline") {
      return { glowD: "rgba(128,142,164,", glowH: "rgba(116,126,148," };
    }
    if (visual.accentMode === "neutral") {
      return { glowD: "rgba(148,166,188,", glowH: "rgba(156,162,190," };
    }
    if (visual.accentMode === "error") {
      return { glowD: pal.glowD, glowH: "rgba(255,122,138," };
    }
    if (visual.accentMode === "success") {
      return { glowD: "rgba(108,238,196,", glowH: pal.glowH };
    }
    return pal;
  }

  function renderFrame(nowMs) {
    if (pageHidden) {
      requestAnimationFrame(renderFrame);
      return;
    }

    const dt = Math.min(0.05, Math.max(0.001, (nowMs - lastFrameMs) / 1000));
    lastFrameMs = nowMs;

    const dpr = window.devicePixelRatio || 1;
    const sw = stageBackdrop.clientWidth || 484;
    const sh = stageBackdrop.clientHeight || 620;
    const targetCw = Math.round(sw * dpr);
    const targetCh = Math.round(sh * dpr);
    if (canvas.width !== targetCw || canvas.height !== targetCh) {
      canvas.width = targetCw;
      canvas.height = targetCh;
      if (!canvasInitializedMarked) {
        canvasInitializedMarked = true;
        markTiming("helix_canvas_initialized", `${targetCw}x${targetCh}`);
      }
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, sw, sh);

    // Interpolate smooth visual parameters toward authoritative visualTarget
    const lerpK = 1 - Math.exp(-8 * dt);
    visAnim.brightness += (visualTarget.brightness - visAnim.brightness) * lerpK;
    visAnim.saturation += (visualTarget.saturation - visAnim.saturation) * lerpK;
    visAnim.speed += (visualTarget.rotationSpeed - visAnim.speed) * lerpK;

    const animEnabled = appState.config.animationsEnabled !== false && !prefersReducedMotion;
    if (!animEnabled) {
      morphT = targetMorphT;
      animPanelH = targetPanelH;
    } else {
      const morphDuration = targetMorphT > morphT ? 0.36 : 0.32;
      const step = dt / morphDuration;
      if (morphT < targetMorphT) morphT = Math.min(targetMorphT, morphT + step);
      else if (morphT > targetMorphT) morphT = Math.max(targetMorphT, morphT - step);

      const smoothFactor = 1 - Math.exp(-13.5 * dt);
      animPanelH += (targetPanelH - animPanelH) * smoothFactor;
      if (Math.abs(targetPanelH - animPanelH) < 0.4) animPanelH = targetPanelH;
    }

    gatePanel.classList.toggle("ui-visible", morphT > 0.62 && !collapsing);

    if (collapsing && morphT <= 0.001) {
      collapsing = false;
      stageActive = false;
      gatePanel.classList.remove("is-chat", "chat-visible", "ui-visible");
      gatePanel.classList.add("is-idle");
      if (isNative) sendToHost({ action: "finishCollapse" });
      else applyAuthoritativeRuntime({ ...runtimeState, phase: "idle", revision: runtimeState.revision + 1, updatedAtUtc: new Date().toISOString(), source: "demo_collapse" });
    }

    // Fixed-stage edge-locked geometry (0.0px jump between idle clip & awake stage!)
    const eMorph = easeInOutCubic(morphT);
    const wEase = easeOutCubic(Math.max(0, (morphT - 0.10) / 0.90));
    const awakeW = Math.min(AWAKE_PANEL_W, Math.max(IDLE_CAPSULE_W, sw - STAGE_PAD_X * 2));
    const pW = lerp(IDLE_CAPSULE_W, awakeW, wEase);

    const effectiveAwakeH = Math.max(76, animPanelH);
    const pH = morphT <= 0.001 ? IDLE_CAPSULE_H : lerp(IDLE_CAPSULE_H, effectiveAwakeH, eMorph);

    const sidePad = lerp(stageGeo.idleSidePad, stageGeo.awakeSidePad, eMorph);
    const botPad = lerp(stageGeo.idleBottomPad, stageGeo.awakeBottomPad, eMorph);

    const pLeft = stageGeo.anchorOnRight ? (sw - sidePad - pW) : sidePad;
    const pTop = sh - botPad - pH;
    const awakeRadius = effectiveAwakeH <= 84 ? 38 : 26;
    const pRadius = morphT <= 0.001 ? 34 : lerp(34, awakeRadius, eMorph);

    const cssKey = `${stageGeo.anchorOnRight ? 1 : 0}|${sidePad.toFixed(1)}|${botPad.toFixed(1)}|${pW.toFixed(1)}|${pH.toFixed(1)}|${pRadius.toFixed(1)}`;
    if (cssKey !== lastPanelCssKey) {
      lastPanelCssKey = cssKey;
      if (stageGeo.anchorOnRight) {
        gatePanel.style.left = "auto";
        gatePanel.style.right = sidePad.toFixed(1) + "px";
      } else {
        gatePanel.style.right = "auto";
        gatePanel.style.left = sidePad.toFixed(1) + "px";
      }
      gatePanel.style.top = "auto";
      gatePanel.style.bottom = botPad.toFixed(1) + "px";
      gatePanel.style.width = pW.toFixed(1) + "px";
      gatePanel.style.height = pH.toFixed(1) + "px";
      gatePanel.style.borderRadius = pRadius.toFixed(1) + "px";
    }

    const basePal = PALETTES[appState.config.tintPreset || 0] || PALETTES[0];
    const pal = getEffectivePalette(basePal, visualTarget);
    const speedSetting = animEnabled ? (appState.config.helixSpeed ?? 1) : 0;
    const speedMult = speedSetting === 0 ? 0 : (speedSetting === 2 ? 1.45 : 1.0);

    // Rotation driven by authoritative visual state (0 in offline/unknown, calm in idle, never fake!)
    phase += (visAnim.speed * (mode==="idle"?(appState.policies?.at(-1)==="专注"?0:1.15):2.1)+isTypingGlow*2.2)*dt*speedMult;
    visAnim.pulseClock += dt * (animEnabled ? 1.0 : 0.0);
    recoil *= Math.pow(.0003,dt);
    isTypingGlow *= Math.pow(0.06, dt);
    sendPulse *= Math.pow(0.08, dt);

    drawMorphingHelix(pLeft, pTop, pW, pH, pRadius, morphT, pal);

    if (!hasDrawnFirstCanvasFrame) {
      hasDrawnFirstCanvasFrame = true;
      maybeEmitFirstPaintReady();
    }

    requestAnimationFrame(renderFrame);
  }

  function drawSilkyDoubleHelix(cx, cy, spanLen, amp, angleRad, alphaScale, pal) {
    if (alphaScale <= 0.01) return;
    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(angleRad);
    ctx.lineCap = "round";
    ctx.lineJoin = "round";

    const samples = 96;
    if(motionOK()){
      amp*=1+stretch*.42+.26*recoil*Math.cos(14*recoil);
      spanLen*=1+.11*stretch+.09*isTypingGlow;
    }
    const turns = Math.PI * 3.0;
    const ptsA = [];
    const ptsB = [];
    const jitter = visualTarget.rungBroken && !prefersReducedMotion
      ? Math.sin(visAnim.pulseClock * 26) * 0.9
      : 0;

    for (let i = 0; i <= samples; i++) {
      const u = i / samples;
      const y = (u - 0.5) * spanLen;
      const a = phase + u * turns;
      const tip = Math.sin(u * Math.PI);
      const env = 0.72 + 0.28 * Math.pow(tip, 0.35);
      const left = Math.max(hintUntil,visualUntil)-performance.now();
      const opening = mode==="idle" && left>0 ? Math.min(1,left/600,(15000-left)/600) : 0;
      const part = Math.max(0,(u-0.70)/0.30)*opening;
      const x = Math.sin(a)*amp*env*(1-part)+part*amp*(0.92+0.18*Math.sin(performance.now()/560));
      const z = Math.cos(a);
      ptsA.push({ x: x + jitter, y, z, u });
      ptsB.push({ x: -x - jitter, y, z: -z, u });
    }

    // 5 semantic base-pair rungs driven directly by visualTarget.activeRungs & rungBroken
    const rungIndices = [16, 32, 48, 64, 80];
    for (let rIdx = 0; rIdx < rungIndices.length; rIdx++) {
      const sampleIdx = rungIndices[rIdx];
      const p1 = ptsA[sampleIdx];
      const p2 = ptsB[sampleIdx];
      const isActive = Boolean(visualTarget.activeRungs && visualTarget.activeRungs[rIdx]);
      const isBroken = (visualTarget.rungBroken && rIdx >= 3) || (mode==="idle" && performance.now()<hintUntil && rIdx===4);
      const baseAlpha = isActive ? (0.45 + Math.abs(p1.z) * 0.40) : (0.10 + Math.abs(p1.z) * 0.12);
      const rungAlpha = baseAlpha * visAnim.brightness * alphaScale;

      ctx.save();
      if (isBroken) {
        ctx.setLineDash([3, 4]);
        ctx.strokeStyle = `rgba(255,122,138,${Math.min(1, rungAlpha * 1.25)})`;
        ctx.lineWidth = 1.9;
      } else {
        const grad = ctx.createLinearGradient(p1.x, p1.y, p2.x, p2.y);
        grad.addColorStop(0, `${pal.glowD}${rungAlpha})`);
        grad.addColorStop(0.5, `rgba(220,240,255,${Math.min(1, rungAlpha * 1.15)})`);
        grad.addColorStop(1, `${pal.glowH}${rungAlpha})`);
        ctx.strokeStyle = grad;
        ctx.lineWidth = isActive ? 2.1 : 1.15;
      }
      ctx.beginPath();
      ctx.moveTo(p1.x, p1.y);
      ctx.lineTo(p2.x, p2.y);
      ctx.stroke();
      ctx.restore();
    }

    // Pulse coordinates (only active when phase actually has input/action/verify flow!)
    const cyanPulsePos = visualTarget.cyanPulseMode === "input_wave"
      ? (visAnim.pulseClock * 0.9) % 1
      : -1;
    const purplePulsePos = !prefersReducedMotion && appState.config.animationsEnabled!==false && appState.synapseTasks?.some(t=>t.status==="执行中") ? (visAnim.pulseClock*.38)%1 : visualTarget.purplePulseMode === "action_flow"
      ? (visAnim.pulseClock * 1.15) % 1
      : (visualTarget.purplePulseMode === "closing_verify"
          ? 0.5 + 0.45 * Math.sin(visAnim.pulseClock * 3.5)
          : (visualTarget.purplePulseMode === "complete_sweep" ? (visAnim.pulseClock * 0.65) % 1 : -1));
    const breathe = (visualTarget.cyanPulseMode === "breathe" || visualTarget.purplePulseMode === "breathe")
      ? (0.85 + 0.15 * Math.sin(visAnim.pulseClock * 2.4))
      : 1.0;

    function drawRibbonPass(pts, glowPrefix, frontPass, pulsePos) {
      for (let i = 0; i < samples; i++) {
        const p0 = pts[i];
        const p1 = pts[i + 1];
        const zAvg = (p0.z + p1.z) * 0.5;
        if (frontPass ? zAvg < 0 : zAvg >= 0) continue;

        const depth = (zAvg + 1) * 0.5;
        const edgeFade = Math.min(1, Math.min(i, samples - i) / 7);
        let boost = 1.0;
        if (pulsePos >= 0) {
          const d = Math.abs(p0.u - pulsePos);
          if (d < 0.16) boost = 1.0 + (1 - d / 0.16) * 0.55;
        }
        const aBase = Math.min(1, (0.28 + depth * 0.70) * edgeFade * visAnim.brightness * breathe * boost * alphaScale);
        const wBody = (1.9 + depth * 2.6) * (boost > 1.1 ? 1.15 : 1.0);

        ctx.beginPath();
        ctx.moveTo(p0.x, p0.y);
        ctx.lineTo(p1.x, p1.y);
        ctx.strokeStyle = `${glowPrefix}${(aBase * 0.20).toFixed(3)})`;
        ctx.lineWidth = wBody * 2.4;
        ctx.stroke();

        ctx.beginPath();
        ctx.moveTo(p0.x, p0.y);
        ctx.lineTo(p1.x, p1.y);
        ctx.strokeStyle = `${glowPrefix}${(aBase * 0.92).toFixed(3)})`;
        ctx.lineWidth = wBody;
        ctx.stroke();

        if (frontPass && depth > 0.55 && visualTarget.accentMode !== "offline") {
          ctx.beginPath();
          ctx.moveTo(p0.x, p0.y);
          ctx.lineTo(p1.x, p1.y);
          ctx.strokeStyle = `rgba(244,252,255,${((depth - 0.5) * 0.80 * edgeFade * visAnim.brightness * alphaScale).toFixed(3)})`;
          ctx.lineWidth = wBody * 0.34;
          ctx.stroke();
        }
      }
    }

    drawRibbonPass(ptsA, pal.glowD, false, cyanPulsePos);
    drawRibbonPass(ptsB, pal.glowH, false, purplePulsePos);
    drawRibbonPass(ptsA, pal.glowD, true, cyanPulsePos);
    drawRibbonPass(ptsB, pal.glowH, true, purplePulsePos);

    ctx.restore();
  }

  function drawMorphingHelix(pLeft, pTop, pW, pH, pRadius, t, pal) {
    const sizeScale = [0.88, 1.0, 1.1][appState.config.helixSize ?? 1] || 1.0;

    const rotProgress = easeInOutCubic(Math.min(1, t / 0.62));
    const idleCx = pLeft + pW / 2;
    const idleCy = pTop + pH / 2;
    const bounds = t>.60 ? dnaAnchor.getBoundingClientRect() : null;
    const anchorCx = bounds?.width ? bounds.left+bounds.width/2 : pLeft+36;
    const anchorCy = bounds?.height ? bounds.top+bounds.height/2 : pTop+pH-38;

    const dnaCx = lerp(idleCx, anchorCx, rotProgress);
    const dnaCy = lerp(idleCy, anchorCy, rotProgress);
    const dnaLen = lerp((IDLE_CAPSULE_H - 36) * sizeScale, 36, rotProgress);
    const dnaAmp = lerp((14.5 + idleHover * 1.4) * sizeScale, 9.2, rotProgress);
    const dnaAngle = rotProgress * (Math.PI / 2);

    drawSilkyDoubleHelix(dnaCx, dnaCy, dnaLen, dnaAmp, dnaAngle, 1.0, pal);

    const uncoil = easeOutCubic(Math.max(0, (t - 0.24) / 0.76));
    if (uncoil <= 0.01) return;

    const xStart = pLeft + Math.max(22, pRadius * 0.85);
    const xEndFull = pLeft + pW - Math.max(22, pRadius * 0.85);
    const xCurEnd = lerp(xStart + 12, xEndFull, uncoil);
    const topY = pTop + 1.8;
    const botY = pTop + pH - 1.8;

    // Top Cyan Strand (Input & Sense)
    const digitalIntensity = Math.min(1, (0.55 + visAnim.brightness * 0.42) * uncoil);
    const flowD = visualTarget.cyanPulseMode === "none" ? 0.5 : (Math.sin(phase * 1.2) + 1) * 0.5;
    const gradTop = ctx.createLinearGradient(xStart, topY, xCurEnd, topY);
    gradTop.addColorStop(0, `${pal.glowD}${(0.18 * uncoil).toFixed(3)})`);
    gradTop.addColorStop(Math.max(0.08, Math.min(0.92, flowD)), `${pal.glowD}${digitalIntensity.toFixed(3)})`);
    gradTop.addColorStop(1, `${pal.glowD}${(0.18 * uncoil).toFixed(3)})`);

    ctx.save();
    ctx.lineCap = "round";
    ctx.beginPath();
    ctx.moveTo(xStart, topY);
    ctx.lineTo(xCurEnd, topY);
    ctx.strokeStyle = `${pal.glowD}${(digitalIntensity * 0.20).toFixed(3)})`;
    ctx.lineWidth = appState.isStreaming ? 7.0 : 5.0;
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(xStart, topY);
    ctx.lineTo(xCurEnd, topY);
    ctx.strokeStyle = gradTop;
    ctx.lineWidth = appState.isStreaming ? 2.4 : 2.0;
    ctx.stroke();
    ctx.restore();

    // Bottom Purple Strand (Output & Action)
    const humanIntensity = Math.min(1.0, (0.52 + visAnim.brightness * 0.25 + isTypingGlow * 0.35 + sendPulse * 0.40)) * uncoil;
    const flowH = visualTarget.purplePulseMode === "none" ? 0.5 : (Math.cos(phase * 1.0) + 1) * 0.5;
    const gradBot = ctx.createLinearGradient(xStart, botY, xCurEnd, botY);
    gradBot.addColorStop(0, `${pal.glowH}${(0.20 * uncoil).toFixed(3)})`);
    gradBot.addColorStop(Math.max(0.08, Math.min(0.92, flowH)), `${pal.glowH}${humanIntensity.toFixed(3)})`);
    gradBot.addColorStop(1, `${pal.glowH}${(0.16 * uncoil).toFixed(3)})`);

    ctx.save();
    ctx.lineCap = "round";
    if (visualTarget.rungBroken) ctx.setLineDash([8, 6]);
    ctx.beginPath();
    ctx.moveTo(xStart, botY);
    ctx.lineTo(xCurEnd, botY);
    ctx.strokeStyle = `${pal.glowH}${(humanIntensity * 0.20).toFixed(3)})`;
    ctx.lineWidth = 5.0 + isTypingGlow * 2.2;
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(xStart, botY);
    ctx.lineTo(xCurEnd, botY);
    ctx.strokeStyle = gradBot;
    ctx.lineWidth = 1.9 + isTypingGlow * 0.6;
    ctx.stroke();
    ctx.restore();
  }

  // Standalone Demo Host (browser preview)
  const demoMessagesBySession = {
    "s-demo-1": [
      { id: "dm-1", sessionId: "s-demo-1", role: "user", content: "帮我理清皮质脊髓侧束的交叉位置", contextBadge: "T1 · Chrome" },
      { id: "dm-2", sessionId: "s-demo-1", role: "assistant", content: "**皮质脊髓侧束**（占下行纤维 80%–85%）在延髓下端的**锥体交叉**处交叉至对侧，随后沿脊髓外侧索下行。\n\n- 临床记忆要点：一侧内囊或锥体交叉以上受损 → 对侧肢体硬瘫；脊髓半切受损 → 同侧损伤平面以下硬瘫。", contextBadge: "T1 · Chrome" }
    ],
    "s-demo-2": []
  };
  if (!isNative) {
    appState.messages = [...(demoMessagesBySession[appState.activeSessionId] || [])];
  }

  function handleDemoHost(payload) {
    if (payload.action === "newSession") {
      const id = "s-demo-" + Date.now();
      const s = { id, title: "新对话", matterId: appState.activeMatterId, preview: "", messageCount: 0, updatedAtUtc: new Date().toISOString() };
      appState.sessions.unshift(s);
      demoMessagesBySession[id] = [];
      onHostMessage({ type: "state", payload: { sessions: [...appState.sessions], activeSessionId: id, messages: [] } });
      showToast("已开启新对话（旧对话已归档）");
      return;
    }
    if (payload.action === "switchSession") {
      const target = appState.sessions.find((x) => x.id === payload.id);
      if (!target) return;
      onHostMessage({
        type: "state",
        payload: {
          activeSessionId: target.id,
          messages: [...(demoMessagesBySession[target.id] || [])]
        }
      });
      return;
    }
    if (payload.action === "renameSession") {
      const target = appState.sessions.find((x) => x.id === payload.id);
      if (target && payload.title) {
        target.title = payload.title.trim().slice(0, 48);
        onHostMessage({ type: "state", payload: { sessions: [...appState.sessions] } });
        showToast(`对话已重命名为「${target.title}」`);
      }
      return;
    }
    if (payload.action === "deleteSession") {
      appState.sessions = appState.sessions.filter((x) => x.id !== payload.id);
      delete demoMessagesBySession[payload.id];
      if (appState.sessions.length === 0) {
        const id = "s-demo-" + Date.now();
        appState.sessions.push({ id, title: "新对话", matterId: appState.activeMatterId, preview: "", messageCount: 0, updatedAtUtc: new Date().toISOString() });
        demoMessagesBySession[id] = [];
      }
      const nextId = appState.sessions[0].id;
      onHostMessage({
        type: "state",
        payload: {
          sessions: [...appState.sessions],
          activeSessionId: nextId,
          messages: [...(demoMessagesBySession[nextId] || [])]
        }
      });
      return;
    }
    if (payload.action === "captureWindowVision") {
      appState.deepSense = {
        ...(appState.deepSense || { appName: "Chrome", windowTitle: "系统解剖学 · 神经系统" }),
        tier: 2,
        hasVisualFrame: true,
        whisperLabel: "Chrome · 系统解剖学（含 选中文本 · 网页地址 · 单帧窗口画面）"
      };
      onHostMessage({ type: "deepSenseUpdated", deepSense: appState.deepSense });
      showToast("已附带「Chrome」单帧窗口画面（仅本轮有效）");
      return;
    }
    if (payload.action === "executeHandoff") {
      const target = (appState.resources || []).find((r) => r.id === payload.resourceId) || { id: payload.resourceId, title: "Gemini", path: "https://gemini.google.com/" };
      const rec = {
        id: "ho-demo-" + Date.now(),
        matterTitle: "神经系统解剖复习",
        resourceId: target.id,
        resourceTitle: target.title,
        stage: payload.stage || "understand",
        intentSummary: payload.query || "深度讨论当前主题",
        durationSeconds: 180,
        status: "dispatched",
        clipboardVerified: true
      };
      appState.handoffRecords.push(rec);
      appState.pendingHandoffReturn = rec;
      applyAuthoritativeRuntime({
        ...runtimeState,
        phase: "success",
        action: { status: "succeeded", label: `上下文接力 → ${target.title}`, currentStep: 4, totalSteps: 4, progress: 1.0, verificationSummary: "剪贴板 SHA-256 校验通过" },
        revision: runtimeState.revision + 1,
        updatedAtUtc: new Date().toISOString(),
        source: "action_executor"
      });
      onHostMessage({ type: "state", payload: { pendingHandoffReturn: rec, handoffRecords: [...appState.handoffRecords] } });
      onHostMessage({ type: "actionExecuted", text: `已发起打开 ${target.title}，上下文提示词已复制并校验（切过去 Ctrl+V 即可）。`, collapse: false });
      return;
    }
    if (payload.action === "distillHandoff") {
      const text = payload.text || "皮质脊髓侧束在延髓锥体交叉，脊髓半切引起同侧平面以下硬瘫。";
      if (appState.pendingHandoffReturn) {
        appState.pendingHandoffReturn.status = "distilled";
        appState.pendingHandoffReturn.distilledTakeaway = text;
      }
      const prev = appState.pendingHandoffReturn;
      appState.pendingHandoffReturn = null;
      onHostMessage({ type: "state", payload: { pendingHandoffReturn: null, handoffRecords: [...appState.handoffRecords] } });
      onHostMessage({
        type: "inlineAction",
        kind: "handoff_next_step",
        summaryLine: text,
        matterTitle: prev?.matterTitle || "神经系统解剖复习",
        guidance: "结论已沉淀，下一步建议转交 NotebookLM 整理复习卡片。",
        nextRecommendation: {
          resourceId: "r-nlm",
          resourceTitle: "NotebookLM",
          resourcePath: "https://notebooklm.google.com/",
          stage: "organize",
          stageLabel: "资料归纳与沉淀",
          strengths: ["教材梳理", "多文档问答", "复习卡片"],
          reason: "NotebookLM 更擅长「教材梳理 · 多文档问答 · 复习卡片」，可承接刚才在 Gemini 的讨论结论"
        }
      });
      return;
    }
    if (payload.action === "dismissHandoff") {
      appState.pendingHandoffReturn = null;
      onHostMessage({ type: "state", payload: { pendingHandoffReturn: null } });
      return;
    }
    if (payload.action === "toggleChecklistItem") {
      const surf = appState.activeFocusSurface;
      if (surf && Array.isArray(surf.blocks)) {
        surf.blocks.forEach((b) => {
          if (Array.isArray(b.items)) {
            const it = b.items.find((x) => x.id === payload.itemId);
            if (it) it.done = !it.done;
          }
        });
        onHostMessage({ type: "focusSurfaceUpdated", surface: surf, autoFocus: false });
      }
      return;
    }
    if (payload.action === "closeFocusSurface") {
      appState.activeFocusSurface = null;
      onHostMessage({ type: "focusSurfaceUpdated", surface: null, autoFocus: false });
      return;
    }
    if (payload.action === "executeBlockAction") {
      if (payload.type === "handoff_resource") {
        handleDemoHost({ action: "executeHandoff", resourceId: payload.target || "r-gemini", query: payload.payload || "深度讨论" });
      } else if (payload.type === "open_resource" || payload.type === "open_url") {
        onHostMessage({ type: "actionExecuted", text: `✓ 已打开资源并校验：${payload.target || "目标资源"}`, collapse: false });
      } else if (payload.type === "send_prompt" && payload.payload) {
        handleDemoHost({ action: "submitInput", text: payload.payload, attachments: [], forceAi: true });
      }
      return;
    }
    if (payload.action === "steerGuidance") {
      const dir = payload.direction || "";
      if (dir === "simpler") {
        const compactSurf = {
          title: "10 分钟极简细胞生物学轻启动卡",
          subtitle: "已按你的双向引导自动降重 · 仅保留最省力的 2 步",
          mode: "focus",
          category: "plan",
          blocks: [
            {
              kind: "checklist",
              heading: "极速 10 分钟清单",
              items: [
                { id: "s1", text: "3 分钟只看 1 张线粒体双层膜结构图", note: "跳过细枝末节，先建空间直觉", done: false },
                { id: "s2", text: "7 分钟带背景去 Gemini 追问 1 个核心问题（TOM/TIM 跨膜转运）", note: "把最难的机制交给强工具拆透", done: false, action: { label: "带背景去 Gemini", type: "handoff_resource", target: "r-gemini", payload: "10 分钟极简拆解线粒体 TOM/TIM 蛋白跨膜转运", style: "primary" } }
              ]
            },
            {
              kind: "resources",
              heading: "顺手捞出的本机沉淀资料",
              resources: [
                { id: "r-cellbio-pdf", title: "细胞生物学_第5章_线粒体笔记.pdf", pathOrUrl: "C:\\Users\\Student\\Documents\\细胞生物学_第5章_线粒体笔记.pdf", badge: "已沉淀 14 天", reason: "自动从 Documents 发现 · 无需手动登记", isForgotten: true, primaryAction: { label: "打开", type: "open_resource", target: "细胞生物学_第5章_线粒体笔记.pdf", style: "primary" } }
              ]
            }
          ],
          steeringChips: [
            { label: "再挖深分子机制", direction: "deeper", prompt: "再展开更深入的呼吸链偶联机制" },
            { label: "我来复述，你挑刺", direction: "user_lead", prompt: "我用自己的话复述，你来挑漏洞" }
          ]
        };
        appState.activeFocusSurface = compactSurf;
        onHostMessage({ type: "focusSurfaceUpdated", surface: compactSurf, autoFocus: true });
        showToast("已按你的方向调整为 10 分钟极简版");
      } else {
        handleDemoHost({ action: "submitInput", text: payload.prompt || "继续深入", attachments: [], forceAi: true });
      }
      return;
    }
    if (payload.action === "submitInput") {
      const q = payload.text || "";
      // Conversational open (fixes "对，你应该打开gemini" bug!)
      if (!payload.forceAi && /(?:应该|帮我|给我|请|直接|顺便)?\s*(?:打开|启动)\s*gemini/i.test(q)) {
        applyAuthoritativeRuntime({
          ...runtimeState,
          phase: "success",
          action: { status: "succeeded", label: "打开资源 · Gemini", currentStep: 2, totalSteps: 2, progress: 1.0, verificationSummary: "已通过授权资源目录发起打开" },
          revision: runtimeState.revision + 1,
          updatedAtUtc: new Date().toISOString(),
          source: "action_executor"
        });
        onHostMessage({ type: "actionExecuted", text: "✓ 已直接打开 Gemini（通过已授权资源目录执行）", collapse: false });
        return;
      }
      if (q.includes("复习方案") || q.includes("运行方案") || q.includes("TodoList") || q.includes("计划")) {
        const sid = appState.activeSessionId;
        const curSess = appState.sessions.find((s) => s.id === sid);
        const uMsg = { id: "u-" + Date.now(), sessionId: sid, role: "user", content: q, attachments: payload.attachments || [] };
        const todoSurf = {
          title: "今晚 25 分钟细胞生物学轻启动方案",
          subtitle: "自动切入聚焦 TodoList 卡片 · 不再挂着长串对话",
          mode: "focus",
          category: "plan",
          blocks: [
            {
              kind: "checklist",
              heading: "最小阻力推进清单",
              items: [
                { id: "c1", text: "5 分钟翻出你电脑里沉淀 14 天的第 5 章线粒体笔记", note: "Helix 已自动在 Documents 中发现该 PDF", done: false, action: { label: "打开笔记 PDF", type: "open_resource", target: "细胞生物学_第5章_线粒体笔记.pdf", style: "secondary" } },
                { id: "c2", text: "12 分钟带核心问题去 Gemini 深聊氧化磷酸化偶联机制", note: "充分利用你已有的 Gemini 工具", done: false, action: { label: "带背景去 Gemini", type: "handoff_resource", target: "r-gemini", payload: "请用机制+临床类比带我拆透线粒体氧化磷酸化偶联机制", style: "primary" } },
                { id: "c3", text: "5 分钟回到 Helix 用 2 道快测检验是否真正内化", note: "防假装学会，完成即收工", done: false }
              ]
            },
            {
              kind: "resources",
              heading: "本机遗忘资料 & 为你定制的新资源",
              resources: [
                { id: "r-cellbio-pdf", title: "细胞生物学_第5章_线粒体笔记.pdf", badge: "已沉淀 14 天", reason: "自动扫描自本机 Documents 目录", isForgotten: true, primaryAction: { label: "打开", type: "open_resource", target: "细胞生物学_第5章_线粒体笔记.pdf", style: "primary" } },
                { id: "r-alberts", title: "NCBI Bookshelf · Molecular Biology of the Cell", badge: "为你定制新资源", reason: "Alberts 细胞生物学经典权威免费在线检索版", isNewDiscovery: true, primaryAction: { label: "查阅", type: "open_url", target: "https://www.ncbi.nlm.nih.gov/books/NBK21054/", style: "secondary" } }
              ]
            }
          ],
          steeringChips: [
            { label: "太重了 · 压缩成 10 分钟版", direction: "simpler", prompt: "压缩成 10 分钟极简版" },
            { label: "举个临床病例", direction: "clinical", prompt: "结合临床线粒体病 MELAS 举个例子" },
            { label: "我来讲，你挑刺", direction: "user_lead", prompt: "我先讲我的理解，你帮我挑刺" }
          ]
        };
        const aMsg = {
          id: "a-" + Date.now(),
          sessionId: sid,
          role: "assistant",
          content: "已为你生成专属 **TodoList 聚焦卡片**，并顺手从电脑里翻出了沉淀 14 天的线粒体笔记。你可以直接按步勾选推进，随时点顶部切换完整对话。",
          contextBadge: "T1 · Chrome",
          surface: { title: "执行回执", blocks: [{ kind: "status", heading: "已自动切入聚焦卡片", body: "勾选进度会自动保存，不会丢失。", tone: "success" }] }
        };
        onHostMessage({ type: "chatStarted", sessionId: sid, sessionTitle: curSess?.title, userMessage: uMsg, assistantMessage: aMsg });
        setTimeout(() => {
          if (!demoMessagesBySession[sid]) demoMessagesBySession[sid] = [];
          demoMessagesBySession[sid].push(uMsg, aMsg);
          onHostMessage({
            type: "chatFinished",
            id: aMsg.id,
            success: true,
            fullText: aMsg.content,
            surface: aMsg.surface,
            autoFocusSurface: true,
            focusSurface: todoSurf
          });
        }, 120);
        return;
      }
      if (!payload.forceAi && (q.includes("深入讨论") || q.includes("深度讨论") || q.includes("Gemini") || q.includes("整理教材") || q.includes("NotebookLM"))) {
        const isNlm = q.includes("整理") || q.includes("NotebookLM");
        const recs = isNlm
          ? [
              { resourceId: "r-nlm", resourceTitle: "NotebookLM", stage: "organize", stageLabel: "资料归纳与沉淀", strengths: ["教材梳理", "多文档问答", "复习卡片"], reason: "NotebookLM 更擅长「教材梳理 · 多文档问答 · 复习卡片」，比在小浮窗硬聊效果更好", contextSummary: "当前窗口：细胞生物学 · 选中文本(38字) + 你的当前问题" },
              { resourceId: "r-gemini", resourceTitle: "Gemini", stage: "understand", stageLabel: "深度理解讨论", strengths: ["深度讨论", "联网调研", "长文理解"], reason: "Gemini 更擅长「深度讨论 · 联网调研 · 长文理解」", contextSummary: "当前窗口：细胞生物学 + 你的当前问题" }
            ]
          : [
              { resourceId: "r-gemini", resourceTitle: "Gemini", stage: "understand", stageLabel: "深度理解讨论", strengths: ["深度讨论", "联网调研", "长文理解"], reason: "Gemini 更擅长「深度讨论 · 联网调研 · 长文理解」，比在小浮窗硬聊效果更好、且直接复用你已有资源", contextSummary: "当前窗口：细胞生物学 · 选中文本(38字) + 你的当前问题" },
              { resourceId: "r-nlm", resourceTitle: "NotebookLM", stage: "organize", stageLabel: "资料归纳与沉淀", strengths: ["教材梳理", "多文档问答", "复习卡片"], reason: "NotebookLM 更擅长围绕整本教材与课程资料做系统梳理", contextSummary: "当前窗口：细胞生物学 · 选中文本(38字) + 你的当前问题" }
            ];
        onHostMessage({
          type: "inlineAction",
          kind: "handoff_suggest",
          headline: "这件事更适合交给你的专属工具来深度处理（Helix 已备好上下文）",
          query: q,
          stage: recs[0].stage,
          matterTitle: "当前学习",
          recommendations: recs
        });
        return;
      }
      if (q.includes("下一代") || q.includes("Antigravity") || q.toLowerCase().includes("helix")) {
        const rev0 = runtimeState.revision + 1;
        applyAuthoritativeRuntime({
          ...runtimeState,
          phase: "acting",
          action: { status: "running", label: "准备 Helix 下一代开发", currentStep: 4, totalSteps: 7, progress: 0.57 },
          revision: rev0,
          updatedAtUtc: new Date().toISOString(),
          source: "action_executor"
        });
        setTimeout(() => {
          applyAuthoritativeRuntime({
            ...runtimeState,
            phase: "verifying",
            action: { status: "verifying", label: "校验 Antigravity 与剪贴板", currentStep: 6, totalSteps: 7, progress: 0.86 },
            revision: runtimeState.revision + 1,
            updatedAtUtc: new Date().toISOString(),
            source: "action_executor"
          });
        }, 380);
        setTimeout(() => {
          applyAuthoritativeRuntime({
            ...runtimeState,
            phase: "success",
            context: {
              usedTokens: 642,
              budgetTokens: 3200,
              memoryCount: 2,
              historyTurnsIncluded: 2,
              historyTurnsTotal: 4,
              sources: [
                { kind: "matter", label: "事情 · Helix 下一代开发", tokens: 290, source: "matter:matter-helix-next" },
                { kind: "perception", label: "Sense 感知 (Chrome)", tokens: 82, source: "pulse_prewake" },
                { kind: "memory", label: "检索记忆 (2 条)", tokens: 120, source: "strand_memory" }
              ]
            },
            action: { status: "succeeded", label: "准备 Helix 下一代开发", currentStep: 7, totalSteps: 7, progress: 1.0, verificationSummary: "已通过 Win32 句柄与剪贴板 SHA256 校验" },
            revision: runtimeState.revision + 1,
            updatedAtUtc: new Date().toISOString(),
            source: "action_executor"
          });
          onHostMessage({ type: "actionExecuted", text: "已打开 Antigravity，研发提示词已复制并验证。", collapse: false });
        }, 820);
        return;
      }
      if (q.startsWith("打开 ")) {
        onHostMessage({ type: "actionExecuted", text: `已零摩擦直接打开 ${q.slice(3)}`, collapse: false });
        return;
      }
      const sid = appState.activeSessionId;
      const curSess = appState.sessions.find((s) => s.id === sid);
      if (curSess && curSess.title === "新对话" && q.length > 0 && !/^(你好|您好|hi|hello|在吗)[!！。.？?]*$/i.test(q)) {
        curSess.title = q.slice(0, 18);
      }
      const senseBadge = payload.excludeAmbientSense ? "" : (appState.deepSense ? `T${appState.deepSense.tier} · ${appState.deepSense.appName}` : "");
      const uMsg = { id: "u-" + Date.now(), sessionId: sid, role: "user", content: q, attachments: payload.attachments || [], quotedText: payload.quotedText };
      const aMsg = { id: "a-" + Date.now(), sessionId: sid, role: "assistant", content: "", contextBadge: senseBadge || null };
      applyAuthoritativeRuntime({
        ...runtimeState,
        phase: "thinking",
        context: {
          usedTokens: 580,
          budgetTokens: 3200,
          memoryCount: 1,
          historyTurnsIncluded: 2,
          historyTurnsTotal: 2,
          sources: [
            { kind: "perception", label: "Sense 感知 (Chrome)", tokens: 90, source: "pulse_prewake" }
          ]
        },
        revision: runtimeState.revision + 1,
        updatedAtUtc: new Date().toISOString(),
        source: "context_assembler"
      });
      onHostMessage({ type: "chatStarted", sessionId: sid, sessionTitle: curSess?.title, userMessage: uMsg, assistantMessage: aMsg });
      const sample = payload.excludeAmbientSense
        ? `已尊重你的设置，**本轮未附带任何应用/屏幕感知**，仅基于你的输入和当前独立对话回答。`
        : `收到！可以试着输入 **「给我一个今晚细胞生物学复习方案」** 体验自动切入可勾选 TodoList 聚焦卡片，或直接说 **「对，你应该打开gemini」** 体验真实动手执行。`;
      let pos = 0;
      const iv = setInterval(() => {
        const step = sample.slice(pos, pos + 6);
        pos += 6;
        if (step) onHostMessage({ type: "chatDelta", id: aMsg.id, delta: step });
        if (pos >= sample.length) {
          clearInterval(iv);
          if (!demoMessagesBySession[sid]) demoMessagesBySession[sid] = [];
          demoMessagesBySession[sid].push(uMsg, { ...aMsg, content: sample });
          if (curSess) {
            curSess.messageCount = demoMessagesBySession[sid].length;
            curSess.preview = sample.slice(0, 36);
          }
          applyAuthoritativeRuntime({
            ...runtimeState,
            phase: "success",
            revision: runtimeState.revision + 1,
            updatedAtUtc: new Date().toISOString(),
            source: "nexus"
          });
          onHostMessage({ type: "chatFinished", id: aMsg.id, success: true, fullText: sample });
        }
      }, 24);
    } else if (payload.action === "openSettings") {
      window.open("settings.html", "_blank");
    } else if (payload.action === "clearMessages") {
      appState.messages = [];
      demoMessagesBySession[appState.activeSessionId] = [];
      renderMessages();
    }
  }

  // Expose read-only inspection hook for automated browser verification
  window.__HELIX_DEBUG__ = {
    getRuntime: () => runtimeState,
    getVisual: () => visualTarget,
    getTimings: () => webTimings,
    setDemoPhase: (p) => {
      if (!isNative) {
        applyAuthoritativeRuntime({ ...runtimeState, phase: p, revision: runtimeState.revision + 1, updatedAtUtc: new Date().toISOString(), source: "demo_test" });
      }
    }
  };

  updatePhaseIndicatorUi();
  updateSessionHeader();
  renderHandoffReturnBar();
  renderSenseWhisper();
  applyAppearance();
  renderFrame(performance.now());
  sendToHost({ action: "ready" });
})();
