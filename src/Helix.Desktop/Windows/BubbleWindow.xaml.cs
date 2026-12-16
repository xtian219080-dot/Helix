using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Helix.Core;
using Helix.Core.Models;
using Helix.Core.Prime;
using Helix.Core.Storage;
using Helix.Desktop.Native;
using Helix.Desktop.Services;
using Microsoft.Web.WebView2.Core;

namespace Helix.Desktop.Windows;

/// <summary>
/// Non-focus-stealing (WS_EX_NOACTIVATE) Adaptive L3 Proactive Inquiry &amp; Dynamic Card surface.
/// Anchors beside the vertical DNA helix, DWM-cloaked until deterministic firstPaintReady.
/// </summary>
public partial class BubbleWindow : Window
{
    private readonly HelixAppController _controller;
    private IntPtr _hwnd;
    private bool _webReady;
    private bool _revealed;
    private bool _cloakedViaDwm;
    private PrimeDecision? _pendingDecision;

    public BubbleWindow(HelixAppController controller)
    {
        _controller = controller;
        InitializeComponent();

        WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            int ex = Win32Interop.GetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE);
            Win32Interop.SetWindowLongW(_hwnd, Win32Interop.GWL_EXSTYLE,
                ex | Win32Interop.WS_EX_TOOLWINDOW | Win32Interop.WS_EX_NOACTIVATE);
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
                    if (action == "firstPaintReady")
                    {
                        RevealAfterFirstPaint();
                        return;
                    }
                    await _controller.HandleWebMessageAsync(args.WebMessageAsJson, "bubble");
                }
                catch { }
            };

            WebView.CoreWebView2.NavigationCompleted += (_, _) =>
            {
                _webReady = true;
                if (_pendingDecision is not null)
                    PushDecision(_pendingDecision);
            };

            WebView.CoreWebView2.Navigate("https://helix.local/bubble.html");
        }
        catch { RevealAfterFirstPaint(); }
    }

    private void RevealAfterFirstPaint()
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
        });
    }

    public void ShowOffer(ProactiveOffer offer, GateWindow? gate)
    {
        var decision = PrimeDecisionEngine.FromProactiveOffer(offer, _controller.State);
        ShowDecision(decision, gate);
    }

    public void ShowDecision(PrimeDecision decision, GateWindow? gate)
    {
        _pendingDecision = decision;

        // Pick comfortable non-clipping height for card or unified 7-block Surface BEFORE showing
        double targetH = decision.Surface is not null
            ? 392
            : decision.Card?.CardType switch
            {
                "quick_choice" => 350,
                "comparison" => 340,
                "resource_bundle" => 295,
                "repetition_offer" => 250,
                _ => 220
            };
        if (Math.Abs(Height - targetH) > 2)
            Height = targetH;

        var work = SystemParameters.WorkArea;
        if (gate is not null)
        {
            double capsuleCenterX = _controller.State.Config.AnchorX > 0
                ? _controller.State.Config.AnchorX
                : work.Right - 46;
            double capsuleCenterY = _controller.State.Config.AnchorY > 0
                ? _controller.State.Config.AnchorY
                : work.Top + work.Height / 2.0;
            bool gateOnRight = capsuleCenterX > work.Left + work.Width / 2.0;
            Left = gateOnRight
                ? Compat.Clamp(capsuleCenterX - 42 - Width - 8, work.Left + 8, work.Right - Width - 8)
                : Compat.Clamp(capsuleCenterX + 42 + 8, work.Left + 8, work.Right - Width - 8);
            Top = Compat.Clamp(capsuleCenterY - Height / 2.0, work.Top + 8, work.Bottom - Height - 8);
        }
        else
        {
            Left = work.Right - Width - 20;
            Top = work.Bottom - Height - 20;
        }

        Show();
        if (_webReady) PushDecision(decision);
    }

    public void HideOffer()
    {
        _pendingDecision = null;
        Hide();
    }

    private void PushDecision(PrimeDecision decision)
    {
        string json = JsonSerializer.Serialize(new { type = "decision", decision }, HelixStore.JsonOptions);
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
