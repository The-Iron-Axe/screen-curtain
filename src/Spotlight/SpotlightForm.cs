using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed class SpotlightForm : Form
    {
        private readonly Rectangle screen;
        private Rectangle opening;
        private bool circular;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= (int)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT); return p; }
        }
        internal SpotlightForm(Rectangle bounds, Rectangle hole, bool circle)
        {
            screen = bounds; opening = hole; circular = circle; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true; BackColor = Color.Black;
            Opacity = 0.70; Bounds = screen;
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateOpening(opening, circular, true);
            Native.Place(Handle, screen);
            Native.SetStyle(Handle, Native.GetStyle(Handle) | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE);
        }
        internal void UpdateOpening(Rectangle value, bool circle, bool force = false)
        {
            // Only monitors intersecting the old or new opening need an updated region.
            if (!screen.IntersectsWith(value)) value = Rectangle.Empty;
            if (!force && opening == value && circular == circle) return;
            opening = value;
            circular = circle;
            if (!IsHandleCreated) return;

            var area = new Region(new Rectangle(Point.Empty, screen.Size));
            if (!opening.IsEmpty)
            {
                value.Offset(-screen.X, -screen.Y);
                if (circle)
                {
                    using var path = new System.Drawing.Drawing2D.GraphicsPath();
                    path.AddEllipse(value);
                    area.Exclude(path);
                }
                else area.Exclude(value);
            }
            Region = area;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }
            base.WndProc(ref m);
        }
    }
}
