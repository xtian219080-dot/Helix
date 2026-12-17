using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using Helix.Core;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Services;
using Microsoft.Web.WebView2.Core;
using Application = System.Windows.Application;

namespace Helix.Desktop.Windows;

/// <summary>
/// Primary Helix Gate surface (vertical DNA double helix -> horizontal Input bar -> Chat stream).
///
/// Zero-flicker architecture:
/// 1. Startup cloak: Window starts DWM-cloaked (DWMWA_CLOAK=1) and WebView.DefaultBackgroundColor=Transparent
///    is configured BEFORE EnsureCoreWebView2Async. Window uncloaks ONLY after gate.js emits deterministic
///    `firstPaintReady` (initial state restored + theme applied + first Canvas DNA frame committed).
/// 2. Fixed-stage + Win32 SetWindowRgn idle clipping: The WebView2 HWND stays at a fixed stage size
///    (484 x stageH) permanently so expanding/collapsing NEVER resizes WebView2, NEVER reallocates
///    DirectComposition swapchains, and NEVER clears the Canvas buffer. In idle mode a rectangular
///    Win32 clip region restricts both presentation and mouse hit-testing strictly to the 84x202
///    DNA capsule area so clicks outside pass straight through to underlying apps.
/// </summary>
public partial class GateWindow : Window
{
    private const int HotkeyWake = 1;
    private const int HotkeySelect = 2;
    private const int HotkeyQuick = 3;

    private const double IdleW = 84;
    private const double IdleH = 202;
    private const double MaxStageW = 484;
    private const double MaxStageH = 620;
    private const double PadX = 8;
    private const double PadBottom = 12;

    private readonly HelixAppController _controller;
    private NotifyIcon? _tray;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private bool _webReady;
    private bool _firstPaintRevealed;
    private bool _cloakedViaDwm;
    private bool _parkedOffscreen;
    private bool _isAwakeStage;
    private bool _fullscreenHidden;
    private bool _suppressDeactivateCollapse;

    // Resting center of the vertical DNA double helix (DIPs)
    private double _anchorCenterX;
    private double _anchorCenterY;
    private bool _anchorOnRight = true;

    // Computed fixed-stage geometry (DIPs)
    private double _stageW = MaxStageW;
    private double _stageH = MaxStageH;
    private double _stageLeft;
    private double _stageTop;
    private double _idleLocalLeft;
    private double _idleLocalTop;
    private double _idleSidePad = PadX;
    private double _idleBottomPad = PadBottom;
    private double _awakeBottomPad = PadBottom;

    public GateWindow(HelixAppController controller)
    {
        _controller = controller;
        InitializeComponent();

        // CRITICAL: Set transparent default background BEFORE WebView2 core initializes
        // so Chromium never paints an initial white frame!
        WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;

        var work = SystemParameters.WorkArea;
        _anchorCenterX = controller.State.Config.AnchorX > 0
            ? Compat.Clamp(controller.State.Config.AnchorX, work.Left + 44, work.Right - 44)
            : work.Right - 46;
        _anchorCenterY = controller.State.Config.AnchorY > 0
            ? Compat.Clamp(controller.State.Config.AnchorY, work.Top + 104, work.Bottom - 104)
            : work.Top + work.Height / 2.0;

        ComputeStageGeometry();
        Left = _stageLeft;
        Top = _stageTop;
        Width = _stageW;
        Height = _stageH;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Deactivated += OnDeactivated;
        Drop += OnWindowDrop;
        DragOver += (_, e) => { e.Effects = System.Windows.DragDropEffects.Copy; e.Handled = true; };

        InitializeTray();
    }

    private void ComputeStageGeometry()
    {
        var work = SystemParameters.WorkArea;
        _stageW = Math.Min(MaxStageW, Math.Max(360, work.Width - 16));
        _stageH = Math.Min(MaxStageH, Math.Max(420, work.Height - 16));

        double idleWinLeft = Compat.Clamp(_anchorCenterX - IdleW / 2.0, work.Left + 4, work.Right - IdleW - 4);
        double idleWinTop = Compat.Clamp(_anchorCenterY - IdleH / 2.0, work.Top + 4, work.Bottom - IdleH - 4);
        double idleWinRight = idleWinLeft + IdleW;
        double idleWinBottom = idleWinTop + IdleH;

        _anchorCenterX = idleWinLeft + IdleW / 2.0;
        _anchorCenterY = idleWinTop + IdleH / 2.0;
        _anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;

        _stageLeft = _anchorOnRight
            ? Compat.Clamp(idleWinRight - _stageW, work.Left + 4, work.Right - _stageW - 4)
            : Compat.Clamp(idleWinLeft, work.Left + 4, work.Right - _stageW - 4);
        _stageTop = Compat.Clamp(idleWinBottom - _stageH, work.Top + 4, work.Bottom - _stageH - 4);

        _idleLocalLeft = Compat.Clamp(idleWinLeft - _stageLeft, 0, Math.Max(0, _stageW - IdleW));
        _idleLocalTop = Compat.Clamp(idleWinTop - _stageTop, 0, Math.Max(0, _stageH - IdleH));

        _idleSidePad = _anchorOnRight
            ? (_stageW - (_idleLocalLeft + IdleW)) + PadX
            : _idleLocalLeft + PadX;
        _idleBottomPad = (_stageH - (_idleLocalTop + IdleH)) + PadBottom;
        _awakeBottomPad = Math.Max(PadBottom, Math.Min(_idleBottomPad, _stageH - 120));
    }

