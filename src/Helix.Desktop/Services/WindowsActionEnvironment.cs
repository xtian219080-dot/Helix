using System.Diagnostics;
using System.Windows;
using Helix.Core.Actions;
using Helix.Core.Link;
using Helix.Core.Models;
using Helix.Desktop.Native;
using Application = System.Windows.Application;

namespace Helix.Desktop.Services;

/// <summary>
/// Real Windows implementation of IActionEnvironment.
/// - Launches ONLY authorized LinkResource paths (never arbitrary shell commands).
/// - Idempotently focuses already-running app windows instead of spawning duplicate instances.
/// - Verifies live OS processes &amp; visible window handles via Win32 EnumWindows + QueryFullProcessImageNameW.
/// - Writes and reads back system clipboard via STA WPF Clipboard API and compares SHA-256 digests
///   without ever logging clipboard body text.
/// </summary>
public sealed class WindowsActionEnvironment : IActionEnvironment
{
    public Task<AppLaunchResult> LaunchAuthorizedResourceAsync(LinkResource resource, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(resource.Path))
            return Task.FromResult(new AppLaunchResult(false, false, null, "资源路径为空", "资源路径为空"));

        try
        {
            if (!LinkCatalogService.IsWebsite(resource.Path))
            {
                // Idempotent check: focus existing visible window instead of spawning duplicates
                if (resource.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                    Win32Interop.FocusExistingWindowForExe(resource.Path))
                {
                    var existing = Win32Interop.FindVisibleWindowByExeOrName(resource.Path);
                    return Task.FromResult(new AppLaunchResult(
                        Invoked: true,
                        AlreadyRunning: true,
                        ProcessId: existing.Found ? (int)existing.Pid : null,
                        Detail: $"已切换到已运行的 {resource.Title}（PID {(existing.Found ? existing.Pid : 0)}）"));
                }

                var byTitle = Win32Interop.FindVisibleWindowByExeOrName(resource.Title);
                if (byTitle.Found && byTitle.Hwnd != IntPtr.Zero)
                {
                    Win32Interop.ShowWindow(byTitle.Hwnd, 9 /* SW_RESTORE */);
                    Win32Interop.SetForegroundWindow(byTitle.Hwnd);
                    return Task.FromResult(new AppLaunchResult(
                        Invoked: true,
                        AlreadyRunning: true,
                        ProcessId: (int)byTitle.Pid,
                        Detail: $"已切换到已运行的 {resource.Title}（PID {byTitle.Pid}）"));
                }
            }

            var proc = Process.Start(new ProcessStartInfo(resource.Path) { UseShellExecute = true });
            int? pid = null;
            try { pid = proc?.Id; } catch { }

            return Task.FromResult(new AppLaunchResult(
                Invoked: true,
                AlreadyRunning: false,
                ProcessId: pid,
                Detail: $"已发起启动 {resource.Title}"));
        }
        catch (Exception ex)
        {
            return Task.FromResult(new AppLaunchResult(false, false, null, "启动异常", ex.Message));
        }
    }

    public async Task<AppVerifyResult> VerifyAppRunningAsync(LinkResource resource, int timeoutMs, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddMilliseconds(Math.Max(800, timeoutMs));

        if (LinkCatalogService.IsWebsite(resource.Path))
        {
            await Task.Delay(300, ct);
            string[] browsers = ["chrome", "msedge", "firefox", "brave"];
            foreach (string b in browsers)
            {
                var found = Win32Interop.FindVisibleWindowByExeOrName(b);
                if (found.Found)
                {
                    return new AppVerifyResult(
                        Verified: false,
                        Unverified: true,
                        Pid: found.Pid,
                        WindowTitle: "",
                        Detail: $"浏览器进程已存在（PID {found.Pid}），网页标签内容需手动确认");
                }
            }
            return new AppVerifyResult(false, true, 0, "", "已向系统提交网页打开请求，但未检测到可见浏览器窗口");
        }

        while (DateTimeOffset.UtcNow <= deadline)
        {
            ct.ThrowIfCancellationRequested();

            var match = Win32Interop.FindVisibleWindowByExeOrName(resource.Path);
            if (!match.Found && !string.IsNullOrWhiteSpace(resource.Title))
                match = Win32Interop.FindVisibleWindowByExeOrName(resource.Title);

            if (match.Found)
            {
                return new AppVerifyResult(
                    Verified: true,
                    Unverified: false,
                    Pid: match.Pid,
                    WindowTitle: match.WindowTitle,
                    Detail: $"已通过 Win32 句柄校验：PID {match.Pid}，HWND 0x{match.Hwnd.ToInt64():X}");
            }

            await Task.Delay(160, ct);
        }

        return new AppVerifyResult(
            Verified: false,
            Unverified: false,
            Pid: 0,
            WindowTitle: "",
            Detail: $"在 {timeoutMs}ms 内未检测到「{resource.Title}」的可见窗口或进程");
    }

    public async Task<ClipboardWriteResult> WriteClipboardTextAsync(string text, CancellationToken ct)
    {
        if (Application.Current is null)
            return new ClipboardWriteResult(false, "WPF Dispatcher 不可用");

        for (int attempt = 0; attempt < 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    System.Windows.Clipboard.SetText(text, System.Windows.TextDataFormat.UnicodeText);
                });
                return new ClipboardWriteResult(true);
            }
            catch (Exception ex) when (attempt < 2)
            {
                await Task.Delay(75, ct);
                _ = ex;
            }
            catch (Exception ex)
            {
                return new ClipboardWriteResult(false, ex.Message);
            }
        }
        return new ClipboardWriteResult(false, "剪贴板被其他进程占用");
    }

    public async Task<ClipboardReadBackResult> ReadBackClipboardHashAsync(CancellationToken ct)
    {
        if (Application.Current is null)
            return new ClipboardReadBackResult(false, false, 0, "", "WPF Dispatcher 不可用");

        try
        {
            string? readText = null;
            bool hasText = false;
            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                hasText = System.Windows.Clipboard.ContainsText(System.Windows.TextDataFormat.UnicodeText) ||
                          System.Windows.Clipboard.ContainsText();
                if (hasText)
                    readText = System.Windows.Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText);
            });

            if (!hasText || readText is null)
                return new ClipboardReadBackResult(true, false, 0, "", "系统剪贴板当前不含文本");

            string sha = ActionExecutor.ComputeSha256Hex(readText);
            return new ClipboardReadBackResult(true, true, readText.Length, sha, "已通过平台剪贴板 API 读回摘要");
        }
        catch (Exception ex)
        {
            return new ClipboardReadBackResult(false, false, 0, "", ex.Message);
        }
    }
}
