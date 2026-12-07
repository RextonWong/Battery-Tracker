using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace BatteryTracker
{
    internal enum ChargeLevel { Unknown, High, Medium, Low, Critical }

    internal static class TrayGraphics
    {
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

        internal static Icon CreatePinnedIcon(DeviceKind kind, ChargeLevel level)
        {
            using (var bitmap = CreateDeviceImage(kind, level))
                return ToIcon(bitmap);
        }

        internal static Bitmap CreateDeviceImage(DeviceKind kind, ChargeLevel level)
        {
            var bitmap = new Bitmap(32, 32);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                DrawTile(graphics, level);
                DrawDevice(graphics, kind, new RectangleF(4, 4, 24, 24), Color.FromArgb(24, 33, 39));
            }
            return bitmap;
        }

        private static void DrawTile(Graphics graphics, ChargeLevel level)
        {
            Color color;
            switch (level)
            {
                case ChargeLevel.High: color = Color.FromArgb(97, 223, 157); break;
                case ChargeLevel.Medium: color = Color.FromArgb(247, 211, 78); break;
                case ChargeLevel.Low: color = Color.FromArgb(255, 156, 80); break;
                case ChargeLevel.Critical: color = Color.FromArgb(250, 116, 125); break;
                default: color = Color.FromArgb(172, 180, 191); break;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var tile = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            using (var border = new Pen(Color.FromArgb(48, 57, 64), 1.5f))
            {
                tile.AddArc(1, 1, 8, 8, 180, 90);
                tile.AddArc(23, 1, 8, 8, 270, 90);
                tile.AddArc(23, 23, 8, 8, 0, 90);
                tile.AddArc(1, 23, 8, 8, 90, 90);
                tile.CloseFigure();
                graphics.FillPath(brush, tile);
                graphics.DrawPath(border, tile);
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
                            graphics.DrawPolygon(pen, new[] {
                                new Point(2, 7), new Point(6, 7), new Point(10, 3), new Point(10, 17),
                                new Point(6, 13), new Point(2, 13)
                            });
                            graphics.DrawArc(pen, 9, 4, 9, 12, -65, 130);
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
