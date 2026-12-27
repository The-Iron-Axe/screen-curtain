using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Forms = System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        internal void BeginSelection(SelectionShape shape)
        {
            if (closing || selecting || HasSettingsDialog) return;
            FinishAnnotations();
            selecting = true; AppWindow.Hide(); RefreshMasks();
            SynchronizationContext previousContext = SynchronizationContext.Current;
            try
            {
                var screen = Forms.SystemInformation.VirtualScreen;
                using (var picker = new SelectionForm(shape, screen, snap: SmartSnap.Capture(screen, Zones)))
                {
                    selection = picker;
                    if (picker.ShowDialog() == Forms.DialogResult.OK && picker.Result != null && !closing)
                    {
                        if (Zones.Count == 0) Master = true;
                        AddDrawnZone(picker.Result);
                    }
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
                selection = null; selecting = false;
                if (!closing) { RefreshMasks(); ShowController(); }
                ScheduleResourceCleanup();
            }
        }
        internal void BeginGeometryEdit(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !Zones.Contains(zone)) return;
            FinishAnnotations();
            selecting = true; AppWindow.Hide(); RefreshMasks();
            SynchronizationContext previousContext = SynchronizationContext.Current;
            try
            {
                var screen = Forms.SystemInformation.VirtualScreen;
                var editBounds = Testing ? new System.Drawing.Rectangle(screen.Right + 500, screen.Bottom + 500, screen.Width, screen.Height) : screen;
                using (var editor = new ZoneEditForm(zone, editBounds, SmartSnap.Capture(editBounds, Zones, zone)))
                {
                    selection = editor;
                    if (editor.ShowDialog() == Forms.DialogResult.OK && editor.Result != null && !closing)
                        CommitGeometry(zone, editor.Result);
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
                selection = null; selecting = false;
                if (!closing) { RefreshMasks(); ShowController(); }
                ScheduleResourceCleanup();
            }
        }
        internal bool CommitGeometry(Zone zone, Zone draft)
        {
            if (closing || !Masks.TryGetValue(zone, out MaskForm mask) || draft == null ||
                draft.Polygon != zone.Polygon || draft.Curve != zone.Curve || !Geometry.Valid(draft)) return false;
            zone.Points = draft.Points.ToList();
            zone.CornerPercent = Math.Clamp(draft.CornerPercent, 0, 50);
            mask.ApplyGeometry();
            RebuildCards(); RefreshMasks(); SaveSettings();
            return true;
        }
        internal void AddZone(Zone zone)
        {
            zone.Number = NextNumber; Zones.Add(zone);
            Masks.Add(zone, new MaskForm(zone, PassThrough.IsOn, () => SetEnabled(zone, false), ShowController, RequestExit));
            RebuildCards(); RefreshMasks(); SaveSettings();
        }
        internal void AddDrawnZone(Zone zone) { DefaultStyle.ApplyTo(zone); AddZone(zone); }
        internal int AddImportedZones(IList<Zone> values)
        {
            if (closing) return 0;
            if (values == null || values.Count == 0 || values.Any(z => !Geometry.Valid(z))) throw new FormatException("导入内容包含无效形状。");
            if (Zones.Count + values.Count > ShapeTextCodec.MaxShapes) throw new FormatException("导入后最多允许 100 个选区。");
            var pending = new Dictionary<Zone, MaskForm>();
            try
            {
                foreach (var value in values)
                {
                    var zone = new Zone { Polygon = value.Polygon, Curve = value.Curve, CornerPercent = value.CornerPercent, Points = value.Points.ToList() };
                    DefaultStyle.ApplyTo(zone);
                    pending.Add(zone, new MaskForm(zone, PassThrough.IsOn, () => SetEnabled(zone, false), ShowController, RequestExit));
                }
            }
            catch { foreach (var mask in pending.Values) mask.Dispose(); throw; }
            int nextNumber = NextNumber;
            if (Zones.Count == 0) Master = true;
            foreach (var entry in pending) { entry.Key.Number = nextNumber++; Zones.Add(entry.Key); Masks.Add(entry.Key, entry.Value); }
            RebuildCards(); RefreshMasks(); SaveSettings();
            return pending.Count;
        }
        internal async Task OpenTransferAsync(bool importing)
        {
            if (closing || selecting || HasSettingsDialog || (!importing && Zones.Count == 0)) return;
            var dialog = new TransferDialog(importing, Zones, Root.XamlRoot, Handle);
            Transfer = dialog; RefreshMasks();
            try
            {
                var result = await dialog.ShowAsync();
                if (result == ContentDialogResult.Primary && !closing)
                {
                    if (importing) AddImportedZones(dialog.ParsedZones);
                    else if (dialog.SavedPath != null) state.Text = "已导出 " + Zones.Count + " 个选区。";
                }
            }
            finally { dialog.Release(); Transfer = null; if (!closing) RefreshMasks(); ScheduleResourceCleanup(); }
        }
        internal void SetEnabled(Zone zone, bool value)
        {
            zone.Enabled = value;
            if (zoneSwitches.TryGetValue(zone, out ToggleSwitch toggle) && toggle.IsOn != value)
            {
                syncingSwitch = true;
                try { toggle.IsOn = value; } finally { syncingSwitch = false; }
            }
            RefreshMasks(); SaveSettings();
        }
        internal void RemoveZone(Zone zone)
        {
            if (Masks.Remove(zone, out MaskForm mask)) mask.Dispose(); Zones.Remove(zone);
            RebuildCards(); RefreshMasks(); SaveSettings();
        }
        internal void ClearZones()
        {
            foreach (MaskForm mask in Masks.Values) mask.Dispose(); Masks.Clear(); Zones.Clear();
            RebuildCards(); RefreshMasks(); SaveSettings();
        }
        internal void ToggleMaster() { if (closing) return; Master = !Master; RefreshMasks(); }
        internal void RefreshMasks()
        {
            if (closing) return;
            bool pass = PassThrough.IsOn;
            foreach (var frame in frozenFrames) frame.SetPassThrough(pass);
            bool showMasks = Master && !selecting && Transfer == null && spotlights.Count == 0 && temporarySpotlights.Count == 0;
            foreach (Zone zone in Zones)
            {
                var mask = Masks[zone];
                mask.SetClickThrough(pass);
                mask.SetMaskVisible(showMasks && zone.Enabled);
            }
            foreach (var spotlight in spotlights) { if (selecting || Transfer != null || temporarySpotlights.Count > 0) spotlight.Hide(); else if (!spotlight.Visible) spotlight.Show(); }
            foreach (var spotlight in temporarySpotlights) { if (!spotlight.Visible) spotlight.Show(); }
            spotlightMenu.Text = traySpotlight.Text = spotlights.Count > 0 && !spotlightFollow && !spotlightCircle ? "关闭矩形固定聚光灯" : "开启矩形固定聚光灯";
            followSpotlightMenu.Text = trayFollowSpotlight.Text = spotlights.Count > 0 && spotlightFollow && !spotlightCircle ? "关闭矩形跟随聚光灯" : "开启矩形跟随聚光灯";
            circleSpotlightMenu.Text = trayCircleSpotlight.Text = spotlights.Count > 0 && !spotlightFollow && spotlightCircle ? "关闭圆形固定聚光灯" : "开启圆形固定聚光灯";
            circleFollowSpotlightMenu.Text = trayCircleFollowSpotlight.Text = spotlights.Count > 0 && spotlightFollow && spotlightCircle ? "关闭圆形跟随聚光灯" : "开启圆形跟随聚光灯";
            UpdateState(); MaintainOverlayOrder();
        }
    }
}
