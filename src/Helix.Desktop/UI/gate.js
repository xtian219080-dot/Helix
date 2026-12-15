(() => {
  const isNative = Boolean(window.chrome && window.chrome.webview);
  const stageBackdrop = document.getElementById("stageBackdrop");
  const gatePanel = document.getElementById("gatePanel");
  const canvas = document.getElementById("helixCanvas");
  const ctx = canvas.getContext("2d");
  const idleOverlay = document.getElementById("idleOverlay");
  const dnaAnchor = document.getElementById("dnaAnchor");
  const promptInput = document.getElementById("promptInput");
  const chatStream = document.getElementById("chatStream");
  const inlineDrawer = document.getElementById("inlineDrawer");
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

  let appState = {
    config: {
      glassPreset: "soft",
      tintPreset: 0,
      helixSize: 1,
      helixSpeed: 1,
      animationsEnabled: true,
      pulseEnabled: true
    },
    resources: [],
    messages: [],
    memoryNotes: [],
    pulseSnapshot: null,
    isStreaming: false
  };

  // Logical state & continuous 60fps animation state
  let mode = "idle"; // idle | input | chat
  let stageActive = false; // true while expanded 500x660 stage is mounted
  let collapsing = false;
  let chatExpandedTall = false;
  let plusOpen = false;
  let attachments = [];
  let quotedText = "";

  // Continuous spring/morph parameters (0 = vertical idle DNA, 1 = full horizontal pill/chat)
  let morphT = 0;
  let targetMorphT = 0;
  let animPanelH = 178;
  let targetPanelH = 178;

  // Edge-locked geometry so Idle (84x202) <-> Awake (484x620) NEVER shifts by even 1px!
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
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2600);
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

  function computeAwakeTargetHeight() {
    if (mode === "input") {
      let h = 76;
      if (attachments.length > 0 || quotedText) h += 38;
      if (plusOpen) h += plusUrlRow.classList.contains("open") ? 180 : 142;
      if (inlineDrawer.classList.contains("open")) h += 102;
      const lines = Math.min(3, Math.max(1, promptInput.value.split("\n").length));
      h += (lines - 1) * 20;
      return Math.min(340, h);
    }
    const maxH = Math.max(360, (stageBackdrop.clientHeight || 620) - STAGE_PAD_BOTTOM - 16);
    if (chatExpandedTall) return Math.min(580, maxH);
    const msgCount = appState.messages.length;
    const totalChars = appState.messages.reduce((acc, m) => acc + (m.content?.length || 0), 0);
    let h = 300 + Math.min(250, msgCount * 38 + Math.floor(totalChars / 18));
    if (attachments.length > 0 || quotedText) h += 36;
    if (plusOpen) h += 136;
    if (inlineDrawer.classList.contains("open")) h += 92;
    return Math.max(330, Math.min(maxH, h));
  }

  function updateTargetHeight() {
    if (mode === "idle") {
      targetPanelH = IDLE_CAPSULE_H;
    } else {
      targetPanelH = computeAwakeTargetHeight();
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

  function enterAwakeMode(targetMode, prefill = "") {
    collapsing = false;
    mode = targetMode;
    targetMorphT = 1;
    gatePanel.classList.remove("is-idle");
    if (mode === "chat") {
      gatePanel.classList.add("is-chat");
      renderMessages();
      requestAnimationFrame(() => {
        gatePanel.classList.add("chat-visible");
        scrollToBottom();
      });
    } else {
      gatePanel.classList.remove("is-chat", "chat-visible");
    }
    if (prefill) promptInput.value = prefill;
    updateTargetHeight();
    setTimeout(() => promptInput.focus(), 140);
  }

  function startSmoothCollapse() {
    if (mode === "idle" && !stageActive) return;
    collapsing = true;
    plusOpen = false;
    plusPopover.classList.remove("open");
    plusUrlRow.classList.remove("open");
    btnPlus.classList.remove("active");
    inlineDrawer.classList.remove("open");
    gatePanel.classList.remove("chat-visible", "ui-visible");
    mode = "idle";
    targetMorphT = 0;
    targetPanelH = IDLE_CAPSULE_H;
  }

  function applyAppearance() {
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
    composerExtras.classList.toggle("has-items", has);
    if (mode !== "idle") updateTargetHeight();
  }

  function updateSendButtonIcon() {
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

    const bodyHtml = isUser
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
      `<button class="msg-act-btn" data-copy-msg="${rawEncoded}">复制</button>` +
      `<button class="msg-act-btn" data-quote-msg="${rawEncoded}">引用</button>` +
      (isLastAssistant && !appState.isStreaming ? `<button class="msg-act-btn" data-regen="1">重新生成</button>` : "") +
      `</div>`;

    const badgeHtml = m.contextBadge ? `<span class="msg-badge">${HelixMarkdown.escapeHtml(m.contextBadge)}</span>` : "";

    return avatarHtml +
      `<div class="msg-col">` +
      `<div class="bubble">${quoteHtml}${attsHtml}${bodyHtml}${interruptedHtml}</div>` +
      `<div class="msg-meta">${badgeHtml}${actionsHtml}</div>` +
      `</div>`;
  }

  function renderMessages() {
    const msgs = appState.messages || [];
    if (msgs.length === 0) {
      seenMsgIds.clear();
      if (!chatStream.querySelector(".chat-empty")) {
        chatStream.innerHTML =
          `<div class="chat-empty">` +
          `<div class="chat-empty-title">你好，我是 Helix</div>` +
          `<div class="chat-empty-sub">直接告诉我你想做什么，或拖拽文件、截图、网页进来</div>` +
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
      const nextSignature = `${m.content || ""}|${m.interrupted ? 1 : 0}|${isLastAssistant && appState.isStreaming ? 1 : 0}|${isLastAssistant ? 1 : 0}`;

      if (!row) {
        row = document.createElement("div");
        const isFirstAppearance = !seenMsgIds.has(m.id);
        seenMsgIds.add(m.id);
        row.className = `msg-row ${isUser ? "user" : "assistant"}${isFirstAppearance ? " is-new" : ""}`;
        row.dataset.msgId = m.id;
        row.dataset.sig = nextSignature;
        row.innerHTML = buildMessageInnerHtml(m, isLastAssistant);
        chatStream.appendChild(row);
      } else if (row.dataset.sig !== nextSignature) {
        row.dataset.sig = nextSignature;
        row.innerHTML = buildMessageInnerHtml(m, isLastAssistant);
      }
    });
  }

  function flushStreamingBubble() {
    streamRafScheduled = false;
    const id = pendingStreamId;
    if (!id) return;
    pendingStreamId = null;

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

  function openInlineDrawer(html) {
    inlineDrawer.innerHTML = html;
    inlineDrawer.classList.add("open");
    updateTargetHeight();
  }

  function closeInlineDrawer() {
    inlineDrawer.classList.remove("open");
    inlineDrawer.innerHTML = "";
    updateTargetHeight();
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
      forceAi
    });

    promptInput.value = "";
    promptInput.style.height = "auto";
    attachments = [];
    quotedText = "";
    renderExtras();
  }

  // Click on transparent backdrop outside glass panel smoothly collapses Helix!
  stageBackdrop.addEventListener("mousedown", (e) => {
    if (e.target === stageBackdrop && mode !== "idle") {
      startSmoothCollapse();
    }
  });

  let dnaDragged = false;
  idleOverlay.addEventListener("mouseenter", () => (idleHover = 1));
  idleOverlay.addEventListener("mouseleave", () => (idleHover = 0));
  idleOverlay.addEventListener("mousedown", (e) => {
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
      requestWake("input");
    }
    dragStart = null;
  });

  dnaAnchor.addEventListener("mousedown", (e) => {
    dnaDragged = false;
    dragStart = { x: e.screenX, y: e.screenY, moved: false };
  });
  dnaAnchor.addEventListener("click", () => {
    if (dnaDragged) { dnaDragged = false; return; }
    if (mode !== "idle") startSmoothCollapse();
  });

  btnPlus.addEventListener("click", () => {
    plusOpen = !plusOpen;
    plusPopover.classList.toggle("open", plusOpen);
    btnPlus.classList.toggle("active", plusOpen);
    if (!plusOpen) plusUrlRow.classList.remove("open");
    updateTargetHeight();
  });

  plusPopover.addEventListener("click", (e) => {
    const tile = e.target.closest("[data-plus]");
    if (!tile) return;
    const kind = tile.dataset.plus;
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
    sendToHost({ action: "clearMessages" });
    showToast("已清空当前对话");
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
    promptInput.style.height = "auto";
    promptInput.style.height = Math.min(80, promptInput.scrollHeight) + "px";
    if (mode === "input") updateTargetHeight();
  });

  promptInput.addEventListener("keydown", (e) => {
    if (e.isComposing) return;
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      submitCurrentInput(false);
    } else if (e.key === "Escape") {
      e.preventDefault();
      startSmoothCollapse();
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

  inlineDrawer.addEventListener("click", (e) => {
    if (e.target.closest("[data-close-drawer]")) { closeInlineDrawer(); return; }
    const openBtn = e.target.closest("[data-open-path]");
    if (openBtn) {
      sendToHost({ action: "directOpenResource", path: openBtn.dataset.openPath, id: openBtn.dataset.openId || null });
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
  function onHostMessage(msg) {
    if (!msg || !msg.type) return;
    switch (msg.type) {
      case "state":
        appState = { ...appState, ...msg.payload };
        applyAppearance();
        updateSendButtonIcon();
        if (mode === "chat") renderMessages();
        break;

      case "anchorSide":
        stageGeo.anchorOnRight = msg.anchorOnRight !== false;
        stageGeo.idleSidePad = msg.padX ?? 8;
        stageGeo.idleBottomPad = msg.padBottom ?? 12;
        stageGeo.awakeSidePad = msg.padX ?? 8;
        stageGeo.awakeBottomPad = msg.padBottom ?? 12;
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
        if (msg.collapse) setTimeout(() => startSmoothCollapse(), 520);
        break;

      case "toast":
        showToast(msg.text || "");
        break;

      case "inlineAction":
        handleInlineAction(msg);
        break;

      case "chatStarted":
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
        const target = appState.messages.find((m) => m.id === msg.id);
        if (target) {
          target.content = msg.fullText;
          target.interrupted = Boolean(msg.interrupted);
        }
        appState.isStreaming = false;
        updateSendButtonIcon();
        renderMessages();
        updateTargetHeight();
        scrollToBottom();
        break;
      }
    }
  }

  function handleInlineAction(msg) {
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
  // Silky 60fps Continuous Morphing & Liquid-Glass Glowing Ribbon DNA Engine
  // =========================================================================
  function renderFrame(nowMs) {
    const dt = Math.min(0.05, Math.max(0.001, (nowMs - lastFrameMs) / 1000));
    lastFrameMs = nowMs;

    const dpr = window.devicePixelRatio || 1;
    const sw = stageBackdrop.clientWidth || 84;
    const sh = stageBackdrop.clientHeight || 196;
    if (canvas.width !== Math.round(sw * dpr) || canvas.height !== Math.round(sh * dpr)) {
      canvas.width = Math.round(sw * dpr);
      canvas.height = Math.round(sh * dpr);
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, sw, sh);

    // Advance morph timeline smoothly (~370ms wake / ~340ms collapse)
    const animEnabled = appState.config.animationsEnabled !== false;
    if (!animEnabled) {
      morphT = targetMorphT;
      animPanelH = targetPanelH;
    } else {
      const morphDuration = targetMorphT > morphT ? 0.37 : 0.34;
      const step = dt / morphDuration;
      if (morphT < targetMorphT) morphT = Math.min(targetMorphT, morphT + step);
      else if (morphT > targetMorphT) morphT = Math.max(targetMorphT, morphT - step);

      // Exponential spring smoothing for panel height (Input <-> Chat <-> Popover)
      const smoothFactor = 1 - Math.exp(-13.5 * dt);
      animPanelH += (targetPanelH - animPanelH) * smoothFactor;
      if (Math.abs(targetPanelH - animPanelH) < 0.4) animPanelH = targetPanelH;
    }

    // Show input controls once pill is mostly unfolded
    gatePanel.classList.toggle("ui-visible", morphT > 0.62 && !collapsing);

    // Finish reverse collapse back to compact native idle window
    if (collapsing && morphT <= 0.001) {
      collapsing = false;
      stageActive = false;
      gatePanel.classList.remove("is-chat", "chat-visible", "ui-visible");
      gatePanel.classList.add("is-idle");
      if (isNative) sendToHost({ action: "finishCollapse" });
    }

    // Compute live panel geometry anchored strictly to the resting side & bottom edge!
    // Even if a resize frame arrives before/after stageReady, the capsule stays at the EXACT same pixel!
    const eMorph = easeInOutCubic(morphT);
    const wEase = easeOutCubic(Math.max(0, (morphT - 0.10) / 0.90));
    const awakeW = Math.min(AWAKE_PANEL_W, Math.max(IDLE_CAPSULE_W, sw - STAGE_PAD_X * 2));
    const pW = lerp(IDLE_CAPSULE_W, awakeW, wEase);

    const effectiveAwakeH = Math.max(76, animPanelH);
    const pH = morphT <= 0.001 ? IDLE_CAPSULE_H : lerp(IDLE_CAPSULE_H, effectiveAwakeH, eMorph);

    const inCompact = sw <= 120;
    const sidePad = inCompact ? STAGE_PAD_X : lerp(stageGeo.idleSidePad, stageGeo.awakeSidePad, eMorph);
    const botPad = inCompact ? STAGE_PAD_BOTTOM : lerp(stageGeo.idleBottomPad, stageGeo.awakeBottomPad, eMorph);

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

    // Advance DNA phase & interactive glow states
    const pal = PALETTES[appState.config.tintPreset || 0] || PALETTES[0];
    const speedSetting = animEnabled ? (appState.config.helixSpeed ?? 1) : 0;
    const baseRate = appState.isStreaming ? 4.4 : (mode === "idle" ? 1.75 : 1.35);
    phase += baseRate * dt * (speedSetting === 0 ? 0 : speedSetting === 2 ? 1.55 : 1.0);
    isTypingGlow *= Math.pow(0.06, dt);
    sendPulse *= Math.pow(0.08, dt);

    drawMorphingHelix(pLeft, pTop, pW, pH, pRadius, morphT, pal);
    requestAnimationFrame(renderFrame);
  }

  // Draws silky glowing 3D Bezier-like continuous ribbon strands (zero bead banding!)
  function drawSilkyDoubleHelix(cx, cy, spanLen, amp, angleRad, alphaScale, pal) {
    if (alphaScale <= 0.01) return;
    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(angleRad);
    ctx.lineCap = "round";
    ctx.lineJoin = "round";

    const samples = 110;
    const turns = Math.PI * 3.0;
    const ptsA = [];
    const ptsB = [];

    for (let i = 0; i <= samples; i++) {
      const u = i / samples;
      const y = (u - 0.5) * spanLen;
      const a = phase + u * turns;
      // Soft taper at top/bottom tips
      const tip = Math.sin(u * Math.PI);
      const env = 0.72 + 0.28 * Math.pow(tip, 0.35);
      const x = Math.sin(a) * amp * env;
      const z = Math.cos(a);
      ptsA.push({ x: x, y, z: z, tip });
      ptsB.push({ x: -x, y, z: -z, tip });
    }

    // 1. Delicate glowing base-pair rungs
    for (let i = 8; i <= samples - 8; i += 10) {
      const p1 = ptsA[i];
      const p2 = ptsB[i];
      const depthFade = 0.14 + Math.abs(p1.z) * 0.16;
      const grad = ctx.createLinearGradient(p1.x, p1.y, p2.x, p2.y);
      grad.addColorStop(0, `${pal.glowD}${depthFade * alphaScale})`);
      grad.addColorStop(0.5, `rgba(215,235,255,${(depthFade + 0.08) * alphaScale})`);
      grad.addColorStop(1, `${pal.glowH}${depthFade * alphaScale})`);
      ctx.beginPath();
      ctx.moveTo(p1.x, p1.y);
      ctx.lineTo(p2.x, p2.y);
      ctx.strokeStyle = grad;
      ctx.lineWidth = 1.25;
      ctx.stroke();
    }

    // Helper: draw smooth depth-ordered ribbon segments (pass 0 = back, pass 1 = front)
    function drawRibbonPass(pts, glowPrefix, frontPass) {
      for (let i = 0; i < samples; i++) {
        const p0 = pts[i];
        const p1 = pts[i + 1];
        const zAvg = (p0.z + p1.z) * 0.5;
        if (frontPass ? zAvg < 0 : zAvg >= 0) continue;

        const depth = (zAvg + 1) * 0.5; // 0 (far) .. 1 (near)
        const edgeFade = Math.min(1, Math.min(i, samples - i) / 7);
        const aBase = (0.28 + depth * 0.70) * edgeFade * alphaScale;
        const wBody = 2.0 + depth * 2.8;

        // Soft outer liquid bloom
        ctx.beginPath();
        ctx.moveTo(p0.x, p0.y);
        ctx.lineTo(p1.x, p1.y);
        ctx.strokeStyle = `${glowPrefix}${aBase * 0.22})`;
        ctx.lineWidth = wBody * 2.55;
        ctx.stroke();

        // Main silky ribbon
        ctx.beginPath();
        ctx.moveTo(p0.x, p0.y);
        ctx.lineTo(p1.x, p1.y);
        ctx.strokeStyle = `${glowPrefix}${aBase * 0.92})`;
        ctx.lineWidth = wBody;
        ctx.stroke();

        // Specular luminous glass core on front segments
        if (frontPass && depth > 0.55) {
          ctx.beginPath();
          ctx.moveTo(p0.x, p0.y);
          ctx.lineTo(p1.x, p1.y);
          ctx.strokeStyle = `rgba(244, 252, 255, ${(depth - 0.5) * 0.85 * edgeFade * alphaScale})`;
          ctx.lineWidth = wBody * 0.34;
          ctx.stroke();
        }
      }
    }

    // Back segments first, then front segments for true 3D intertwining!
    drawRibbonPass(ptsA, pal.glowD, false);
    drawRibbonPass(ptsB, pal.glowH, false);
    drawRibbonPass(ptsA, pal.glowD, true);
    drawRibbonPass(ptsB, pal.glowH, true);

    ctx.restore();
  }

  function drawMorphingHelix(pLeft, pTop, pW, pH, pRadius, t, pal) {
    const sizeScale = [0.88, 1.0, 1.1][appState.config.helixSize ?? 1] || 1.0;

    // 1. Rotating DNA Helix: smoothly transitions from vertical capsule center
    //    -> 90° rotated compact braided anchor in bottom-left of the panel!
    const rotProgress = easeInOutCubic(Math.min(1, t / 0.62));
    const idleCx = pLeft + pW / 2;
    const idleCy = pTop + pH / 2;
    const anchorCx = pLeft + 35;
    const anchorCy = pTop + pH - 38;

    const dnaCx = lerp(idleCx, anchorCx, rotProgress);
    const dnaCy = lerp(idleCy, anchorCy, rotProgress);
    const dnaLen = lerp((IDLE_CAPSULE_H - 36) * sizeScale, 42, rotProgress);
    const dnaAmp = lerp((14.5 + idleHover * 1.4) * sizeScale, 9.2, rotProgress);
    const dnaAngle = rotProgress * (Math.PI / 2);

    drawSilkyDoubleHelix(dnaCx, dnaCy, dnaLen, dnaAmp, dnaAngle, 1.0, pal);

    // 2. Uncoiling Top Digital Strand (mint-cyan) & Bottom Human Strand (lavender)
    const uncoil = easeOutCubic(Math.max(0, (t - 0.24) / 0.76));
    if (uncoil <= 0.01) return;

    const xStart = pLeft + Math.max(22, pRadius * 0.85);
    const xEndFull = pLeft + pW - Math.max(22, pRadius * 0.85);
    const xCurEnd = lerp(xStart + 12, xEndFull, uncoil);
    const topY = pTop + 1.8;
    const botY = pTop + pH - 1.8;

    // Top Digital Strand (mint-cyan) — rises seamlessly with Chat panel height!
    const digitalIntensity = (appState.isStreaming ? 0.98 : (mode === "chat" ? 0.76 : 0.66)) * uncoil;
    const flowD = (Math.sin(phase * 1.35) + 1) * 0.5;
    const gradTop = ctx.createLinearGradient(xStart, topY, xCurEnd, topY);
    gradTop.addColorStop(0, `${pal.glowD}${0.18 * uncoil})`);
    gradTop.addColorStop(Math.max(0.08, Math.min(0.92, flowD)), `${pal.glowD}${digitalIntensity})`);
    gradTop.addColorStop(1, `${pal.glowD}${0.18 * uncoil})`);

    ctx.save();
    ctx.lineCap = "round";
    // Soft outer halo (no shadowBlur GPU stall)
    ctx.beginPath();
    ctx.moveTo(xStart, topY);
    ctx.lineTo(xCurEnd, topY);
    ctx.strokeStyle = `${pal.glowD}${(digitalIntensity * 0.22).toFixed(3)})`;
    ctx.lineWidth = appState.isStreaming ? 7.5 : 5.5;
    ctx.stroke();
    // Crisp luminous Digital Strand core
    ctx.beginPath();
    ctx.moveTo(xStart, topY);
    ctx.lineTo(xCurEnd, topY);
    ctx.strokeStyle = gradTop;
    ctx.lineWidth = appState.isStreaming ? 2.5 : 2.0;
    ctx.stroke();
    ctx.restore();

    // Bottom Human Strand (lavender) — anchored along bottom of input bar!
    const humanIntensity = Math.min(1.0, (0.56 + isTypingGlow * 0.42 + sendPulse * 0.48)) * uncoil;
    const flowH = (Math.cos(phase * 1.05) + 1) * 0.5;
    const gradBot = ctx.createLinearGradient(xStart, botY, xCurEnd, botY);
    gradBot.addColorStop(0, `${pal.glowH}${0.22 * uncoil})`);
    gradBot.addColorStop(Math.max(0.08, Math.min(0.92, flowH)), `${pal.glowH}${humanIntensity})`);
    gradBot.addColorStop(1, `${pal.glowH}${0.16 * uncoil})`);

    ctx.save();
    ctx.lineCap = "round";
    ctx.beginPath();
    ctx.moveTo(xStart, botY);
    ctx.lineTo(xCurEnd, botY);
    ctx.strokeStyle = `${pal.glowH}${(humanIntensity * 0.22).toFixed(3)})`;
    ctx.lineWidth = 5.5 + isTypingGlow * 2.5;
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(xStart, botY);
    ctx.lineTo(xCurEnd, botY);
    ctx.strokeStyle = gradBot;
    ctx.lineWidth = 1.9 + isTypingGlow * 0.7;
    ctx.stroke();
    ctx.restore();
  }

  // Standalone Demo Host
  function handleDemoHost(payload) {
    if (payload.action === "submitInput") {
      const q = payload.text || "";
      if (q.startsWith("打开 ")) {
        onHostMessage({ type: "actionExecuted", text: `已零摩擦直接打开 ${q.slice(3)}`, collapse: false });
        return;
      }
      if (q.includes("学习") && q.length < 10) {
        onHostMessage({
          type: "inlineAction",
          kind: "prepare_scene",
          reason: "为「医学学习」准备好 3 项常用资源",
          candidates: [
            { title: "NotebookLM", path: "https://notebooklm.google.com/" },
            { title: "PubMed", path: "https://pubmed.ncbi.nlm.nih.gov/" },
            { title: "记事本", path: "notepad.exe" }
          ]
        });
        return;
      }
      const uMsg = { id: "u-" + Date.now(), role: "user", content: q, attachments: payload.attachments || [], quotedText: payload.quotedText };
      const aMsg = { id: "a-" + Date.now(), role: "assistant", content: "", contextBadge: "感知 · Chrome (医学导论)" };
      onHostMessage({ type: "chatStarted", userMessage: uMsg, assistantMessage: aMsg });
      const sample =
        `我感知到你刚才一直在浏览 **医学导论与解剖学资料**。\n\n` +
        `结合你资源库里的 **NotebookLM** 和 **PubMed**，建议按三步推进：\n` +
        `- 先用 10 分钟梳理本节核心概念框架\n` +
        `- 把疑惑点直接按 \`Alt+Shift+S\` 选文发给我拆解\n` +
        `- 最后用费曼复述检验掌握程度`;
      let pos = 0;
      const iv = setInterval(() => {
        const step = sample.slice(pos, pos + 6);
        pos += 6;
        if (step) onHostMessage({ type: "chatDelta", id: aMsg.id, delta: step });
        if (pos >= sample.length) {
          clearInterval(iv);
          onHostMessage({ type: "chatFinished", id: aMsg.id, success: true, fullText: sample });
        }
      }, 28);
    } else if (payload.action === "openSettings") {
      window.open("settings.html", "_blank");
    } else if (payload.action === "clearMessages") {
      appState.messages = [];
      renderMessages();
      updateTargetHeight();
    }
  }

  window.HelixGateDemo = { requestWake, startSmoothCollapse, onHostMessage, getState: () => appState };
  sendToHost({ action: "ready" });
  requestAnimationFrame(renderFrame);
})();
