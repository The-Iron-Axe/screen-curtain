using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ScreenCurtain
{
    // All calculations are in selector-client pixels, including on negative-origin monitors.
    internal sealed class SmartSnap
    {
        private readonly Rectangle desktop;
        private readonly Rectangle[] masks;
        private readonly Axis horizontal, vertical;
        private readonly record struct Span(int First, int Last, int Near, int Far)
        {
            internal int Center => First + (Last - First) / 2;
            internal bool Overlaps(Span other) => Near <= other.Far && Far >= other.Near;
            internal static Span From(Rectangle r, bool x) => x
                ? new(r.Left, r.Right - 1, r.Top, r.Bottom - 1)
                : new(r.Top, r.Bottom - 1, r.Left, r.Right - 1);
        }

        private sealed class Axis
        {
            private readonly Span[] edges, zones;
            private readonly List<(Span a, Span b)> neighbors = new();
            internal int? Guide;
            internal int? Gap;
            internal Axis(IEnumerable<Rectangle> frames, Rectangle[] masks, bool x)
            {
                edges = frames.Select(r => Span.From(r, x)).ToArray();
                zones = masks.Select(r => Span.From(r, x)).OrderBy(s => s.First).ToArray();
                foreach (var a in zones)
                {
                    foreach (var b in zones)
                    {
                        if (b.First <= a.Last || !a.Overlaps(b)) continue;
                        neighbors.Add((a, b));
                        break;
                    }
                }
            }

            internal int Offset(Span item, int extent, int radius, bool moving, int? fixedEdge)
            {
                Guide = Gap = null;
                int best = radius + 1, delta = 0;
                void Try(int anchor, int target, int? gap = null)
                {
                    int d = target - anchor;
                    if (Math.Abs(d) >= best || item.First + d < 0 || item.Last + d >= extent) return;
                    best = Math.Abs(d); delta = d; Guide = target; Gap = gap;
                }
                void Align(int line)
                {
                    Try(item.First, line);
                    if (moving) { Try(item.Last, line); Try(item.Center, line); }
                }

                foreach (var z in zones) { Align(z.First); Align(z.Last); Align(z.Center); }
                foreach (var (a, b) in neighbors)
                {
                    if (!item.Overlaps(a) || !item.Overlaps(b)) continue;
                    int gap = b.First - a.Last - 1;
                    if (!fixedEdge.HasValue || item.First < fixedEdge)
                        Try(item.First, b.Last + 1 + gap, gap);
                    if (!fixedEdge.HasValue || item.Last > fixedEdge)
                        Try(item.Last, a.First - 1 - gap, gap);
                    // During a resize, mirror the stationary edge across the gap midpoint.
                    if (fixedEdge is int anchor && anchor > a.Last && anchor < b.First)
                    {
                        int reflected = a.Last + b.First - anchor;
                        if (Math.Abs(reflected - anchor) >= 2)
                            Try(item.First, reflected, Math.Min(anchor, reflected) - a.Last - 1);
                    }
                    int free = gap - (item.Last - item.First + 1);
                    if (moving && free >= 0 && free % 2 == 0)
                        Try(item.First, a.Last + 1 + free / 2, free / 2);
                }
                foreach (var edge in edges)
                {
                    if (item.Far + radius < edge.Near || item.Near - radius > edge.Far) continue;
                    Try(item.First, edge.First); Try(item.Last, edge.Last);
                    if (moving) { Try(item.Last, edge.First); Try(item.First, edge.Last); }
                }
                return delta;
            }
        }

        internal static SmartSnap Capture(Rectangle desktop, IEnumerable<Zone> zones, Zone editing = null) =>
            new(desktop, Screen.AllScreens.Select(s => s.Bounds).Concat(OverlayOrder.WindowTargets(desktop)),
                zones.Where(z => z != editing && z.Enabled && z.OpacityPercent > 0).Select(z => z.Bounds));

        internal SmartSnap(Rectangle desktop, IEnumerable<Rectangle> frames, IEnumerable<Rectangle> zones)
        {
            this.desktop = desktop;
            Rectangle Local(Rectangle r) { r.Offset(-desktop.X, -desktop.Y); return r; }
            masks = zones.Where(desktop.IntersectsWith).Select(Local).ToArray();
            var edges = frames.Select(Local).ToArray();
            horizontal = new Axis(edges, masks, true);
            vertical = new Axis(edges, masks, false);
        }

        internal void Clear() { horizontal.Guide = vertical.Guide = null; }
        internal Point Snap(Point location, Size size, bool bypass, bool moving, Point? opposite = null)
        {
            Clear();
            if (bypass) return location;
            int radius = Native.PixelsAt(new Point(desktop.X + location.X, desktop.Y + location.Y), 6, 96);
            var bounds = new Rectangle(location, size);
            return new Point(location.X + horizontal.Offset(Span.From(bounds, true), desktop.Width, radius, moving, opposite?.X),
                location.Y + vertical.Offset(Span.From(bounds, false), desktop.Height, radius, moving, opposite?.Y));
        }
        internal Point Vertex(Point p, bool bypass, Point? opposite = null) => Snap(p, new Size(1, 1), bypass, false, opposite);

        // A constrained circle can only follow one axis. Do not advertise a missed guide.
        internal void Constrain(Point actual)
        {
            if (horizontal.Guide != actual.X) horizontal.Guide = null;
            if (vertical.Guide != actual.Y) vertical.Guide = null;
        }

        internal void Draw(Graphics graphics, Font font)
        {
            using var outline = new Pen(Color.FromArgb(160, 187, 206, 226)) { DashStyle = DashStyle.Dot };
            foreach (var r in masks) graphics.DrawRectangle(outline, r.X, r.Y, r.Width - 1, r.Height - 1);
            using var line = new Pen(Color.FromArgb(255, 197, 69), 2) { DashStyle = DashStyle.Dash };
            if (horizontal.Guide is int x) graphics.DrawLine(line, x, 0, x, desktop.Height);
            if (vertical.Guide is int y) graphics.DrawLine(line, 0, y, desktop.Width, y);
            int? gap = horizontal.Guide.HasValue ? horizontal.Gap : null;
            if (vertical.Guide.HasValue) gap ??= vertical.Gap;
            if (gap.HasValue)
            {
                var p = Cursor.Position;
                var monitor = Screen.FromPoint(p).Bounds;
                string label = $"等间距 {gap} px";
                Size size = TextRenderer.MeasureText(graphics, label, font);
                var at = new Point(Math.Min(p.X + 12, monitor.Right - size.Width) - desktop.X,
                    Math.Min(p.Y + 18, monitor.Bottom - size.Height) - desktop.Y);
                TextRenderer.DrawText(graphics, label, font, at, line.Color, Color.Black);
            }
        }
    }
}
