using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed partial class FrozenFrameForm
    {
        // Keep strokes separate from the captured pixels. Undo never needs a second screenshot.
        private sealed class Stroke(AnnotationTool tool, Color color, Point origin, float width, string text)
        {
            private readonly Point start = origin;
            private List<Point> points = tool == AnnotationTool.Pen ? new() { origin } : null;
            private Point end = origin;
            private Point[] finished;
            internal void Seal()
            {
                if (points != null) { finished = points.ToArray(); points = null; }
            }
            internal bool Valid => tool switch
            {
                AnnotationTool.Text => !string.IsNullOrWhiteSpace(text),
                AnnotationTool.Box => end.X != start.X && end.Y != start.Y,
                AnnotationTool.Pen => true,
                _ => end != start
            };

            internal void Move(Point p)
            {
                if (p == end) return;
                end = p;
                if (tool == AnnotationTool.Pen) points.Add(p);
            }

            internal void Draw(Graphics g)
            {
                if (!Valid) return;
                using var pen = new Pen(color, width) { LineJoin = LineJoin.Round };
                switch (tool)
                {
                    case AnnotationTool.Arrow:
                        using (var head = new AdjustableArrowCap(4, 5))
                        {
                            pen.CustomEndCap = head;
                            g.DrawLine(pen, start, end);
                        }
                        break;
                    case AnnotationTool.Box:
                        g.DrawRectangle(pen, Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                            Math.Abs(start.X - end.X), Math.Abs(start.Y - end.Y));
                        break;
                    case AnnotationTool.Pen:
                        if ((finished?.Length ?? points.Count) == 1)
                        {
                            using var dot = new SolidBrush(color);
                            g.FillEllipse(dot, start.X - width / 2, start.Y - width / 2, width, width);
                        }
                        else
                        {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            g.DrawLines(pen, finished ?? points.ToArray());
                        }
                        break;
                    case AnnotationTool.Text:
                        using (var font = new Font("Microsoft YaHei UI", width * 6, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var brush = new SolidBrush(color))
                        using (var format = StringFormat.GenericTypographic)
                            g.DrawString(text, font, brush, start, format);
                        break;
                }
            }
        }

        private readonly List<Stroke> strokes = new();
        private Stroke pending;
        internal AnnotationToolbar Toolbar { get; private set; }
        internal int StrokeCount => strokes.Count;
        internal event Action<FrozenFrameForm> AnnotationRequested;

        internal void BeginAnnotation()
        {
            if (Toolbar != null) { Toolbar.Activate(); return; }
            var bar = new AnnotationToolbar(area, UndoStroke);
            Toolbar = bar;
            bar.EnableUndo(strokes.Count > 0);
            bar.FormClosed += (_, _) =>
            {
                Toolbar = null;
                CancelStroke();
                Cursor = Cursors.Default;
                DoubleBuffered = false;
                if (!Disposing && !IsDisposed) SetPassThrough(passThrough);
                Invalidate();
            };
            SetPassThrough(passThrough);
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            bar.Show(this);
            Invalidate();
        }

        private void CancelStroke()
        {
            pending = null;
            Capture = false;
            Invalidate();
        }

        internal void UndoStroke()
        {
            if (pending != null) { CancelStroke(); return; }
            if (strokes.Count > 0) strokes.RemoveAt(strokes.Count - 1);
            Toolbar?.EnableUndo(strokes.Count > 0);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (Toolbar == null)
            {
                if (!passThrough && e.Clicks == 2) AnnotationRequested?.Invoke(this);
                return;
            }
            Toolbar.Activate();
            if (Toolbar.Tool == AnnotationTool.Text && string.IsNullOrWhiteSpace(Toolbar.Input.Text))
            { Toolbar.Input.Focus(); return; }
            pending = new Stroke(Toolbar.Tool, Toolbar.Ink, e.Location,
                Native.PixelsAt(PointToScreen(e.Location), 3, DeviceDpi), Toolbar.Input.Text);
            Capture = true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pending == null) return;
            pending.Move(e.Location);
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && pending != null) CancelStroke();
        }
        private void FinishStroke(Point p)
        {
            if (pending == null) return;
            pending.Move(p);
            if (pending.Valid)
            {
                pending.Seal();
                strokes.Add(pending);
                Toolbar.EnableUndo(true);
                if (Toolbar.Tool == AnnotationTool.Text) { Toolbar.Input.Clear(); Toolbar.Input.Focus(); }
            }
            CancelStroke();
        }

        private void DrawAnnotations(Graphics g)
        {
            if (Toolbar == null && strokes.Count == 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var stroke in strokes) stroke.Draw(g);
            pending?.Draw(g);
            if (Toolbar != null)
            {
                using var border = new Pen(Color.DeepSkyBlue, 2) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }
    }
}
