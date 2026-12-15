using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Helix.Core.Models;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace Helix.Desktop.Native;

/// <summary>
/// Lightweight native region screenshot picker for "＋ → 截取屏幕区域".
/// </summary>
internal static class ScreenSnipOverlay
{
    public static Task<InputAttachment?> CaptureRegionAsync()
    {
        var tcs = new TaskCompletionSource<InputAttachment?>();

        var vsLeft = SystemParameters.VirtualScreenLeft;
        var vsTop = SystemParameters.VirtualScreenTop;
        var vsWidth = SystemParameters.VirtualScreenWidth;
        var vsHeight = SystemParameters.VirtualScreenHeight;

        var overlay = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = new SolidColorBrush(Color.FromArgb(95, 12, 17, 28)),
            Topmost = true,
            ShowInTaskbar = false,
            Cursor = System.Windows.Input.Cursors.Cross,
            Left = vsLeft,
            Top = vsTop,
            Width = vsWidth,
            Height = vsHeight
        };

        var canvas = new Canvas();
        var hint = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 20, 27, 42)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 117, 243, 219)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 8, 16, 8),
            Child = new TextBlock
            {
                Text = "拖动鼠标框选屏幕区域 · 按 Esc 取消",
                Foreground = Brushes.White,
                FontSize = 13,
                FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI")
            }
        };
        Canvas.SetLeft(hint, (vsWidth - 260) / 2);
        Canvas.SetTop(hint, 28);
        canvas.Children.Add(hint);

        var rectShape = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(117, 243, 219)),
            StrokeThickness = 2,
            Fill = new SolidColorBrush(Color.FromArgb(35, 117, 243, 219)),
            Visibility = Visibility.Collapsed
        };
        canvas.Children.Add(rectShape);
        overlay.Content = canvas;

        Point? startDip = null;

        overlay.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                overlay.Close();
                tcs.TrySetResult(null);
            }
        };

        overlay.MouseLeftButtonDown += (_, e) =>
        {
            startDip = e.GetPosition(canvas);
            Canvas.SetLeft(rectShape, startDip.Value.X);
            Canvas.SetTop(rectShape, startDip.Value.Y);
            rectShape.Width = 0;
            rectShape.Height = 0;
            rectShape.Visibility = Visibility.Visible;
            overlay.CaptureMouse();
        };

        overlay.MouseMove += (_, e) =>
        {
            if (startDip is null) return;
            var cur = e.GetPosition(canvas);
            double x = Math.Min(startDip.Value.X, cur.X);
            double y = Math.Min(startDip.Value.Y, cur.Y);
            Canvas.SetLeft(rectShape, x);
            Canvas.SetTop(rectShape, y);
            rectShape.Width = Math.Abs(cur.X - startDip.Value.X);
            rectShape.Height = Math.Abs(cur.Y - startDip.Value.Y);
        };

        overlay.MouseLeftButtonUp += async (_, e) =>
        {
            if (startDip is null) return;
            overlay.ReleaseMouseCapture();
            var cur = e.GetPosition(canvas);

            var dpi = VisualTreeHelper.GetDpi(overlay);
            int px = (int)Math.Round((vsLeft + Math.Min(startDip.Value.X, cur.X)) * dpi.DpiScaleX);
            int py = (int)Math.Round((vsTop + Math.Min(startDip.Value.Y, cur.Y)) * dpi.DpiScaleY);
            int pw = (int)Math.Round(Math.Abs(cur.X - startDip.Value.X) * dpi.DpiScaleX);
            int ph = (int)Math.Round(Math.Abs(cur.Y - startDip.Value.Y) * dpi.DpiScaleY);

            overlay.Close();
            if (pw < 12 || ph < 12)
            {
                tcs.TrySetResult(null);
                return;
            }

            await Task.Delay(70); // Allow overlay to disappear before capturing screen pixels
            try
            {
                using var bmp = new Bitmap(pw, ph, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(px, py, 0, 0, new System.Drawing.Size(pw, ph), CopyPixelOperation.SourceCopy);
                }
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                string b64 = Convert.ToBase64String(ms.ToArray());

                tcs.TrySetResult(new InputAttachment
                {
                    Kind = "screenshot",
                    Label = $"屏幕截图 {pw}×{ph}",
                    Base64ImageData = b64,
                    MimeType = "image/png"
                });
            }
            catch
            {
                tcs.TrySetResult(null);
            }
        };

        overlay.Show();
        overlay.Activate();
        return tcs.Task;
    }
}
