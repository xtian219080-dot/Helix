using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Helix.Core;
using Helix.Core.Models;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Services;
using Microsoft.Web.WebView2.Core;

namespace Helix.Desktop.Windows;

public partial class BubbleWindow : Window
{
    private readonly HelixAppController _controller;
    private IntPtr _hwnd;
    private bool _webReady;
    private ProactiveOffer? _pendingOffer;

    public BubbleWindow(HelixAppController controller)
    {
        _controller = controller;
        InitializeComponent();

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            int ex = Win32Interop.GetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE);
            Win32Interop.SetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE,
                ex | Win32Interop.WS_EX_TOOLWINDOW | Win32Interop.WS_EX_NOACTIVATE);
            Win32Interop.EnableTransparentFramelessDwm(_hwnd);
            var src = HwndSource.FromHwnd(_hwnd);
            if (src?.CompositionTarget is not null)
                src.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;
        };

        Loaded += OnLoaded;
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
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "helix.local",
                App.GetUiDirectory(),
                CoreWebView2HostResourceAccessKind.Allow);

            WebView.CoreWebView2.WebMessageReceived += async (_, args) =>
            {
                try { await _controller.HandleWebMessageAsync(args.WebMessageAsJson, "bubble"); }
                catch { }
            };

            WebView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                _webReady = true;
                if (_pendingOffer is not null)
                    PushOffer(_pendingOffer);
            };

            WebView.CoreWebView2.Navigate("https://helix.local/bubble.html");
        }
        catch { }
    }

    public void ShowOffer(ProactiveOffer offer, GateWindow? gate)
    {
        _pendingOffer = offer;
        var work = SystemParameters.WorkArea;
        if (gate is not null)
        {
            bool gateOnRight = gate.Left + gate.Width / 2.0 > work.Left + work.Width / 2.0;
            Left = gateOnRight
                ? Compat.Clamp(gate.Left - Width - 6, work.Left + 8, work.Right - Width - 8)
                : Compat.Clamp(gate.Left + gate.Width + 6, work.Left + 8, work.Right - Width - 8);
            Top = Compat.Clamp(gate.Top + 4, work.Top + 8, work.Bottom - Height - 8);
        }
        else
        {
            Left = work.Right - Width - 20;
            Top = work.Bottom - Height - 20;
        }

        Show();
        if (_webReady) PushOffer(offer);
    }

    public void HideOffer()
    {
        _pendingOffer = null;
        Hide();
    }

    private void PushOffer(ProactiveOffer offer)
    {
        string json = JsonSerializer.Serialize(new { type = "offer", offer }, HelixStore.JsonOptions);
        Dispatcher.BeginInvoke(() =>
        {
            try { WebView.CoreWebView2?.PostWebMessageAsJson(json); } catch { }
        });
    }
}
