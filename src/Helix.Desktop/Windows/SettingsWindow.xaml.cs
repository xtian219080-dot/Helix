using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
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

    public SettingsWindow(HelixAppController controller, string initialTab = "general")
    {
        _controller = controller;
        _initialTab = initialTab;
        InitializeComponent();

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win32Interop.ApplyModernDwmStyle(_hwnd, tryAcrylic: true);
            var dpi = VisualTreeHelper.GetDpi(this);
            Win32Interop.ApplyRoundedRegion(
                _hwnd,
                (int)Math.Round(Width * dpi.DpiScaleX),
                (int)Math.Round(Height * dpi.DpiScaleY),
                (int)Math.Round(22 * dpi.DpiScaleX));
        };

        Loaded += OnLoaded;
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
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "helix.local",
                App.GetUiDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            WebView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                try
                {
                    using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                    string action = doc.RootElement.TryGetProperty("action", out var a) ? a.GetString() ?? "" : "";
                    if (action == "dragSettingsWindow")
                    {
                        try { DragMove(); } catch { }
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

            WebView.CoreWebView2.Navigate("https://helix.local/settings.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"打开设置中心失败：{ex.Message}", "Helix 设置中心");
        }
    }

    public void SelectTab(string tab)
    {
        PostToWeb(new { type = "selectTab", tab });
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
