(() => {
  const isNative = Boolean(window.chrome && window.chrome.webview);
  const gateRoot = document.getElementById("gateRoot");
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

  let mode = "idle"; // idle | input | chat
  let chatExpandedTall = false;
  let plusOpen = false;
  let attachments = [];
  let quotedText = "";
  let isTypingGlow = 0;
  let sendPulse = 0;
  let phase = 0;
  let dragStart = null;
  let toastTimer = null;

  // Communication bridge (Native WebView2 OR Standalone Browser Demo Mode)
  function sendToHost(payload) {
    if (isNative) {
      window.chrome.webview.postMessage(payload);
    } else {
      handleDemoHost(payload);
    }
  }

  function showToast(text) {
    toastEl.textContent = text;
    toastEl.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2600);
  }

  function computeRequestedHeight() {
    if (mode === "idle") return 178;
    if (mode === "input") {
      let h = 76;
      if (attachments.length > 0 || quotedText) h += 38;
      if (plusOpen) h += plusUrlRow.classList.contains("open") ? 174 : 136;
      if (inlineDrawer.classList.contains("open")) h += 94;
      const lines = Math.min(3, Math.max(1, promptInput.value.split("\n").length));
      h += (lines - 1) * 20;
      return Math.min(320, h);
    }
    // Chat mode: adaptive height based on message count & length!
    if (chatExpandedTall) return 580;
    const msgCount = appState.messages.length;
    const totalChars = appState.messages.reduce((acc, m) => acc + (m.content?.length || 0), 0);
    let h = 290 + Math.min(240, msgCount * 36 + Math.floor(totalChars / 18));
    if (attachments.length > 0 || quotedText) h += 36;
    if (plusOpen) h += 126;
    if (inlineDrawer.classList.contains("open")) h += 84;
    return Math.max(320, Math.min(590, h));
  }

  function syncModeClassAndResize() {
    gateRoot.classList.remove("mode-idle", "mode-input", "mode-input-compact", "mode-chat");
    if (mode === "idle") {
      gateRoot.classList.add("mode-idle");
    } else if (mode === "input") {
      gateRoot.classList.add("mode-input");
      if (!plusOpen && !inlineDrawer.classList.contains("open") && attachments.length === 0 && !quotedText) {
        gateRoot.classList.add("mode-input-compact");
      }
    } else {
      gateRoot.classList.add("mode-chat");
    }
    const h = computeRequestedHeight();
    sendToHost({ action: "setGateMode", mode, height: h });
    if (!isNative && window.__demoResize) window.__demoResize(mode, h);
  }

  function setMode(nextMode) {
    mode = nextMode;
    if (nextMode === "idle") {
      plusOpen = false;
      plusPopover.classList.remove("open");
      btnPlus.classList.remove("active");
      inlineDrawer.classList.remove("open");
    }
    syncModeClassAndResize();
    if (nextMode !== "idle") {
      setTimeout(() => promptInput.focus(), 40);
    }
    if (nextMode === "chat") {
      renderMessages();
      scrollToBottom();
    }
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
    if (mode !== "idle") syncModeClassAndResize();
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

  function renderMessages() {
    const msgs = appState.messages || [];
    if (msgs.length === 0) {
      chatStream.innerHTML =
        `<div class="chat-empty">` +
        `<div class="chat-empty-title">你好，我是 Helix</div>` +
        `<div class="chat-empty-sub">直接告诉我你想做什么，或拖拽文件、截图、网页进来</div>` +
        `</div>`;
      return;
    }

    chatStream.innerHTML = msgs.map((m, idx) => {
      const isUser = m.role === "user";
      const isLastAssistant = !isUser && idx === msgs.length - 1;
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

      return `<div class="msg-row ${isUser ? "user" : "assistant"}" data-msg-id="${m.id}">` +
        avatarHtml +
        `<div class="msg-col">` +
        `<div class="bubble">${quoteHtml}${attsHtml}${bodyHtml}${interruptedHtml}</div>` +
        `<div class="msg-meta">${badgeHtml}${actionsHtml}</div>` +
        `</div></div>`;
    }).join("");
  }

  function scrollToBottom() {
    requestAnimationFrame(() => {
      chatStream.scrollTop = chatStream.scrollHeight;
    });
  }

  function openInlineDrawer(html) {
    inlineDrawer.innerHTML = html;
    inlineDrawer.classList.add("open");
    syncModeClassAndResize();
  }

  function closeInlineDrawer() {
    inlineDrawer.classList.remove("open");
    inlineDrawer.innerHTML = "";
    syncModeClassAndResize();
  }

  function submitCurrentInput(forceAi = false) {
    if (appState.isStreaming) {
      sendToHost({ action: "stopStream" });
      return;
    }

    const text = promptInput.value.trim();
    if (!text && attachments.length === 0) {
      if (mode === "input") setMode("chat");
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

  // Event Wiring
  idleOverlay.addEventListener("mousedown", (e) => {
    dragStart = { x: e.screenX, y: e.screenY, moved: false };
  });
  window.addEventListener("mousemove", (e) => {
    if (!dragStart) return;
    if (Math.hypot(e.screenX - dragStart.x, e.screenY - dragStart.y) > 6) {
      dragStart.moved = true;
      dragStart = null;
      sendToHost({ action: "startDrag" });
    }
  });
  window.addEventListener("mouseup", () => {
    if (dragStart && !dragStart.moved && mode === "idle") {
      setMode("input");
    }
    dragStart = null;
  });

  dnaAnchor.addEventListener("mousedown", (e) => {
    dragStart = { x: e.screenX, y: e.screenY, moved: false };
  });
  dnaAnchor.addEventListener("click", () => {
    if (mode !== "idle") setMode("idle");
  });

  btnPlus.addEventListener("click", () => {
    plusOpen = !plusOpen;
    plusPopover.classList.toggle("open", plusOpen);
    btnPlus.classList.toggle("active", plusOpen);
    if (!plusOpen) plusUrlRow.classList.remove("open");
    syncModeClassAndResize();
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
      syncModeClassAndResize();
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
      if (notes.length === 0) {
        showToast("暂无保存的记忆笔记，可在设置中心 → 记忆添加");
      } else {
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
      } else {
        showToast("尚未采集到外部应用感知，可在设置中心 → 感知开启");
      }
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
    syncModeClassAndResize();
  });
  document.getElementById("btnChatCollapse").addEventListener("click", () => setMode("idle"));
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
    if (mode === "input") syncModeClassAndResize();
  });

  promptInput.addEventListener("keydown", (e) => {
    if (e.isComposing) return;
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      submitCurrentInput(false);
    } else if (e.key === "Escape") {
      e.preventDefault();
      setMode("idle");
    }
  });

  // Paste image directly into Everything is Input!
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
          attachments.push({
            id: "paste-" + Date.now(),
            kind: "image",
            label: "粘贴的图片",
            base64ImageData: base64,
            mimeType: item.type
          });
          renderExtras();
        };
        reader.readAsDataURL(file);
        e.preventDefault();
      }
    }
  });

  // Delegated clicks inside chatStream & inlineDrawer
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
    if (regen) {
      sendToHost({ action: "regenerateLast" });
      return;
    }
    const link = e.target.closest("[data-open-url]");
    if (link) {
      e.preventDefault();
      sendToHost({ action: "directOpenResource", path: link.dataset.openUrl });
    }
  });

  inlineDrawer.addEventListener("click", (e) => {
    if (e.target.closest("[data-close-drawer]")) {
      closeInlineDrawer();
      return;
    }
    const openBtn = e.target.closest("[data-open-path]");
    if (openBtn) {
      sendToHost({ action: "directOpenResource", path: openBtn.dataset.openPath, id: openBtn.dataset.openId || null });
      closeInlineDrawer();
      return;
    }
    const scanBtn = e.target.closest("[data-scan-apps]");
    if (scanBtn) {
      sendToHost({ action: "scanApps" });
      closeInlineDrawer();
      return;
    }
    const settingsBtn = e.target.closest("[data-open-tab]");
    if (settingsBtn) {
      sendToHost({ action: "openSettings", tab: settingsBtn.dataset.openTab });
      closeInlineDrawer();
      return;
    }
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

      case "command":
        if (msg.command === "wakeInput") setMode("input");
        else if (msg.command === "wakeChat") {
          setMode("chat");
          if (msg.prefill) {
            promptInput.value = msg.prefill;
            promptInput.focus();
          }
        } else if (msg.command === "collapse") setMode("idle");
        break;

      case "attachmentAdded":
        if (mode === "idle") setMode("input");
        attachments.push(msg.attachment);
        renderExtras();
        break;

      case "actionExecuted":
        showToast(msg.text || "已执行");
        if (msg.collapse) setTimeout(() => setMode("idle"), 550);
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
        if (mode !== "chat") setMode("chat");
        else { renderMessages(); syncModeClassAndResize(); }
        scrollToBottom();
        break;

      case "chatDelta": {
        const target = appState.messages.find((m) => m.id === msg.id);
        if (target) {
          target.content += msg.delta;
          renderMessages();
          scrollToBottom();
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
        syncModeClassAndResize();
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
  // 60fps Luminous DNA Double-Helix Canvas Renderer
  // - Idle: Vertical braided 3D double helix with subtle base-pair rungs
  // - Input / Chat: Left braided helix anchor smoothly splits into:
  //   * Top Digital Strand (mint-cyan) along the top edge (lifts upward with Chat!)
  //   * Bottom Human Strand (lavender) along the bottom edge of the input bar
  // =========================================================================
  function renderHelixFrame() {
    const dpr = window.devicePixelRatio || 1;
    const w = gateRoot.clientWidth;
    const h = gateRoot.clientHeight;
    if (canvas.width !== Math.round(w * dpr) || canvas.height !== Math.round(h * dpr)) {
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
    }
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, w, h);

    const pal = PALETTES[appState.config.tintPreset || 0] || PALETTES[0];
    const speedFactor = appState.config.animationsEnabled === false ? 0 : (appState.config.helixSpeed ?? 1);
    const baseSpeed = appState.isStreaming ? 0.075 : (mode === "idle" ? 0.028 : 0.022);
    phase += baseSpeed * (speedFactor === 0 ? 0 : speedFactor === 2 ? 1.55 : 1.0);
    isTypingGlow *= 0.92;
    sendPulse *= 0.90;

    if (mode === "idle") {
      drawVerticalHelix(w, h, pal);
    } else {
      drawIntegratedStrands(w, h, pal);
    }
    requestAnimationFrame(renderHelixFrame);
  }

  function drawVerticalHelix(w, h, pal) {
    const cx = w / 2;
    const cy = h / 2;
    const sizeScale = [0.85, 1.0, 1.12][appState.config.helixSize ?? 1] || 1.0;
    const amp = 14.5 * sizeScale;
    const span = (h - 38) * Math.min(1.0, sizeScale);
    const steps = 64;

    // Rungs first
    for (let i = 4; i < steps - 4; i += 6) {
      const t = i / steps;
      const y = cy - span / 2 + t * span;
      const a = phase + t * Math.PI * 3.1;
      const x1 = cx + Math.sin(a) * amp;
      const x2 = cx - Math.sin(a) * amp;
      const depth = Math.abs(Math.cos(a));
      ctx.beginPath();
      ctx.moveTo(x1, y);
      ctx.lineTo(x2, y);
      ctx.strokeStyle = `rgba(186, 224, 255, ${0.12 + depth * 0.16})`;
      ctx.lineWidth = 1.2;
      ctx.stroke();
    }

    // Two depth-shaded glowing strands
    for (let s = 0; s < 2; s++) {
      const sign = s === 0 ? 1 : -1;
      const glowPrefix = s === 0 ? pal.glowD : pal.glowH;
      for (let i = 0; i < steps; i++) {
        const t = i / steps;
        const y = cy - span / 2 + t * span;
        const a = phase + t * Math.PI * 3.1;
        const x = cx + sign * Math.sin(a) * amp;
        const z = sign * Math.cos(a); // -1..1
        const r = 1.7 + (z + 1) * 0.95;
        const alpha = 0.36 + (z + 1) * 0.32;

        ctx.beginPath();
        ctx.arc(x, y, r * 2.5, 0, Math.PI * 2);
        ctx.fillStyle = `${glowPrefix}${alpha * 0.16})`;
        ctx.fill();

        ctx.beginPath();
        ctx.arc(x, y, r, 0, Math.PI * 2);
        ctx.fillStyle = `${glowPrefix}${alpha})`;
        ctx.fill();
      }
    }
  }

  function drawIntegratedStrands(w, h, pal) {
    const barCenterY = h - 38;
    const leftX = 14;
    const braidEndX = 56;
    const topY = 2.5;
    const bottomY = h - 2.5;

    // 1. Mini braided double-helix anchor in bottom-left
    const braidSteps = 28;
    for (let s = 0; s < 2; s++) {
      const sign = s === 0 ? 1 : -1;
      const glowPrefix = s === 0 ? pal.glowD : pal.glowH;
      for (let i = 0; i <= braidSteps; i++) {
        const t = i / braidSteps;
        const x = leftX + t * (braidEndX - leftX);
        const a = phase * 1.15 + t * Math.PI * 2.2;
        const envelope = Math.sin(t * Math.PI);
        const y = barCenterY + sign * Math.sin(a) * 9.5 * (0.45 + 0.55 * envelope);
        const z = sign * Math.cos(a);
        const alpha = 0.45 + (z + 1) * 0.27;
        const r = 1.55 + (z + 1) * 0.65;

        ctx.beginPath();
        ctx.arc(x, y, r * 2.2, 0, Math.PI * 2);
        ctx.fillStyle = `${glowPrefix}${alpha * 0.16})`;
        ctx.fill();

        ctx.beginPath();
        ctx.arc(x, y, r, 0, Math.PI * 2);
        ctx.fillStyle = `${glowPrefix}${alpha})`;
        ctx.fill();
      }
    }

    // 2. Top Digital Strand (mint-cyan) — gracefully arcs up to the top rim of the glass surface!
    const digitalIntensity = appState.isStreaming ? 0.96 : (mode === "chat" ? 0.72 : 0.62);
    const gradTop = ctx.createLinearGradient(0, 0, w, 0);
    const flowOffset = (Math.sin(phase * 1.4) + 1) * 0.5;
    gradTop.addColorStop(0, `${pal.glowD}0.15)`);
    gradTop.addColorStop(Math.max(0.08, Math.min(0.92, flowOffset)), `${pal.glowD}${digitalIntensity})`);
    gradTop.addColorStop(1, `${pal.glowD}0.18)`);

    ctx.save();
    ctx.beginPath();
    ctx.moveTo(26, topY);
    ctx.lineTo(w - 26, topY);
    ctx.strokeStyle = gradTop;
    ctx.lineWidth = appState.isStreaming ? 2.6 : 2.0;
    ctx.shadowColor = pal.digital;
    ctx.shadowBlur = appState.isStreaming ? 14 : 8;
    ctx.stroke();
    ctx.restore();

    // 3. Bottom Human Strand (lavender) — anchored along the bottom of the input bar!
    const humanIntensity = Math.min(1.0, 0.52 + isTypingGlow * 0.42 + sendPulse * 0.48);
    const gradBot = ctx.createLinearGradient(0, 0, w, 0);
    const hFlow = (Math.cos(phase * 1.1) + 1) * 0.5;
    gradBot.addColorStop(0, `${pal.glowH}0.24)`);
    gradBot.addColorStop(Math.max(0.1, Math.min(0.9, hFlow)), `${pal.glowH}${humanIntensity})`);
    gradBot.addColorStop(1, `${pal.glowH}0.16)`);

    ctx.save();
    ctx.beginPath();
    ctx.moveTo(26, bottomY);
    ctx.lineTo(w - 26, bottomY);
    ctx.strokeStyle = gradBot;
    ctx.lineWidth = 1.9 + isTypingGlow * 0.7;
    ctx.shadowColor = pal.human;
    ctx.shadowBlur = 7 + isTypingGlow * 8;
    ctx.stroke();
    ctx.restore();
  }

  // Standalone Demo Host (allows interactive preview in any browser without WebView2)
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
        `- 最后用费曼复述检验掌握程度\n\n` +
        `> 想开始的话，直接输入「我想学习」我就能一键把资料和工具都准备好。`;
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
      syncModeClassAndResize();
    }
  }

  // Expose helper for standalone preview harness
  window.HelixGateDemo = {
    setMode,
    onHostMessage,
    getState: () => appState
  };

  sendToHost({ action: "ready" });
  requestAnimationFrame(renderHelixFrame);
})();
