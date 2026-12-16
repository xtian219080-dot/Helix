using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Automation;
using Helix.Core;
using Helix.Core.Context;
using Helix.Core.Link;
using Helix.Core.Models;
using Helix.Desktop.Native;

namespace Helix.Desktop.Services;

/// <summary>
/// Tiered Windows Deep Sense Collector.
/// - Tier 1 (On-Wake UI Automation): reads browser URL, zero-clipboard-pollution selection, and focused document excerpt
///   within a strict 450ms budget while hard-blocking password fields and excluded apps.
/// - Tier 2 (On-Demand Single-Frame Vision): NEVER runs in background; captures ONLY the target external window
///   when explicitly authorized and requested by visual intent or user toggle.
/// </summary>
public static class DeepSenseCollector
{
    private static readonly HashSet<string> BrowserExeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "arc.exe", "vivaldi.exe"
    };

    public static Task<DeepSenseSnapshot?> CaptureTier1Async(
        IntPtr externalHwnd,
        string externalExePath,
        string externalTitle,
        HelixConfig config,
        CancellationToken ct = default)
    {
        if (externalHwnd == IntPtr.Zero ||
            !config.PulseEnabled ||
            !config.ShareActivityWithAi ||
            !config.DeepSenseUiaEnabled ||
            string.IsNullOrWhiteSpace(externalExePath))
        {
            return Task.FromResult<DeepSenseSnapshot?>(null);
        }

        string baseName = LinkCatalogService.GetBaseName(externalExePath);
        if (LinkCatalogService.IsSystemNoisePath(externalExePath) ||
            config.ExcludedApps.Any(e => e.Equals(baseName, StringComparison.OrdinalIgnoreCase)))
        {
            return Task.FromResult<DeepSenseSnapshot?>(null);
        }

        return Task.Run(() => CaptureTier1Sync(externalHwnd, externalExePath, baseName, externalTitle, config, ct), ct);
    }

    private static DeepSenseSnapshot? CaptureTier1Sync(
        IntPtr hwnd,
        string exePath,
        string baseName,
        string windowTitle,
        HelixConfig config,
        CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        const int budgetMs = 420;

        var snap = new DeepSenseSnapshot
        {
            CapturedAtUtc = DateTimeOffset.UtcNow,
            Tier = 0,
            AppPath = exePath,
            AppName = LinkCatalogService.CleanDisplayName(exePath),
            WindowTitle = config.WindowTitleEnabled ? SanitizeText(windowTitle, 140) : ""
        };

        try
        {
            Win32Interop.GetWindowThreadProcessId(hwnd, out uint targetPid);
            if (targetPid == 0 || targetPid == (uint)Process.GetCurrentProcess().Id)
                return null;

            var root = AutomationElement.FromHandle(hwnd);
            if (root is null) return snap;

            // 1. Try FocusedElement (fastest path for zero-clipboard selection & active editor text)
            try
            {
                var focused = AutomationElement.FocusedElement;
                if (focused is not null &&
                    !IsPasswordControl(focused) &&
                    focused.Current.ProcessId == (int)targetPid)
                {
                    ExtractTextPatternData(focused, snap);
                    if (string.IsNullOrWhiteSpace(snap.FocusedExcerpt) &&
                        focused.TryGetCurrentPattern(ValuePattern.Pattern, out object valObj) &&
                        valObj is ValuePattern vp)
                    {
                        string val = SanitizeText(vp.Current.Value, 1200);
                        if (LooksLikeUrl(val))
                        {
                            if (string.IsNullOrWhiteSpace(snap.BrowserUrl))
                                snap.BrowserUrl = NormalizeUrl(val);
                        }
                        else if (val.Length >= 15)
                        {
                            snap.FocusedExcerpt = val;
                        }
                    }
                }
            }
            catch { }

            // 2. If browser, read address bar URL cleanly (with strict time cap)
            if (BrowserExeNames.Contains(baseName) && string.IsNullOrWhiteSpace(snap.BrowserUrl) && sw.ElapsedMilliseconds < budgetMs && !ct.IsCancellationRequested)
            {
                snap.BrowserUrl = TryReadBrowserUrl(root, sw, budgetMs, ct);
            }

            // 3. If still no focused excerpt, try Document TextPattern or shallow BFS text read (capped at 70 nodes / 380ms)
            if (string.IsNullOrWhiteSpace(snap.FocusedExcerpt) && sw.ElapsedMilliseconds < budgetMs && !ct.IsCancellationRequested)
            {
                snap.FocusedExcerpt = TryCollectVisibleExcerpt(root, sw, budgetMs, ct);
            }

            snap.Tier = snap.HasTier1Content ? 1 : 0;
            snap.SourceSummary = snap.BuildWhisperLabel();
            return snap;
        }
        catch
        {
            snap.SourceSummary = snap.BuildWhisperLabel();
            return snap;
        }
    }

    /// <summary>
    /// Tier 2: Captures a single downscaled JPEG frame of ONLY the specified external window.
    /// Never runs in background; called strictly on demand when DeepSenseVisionEnabled is true.
    /// </summary>
    public static (bool Ok, string Base64, string MimeType) CaptureSingleWindowFrame(IntPtr externalHwnd)
    {
        if (externalHwnd == IntPtr.Zero || !Win32Interop.IsWindowVisible(externalHwnd))
            return (false, "", "");

        try
        {
            if (!Win32Interop.GetWindowRect(externalHwnd, out var rect))
                return (false, "", "");

            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w < 80 || h < 80 || w > 8000 || h > 5000)
                return (false, "", "");

            using var rawBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            bool captured = false;

            using (var g = Graphics.FromImage(rawBmp))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    captured = Win32Interop.PrintWindow(externalHwnd, hdc, Win32Interop.PW_RENDERFULLCONTENT);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }

                if (!captured)
                {
                    g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                    captured = true;
                }
            }

            if (!captured) return (false, "", "");

            // Downscale to max 1024px wide to keep API latency & payload compact (~70-120KB)
            const int maxW = 1024;
            Bitmap finalBmp = rawBmp;
            Bitmap? resized = null;
            if (w > maxW)
            {
                int newH = Math.Max(60, (int)Math.Round(h * (maxW / (double)w)));
                resized = new Bitmap(maxW, newH, PixelFormat.Format24bppRgb);
                using var gr = Graphics.FromImage(resized);
                gr.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gr.DrawImage(rawBmp, 0, 0, maxW, newH);
                finalBmp = resized;
            }

            try
            {
                using var ms = new MemoryStream();
                var jpegCodec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/jpeg");
                if (jpegCodec is not null)
                {
                    using var ep = new EncoderParameters(1);
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 78L);
                    finalBmp.Save(ms, jpegCodec, ep);
                    return (true, Convert.ToBase64String(ms.ToArray()), "image/jpeg");
                }
                finalBmp.Save(ms, ImageFormat.Png);
                return (true, Convert.ToBase64String(ms.ToArray()), "image/png");
            }
            finally
            {
                resized?.Dispose();
            }
        }
        catch
        {
            return (false, "", "");
        }
    }

    private static bool IsPasswordControl(AutomationElement el)
    {
        try
        {
            object val = el.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty, true);
            return val is bool b && b;
        }
        catch { return true; } // Fail-safe: skip if unreadable
    }

    private static void ExtractTextPatternData(AutomationElement el, DeepSenseSnapshot snap)
    {
        if (!el.TryGetCurrentPattern(TextPattern.Pattern, out object patObj) || patObj is not TextPattern tp)
            return;

        try
        {
            var sel = tp.GetSelection();
            if (sel is { Length: > 0 })
            {
                var sb = new StringBuilder();
                foreach (var range in sel)
                {
                    string piece = range.GetText(1600);
                    if (!string.IsNullOrWhiteSpace(piece))
                        sb.AppendLine(piece.Trim());
                    if (sb.Length >= 1600) break;
                }
                string s = SanitizeText(sb.ToString(), 1500);
                if (!string.IsNullOrWhiteSpace(s))
                    snap.SelectedText = s;
            }
        }
        catch { }

        try
        {
            string docText = tp.DocumentRange.GetText(1500);
            string cleaned = SanitizeText(docText, 1300);
            if (cleaned.Length >= 15)
                snap.FocusedExcerpt = cleaned;
        }
        catch { }
    }

    private static string TryReadBrowserUrl(AutomationElement root, Stopwatch sw, int budgetMs, CancellationToken ct)
    {
        try
        {
            var edits = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
            int checkedCount = 0;
            foreach (AutomationElement edit in edits)
            {
                if (ct.IsCancellationRequested || sw.ElapsedMilliseconds >= budgetMs || ++checkedCount > 24)
                    break;
                if (IsPasswordControl(edit)) continue;

                string name = "";
                try { name = edit.Current.Name ?? ""; } catch { }
                bool looksAddressBar =
                    name.ContainsIgnoreCase("address") ||
                    name.ContainsIgnoreCase("地址") ||
                    name.ContainsIgnoreCase("url") ||
                    name.ContainsIgnoreCase("search or enter") ||
                    name.ContainsIgnoreCase("搜索或输入");
                if (!looksAddressBar) continue;

                if (edit.TryGetCurrentPattern(ValuePattern.Pattern, out object valObj) && valObj is ValuePattern vp)
                {
                    string raw = SanitizeText(vp.Current.Value, 300);
                    if (LooksLikeUrl(raw))
                        return NormalizeUrl(raw);
                }
            }
        }
        catch { }
        return "";
    }

    private static string TryCollectVisibleExcerpt(AutomationElement root, Stopwatch sw, int budgetMs, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<(AutomationElement El, int Depth)>();
        queue.Enqueue((root, 0));
        int visited = 0;
        var walker = TreeWalker.ContentViewWalker;

        while (queue.Count > 0 && visited < 70 && sb.Length < 1200 && sw.ElapsedMilliseconds < budgetMs && !ct.IsCancellationRequested)
        {
            var (cur, depth) = queue.Dequeue();
            visited++;

            try
            {
                if (IsPasswordControl(cur)) continue;

                if (cur.Current.ControlType == ControlType.Document &&
                    cur.TryGetCurrentPattern(TextPattern.Pattern, out object tpObj) &&
                    tpObj is TextPattern tp)
                {
                    string docText = SanitizeText(tp.DocumentRange.GetText(1300), 1250);
                    if (docText.Length >= 25)
                        return docText;
                }

                if (cur.Current.ControlType == ControlType.Text)
                {
                    string txt = SanitizeText(cur.Current.Name, 300);
                    if (txt.Length >= 10 && seen.Add(txt))
                    {
                        sb.AppendLine(txt);
                    }
                }

                if (depth < 5)
                {
                    AutomationElement? child = walker.GetFirstChild(cur);
                    int siblings = 0;
                    while (child is not null && siblings < 14 && sw.ElapsedMilliseconds < budgetMs)
                    {
                        queue.Enqueue((child, depth + 1));
                        siblings++;
                        child = walker.GetNextSibling(child);
                    }
                }
            }
            catch { }
        }

        return SanitizeText(sb.ToString(), 1200);
    }

    private static bool LooksLikeUrl(string s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 300 || s.ContainsChar(' ')) return false;
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return true;
        return s.ContainsChar('.') && !s.StartsWith(".") && (s.ContainsChar('/') || s.EndsWith(".com", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".org", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".cn", StringComparison.OrdinalIgnoreCase) || s.EndsWith(".edu", StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeUrl(string s) =>
        s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? s
            : "https://" + s;

    private static string SanitizeText(string? raw, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var sb = new StringBuilder(Math.Min(raw.Length, maxLen + 8));
        bool lastWasSpace = false;
        foreach (char ch in raw)
        {
            if (char.IsControl(ch) && ch != '\n') continue;
            if (ch == '\r') continue;
            if (ch == ' ' || ch == '\t')
            {
                if (lastWasSpace) continue;
                lastWasSpace = true;
                sb.Append(' ');
            }
            else
            {
                lastWasSpace = false;
                sb.Append(ch);
            }
            if (sb.Length >= maxLen) break;
        }
        return sb.ToString().Trim();
    }
}
