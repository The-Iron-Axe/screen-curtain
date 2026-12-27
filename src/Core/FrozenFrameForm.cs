using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenCurtain
{
    // Owns a single, opaque bitmap. No screen polling or backing file.
    internal sealed partial class FrozenFrameForm : Form
    {
        private readonly Bitmap pixels;
        private readonly Rectangle area;
        private bool passThrough;
        internal event Action<FrozenFrameForm> ReleaseRequested;

        [DllImport("dwmapi.dll")] private static extern int DwmFlush();
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool BitBlt(IntPtr target, int x, int y, int width, int height,
            IntPtr source, int left, int top, uint operation);

        internal static Bitmap Snapshot(Rectangle area)
        {
            // Wait for the selector to disappear before reading the selected pixels.
            Marshal.ThrowExceptionForHR(DwmFlush());
            using var desktop = Graphics.FromHwnd(IntPtr.Zero);
            return CopyPixels(desktop, area);
        }

        internal static Bitmap CopyPixels(Graphics source, Rectangle area)
        {
            const uint SourceCopy = 0x00CC0020, CaptureLayered = 0x40000000;
            var result = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
            try
            {
                using var target = Graphics.FromImage(result);
                IntPtr src = source.GetHdc();
                try
                {
                    IntPtr dst = target.GetHdc();
                    try
                    {
                        if (!BitBlt(dst, 0, 0, area.Width, area.Height, src, area.Left, area.Top, SourceCopy | CaptureLayered))
                            throw new Win32Exception(Marshal.GetLastWin32Error());
                    }
                    finally { target.ReleaseHdc(dst); }
                }
                finally { source.ReleaseHdc(src); }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        internal FrozenFrameForm(Point location, Bitmap image, bool pass)
        {
            pixels = image;
            area = new Rectangle(location, image.Size);
            passThrough = pass;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Bounds = area;
            SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
        }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= (int)(Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_LAYERED);
                if (passThrough && Toolbar == null) p.ExStyle |= (int)Native.WS_EX_TRANSPARENT;
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.Place(Handle, area);
            Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
        }

        internal void SetPassThrough(bool pass)
        {
            passThrough = pass;
            if (!IsHandleCreated) return;
            long current = Native.GetStyle(Handle);
            long next = current | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE;
            next = pass && Toolbar == null ? next | Native.WS_EX_TRANSPARENT : next & ~Native.WS_EX_TRANSPARENT;
            if (next != current)
            {
                Native.SetStyle(Handle, next);
                Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(pixels, 0, 0);
            DrawAnnotations(e.Graphics);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (Toolbar != null)
            {
                if (e.Button == MouseButtons.Left) FinishStroke(e.Location);
                if (e.Button == MouseButtons.Right) Toolbar.Close();
                return;
            }
            if (!passThrough && e.Button == MouseButtons.Right) ReleaseRequested?.Invoke(this);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseRequested = AnnotationRequested = null;
                Toolbar?.Close();
                strokes.Clear();
                pixels?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
