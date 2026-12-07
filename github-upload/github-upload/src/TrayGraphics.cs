using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace BatteryTracker
{
    internal enum ChargeLevel { Unknown, High, Medium, Low, Critical }

    internal static class TrayGraphics
    {
        private const string FluentFont = "Segoe Fluent Icons";
        private static readonly Color Teal = Color.FromArgb(14, 95, 101);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        internal static Icon CreateAppIcon()
        {
            using (var bitmap = new Bitmap(32, 32))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var background = new SolidBrush(Teal))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillEllipse(background, 0, 0, 31, 31);
                DrawDevice(graphics, DeviceKind.Other, new RectangleF(4, 4, 24, 24), Color.White);
                return ToIcon(bitmap);
            }
        }

        internal static ChargeLevel LevelFor(int? battery)
        {
            if (!battery.HasValue) return ChargeLevel.Unknown;
            if (battery.Value >= 75) return ChargeLevel.High;
            if (battery.Value >= 50) return ChargeLevel.Medium;
            if (battery.Value >= 25) return ChargeLevel.Low;
            return ChargeLevel.Critical;
        }

        internal static string ImageKey(DeviceKind kind, ChargeLevel level)
        {
            return kind + "-" + level;
        }

        internal static Icon CreatePinnedIcon(DeviceKind kind, ChargeLevel level, bool lightTaskbar)
        {
            Color ink = lightTaskbar ? Color.FromArgb(28, 30, 33) : Color.FromArgb(248, 249, 250);
            using (var bitmap = DrawStatusIcon(kind, level, ink, lightTaskbar))
                return ToIcon(bitmap);
        }

        internal static Bitmap CreateDeviceImage(DeviceKind kind, ChargeLevel level)
        {
            Color surface = SystemColors.Window;
            return DrawStatusIcon(kind, level, SystemColors.WindowText, surface.GetBrightness() >= 0.5f);
        }

        private static Bitmap DrawStatusIcon(DeviceKind kind, ChargeLevel level, Color ink, bool lightSurface)
        {
            var bitmap = new Bitmap(32, 32);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var font = new Font(FluentFont, 29, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    if (font.FontFamily.Name == FluentFont)
                    {
                        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        // The wide keyboard glyph needs room both at the right edge and above the status dot.
                        PointF origin = kind == DeviceKind.Keyboard ? new PointF(-3, -3) : new PointF(-1, 0);
                        using (var foreground = new SolidBrush(ink))
                            graphics.DrawString(FluentGlyph(kind), font, foreground, origin);
                    }
                    else
                    {
                        DrawDevice(graphics, kind, new RectangleF(1, 0.5f, 28, 28), ink);
                    }
                }

                // Leave a transparent gap around the dot where it overlaps the device outline.
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.FillEllipse(Brushes.Transparent, 20.75f, 20.75f, 12, 12);
                graphics.CompositingMode = CompositingMode.SourceOver;
                using (var dot = new SolidBrush(StatusColor(level, lightSurface)))
                    graphics.FillEllipse(dot, 22, 22, 9.5f, 9.5f);
            }
            return bitmap;
        }

        private static string FluentGlyph(DeviceKind kind)
        {
            switch (kind)
            {
                case DeviceKind.Headphones: return "\uE7F6";
                case DeviceKind.Mouse: return "\uE962";
                case DeviceKind.Keyboard: return "\uE765";
                case DeviceKind.Speaker: return "\uE7F5";
                default: return "\uE772";
            }
        }

        private static Color StatusColor(ChargeLevel level, bool lightSurface)
        {
            switch (level)
            {
                case ChargeLevel.High: return lightSurface ? Color.FromArgb(19, 148, 86) : Color.FromArgb(57, 227, 134);
                case ChargeLevel.Medium: return lightSurface ? Color.FromArgb(174, 124, 0) : Color.FromArgb(255, 210, 57);
                case ChargeLevel.Low: return lightSurface ? Color.FromArgb(202, 86, 23) : Color.FromArgb(255, 144, 63);
                case ChargeLevel.Critical: return lightSurface ? Color.FromArgb(213, 49, 65) : Color.FromArgb(255, 83, 98);
                default: return lightSurface ? Color.FromArgb(111, 116, 123) : Color.FromArgb(173, 179, 187);
            }
        }

        private static void DrawDevice(Graphics graphics, DeviceKind kind, RectangleF bounds, Color ink)
        {
            GraphicsState state = graphics.Save();
            try
            {
                graphics.TranslateTransform(bounds.X, bounds.Y);
                graphics.ScaleTransform(bounds.Width / 20, bounds.Height / 20);
                using (var pen = new Pen(ink, 2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (var brush = new SolidBrush(ink))
                {
                    switch (kind)
                    {
                        case DeviceKind.Headphones:
                            graphics.DrawArc(pen, 3, 3, 14, 14, 180, 180);
                            graphics.DrawLine(pen, 3, 10, 3, 14);
                            graphics.DrawLine(pen, 17, 10, 17, 14);
                            graphics.FillRectangle(brush, 2, 12, 5, 6);
                            graphics.FillRectangle(brush, 13, 12, 5, 6);
                            break;
                        case DeviceKind.Mouse:
                            graphics.DrawEllipse(pen, 5, 2, 10, 16);
                            graphics.DrawLine(pen, 10, 3, 10, 8);
                            break;
                        case DeviceKind.Keyboard:
                            graphics.DrawRectangle(pen, 1.5f, 5, 17, 10);
                            graphics.DrawLine(pen, 5, 9, 5.5f, 9);
                            graphics.DrawLine(pen, 10, 9, 10.5f, 9);
                            graphics.DrawLine(pen, 14.5f, 9, 15, 9);
                            graphics.DrawLine(pen, 7, 12, 13, 12);
                            break;
                        case DeviceKind.Speaker:
                            graphics.DrawRectangle(pen, 4, 1.5f, 12, 17);
                            graphics.FillEllipse(brush, 9, 4.5f, 2, 2);
                            graphics.DrawEllipse(pen, 7, 9, 6, 6);
                            break;
                        default:
                            graphics.DrawRectangle(pen, 2, 5, 14, 10);
                            graphics.FillRectangle(brush, 16, 8, 3, 4);
                            graphics.FillRectangle(brush, 5, 8, 8, 4);
                            break;
                    }
                }
            }
            finally { graphics.Restore(state); }
        }

        private static Icon ToIcon(Bitmap bitmap)
        {
            IntPtr handle = bitmap.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { DestroyIcon(handle); }
        }

        internal static string Tooltip(string text)
        {
            if (text.Length <= 63) return text;
            int length = char.IsHighSurrogate(text[61]) ? 61 : 62;
            return text.Substring(0, length) + "…";
        }
    }
}
