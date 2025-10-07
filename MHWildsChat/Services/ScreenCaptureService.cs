using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MHWildsChat.Services
{
    public interface IScreenCaptureService
    {
        Bitmap? CaptureRegion(int x, int y, int width, int height);
        Bitmap? CaptureWindow(IntPtr windowHandle);
    }

    public class ScreenCaptureService : IScreenCaptureService
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowRect(IntPtr hWnd, ref Rect rect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern Int32 ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private const int SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public Bitmap? CaptureRegion(int x, int y, int width, int height)
        {
            try
            {
                var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(x, y, 0, 0, new Size(width, height), CopyPixelOperation.SourceCopy);
                }
                return bitmap;
            }
            catch
            {
                return null;
            }
        }

        public Bitmap? CaptureWindow(IntPtr windowHandle)
        {
            try
            {
                var rect = new Rect();
                GetWindowRect(windowHandle, ref rect);
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;

                var hdcSrc = GetDC(windowHandle);
                var hdcDest = CreateCompatibleDC(hdcSrc);
                var hBitmap = CreateCompatibleBitmap(hdcSrc, width, height);
                var hOld = SelectObject(hdcDest, hBitmap);

                BitBlt(hdcDest, 0, 0, width, height, hdcSrc, 0, 0, SRCCOPY);
                SelectObject(hdcDest, hOld);
                DeleteDC(hdcDest);
                ReleaseDC(windowHandle, hdcSrc);

                var bitmap = Image.FromHbitmap(hBitmap);
                DeleteObject(hBitmap);

                return bitmap;
            }
            catch
            {
                return null;
            }
        }
    }
}