    private void ApplyIdleClipRegion()
    {
        if (_hwnd == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int x1 = (int)Math.Floor(_idleLocalLeft * dpi.DpiScaleX);
        int y1 = (int)Math.Floor(_idleLocalTop * dpi.DpiScaleY);
        int x2 = (int)Math.Ceiling((_idleLocalLeft + IdleW) * dpi.DpiScaleX);
        int y2 = (int)Math.Ceiling((_idleLocalTop + IdleH) * dpi.DpiScaleY);
        Win32Interop.ApplyRectClipRegion(_hwnd, x1, y1, x2, y2);
    }

    private void SetBoundsAtomic(double dipLeft, double dipTop, double dipWidth, double dipHeight, bool activate = false)
    {
        if (_hwnd == IntPtr.Zero)
        {
            Left = dipLeft;
            Top = dipTop;
            Width = dipWidth;
            Height = dipHeight;
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        int px = (int)Math.Round(dipLeft * dpi.DpiScaleX);
        int py = (int)Math.Round(dipTop * dpi.DpiScaleY);
        int pw = (int)Math.Round(dipWidth * dpi.DpiScaleX);
        int ph = (int)Math.Round(dipHeight * dpi.DpiScaleY);

        uint flags = Win32Interop.SWP_SHOWWINDOW | (activate ? 0u : Win32Interop.SWP_NOACTIVATE);
        Win32Interop.SetWindowPos(_hwnd, Win32Interop.HWND_TOPMOST, px, py, pw, ph, flags);
    }

    private void PostStageGeometry()
    {
        PostToWeb(new
        {
            type = "anchorSide",
            anchorOnRight = _anchorOnRight,
            idleSidePad = _idleSidePad,
            idleBottomPad = _idleBottomPad,
            awakeSidePad = PadX,
            awakeBottomPad = _awakeBottomPad,
            padX = PadX,
            padBottom = PadBottom
        });
    }

    private void InitializeTray()
    {
        Icon? icon = null;
        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "helix.ico");
        if (File.Exists(icoPath))
            icon = new Icon(icoPath);

        _tray = new NotifyIcon
        {
            Text = "Helix v" + _controller.State.Version,
            Icon = icon ?? SystemIcons.Application,
            Visible = true
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("唤醒 Helix  (Alt+Shift+H)", null, (_, _) => WakeAndOpenInput());
        menu.Items.Add("设置中心", null, (_, _) => _controller.OpenSettings("general"));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("回到右侧中央", null, (_, _) => ResetPositionToRightCenter());
        menu.Items.Add("退出 Helix", null, (_, _) => Application.Current.Shutdown());

        _tray.ContextMenuStrip = menu;
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) WakeAndOpenInput();
        };
    }

