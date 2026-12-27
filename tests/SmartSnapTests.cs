using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenCurtain
{
    internal static class SmartSnapTests
    {
        internal static void Run(Action<bool, string> check)
        {
            var screen = new Rectangle(-1200, -600, 1200, 800);
            Rectangle At(int x, int y, int w, int h) => new(screen.Left + x, screen.Top + y, w, h);
            var edges = new[] { screen, At(170, 150, 621, 416) };
            var masks = new[] { At(100, 200, 81, 61), At(300, 200, 81, 61), At(100, 400, 81, 61) };
            var snap = new SmartSnap(screen, edges, masks);
            check(snap.Vertex(new Point(2, 798), false) == new Point(0, 799), "Screen snapping honors negative origins and inclusive endpoints");
            check(snap.Vertex(new Point(788, 152), false) == new Point(790, 150), "Window edges use the last visible pixel");
            check(snap.Vertex(new Point(789, 700), false) == new Point(789, 700), "Window edges stop at their visible span");
            check(snap.Vertex(new Point(141, 258), false) == new Point(140, 260), "A vertex can align to a mask center and bottom edge");
            check(snap.Vertex(new Point(141, 258), true) == new Point(141, 258), "Bypass preserves exact coordinates");
            var size = new Size(81, 61);
            Point Move(int x, int y) => snap.Snap(new Point(x, y), size, false, true);
            check(Move(502, 198) == new Point(500, 200), "Equal horizontal spacing continues for a third mask");
            check(Move(98, 602) == new Point(100, 600), "Equal vertical spacing works independently");
            check(Move(201, 202) == new Point(200, 200), "A mask can snap halfway between two neighbors");
            check(snap.Vertex(new Point(272, 230), false, new Point(210, 200)).X == 270 &&
                snap.Vertex(new Point(208, 200), false, new Point(270, 230)).X == 210,
                "Drawing or resizing between two masks equalizes gaps from either direction");
            check(Move(1117, 737) == new Point(1119, 739), "Movement snaps the trailing edges without changing size");
            check(Move(502, 700).X == 502, "Equal gaps do not attract unrelated rows");
            check(snap.Snap(new Point(120, 215), new Size(39, 29), false, true) == new Point(121, 216),
                "Different-sized masks can align center to center");
            void Drag(Form form, int x, int y, int a, int b)
            {
                Native.SendMessage(form.Handle, 0x0201, new IntPtr(1), new IntPtr((y << 16) | x));
                Native.SendMessage(form.Handle, 0x0202, IntPtr.Zero, new IntPtr((b << 16) | a));
            }
            using var picker = new SelectionForm(SelectionShape.Rectangle, screen, snap: snap);
            Drag(picker, 788, 562, 171, 152);
            check(picker.Result?.Bounds == edges[1], "Reverse selection applies the same snapping at mouse down and up");
            var zone = Geometry.RectangleZone(new Point(600, 350), new Point(680, 410), screen.Location);
            using var editor = new ZoneEditForm(zone, screen, snap);
            Drag(editor, 640, 380, 542, 232);
            check(editor.Draft.Bounds == At(500, 200, 81, 61), "Dragging inside a mask snaps the whole shape");
            SelfTest.KeySelector(editor, Keys.Right);
            check(editor.Draft.Bounds == At(501, 200, 81, 61), "Arrow keys can nudge one pixel off a guide");
            Drag(editor, 501, 200, 382, 149);
            check(editor.Draft.Bounds == At(380, 150, 202, 111), "Corner edits snap while preserving the opposite corner");
            var isolated = new Rectangle(-50000, -50000, 800, 700);
            var self = Geometry.RectangleZone(new Point(200, 200), new Point(360, 340), isolated.Location);
            var disabled = Geometry.RectangleZone(new Point(640, 332), new Point(710, 374), isolated.Location);
            disabled.Enabled = false;
            check(SmartSnap.Capture(isolated, new[] { self, disabled }, self).Vertex(new Point(202, 334), false) == new Point(202, 334),
                "The edited zone and disabled masks do not supply guides");
        }
    }
}
