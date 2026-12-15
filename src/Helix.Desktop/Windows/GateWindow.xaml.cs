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

public partial class GateWindow : Window
{
    private const int HotkeyWake = 1;
    private const int HotkeySelect = 2;
    private const int HotkeyQuick = 3;

    // Exact shared margins so Idle (84x202) -> Awake (484x620) keeps the anchored corner
    // at the EXACT SAME screen pixel (0.0px jump, zero flicker!).
    private const double IdleW = 84;
    private const double IdleH = 202;
    private const double StageW = 484;
    private const double StageH = 620;
    private const double PadX = 8;
    private const double PadBottom = 12;

    private readonly HelixAppController _controller;
    private NotifyIcon? _tray;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private bool _webReady;
    private bool _isAwakeStage;
    private bool _fullscreenHidden;
    private bool _suppressDeactivateCollapse;

    // Resting center of the vertical DNA double helix (DIPs)
    private double _anchorCenterX;
    private double _anchorCenterY;
    private bool _anchorOnRight = true;

    public GateWindow(HelixAppController controller)
    {
        _controller = controller;
        InitializeComponent();

        var work = SystemParameters.WorkArea;
        _anchorCenterX = controller.State.Config.AnchorX > 0
            ? Compat.Clamp(controller.State.Config.AnchorX, work.Left + 44, work.Right - 44)
            : work.Right - 46;
        _anchorCenterY = controller.State.Config.AnchorY > 0
            ? Compat.Clamp(controller.State.Config.AnchorY, work.Top + 104, work.Bottom - 104)
            : work.Top + work.Height / 2.0;

        _anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;
        PositionIdleCompact(useAtomicWin32: false);

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Deactivated += OnDeactivated;
        Drop += OnWindowDrop;
        DragOver += (_, e) => { e.Effects = System.Windows.DragDropEffects.Copy; e.Handled = true; };

        InitializeTray();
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

    private void PositionIdleCompact(bool useAtomicWin32 = true)
    {
        var work = SystemParameters.WorkArea;
        double left = Compat.Clamp(_anchorCenterX - IdleW / 2.0, work.Left + 4, work.Right - IdleW - 4);
        double top = Compat.Clamp(_anchorCenterY - IdleH / 2.0, work.Top + 4, work.Bottom - IdleH - 4);
        _anchorCenterX = left + IdleW / 2.0;
        _anchorCenterY = top + IdleH / 2.0;
        _anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;

        if (useAtomicWin32)
            SetBoundsAtomic(left, top, IdleW, IdleH, activate: false);
        else
        {
            Left = left; Top = top; Width = IdleW; Height = IdleH;
        }
    }

    private void InitializeTray()
    {
        Icon? icon = null;
        string icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "helix.ico");
        if (File.Exists(icoPath))
            icon = new Icon(icoPath);

        _tray = new NotifyIcon
        {
            Text = "Helix v0.15",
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

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        if (_hwndSource?.CompositionTarget is not null)
            _hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
        _hwndSource?.AddHook(WndProc);

        Win32Interop.RegisterHotKey(_hwnd, HotkeyWake, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'H');
        Win32Interop.RegisterHotKey(_hwnd, HotkeySelect, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'S');
        Win32Interop.RegisterHotKey(_hwnd, HotkeyQuick, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'Q');
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, App.GetWebViewUserDataFolder());
            await WebView.EnsureCoreWebView2Async(env);
            WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            WebView.CoreWebView2.Settings.IsZoomControlEnabled = false;
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "helix.local",
                App.GetUiDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            WebView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                try
                {
                    await _controller.HandleWebMessageAsync(args.WebMessageAsJson, "gate");
                }
                catch { }
            };

            WebView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                _webReady = true;
                PostToWeb(new { type = "anchorSide", anchorOnRight = _anchorOnRight, padX = PadX, padBottom = PadBottom });
                _controller.BroadcastState();
            };

            WebView.CoreWebView2.Navigate("https://helix.local/gate.html");
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"初始化 Helix 界面失败：{ex.Message}", "Helix v0.15");
        }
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
        var work = SystemParameters.WorkArea;
        double stageH = Math.Min(StageH, Math.Max(420, work.Height - 16));

        // Exact current idle window outer edges so the anchored corner stays 100% immobile!
        double idleWinLeft = Compat.Clamp(_anchorCenterX - IdleW / 2.0, work.Left + 4, work.Right - IdleW - 4);
        double idleWinRight = idleWinLeft + IdleW;
        double idleWinBottom = Compat.Clamp(_anchorCenterY + IdleH / 2.0, work.Top + IdleH + 4, work.Bottom - 4);

        _anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;

        double stageLeft = _anchorOnRight
            ? Compat.Clamp(idleWinRight - StageW, work.Left + 4, work.Right - StageW - 4)
            : Compat.Clamp(idleWinLeft, work.Left + 4, work.Right - StageW - 4);

        double stageTop = Compat.Clamp(idleWinBottom - stageH, work.Top + 4, work.Bottom - stageH - 4);
        double stageBottom = stageTop + stageH;

        // Exact offset of the capsule inside the expanded stage so t=0 matches idle to 0.00px!
        double idleBottomPad = (stageBottom - idleWinBottom) + PadBottom;
        double idleSidePad = _anchorOnRight
            ? (stageLeft + StageW - idleWinRight) + PadX
            : (idleWinLeft - stageLeft) + PadX;

        // Send exact pre-expanded anchor BEFORE atomic SetWindowPos so WebView2 never renders a centered frame!
        PostToWeb(new
        {
            type = "stageReady",
            targetMode,
            prefill,
            anchorOnRight = _anchorOnRight,
            idleSidePad,
            idleBottomPad,
            awakeSidePad = PadX,
            awakeBottomPad = Math.Max(PadBottom, Math.Min(idleBottomPad, stageH - 120))
        });

        _suppressDeactivateCollapse = true;
        try
        {
            _isAwakeStage = true;
            _controller.SetGateExpanded(true);
            SetBoundsAtomic(stageLeft, stageTop, StageW, stageH, activate: true);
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
        PositionIdleCompact(useAtomicWin32: true);
        PostToWeb(new { type = "anchorSide", anchorOnRight = _anchorOnRight, padX = PadX, padBottom = PadBottom });
    }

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
        _anchorOnRight = true;
        _controller.State.Config.AnchorX = _anchorCenterX;
        _controller.State.Config.AnchorY = _anchorCenterY;
        _controller.SaveState();
        PostToWeb(new { type = "anchorSide", anchorOnRight = true, padX = PadX, padBottom = PadBottom });
        if (!_isAwakeStage) PositionIdleCompact(useAtomicWin32: true);
        else PrepareAwakeStage("input", "");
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
                _anchorCenterX = Compat.Clamp(Left + Width / 2.0, work.Left + 44, work.Right - 44);
                _anchorCenterY = Compat.Clamp(Top + Height / 2.0, work.Top + 104, work.Bottom - 104);
                _anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;
                PostToWeb(new { type = "anchorSide", anchorOnRight = _anchorOnRight, padX = PadX, padBottom = PadBottom });
            }
            else
            {
                _anchorCenterX = _anchorOnRight
                    ? Compat.Clamp(Left + StageW - PadX - 34, work.Left + 44, work.Right - 44)
                    : Compat.Clamp(Left + PadX + 34, work.Left + 44, work.Right - 44);
                _anchorCenterY = Compat.Clamp(Top + Height - PadBottom - 89, work.Top + 104, work.Bottom - 104);
            }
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
