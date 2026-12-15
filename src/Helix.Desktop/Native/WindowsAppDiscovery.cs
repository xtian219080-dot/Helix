using System.IO;
using Microsoft.Win32;
using Helix.Core;
using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Desktop.Native;

/// <summary>
/// Auto-discovers installed Windows applications from Start Menu shortcuts, Registry App Paths,
/// and running visible windows, filtering out system components and uninstallers.
/// </summary>
internal static class WindowsAppDiscovery
{
    private static readonly string[] NoiseTitleFragments =
    [
        "uninstall", "卸载", "readme", "自述", "help", "帮助", "manual", "文档",
        "license", "website", "主页", "update", "updater", "修复", "repair"
    ];

    public static List<LinkResource> DiscoverAll()
    {
        var results = new List<LinkResource>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string title, string path, string kind = "app")
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            path = path.Trim().Trim('"');
            if (LinkCatalogService.IsSystemNoisePath(path)) return;
            if (string.IsNullOrWhiteSpace(title)) title = LinkCatalogService.CleanDisplayName(path);
            if (NoiseTitleFragments.Any(f => title.ContainsIgnoreCase(f))) return;
            if (!seenPaths.Add(path)) return;

            results.Add(new LinkResource
            {
                Title = title,
                Path = path,
                Kind = kind,
                AutoDiscovered = true,
                ShareWithAi = true
            });
        }

        // 1. Start Menu shortcuts (User + Common)
        foreach (var folder in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        })
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) continue;
            ScanShortcuts(folder, 0, TryAdd);
        }

        // 2. Registry App Paths (HKLM + HKCU)
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            try
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
                if (key is null) continue;
                foreach (string subName in key.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = key.OpenSubKey(subName);
                        string? exePath = sub?.GetValue("") as string;
                        if (string.IsNullOrWhiteSpace(exePath)) continue;
                        exePath = Environment.ExpandEnvironmentVariables(exePath!.Trim().Trim('"'));
                        if (File.Exists(exePath))
                            TryAdd(LinkCatalogService.CleanDisplayName(subName), exePath, "app");
                    }
                    catch { }
                }
            }
            catch { }
        }

        // 3. Currently visible user windows (catches portable / Store / QQ / WeChat apps!)
        uint selfPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        Win32Interop.EnumWindows((hWnd, _) =>
        {
            if (!Win32Interop.IsWindowVisible(hWnd)) return true;
            Win32Interop.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == selfPid) return true;
            string? exe = Win32Interop.GetProcessImagePath(pid);
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(exe))
                TryAdd(LinkCatalogService.CleanDisplayName(exe!), exe!, "app");
            return true;
        }, IntPtr.Zero);

        return results;
    }

    private static void ScanShortcuts(string dir, int depth, Action<string, string, string> add)
    {
        if (depth > 4) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(dir))
            {
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    add(LinkCatalogService.CleanDisplayName(file), file, "app");
                else if (file.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
                    add(LinkCatalogService.CleanDisplayName(file), file, "web");
            }
            foreach (string sub in Directory.EnumerateDirectories(dir))
            {
                string name = Path.GetFileName(sub);
                if (name.StartsWith(".") || name.Equals("Accessibility", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Administrative Tools", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Windows System", StringComparison.OrdinalIgnoreCase))
                    continue;
                ScanShortcuts(sub, depth + 1, add);
            }
        }
        catch { }
    }
}
