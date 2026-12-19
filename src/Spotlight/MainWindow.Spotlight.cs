using System;
using System.Threading;
using Forms = System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        internal void BeginTemporarySpotlight()
        {
            if (closing || selecting || HasSettingsDialog || temporarySpotlights.Count > 0) return;
            var cursor = Forms.Cursor.Position;
            var opening = FollowingOpening(new System.Drawing.Size(temporaryDiameter, temporaryDiameter), cursor, true);
            try
            {
                foreach (var screen in Forms.Screen.AllScreens)
                {
                    var bounds = screen.Bounds;
                    if (Testing) bounds.Offset(Forms.SystemInformation.VirtualScreen.Width + 5000, Forms.SystemInformation.VirtualScreen.Height + 5000);
                    temporarySpotlights.Add(new SpotlightForm(bounds, opening));
                }
                if (!Testing) temporaryWheel = new TemporarySpotlightWheel(delta => DispatcherQueue.TryEnqueue(() => ResizeTemporarySpotlight(delta)));
                if (!Testing && !temporaryWheel.Available) { warning = "临时聚光的滚轮调整不可用。"; }
                temporaryCursor = cursor; wheelRemainder = 0;
                RefreshMasks(); if (!Testing) temporarySpotlightTimer.Start();
            }
            catch { EndTemporarySpotlight(); throw; }
        }
        internal void ResizeTemporarySpotlight(int delta)
        {
            if (temporarySpotlights.Count == 0) return;
            wheelRemainder += delta;
            int steps = wheelRemainder / 120; wheelRemainder %= 120;
            if (steps == 0) return;
            temporaryDiameter = (int)Math.Clamp((long)temporaryDiameter + (long)steps * 30, 80, 2000);
            temporaryCursor = null; UpdateTemporarySpotlight();
        }
        private void UpdateTemporarySpotlight()
        {
            if (temporarySpotlights.Count == 0) return;
            var cursor = Forms.Cursor.Position;
            if (temporaryCursor.HasValue && temporaryCursor.Value == cursor) return;
            temporaryCursor = cursor;
            var opening = FollowingOpening(new System.Drawing.Size(temporaryDiameter, temporaryDiameter), cursor, true);
            foreach (var spotlight in temporarySpotlights) spotlight.UpdateOpening(opening);
        }
        internal void EndTemporarySpotlight()
        {
            temporarySpotlightTimer?.Stop(); temporaryWheel?.Dispose(); temporaryWheel = null; temporaryCursor = null;
            foreach (var spotlight in temporarySpotlights) spotlight.Dispose(); temporarySpotlights.Clear();
            if (!closing) RefreshMasks();
        }
        internal void ToggleSpotlight(bool follow = false, bool circle = false)
        {
            if (closing || selecting || HasSettingsDialog) return;
            if (spotlights.Count > 0 && spotlightFollow == follow && spotlightCircle == circle) { StopSpotlight(); return; }
            selecting = true; AppWindow.Hide(); RefreshMasks();
            SynchronizationContext previous = SynchronizationContext.Current;
            try
            {
                using (var picker = new SelectionForm(circle ? SelectionShape.Ellipse : SelectionShape.Rectangle, Forms.SystemInformation.VirtualScreen, circle))
                {
                    selection = picker;
                    if (picker.ShowDialog() == Forms.DialogResult.OK && picker.Result != null && !closing)
                    {
                        StopSpotlight(); spotlightFollow = follow; spotlightCircle = circle; spotlightSize = picker.Result.Bounds.Size; spotlightCursor = null;
                        var opening = follow ? FollowingOpening(spotlightSize, Forms.Cursor.Position, circle) : picker.Result;
                        foreach (var screen in Forms.Screen.AllScreens) spotlights.Add(new SpotlightForm(screen.Bounds, opening));
                        if (follow) spotlightTimer.Start();
                    }
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous); selection = null; selecting = false;
                if (!closing) { RefreshMasks(); ShowController(); }
                ScheduleResourceCleanup();
            }
        }
        internal void StopSpotlight()
        {
            spotlightTimer?.Stop(); spotlightFollow = false; spotlightCircle = false; spotlightCursor = null;
            foreach (var spotlight in spotlights) spotlight.Dispose(); spotlights.Clear();
            if (!closing) RefreshMasks();
        }
        internal static Zone FollowingOpening(System.Drawing.Size size, System.Drawing.Point cursor, bool circle = false)
        {
            var origin = new System.Drawing.Point(cursor.X - size.Width / 2, cursor.Y - size.Height / 2);
            var zone = Geometry.RectangleZone(origin, new System.Drawing.Point(origin.X + size.Width - 1, origin.Y + size.Height - 1), System.Drawing.Point.Empty);
            if (circle) zone.Curve = CurveShape.Ellipse;
            return zone;
        }
        private void UpdateFollowingSpotlight()
        {
            if (!spotlightFollow || selecting || Transfer != null || spotlights.Count == 0) return;
            var cursor = Forms.Cursor.Position;
            if (spotlightCursor.HasValue && spotlightCursor.Value == cursor) return;
            spotlightCursor = cursor; var opening = FollowingOpening(spotlightSize, cursor, spotlightCircle);
            foreach (var spotlight in spotlights) spotlight.UpdateOpening(opening);
        }
    }
}
