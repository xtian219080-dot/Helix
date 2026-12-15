using System.Diagnostics;
using System.IO;
using System.Windows;
using Helix.Desktop.Native;
using Helix.Desktop.Services;
using Helix.Desktop.Windows;
using Microsoft.Web.WebView2.Core;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace Helix.Desktop;

public partial class App : Application
{
    private Mutex? _singleInstanceMutex;
    private HelixAppController? _controller;
    private GateWindow? _gateWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if NET48
        try
        {
            System.Net.ServicePointManager.SecurityProtocol |=
                System.Net.SecurityProtocolType.Tls12 | (System.Net.SecurityProtocolType)12288;
        }
        catch { }
        try { Win32Interop.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
#endif

        // Single-instance check
        _singleInstanceMutex = new Mutex(true, "Local\\Helix_v015_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        // Friendly reminder if user still has v0.14.1 running
        if (Win32Interop.IsAnyLegacyHelixRunning())
        {
            MessageBox.Show(
                "检测到旧版 Helix Strand 正在运行。请先从系统托盘退出旧版，再启动 Helix v0.15（已为你自动兼容迁移旧版数据）。",
                "Helix v0.15",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Check Edge WebView2 Runtime availability (built-in on Windows 11 & updated Windows 10)
        try
        {
            _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            var res = MessageBox.Show(
                "Helix v0.15 需要 Microsoft Edge WebView2 运行时来渲染现代玻璃界面。\n是否立即打开微软官方下载页面？",
                "Helix v0.15",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                try
                {
                    Process.Start(new ProcessStartInfo("https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download-section")
                    {
                        UseShellExecute = true
                    });
                }
                catch { }
            }
            Shutdown();
            return;
        }

        _controller = new HelixAppController();
        _gateWindow = new GateWindow(_controller);
        _controller.GateWindow = _gateWindow;
        _gateWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _gateWindow?.CleanupTray();
        _controller?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    public static string GetWebViewUserDataFolder()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Helix", "v015", "WebView2Cache");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetUiDirectory() =>
        Path.Combine(AppContext.BaseDirectory, "UI");
}
