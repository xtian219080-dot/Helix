using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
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

    private readonly HelixAppController _controller;
    private NotifyIcon? _tray;
    private HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private bool _webReady;
    private string _currentMode = "idle";
    private bool _fullscreenHidden;
    private bool _suppressDeactivateCollapse;

    // Anchor represents the resting center of the vertical DNA helix (DIPs)
    private double _anchorCenterX;
    private double _anchorCenterY;

    public GateWindow(HelixAppController controller)
    {
        _controller = controller;
        InitializeComponent();

        var work = SystemParameters.WorkArea;
        _anchorCenterX = controller.State.Config.AnchorX > 0
            ? Helix.Core.Compat.Clamp(controller.State.Config.AnchorX, work.Left + 44, work.Right - 44)
            : work.Right - 46;
        _anchorCenterY = controller.State.Config.AnchorY > 0
            ? Helix.Core.Compat.Clamp(controller.State.Config.AnchorY, work.Top + 96, work.Bottom - 96)
            : work.Top + work.Height / 2.0;

        Left = _anchorCenterX - Width / 2.0;
        Top = _anchorCenterY - Height / 2.0;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Deactivated += OnDeactivated;
        Drop += OnWindowDrop;
        DragOver += (_, e) => { e.Effects = System.Windows.DragDropEffects.Copy; e.Handled = true; };

        InitializeTray();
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
        Win32Interop.ApplyModernDwmStyle(_hwnd, tryAcrylic: true);

        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);

        Win32Interop.RegisterHotKey(_hwnd, HotkeyWake, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'H');
        Win32Interop.RegisterHotKey(_hwnd, HotkeySelect, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'S');
        Win32Interop.RegisterHotKey(_hwnd, HotkeyQuick, Win32Interop.MOD_ALT | Win32Interop.MOD_SHIFT | Win32Interop.MOD_NOREPEAT, 'Q');

        UpdateRoundedShape(34);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, App.GetWebViewUserDataFolder());
            await WebView.EnsureCoreWebView2Async(env);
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
        if (msg == Win32Interop.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == HotkeyWake || id == HotkeyQuick)
            {
                if (_currentMode == "idle") WakeAndOpenInput();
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
        // Non-destructive Ctrl+C copy with backup/restore so Alt+Shift+S works across browsers, PDFs, and editors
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
        if (_currentMode != "idle" && _controller.State.Config.ClickOutsideCollapse)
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

    public void WakeAndOpenInput()
    {
        if (_fullscreenHidden) SetFullscreenHidden(false);
        Show();
        Activate();
        PostToWeb(new { type = "command", command = "wakeInput" });
    }

    public void WakeAndOpenChat(string prefill = "")
    {
        if (_fullscreenHidden) SetFullscreenHidden(false);
        Show();
        Activate();
        PostToWeb(new { type = "command", command = "wakeChat", prefill });
    }

    public void CollapseToIdle()
    {
        PostToWeb(new { type = "command", command = "collapse" });
    }

    public void SetFullscreenHidden(bool hidden)
    {
        if (_fullscreenHidden == hidden) return;
        _fullscreenHidden = hidden;
        if (hidden && _currentMode == "idle") Hide();
        else if (!hidden) Show();
    }

    public void ResetPositionToRightCenter()
    {
        var work = SystemParameters.WorkArea;
        _anchorCenterX = work.Right - 46;
        _anchorCenterY = work.Top + work.Height / 2.0;
        _controller.State.Config.AnchorX = _anchorCenterX;
        _controller.State.Config.AnchorY = _anchorCenterY;
        _controller.SaveState();
        ApplyGateMode(_currentMode, (int)Height);
        Show();
    }

    public void BeginWindowDrag()
    {
        _suppressDeactivateCollapse = true;
        try
        {
            DragMove();
            // Save updated anchor position
            if (_currentMode == "idle")
            {
                _anchorCenterX = Left + Width / 2.0;
                _anchorCenterY = Top + Height / 2.0;
            }
            else
            {
                _anchorCenterX = Left + Width - 34;
                _anchorCenterY = Top + Height - 38;
            }
            _controller.State.Config.AnchorX = _anchorCenterX;
            _controller.State.Config.AnchorY = _anchorCenterY;
            _controller.SaveState();
        }
        catch { }
        finally { _suppressDeactivateCollapse = false; }
    }

    public void ApplyGateMode(string mode, int requestedHeight)
    {
        _currentMode = mode;
        var work = SystemParameters.WorkArea;

        double targetW;
        double targetH;
        int radiusDip;

        if (mode == "idle")
        {
            targetW = 68;
            targetH = 178;
            radiusDip = 34;
        }
        else if (mode == "input")
        {
            targetW = 468;
            targetH = Helix.Core.Compat.Clamp(requestedHeight, 76, 320);
            radiusDip = targetH <= 84 ? 38 : 26;
        }
        else // chat
        {
            targetW = 468;
            targetH = Helix.Core.Compat.Clamp(requestedHeight, 260, Math.Min(640, work.Height - 48));
            radiusDip = 26;
        }

        double newLeft;
        double newTop;

        if (mode == "idle")
        {
            newLeft = Helix.Core.Compat.Clamp(_anchorCenterX - targetW / 2.0, work.Left + 8, work.Right - targetW - 8);
            newTop = Helix.Core.Compat.Clamp(_anchorCenterY - targetH / 2.0, work.Top + 8, work.Bottom - targetH - 8);
        }
        else
        {
            // Expand smoothly toward the screen center horizontally, and grow UPWARD keeping bottom input bar anchored!
            bool anchorOnRight = _anchorCenterX > work.Left + work.Width / 2.0;
            newLeft = anchorOnRight
                ? Helix.Core.Compat.Clamp(_anchorCenterX + 34 - targetW, work.Left + 12, work.Right - targetW - 12)
                : Helix.Core.Compat.Clamp(_anchorCenterX - 34, work.Left + 12, work.Right - targetW - 12);

            double barBottomY = Helix.Core.Compat.Clamp(_anchorCenterY + 38, work.Top + 120, work.Bottom - 16);
            newTop = Helix.Core.Compat.Clamp(barBottomY - targetH, work.Top + 12, work.Bottom - targetH - 12);
        }

        Width = targetW;
        Height = targetH;
        Left = newLeft;
        Top = newTop;

        UpdateRoundedShape(radiusDip);
        if (mode != "idle") Activate();
    }

    private void UpdateRoundedShape(int radiusDip)
    {
        if (_hwnd == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int pw = (int)Math.Round(Width * dpi.DpiScaleX);
        int ph = (int)Math.Round(Height * dpi.DpiScaleY);
        int pr = (int)Math.Round(radiusDip * dpi.DpiScaleX);
        Win32Interop.ApplyRoundedRegion(_hwnd, pw, ph, pr);
    }

    public void PostToWeb(object payload)
    {
        if (!_webReady || WebView.CoreWebView2 is null) return;
        string json = JsonSerializer.Serialize(payload, HelixStore.JsonOptions);
        Dispatcher.BeginInvoke(() =>
        {
            try { WebView.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
        });
    }
}
