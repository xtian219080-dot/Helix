using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Services;
using Microsoft.Web.WebView2.Core;
using MessageBox = System.Windows.MessageBox;

namespace Helix.Desktop.Windows;

public partial class SettingsWindow : Window
{
    private readonly HelixAppController _controller;
    private readonly string _initialTab;
    private IntPtr _hwnd;
    private bool _webReady;
    private bool _revealed;
    private bool _cloakedViaDwm;

    public SettingsWindow(HelixAppController controller, string initialTab = "general")
    {
        _controller = controller;
        _initialTab = initialTab;
        InitializeComponent();

        // Set transparent background BEFORE EnsureCoreWebView2Async to prevent white init flash
        WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.EnableTransparentFramelessDwm(_hwnd);
            _cloakedViaDwm = Win32Interop.SetDwmCloak(_hwnd, true);
            var src = HwndSource.FromHwnd(_hwnd);
            if (src?.CompositionTarget is not null)
                src.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;
            src?.AddHook(WndProc);
        };
        Loaded += OnLoaded;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0014 /* WM_ERASEBKGND */)
        {
            handled = true;
            return new IntPtr(1);
        }
        return IntPtr.Zero;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await App.GetSharedWebViewEnvironmentAsync();
            await WebView.EnsureCoreWebView2Async(env);
            WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
            WebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            WebView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            WebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "helix.local",
                App.GetUiDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            bool Trusted(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="helix.local"&&u.IsDefaultPort&&u.AbsolutePath=="/settings.html";
            WebView.CoreWebView2.NavigationStarting+=(_,e)=>{if(!Trusted(e.Uri))e.Cancel=true;};
            WebView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                try
                {
                    if(!Trusted(args.Source))return;
                    using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                    string action = doc.RootElement.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";
                    if (action == "dragSettingsWindow")
                    {
                        try { DragMove(); } catch { }
                        return;
                    }
                    if (action == "firstPaintReady")
                    {
                        RevealAfterFirstPaint();
                        return;
                    }
                    await _controller.HandleWebMessageAsync(args.WebMessageAsJson, "settings");
                }
                catch { }
            };

            WebView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                _webReady = true;
                PostToWeb(new { type = "state", payload = _controller.BuildFullUiPayload() });
                SelectTab(_initialTab);
            };

            string glass = Uri.EscapeDataString(_controller.State.Config.GlassPreset ?? "soft");
            WebView.CoreWebView2.Navigate($"https://helix.local/settings.html?glass={glass}&v={Uri.EscapeDataString(_controller.State.Version)}");
        }
        catch (Exception ex)
        {
            RevealAfterFirstPaint();
            MessageBox.Show($"打开设置中心失败：{ex.Message}", "Helix 设置中心");
        }
    }

    public void RevealAfterFirstPaint()
    {
        if (_revealed) return;
        _revealed = true;
        Dispatcher.Invoke(() =>
        {
            if (_cloakedViaDwm)
            {
                Win32Interop.SetDwmCloak(_hwnd, false);
                _cloakedViaDwm = false;
            }
            Activate();
        });
    }

    public void SelectTab(string tab)
    {
        PostToWeb(new { type = "selectTab", tab });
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