    public void CleanupTray()
    {
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }
        if (_hwnd != IntPtr.Zero)
        {
            Win32Interop.UnregisterHotKey(_hwnd, HotkeyWake);
            Win32Interop.UnregisterHotKey(_hwnd, HotkeySelect);
            Win32Interop.UnregisterHotKey(_hwnd, HotkeyQuick);
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        int ex = Win32Interop.GetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE);
        Win32Interop.SetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE, ex | Win32Interop.WS_EX_TOOLWINDOW);
        Win32Interop.EnableTransparentFramelessDwm(_hwnd);

        // Cloak at DWM level BEFORE first presentation so zero uninitialized/white/blank frames ever appear!
        _cloakedViaDwm = Win32Interop.SetDwmCloak(_hwnd, true);
        if (!_cloakedViaDwm)
        {
            _parkedOffscreen = true;
            Left = -32000;
            Top = -32000;
        }
        StartupTracer.Mark("hwnd_initialized_cloaked", _cloakedViaDwm ? "dwm_cloak" : "offscreen_fallback");

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        if (_hwndSource?.CompositionTarget is not null)
            _hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
        _hwndSource?.AddHook(WndProc);

        ApplyIdleClipRegion();

        Win32Interop.RegisterHotKey(_hwnd, HotkeyWake, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'H');
        Win32Interop.RegisterHotKey(_hwnd, HotkeySelect, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'S');
        Win32Interop.RegisterHotKey(_hwnd, HotkeyQuick, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'Q');
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await App.GetSharedWebViewEnvironmentAsync();
            StartupTracer.Mark("webview2_env_ready");
            await WebView.EnsureCoreWebView2Async(env);
            StartupTracer.Mark("webview2_core_ready");

            WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            WebView.CoreWebView2.Settings.IsZoomControlEnabled = false;
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "helix.local",
                App.GetUiDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            bool IsGate(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.Scheme=="https" && uri.Host=="helix.local" && uri.IsDefaultPort && uri.AbsolutePath=="/gate.html";
            WebView.CoreWebView2.NavigationStarting+=(_,e)=>{if(!IsGate(e.Uri))e.Cancel=true;};
            WebView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                try
                {
                    if(!IsGate(args.Source))return;
                    await _controller.HandleWebMessageAsync(args.WebMessageAsJson, "gate");
                }
                catch { }
            };

            WebView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                _webReady = true;
                StartupTracer.Mark("html_css_loaded");
                PostStageGeometry();
                _controller.BroadcastState();
            };

            // Pass initial glass preset in query string so HTML/JS applies exact theme synchronously before first frame!
            string glass = Uri.EscapeDataString(_controller.State.Config.GlassPreset ?? "soft");
            WebView.CoreWebView2.Navigate($"https://helix.local/gate.html?glass={glass}&v={Uri.EscapeDataString(_controller.State.Version)}");
        }
        catch (Exception ex)
        {
            RevealAfterFirstPaint("init_error_fallback");
            System.Windows.MessageBox.Show($"初始化 Helix 界面失败：{ex.Message}", "Helix");
        }
    }

    /// <summary>
    /// Deterministic reveal triggered by gate.js ONLY after theme applied + first Canvas DNA frame committed.
    /// </summary>
    public void RevealAfterFirstPaint(string? detail = null)
    {
        if (_firstPaintRevealed) return;
        _firstPaintRevealed = true;

        Dispatcher.Invoke(() =>
        {
            if (!_isAwakeStage)
                ApplyIdleClipRegion();

            if (_parkedOffscreen)
            {
                _parkedOffscreen = false;
                SetBoundsAtomic(_stageLeft, _stageTop, _stageW, _stageH, activate: false);
            }
            if (_cloakedViaDwm)
            {
                Win32Interop.SetDwmCloak(_hwnd, false);
                _cloakedViaDwm = false;
            }
            StartupTracer.Mark("window_shown", detail);
            StartupTracer.Mark("ui_stable");
            _controller.FlushStartupDiagnostics();
        });
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0014 /* WM_ERASEBKGND */)
        {
            handled = true;
            return new IntPtr(1);
        }
        if (msg == Win32Interop.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == HotkeyWake || id == HotkeyQuick)
            {
                if (!_isAwakeStage) WakeAndOpenInput();
                else CollapseToIdle();
                handled = true;
            }
            else if (id == HotkeySelect)
            {
                _ = CaptureSelectionAndWakeAsync();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private async Task CaptureSelectionAndWakeAsync()
    {
        string? backup = null;
        try { if (System.Windows.Clipboard.ContainsText()) backup = System.Windows.Clipboard.GetText(); } catch { }

        try
        {
            SendKeys.SendWait("^c");
            await Task.Delay(90);
            string selected = System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : "";
            if (backup is not null)
            {
                try { System.Windows.Clipboard.SetText(backup); } catch { }
            }

            WakeAndOpenInput();
            if (!string.IsNullOrWhiteSpace(selected) && selected != backup)
            {
                PostToWeb(new
                {
                    type = "attachmentAdded",
                    attachment = new
                    {
                        id = Guid.NewGuid().ToString("N")[..8],
                        kind = "context",
                        label = "选中文本",
                        previewText = selected.Length > 4000 ? selected[..4000] : selected
                    }
                });
            }
        }
        catch
        {
            WakeAndOpenInput();
        }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_suppressDeactivateCollapse) return;
        if (_isAwakeStage && _controller.State.Config.ClickOutsideCollapse)
        {
            CollapseToIdle();
        }
    }

    private void OnWindowDrop(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)) return;
        if (e.Data.GetData(System.Windows.DataFormats.FileDrop) is not string[] files) return;

        WakeAndOpenInput();
        foreach (string file in files.Take(6))
        {
            var att = HelixAppController.BuildAttachmentFromFile(file);
            if (att is not null)
                PostToWeb(new { type = "attachmentAdded", attachment = att });
        }
    }

    public void PrepareAwakeStage(string targetMode = "input", string prefill = "")
    {
        if (_fullscreenHidden) SetFullscreenHidden(false);

        // Zero HWND resize, zero WebView2 swapchain reallocation: just unclip the already-rendered fixed stage!
        _suppressDeactivateCollapse = true;
        try
        {
            _isAwakeStage = true;
            _controller.SetGateExpanded(true);
            Win32Interop.ClearClipRegion(_hwnd);
            PostToWeb(new
            {
                type = "stageReady",
                targetMode,
                prefill,
                anchorOnRight = _anchorOnRight,
                idleSidePad = _idleSidePad,
                idleBottomPad = _idleBottomPad,
                awakeSidePad = PadX,
                awakeBottomPad = _awakeBottomPad
            });
            Activate();
        }
        finally
        {
            _suppressDeactivateCollapse = false;
        }
    }

    public void ShrinkToIdleCompact()
    {
        _isAwakeStage = false;
        _controller.SetGateExpanded(false);
        // Zero HWND resize: simply re-apply exact idle capsule clip region!
        ApplyIdleClipRegion();
        PostStageGeometry();
    }

    public System.Windows.Point PulseCenter => new System.Windows.Point(Left+_idleLocalLeft+IdleW/2,Top+_idleLocalTop+IdleH/2);
    public void WakeAndOpenInput() => PrepareAwakeStage("input", "");

    public void WakeAndOpenChat(string prefill = "") => PrepareAwakeStage("chat", prefill);

    public void CollapseToIdle()
    {
        if (!_isAwakeStage) return;
        PostToWeb(new { type = "command", command = "collapse" });
    }

    public void ApplyGateMode(string mode, int requestedHeight)
    {
        if (mode == "idle")
            ShrinkToIdleCompact();
        else if (!_isAwakeStage)
            PrepareAwakeStage(mode, "");
    }

    public void SetFullscreenHidden(bool hidden)
    {
        if (_fullscreenHidden == hidden) return;
        _fullscreenHidden = hidden;
        if (hidden && !_isAwakeStage) Hide();
        else if (!hidden) Show();
    }

    public void ResetPositionToRightCenter()
    {
        var work = SystemParameters.WorkArea;
        _anchorCenterX = work.Right - 46;
        _anchorCenterY = work.Top + work.Height / 2.0;
        ComputeStageGeometry();
        _controller.State.Config.AnchorX = _anchorCenterX;
        _controller.State.Config.AnchorY = _anchorCenterY;
        _controller.SaveState();

        SetBoundsAtomic(_stageLeft, _stageTop, _stageW, _stageH, activate: _isAwakeStage);
        if (!_isAwakeStage) ApplyIdleClipRegion();
        else Win32Interop.ClearClipRegion(_hwnd);
        PostStageGeometry();
        Show();
    }

    public void BeginWindowDrag()
    {
        _suppressDeactivateCollapse = true;
        try
        {
            DragMove();
            var work = SystemParameters.WorkArea;
            if (!_isAwakeStage)
            {
                double idleScreenLeft = Left + _idleLocalLeft;
                double idleScreenTop = Top + _idleLocalTop;
                _anchorCenterX = Compat.Clamp(idleScreenLeft + IdleW / 2.0, work.Left + 44, work.Right - 44);
                _anchorCenterY = Compat.Clamp(idleScreenTop + IdleH / 2.0, work.Top + 104, work.Bottom - 104);
            }
            else
            {
                _anchorCenterX = _anchorOnRight
                    ? Compat.Clamp(Left + _stageW - PadX - 34, work.Left + 44, work.Right - 44)
                    : Compat.Clamp(Left + PadX + 34, work.Left + 44, work.Right - 44);
                _anchorCenterY = Compat.Clamp(Top + _stageH - _awakeBottomPad - 89, work.Top + 104, work.Bottom - 104);
            }

            ComputeStageGeometry();
            SetBoundsAtomic(_stageLeft, _stageTop, _stageW, _stageH, activate: _isAwakeStage);
            if (!_isAwakeStage) ApplyIdleClipRegion();
            PostStageGeometry();

            _controller.State.Config.AnchorX = _anchorCenterX;
            _controller.State.Config.AnchorY = _anchorCenterY;
            _controller.SaveState();
        }
        catch { }
        finally { _suppressDeactivateCollapse = false; }
    }

    public void PostToWeb(object payload)
    {
        if (!_webReady || WebView.CoreWebView2 is null) return;
        string json = JsonSerializer.Serialize(payload, HelixStore.JsonOptions);
        if (Dispatcher.CheckAccess())
        {
            try { WebView.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
            return;
        }
        Dispatcher.BeginInvoke(() =>
        {
            try { WebView.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
        });
    }
}
