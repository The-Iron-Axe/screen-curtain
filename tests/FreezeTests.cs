using System;
using System.Drawing;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        // Exercise the actual modal selector over a small, solid test window.
        // Sample its DC directly so other desktop windows cannot affect pixel assertions.
        internal async Task CheckFreezeAsync(Action<bool, string> check, string output)
        {
            var desktop = Forms.SystemInformation.VirtualScreen;
            var work = Forms.Screen.PrimaryScreen.WorkingArea;
            var area = new Rectangle(work.Left + 92, work.Top + 142, 100, 60);
            var first = Color.FromArgb(27, 106, 196);
            var next = Color.FromArgb(184, 59, 41);
            using var surface = new Forms.Form
            {
                AutoScaleMode = Forms.AutoScaleMode.None, FormBorderStyle = Forms.FormBorderStyle.None,
                StartPosition = Forms.FormStartPosition.Manual, ShowInTaskbar = false, TopMost = true,
                Bounds = Rectangle.Inflate(area, 16, 16), BackColor = first
            };
            var originalPass = PassThrough.IsOn;
            bool originalMaster = Master;
            int zones = Zones.Count;
            static bool Near(Color a, Color b) => Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B) <= 8;
            Bitmap CaptureSurface(Rectangle selected)
            {
                using var source = Graphics.FromHwnd(surface.Handle);
                return FrozenFrameForm.CopyPixels(source, surface.RectangleToClient(selected));
            }
            Color Center()
            {
                using var image = CaptureSurface(area);
                return image.GetPixel(area.Width / 2, area.Height / 2);
            }
            static Color RenderedCenter(FrozenFrameForm frame)
            {
                using var output = new Bitmap(frame.Width, frame.Height);
                frame.DrawToBitmap(output, frame.ClientRectangle);
                return output.GetPixel(output.Width / 2, output.Height / 2);
            }
            void Pick(bool cancel)
            {
                using var timer = new Forms.Timer { Interval = 125 };
                timer.Tick += (_, _) =>
                {
                    if (selection is not SelectionForm picker) return;
                    timer.Stop();
                    if (cancel) { SelfTest.KeySelector(picker, Forms.Keys.Escape); return; }
                    IntPtr At(int x, int y) => new IntPtr(((y - desktop.Top) << 16) | ((x - desktop.Left) & 0xffff));
                    Native.SendMessage(picker.Handle, 0x0201, new IntPtr(1), At(area.Right-1, area.Bottom-1));
                    Native.SendMessage(picker.Handle, 0x0200, new IntPtr(1), At(area.Left, area.Top));
                    Native.SendMessage(picker.Handle, 0x0202, IntPtr.Zero, At(area.Left, area.Top));
                };
                timer.Start();
                if (cancel) BeginFreeze(); else SelectFrame(CaptureSurface);
            }
            try
            {
                PassThrough.IsOn = false;
                surface.Show(); surface.Refresh(); await Task.Delay(130);
                var probe = Center(); check(Near(probe, first), $"Screen capture samples the synthetic source before freezing ({probe} {surface.Bounds} {area} visible={surface.Visible})");
                Pick(false);
                check(frozenFrames.Count == 1 && frozenFrames[0].Bounds == area && frozenFrames[0].Visible,
                    $"A reverse drag preserves original pixel coordinates ({frozenFrames[0].Bounds} expected {area})");
                var frame = frozenFrames[0];
                surface.BackColor = next; surface.Refresh(); await Task.Delay(130);
                check(Near(Center(), next) && Near(RenderedCenter(frame), first),
                    "Frozen pixels remain unchanged while the source repaints to a different color");
                Pick(true);
                check(frozenFrames.Count == 1 && !IsSelecting && AppWindow.IsVisible,
                    "Escape cancels selection without dropping an existing frame");
                PassThrough.IsOn = true;
                check((Native.GetStyle(frame.Handle) & Native.WS_EX_TRANSPARENT) != 0, "Frozen pixels support mouse pass-through");
                AnnotateLast();
                var bar = frame.Toolbar;
                check(bar != null && bar.Visible && PassThrough.IsOn && (Native.GetStyle(frame.Handle) & Native.WS_EX_TRANSPARENT) == 0,
                    "Annotating the newest frame temporarily overrides pass-through for that frame");
                using (var image = new Bitmap(bar.Width, bar.Height))
                {
                    bar.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                    image.Save(System.IO.Path.Combine(output, "annotation-toolbar.png"));
                }
                void Draw(int x, int y, int endX, int endY)
                {
                    IntPtr At(int a, int b) => new IntPtr((b << 16) | a);
                    Native.SendMessage(frame.Handle, 0x0201, new IntPtr(1), At(x, y));
                    Native.SendMessage(frame.Handle, 0x0200, new IntPtr(1), At((x + endX) / 2, (y + endY) / 2));
                    Native.SendMessage(frame.Handle, 0x0202, IntPtr.Zero, At(endX, endY));
                }
                Draw(8, 30, 92, 30);
                check(frame.StrokeCount == 1 && Near(RenderedCenter(frame), bar.Ink), "Arrow is painted over the frozen pixels");
                bar.Choose(AnnotationTool.Box);
                Draw(90, 52, 8, 8);
                bar.Choose(AnnotationTool.Pen);
                Draw(10, 50, 84, 12);
                bar.Choose(AnnotationTool.Text);
                bar.Input.Text = "标注";
                using (var image = new Bitmap(bar.Width, bar.Height))
                {
                    bar.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
                    image.Save(System.IO.Path.Combine(output, "annotation-text.png"));
                }
                Draw(13, 10, 13, 10);
                check(frame.StrokeCount == 4 && bar.Input.Text == "", "A reverse rectangle, freehand stroke and Chinese label commit independently");
                using (var image = new Bitmap(frame.Width, frame.Height))
                {
                    frame.DrawToBitmap(image, frame.ClientRectangle);
                    image.Save(System.IO.Path.Combine(output, "annotation-example.png"));
                    check(Near(image.GetPixel(90, 40), bar.Ink) && Near(image.GetPixel(47, 31), bar.Ink),
                        "Rectangle and pen render on the original bitmap at the selected positions");
                }
                SelfTest.KeySelector(bar, Forms.Keys.Control | Forms.Keys.Z);
                check(frame.StrokeCount == 3, "Ctrl+Z removes one annotation");
                Native.SendMessage(bar.Input.Handle, 0x0100, new IntPtr((int)Forms.Keys.Escape), IntPtr.Zero);
                check(frame.Toolbar == null && frame.StrokeCount == 3 && (Native.GetStyle(frame.Handle) & Native.WS_EX_TRANSPARENT) != 0,
                    "Escape retains annotations and restores pass-through");
                HideToTray(); ToggleMaster();
                check(frame.Visible && frozenFrames.Count == 1 && Zones.Count == zones && releaseAll.IsEnabled,
                    "Tray hiding and mask toggles preserve frozen frames independently of saved zones");
                ShowController();
                var outside = new Point(desktop.Right + 1500, desktop.Bottom + 500);
                var extra = AddFrozenFrame(outside, new Bitmap(90, 75));
                check((Native.GetStyle(extra.Handle) & Native.WS_EX_TRANSPARENT) != 0 && frozenFrames.Count == 2,
                    "A second frame inherits the active pass-through setting");
                AnnotateLast();
                check(extra.Toolbar != null && extra.StrokeCount == 0 && frame.StrokeCount == 3,
                    "Annotation history is independent for each frozen region");
                var extraBar = extra.Toolbar;
                Native.SendMessage(Handle, Native.WM_HOTKEY, new IntPtr(7), IntPtr.Zero);
                await Task.Delay(120);
                check(extra.IsDisposed && !frame.IsDisposed && frozenFrames.Count == 1, "Undo freeze releases only the latest bitmap window");
                PassThrough.IsOn = false;
                check(extraBar.IsDisposed, "Releasing the active frame closes its toolbar");
                Native.SendMessage(frame.Handle, 0x0203, new IntPtr(1), new IntPtr(0x00050005));
                Native.SendMessage(frame.Handle, 0x0202, IntPtr.Zero, new IntPtr(0x00050005));
                check(frame.Toolbar != null && frame.StrokeCount == 3, "Double-click resumes editing without adding a stroke");
                for (int i = 0; i < 4; i++) frame.UndoStroke();
                Native.SendMessage(frame.Handle, 0x0205, IntPtr.Zero, new IntPtr(0x00050005));
                check(frame.Toolbar == null && !frame.IsDisposed && Near(RenderedCenter(frame), first),
                    "Undo restores original pixels and the first right click finishes annotation");
                Native.SendMessage(frame.Handle, 0x0205, IntPtr.Zero, new IntPtr(0x00050005));
                await Task.Delay(130);
                check(frame.IsDisposed && frozenFrames.Count == 0 && Near(Center(), next),
                    "Right-click restores the underlying live pixels after a background update");
                var a = AddFrozenFrame(outside, new Bitmap(40, 40));
                var b = AddFrozenFrame(outside, new Bitmap(50, 50));
                ReleaseAllFrames();
                check(a.IsDisposed && b.IsDisposed && !releaseAll.IsEnabled && !trayReleaseLast.Enabled,
                    "Release all disposes every frame and disables empty release commands");
            }
            finally
            {
                ReleaseAllFrames();
                PassThrough.IsOn = originalPass;
                if (originalMaster != Master) ToggleMaster();
            }
        }
    }
}
