(function (root, factory) {
  if (typeof module === "object" && module.exports) {
    module.exports = factory();
  } else {
    root.HelixVisual = factory();
  }
})(typeof globalThis !== "undefined" ? globalThis : window, function () {
  const PHASE_LABELS = {
    unknown: "未初始化",
    idle: "待机感知",
    awake: "已唤醒",
    perceiving: "感知输入",
    thinking: "理解与推理",
    acting: "执行动作",
    verifying: "结果验证",
    waiting: "等待回应",
    success: "已完成",
    error: "异常中断",
    offline: "离线 / 未连接"
  };

  const RUNG_LABELS = [
    "事情 ↔ 推理",
    "感知 ↔ 意图",
    "记忆 ↔ 上下文",
    "计划 ↔ 行动",
    "行动 ↔ 验证"
  ];

  function clamp(v, lo, hi) {
    return Math.max(lo, Math.min(hi, v));
  }

  /**
   * Pure deterministic visual mapper: deriveHelixVisual(stateSnapshot) -> visualState.
   * Mirrors Helix.Core.State.HelixVisualMapper 1:1.
   * Never mutates stateSnapshot and never fabricates activity when data is absent.
   */
  function deriveHelixVisual(snapshot) {
    const phase = snapshot && typeof snapshot.phase === "string" ? snapshot.phase : "unknown";
    if (!snapshot || phase === "unknown" || !PHASE_LABELS[phase]) {
      return {
        phase: "unknown",
        statusLabel: PHASE_LABELS.unknown,
        brightness: 0.50,
        saturation: 0.40,
        rotationSpeed: 0.0,
        cyanPulseMode: "muted",
        purplePulseMode: "muted",
        activeRungs: [false, false, false, false, false],
        rungBroken: false,
        contextLoadRatio: 0.0,
        accentMode: "neutral",
        dataPresent: false
      };
    }

    const ctx = snapshot.context || {};
    const budget = Math.max(1, Number(ctx.budgetTokens) || 3200);
    const used = Math.max(0, Number(ctx.usedTokens) || 0);
    const loadRatio = Math.round(clamp(used / budget, 0, 1) * 1000) / 1000;

    const hasMatter = Boolean(snapshot.activeMatter && snapshot.activeMatter.id);
    const perc = snapshot.perception || {};
    const hasSense = (perc.status === "active" || perc.status === "idle") && Boolean(perc.lastEventUtc);
    const hasMemoryHit = Boolean(snapshot.memory && Number(snapshot.memory.hitCount) > 0);
    const actStatus = snapshot.action && snapshot.action.status ? snapshot.action.status : "idle";
    const hasAction = ["planning", "running", "verifying", "succeeded", "partial", "failed"].includes(actStatus);

    const out = {
      phase,
      statusLabel: PHASE_LABELS[phase],
      brightness: 0.56,
      saturation: 0.85,
      rotationSpeed: 0.55,
      cyanPulseMode: "none",
      purplePulseMode: "none",
      activeRungs: [false, false, false, false, false],
      rungBroken: false,
      contextLoadRatio: loadRatio,
      accentMode: "normal",
      dataPresent: true
    };

    switch (phase) {
      case "idle":
        out.brightness = 0.56;
        out.saturation = 0.85;
        out.rotationSpeed = 0.55;
        out.cyanPulseMode = "none";
        out.purplePulseMode = "none";
        out.activeRungs = [hasMatter, false, false, false, false];
        break;
      case "awake":
        out.brightness = 0.84;
        out.saturation = 1.0;
        out.rotationSpeed = 0.85;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "steady";
        out.activeRungs = [hasMatter, hasSense, hasMemoryHit, false, false];
        break;
      case "perceiving":
        out.brightness = 0.86;
        out.saturation = 1.0;
        out.rotationSpeed = 0.92;
        out.cyanPulseMode = "input_wave";
        out.purplePulseMode = "steady";
        out.activeRungs = [hasMatter, true, hasMemoryHit, false, false];
        break;
      case "thinking":
        out.brightness = 0.95;
        out.saturation = 1.0;
        out.rotationSpeed = 1.15;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "breathe";
        out.activeRungs = [true, hasSense, true, true, false];
        break;
      case "acting":
        out.brightness = 0.96;
        out.saturation = 1.0;
        out.rotationSpeed = 1.25;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "action_flow";
        out.activeRungs = [hasMatter, hasSense, hasMemoryHit, true, false];
        break;
      case "verifying":
        out.brightness = 0.94;
        out.saturation = 1.0;
        out.rotationSpeed = 1.05;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "closing_verify";
        out.activeRungs = [hasMatter, false, false, true, true];
        break;
      case "waiting":
        out.brightness = 0.74;
        out.saturation = 0.90;
        out.rotationSpeed = 0.65;
        out.cyanPulseMode = "breathe";
        out.purplePulseMode = "breathe";
        out.activeRungs = [hasMatter, hasSense, hasMemoryHit, hasAction, false];
        break;
      case "success":
        out.brightness = 0.96;
        out.saturation = 1.0;
        out.rotationSpeed = 0.85;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "complete_sweep";
        out.activeRungs = [true, true, true, true, true];
        out.accentMode = "success";
        break;
      case "error":
        out.brightness = 0.82;
        out.saturation = 0.95;
        out.rotationSpeed = 0.25;
        out.cyanPulseMode = "steady";
        out.purplePulseMode = "error_break";
        out.activeRungs = [hasMatter, false, false, true, false];
        out.rungBroken = true;
        out.accentMode = "error";
        break;
      case "offline":
        out.brightness = 0.44;
        out.saturation = 0.14;
        out.rotationSpeed = 0.0;
        out.cyanPulseMode = "none";
        out.purplePulseMode = "none";
        out.activeRungs = [false, false, false, false, false];
        out.accentMode = "offline";
        break;
    }

    return out;
  }

  return {
    PHASE_LABELS,
    RUNG_LABELS,
    deriveHelixVisual
  };
});
