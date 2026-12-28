using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FreefallWin
{
    internal sealed class ScreenFrame
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string DataUrl { get; set; }
        public byte[] ImageBytes { get; set; }
        public IntPtr TargetWindowHandle { get; set; }
        public uint TargetProcessId { get; set; }
        public string TargetWindowTitle { get; set; }
    }

    internal static class ScreenCapture
    {
        private const int MaximumWidth = 1280;
        private const int MaximumHeight = 720;
        private const int SmCxScreen = 0;
        private const int SmCyScreen = 1;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        public static ScreenFrame CapturePrimaryDisplay(IntPtr assistantWindow)
        {
            var targetWindow = GetForegroundWindow();
            if (targetWindow == IntPtr.Zero || targetWindow == assistantWindow || !IsWindowVisible(targetWindow))
            {
                throw new InvalidOperationException("No visible app window was active behind FreefallWin to use as the action target.");
            }

            uint targetProcessId;
            if (GetWindowThreadProcessId(targetWindow, out targetProcessId) == 0 || targetProcessId == 0)
            {
                throw new InvalidOperationException("Windows could not identify the active app window.");
            }

            var sourceWidth = GetSystemMetrics(SmCxScreen);
            var sourceHeight = GetSystemMetrics(SmCyScreen);
            if (sourceWidth <= 0 || sourceHeight <= 0)
            {
                throw new InvalidOperationException("Windows did not report a usable primary display.");
            }

            var scale = Math.Min(1d, Math.Min((double)MaximumWidth / sourceWidth, (double)MaximumHeight / sourceHeight));
            var outputWidth = Math.Max(1, (int)Math.Round(sourceWidth * scale));
            var outputHeight = Math.Max(1, (int)Math.Round(sourceHeight * scale));

            using (var source = new Bitmap(sourceWidth, sourceHeight, PixelFormat.Format24bppRgb))
            using (var sourceGraphics = Graphics.FromImage(source))
            using (var output = new Bitmap(outputWidth, outputHeight, PixelFormat.Format24bppRgb))
            using (var outputGraphics = Graphics.FromImage(output))
            using (var imageStream = new MemoryStream())
            {
                sourceGraphics.CopyFromScreen(0, 0, 0, 0, new Size(sourceWidth, sourceHeight), CopyPixelOperation.SourceCopy);
                outputGraphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                outputGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                outputGraphics.DrawImage(source, new Rectangle(0, 0, outputWidth, outputHeight));
                output.Save(imageStream, ImageFormat.Jpeg);

                var bytes = imageStream.ToArray();
                return new ScreenFrame
                {
                    Width = outputWidth,
                    Height = outputHeight,
                    ImageBytes = bytes,
                    DataUrl = "data:image/jpeg;base64," + Convert.ToBase64String(bytes),
                    TargetWindowHandle = targetWindow,
                    TargetProcessId = targetProcessId,
                    TargetWindowTitle = GetWindowTitle(targetWindow)
                };
            }
        }

        private static string GetWindowTitle(IntPtr handle)
        {
            var title = new StringBuilder(512);
            GetWindowText(handle, title, title.Capacity);
            return title.ToString();
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr handle, StringBuilder text, int maximumCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    }
}
