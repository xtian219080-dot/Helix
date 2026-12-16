/* Helix v0.19 — Shared 7-Block Adaptive Output Renderer
   Renders AdaptiveSurface JSON across L3 Bubble, Gate Focus Surface, and Inline Chat Messages.
   Primitives: summary, checklist, resources, compare, choice, keypoints, status + steeringChips. */
(() => {
  const esc = (s) => {
    if (window.HelixMarkdown && typeof window.HelixMarkdown.escapeHtml === "function") {
      return window.HelixMarkdown.escapeHtml(s ?? "");
    }
    return String(s ?? "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  };

  function renderActionBtn(act, idxKey, extraClass = "") {
    if (!act || !act.label) return "";
    const style = act.style === "primary" ? "primary" : (act.style === "ghost" ? "ghost" : "");
    return `<button class="hx-btn ${style} ${extraClass}" data-hx-act="${esc(idxKey)}">${esc(act.label)}</button>`;
  }

  /**
   * Renders an AdaptiveSurface into a DOM container with full interactive delegation.
   * @param {HTMLElement} container
   * @param {object} surface - AdaptiveSurface JSON
   * @param {object} opts - { compact, inline, showHeader, onToggleCheck, onAction, onSteer, onClose, onSwitchToChat }
   */
  function renderSurface(container, surface, opts = {}) {
    if (!container) return;
    if (!surface || !Array.isArray(surface.blocks) || surface.blocks.length === 0) {
      container.innerHTML = "";
      return;
    }

    const compact = Boolean(opts.compact);
    const inline = Boolean(opts.inline);
    const showHeader = opts.showHeader !== false;

    // Local transient state for choice selection (keyed by blockIndex)
    const choiceState = surface.__choiceState || (surface.__choiceState = {});
    const actionMap = new Map();
    let actSeq = 0;
    const registerAction = (act) => {
      const key = `a_${++actSeq}`;
      actionMap.set(key, act);
      return key;
    };

    const parts = [];
    const cls = `hx-surface ${compact ? "is-compact" : ""} ${inline ? "is-inline" : ""}`;
    parts.push(`<div class="${cls}">`);

    if (showHeader && (surface.title || surface.subtitle)) {
      parts.push(`<div class="hx-surface-head">`);
      parts.push(`<div>`);
      if (surface.title) parts.push(`<div class="hx-surface-title">${esc(surface.title)}</div>`);
      if (surface.subtitle) parts.push(`<div class="hx-surface-sub">${esc(surface.subtitle)}</div>`);
      parts.push(`</div>`);
      if (!compact && !inline) {
        parts.push(`<div class="hx-surface-head-acts">`);
        if (typeof opts.onSwitchToChat === "function") {
          parts.push(`<button class="hx-btn ghost" data-hx-switch-chat="1" title="查看完整对话流">切回对话</button>`);
        }
        if (typeof opts.onClose === "function") {
          parts.push(`<button class="hx-btn ghost" data-hx-close-surface="1" title="收起这张聚焦卡片">完成收起</button>`);
        }
        parts.push(`</div>`);
      }
      parts.push(`</div>`);
    }

    surface.blocks.forEach((b, bIdx) => {
      const kind = (b.kind || "summary").toLowerCase();

      if (kind === "checklist") {
        const items = Array.isArray(b.items) ? b.items : [];
        const doneCount = items.filter((i) => i.done).length;
        const pct = items.length > 0 ? Math.round((doneCount / items.length) * 100) : 0;
        parts.push(`<div class="hx-block" data-kind="checklist">`);
        parts.push(
          `<div class="hx-block-head">` +
          `<span class="hx-block-title">${esc(b.heading || "执行清单")}</span>` +
          `<span class="hx-block-meta">${doneCount}/${items.length} 完成</span>` +
          `</div>` +
          `<div class="hx-check-bar-wrap"><div class="hx-check-bar-fill" style="width:${pct}%"></div></div>` +
          `<div class="hx-check-list">`
        );
        items.forEach((it) => {
          const itemId = it.id || `item_${bIdx}`;
          const actHtml = it.action ? `<div class="hx-check-act">${renderActionBtn(it.action, registerAction(it.action))}</div>` : "";
          parts.push(
            `<div class="hx-check-item ${it.done ? "is-done" : ""}">` +
            `<button class="hx-check-box" data-hx-check="${esc(itemId)}" aria-label="勾选完成">${it.done ? "✓" : ""}</button>` +
            `<div class="hx-check-main">` +
            `<div class="hx-check-text">${esc(it.text)}</div>` +
            (it.note ? `<div class="hx-check-note">${esc(it.note)}</div>` : "") +
            actHtml +
            `</div></div>`
          );
        });
        parts.push(`</div></div>`);
        return;
      }

      if (kind === "resources") {
        const resList = Array.isArray(b.resources) ? b.resources : [];
        parts.push(`<div class="hx-block" data-kind="resources">`);
        if (b.heading) {
          parts.push(`<div class="hx-block-head"><span class="hx-block-title">${esc(b.heading)}</span><span class="hx-block-meta">${resList.length} 项</span></div>`);
        }
        parts.push(`<div class="hx-res-list">`);
        resList.forEach((r) => {
          const rowCls = r.isForgotten ? "is-forgotten" : (r.isNewDiscovery ? "is-new" : "");
          const badgeCls = r.isForgotten ? "forgotten" : (r.isNewDiscovery ? "discovery" : "");
          const act = r.primaryAction || {
            label: r.supportsHandoff ? "带背景打开" : "打开",
            type: r.supportsHandoff ? "handoff_resource" : "open_resource",
            target: r.id || r.pathOrUrl || "",
            style: "primary"
          };
          parts.push(
            `<div class="hx-res-row ${rowCls}">` +
            `<div class="hx-res-info">` +
            `<div class="hx-res-title-line">` +
            `<span class="hx-res-title" title="${esc(r.title)}">${esc(r.title)}</span>` +
            (r.badge ? `<span class="hx-badge ${badgeCls}">${esc(r.badge)}</span>` : "") +
            `</div>` +
            (r.reason ? `<div class="hx-res-reason" title="${esc(r.reason)}">${esc(r.reason)}</div>` : "") +
            `</div>` +
            renderActionBtn(act, registerAction(act)) +
            `</div>`
          );
        });
        parts.push(`</div></div>`);
        return;
      }

      if (kind === "compare") {
        const cols = Array.isArray(b.columns) ? b.columns : [];
        parts.push(`<div class="hx-block" data-kind="compare">`);
        if (b.heading) parts.push(`<div class="hx-block-head"><span class="hx-block-title">${esc(b.heading)}</span></div>`);
        parts.push(`<div class="hx-compare-grid">`);
        cols.forEach((c) => {
          parts.push(
            `<div class="hx-compare-col">` +
            `<div class="hx-compare-title"><span>${esc(c.title)}</span>${c.badge ? `<span class="hx-badge">${esc(c.badge)}</span>` : ""}</div>` +
            (Array.isArray(c.points) ? c.points.map((p) => `<div class="hx-compare-pt">• ${esc(p)}</div>`).join("") : "") +
            `</div>`
          );
        });
        parts.push(`</div></div>`);
        return;
      }

      if (kind === "choice") {
        const options = Array.isArray(b.options) ? b.options : [];
        const pickedId = choiceState[bIdx] || null;
        const picked = options.find((o) => o.id === pickedId);
        parts.push(`<div class="hx-block" data-kind="choice">`);
        if (b.heading) parts.push(`<div class="hx-block-title">${esc(b.heading)}</div>`);
        parts.push(`<div class="hx-choice-list">`);
        options.forEach((o) => {
          let st = "";
          if (pickedId) {
            if (o.isCorrect === true) st = "is-correct";
            else if (o.id === pickedId && o.isCorrect === false) st = "is-wrong";
            else if (o.id === pickedId) st = "is-picked";
          }
          parts.push(`<button class="hx-choice-btn ${st}" data-hx-choice-block="${bIdx}" data-hx-choice-id="${esc(o.id)}">${esc(o.label)}</button>`);
        });
        parts.push(`</div>`);
        if (picked && picked.feedback) {
          const prefix = picked.isCorrect === true ? "✓ " : (picked.isCorrect === false ? "💡 " : "");
          parts.push(`<div class="hx-choice-feedback">${prefix}${esc(picked.feedback)}</div>`);
        }
        parts.push(`</div>`);
        return;
      }

      if (kind === "keypoints") {
        const pts = Array.isArray(b.points) ? b.points : [];
        parts.push(`<div class="hx-block" data-kind="keypoints">`);
        if (b.heading) parts.push(`<div class="hx-block-title">${esc(b.heading)}</div>`);
        parts.push(`<ul class="hx-kp-list">` + pts.map((p) => `<li class="hx-kp-item"><span class="hx-kp-dot"></span><span>${esc(p)}</span></li>`).join("") + `</ul>`);
        parts.push(`</div>`);
        return;
      }

      if (kind === "status") {
        const tone = b.tone || "info";
        const acts = Array.isArray(b.actions) && b.actions.length > 0
          ? `<div class="hx-act-row">${b.actions.map((a) => renderActionBtn(a, registerAction(a))).join("")}</div>`
          : "";
        parts.push(
          `<div data-kind="status" class="hx-block is-status tone-${esc(tone)}">` +
          (b.heading ? `<div class="hx-block-title">${esc(b.heading)}</div>` : "") +
          (b.body ? `<div class="hx-summary-body">${esc(b.body)}</div>` : "") +
          acts +
          `</div>`
        );
        return;
      }

      // Default: summary
      const acts = Array.isArray(b.actions) && b.actions.length > 0
        ? `<div class="hx-act-row">${b.actions.map((a) => renderActionBtn(a, registerAction(a))).join("")}</div>`
        : "";
      parts.push(
        `<div class="hx-block" data-kind="summary">` +
        (b.heading ? `<div class="hx-block-title">${esc(b.heading)}</div>` : "") +
        (b.body ? `<div class="hx-summary-body">${esc(b.body)}</div>` : "") +
        acts +
        `</div>`
      );
    });

    // Bidirectional Steering Chips (let user steer AI direction or take lead in 1 click)
    const chips = Array.isArray(surface.steeringChips) ? surface.steeringChips : [];
    if (chips.length > 0 && !inline) {
      parts.push(`<div class="hx-steer-bar"><span class="hx-steer-label">双向引导：</span>`);
      chips.forEach((c, idx) => {
        parts.push(`<button class="hx-steer-chip" data-hx-steer-idx="${idx}">${esc(c.label)}</button>`);
      });
      parts.push(`</div>`);
    }

    parts.push(`</div>`);
    container.innerHTML = parts.join("");

    // Bind delegated click handler cleanly (replace prior listener via property)
    container.onclick = (ev) => {
      const checkBtn = ev.target.closest("[data-hx-check]");
      if (checkBtn) {
        const itemId = checkBtn.dataset.hxCheck;
        if (typeof opts.onToggleCheck === "function") {
          opts.onToggleCheck(itemId, surface);
        } else {
          // Local optimistic toggle
          for (const b of surface.blocks) {
            if (Array.isArray(b.items)) {
              const found = b.items.find((i) => i.id === itemId);
              if (found) found.done = !found.done;
            }
          }
          renderSurface(container, surface, opts);
        }
        return;
      }

      const choiceBtn = ev.target.closest("[data-hx-choice-id]");
      if (choiceBtn) {
        const bIdx = Number(choiceBtn.dataset.hxChoiceBlock);
        const cId = choiceBtn.dataset.hxChoiceId;
        choiceState[bIdx] = cId;
        const opt = ((surface.blocks[bIdx] && surface.blocks[bIdx].options) || []).find((o) => o.id === cId);
        renderSurface(container, surface, opts);
        if (typeof opts.onChoicePicked === "function") opts.onChoicePicked(opt, bIdx);
        return;
      }

      const actBtn = ev.target.closest("[data-hx-act]");
      if (actBtn) {
        const act = actionMap.get(actBtn.dataset.hxAct);
        if (act && typeof opts.onAction === "function") opts.onAction(act);
        return;
      }

      const steerBtn = ev.target.closest("[data-hx-steer-idx]");
      if (steerBtn) {
        const chip = (surface.steeringChips || [])[Number(steerBtn.dataset.hxSteerIdx)];
        if (chip && typeof opts.onSteer === "function") opts.onSteer(chip);
        return;
      }

      if (ev.target.closest("[data-hx-switch-chat]") && typeof opts.onSwitchToChat === "function") {
        opts.onSwitchToChat();
        return;
      }

      if (ev.target.closest("[data-hx-close-surface]") && typeof opts.onClose === "function") {
        opts.onClose();
      }
    };
  }

  window.HelixBlocks = { renderSurface };
})();
