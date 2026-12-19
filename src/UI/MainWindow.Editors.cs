using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        internal async Task OpenAppearanceAsync(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !Masks.TryGetValue(zone, out MaskForm mask)) return;
            var editor = new AppearanceEditor(zone, Root.XamlRoot, (rgb, percent) =>
            {
                if (closing || mask.IsDisposed) return;
                mask.ApplyAppearance(rgb, percent); UpdateState(); MaintainOverlayOrder();
            }, CreateDefaultZone());
            Editor = editor;
            try
            {
                ContentDialogResult result = await editor.ShowAsync();
                if (result == ContentDialogResult.Primary && !closing)
                {
                    zone.ColorRgb = editor.ColorRgb; zone.OpacityPercent = editor.OpacityPercent; SaveSettings();
                }
            }
            finally
            {
                editor.Release(); Editor = null;
                if (!closing && !mask.IsDisposed)
                {
                    mask.ApplyAppearance(zone.ColorRgb, zone.OpacityPercent); RebuildCards(); RefreshMasks();
                }
                ScheduleResourceCleanup();
            }
        }
        internal async Task OpenBorderAsync(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !Masks.TryGetValue(zone, out MaskForm mask)) return;
            var editor = new BorderEditor(zone, Root.XamlRoot, value =>
            {
                if (closing || mask.IsDisposed) return;
                mask.ApplyBorder(value); MaintainOverlayOrder();
            }, CreateDefaultZone());
            BorderEditor = editor;
            try
            {
                if (await editor.ShowAsync() == ContentDialogResult.Primary && !closing)
                {
                    editor.Value.ApplyTo(zone); SaveSettings();
                }
            }
            finally
            {
                editor.Release(); BorderEditor = null;
                if (!closing && !mask.IsDisposed) { mask.ApplyBorder(BorderSettings.FromZone(zone)); RebuildCards(); RefreshMasks(); }
                ScheduleResourceCleanup();
            }
        }
        private Zone CreateDefaultZone() { var zone = new Zone(); DefaultStyle.ApplyTo(zone); return zone; }
        internal void UpdateDefaultStyle(ZoneStyle style)
        {
            DefaultStyle = style; SaveSettings();
            if (warning.Length == 0) state.Text = "已保存默认设置 · 用于之后框选、导入的新遮罩。";
        }
        internal async Task OpenDefaultAppearanceAsync()
        {
            if (closing || selecting || HasSettingsDialog) return;
            var draft = CreateDefaultZone();
            var editor = new AppearanceEditor(draft, Root.XamlRoot, (rgb, opacity) => { }, editingDefaults: true);
            Editor = editor;
            try
            {
                if (await editor.ShowAsync() == ContentDialogResult.Primary && !closing)
                {
                    draft.ColorRgb = editor.ColorRgb; draft.OpacityPercent = editor.OpacityPercent;
                    UpdateDefaultStyle(ZoneStyle.FromZone(draft));
                }
            }
            finally { editor.Release(); Editor = null; ScheduleResourceCleanup(); }
        }
        internal async Task OpenDefaultBorderAsync()
        {
            if (closing || selecting || HasSettingsDialog) return;
            var draft = CreateDefaultZone();
            var editor = new BorderEditor(draft, Root.XamlRoot, value => { }, editingDefaults: true);
            BorderEditor = editor;
            try
            {
                if (await editor.ShowAsync() == ContentDialogResult.Primary && !closing)
                {
                    editor.Value.ApplyTo(draft); UpdateDefaultStyle(ZoneStyle.FromZone(draft));
                }
            }
            finally { editor.Release(); BorderEditor = null; ScheduleResourceCleanup(); }
        }
        internal async Task OpenRenameAsync(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !Zones.Contains(zone)) return;
            var editor = new RenameEditor(zone, Root.XamlRoot);
            RenameEditor = editor;
            try
            {
                if (await editor.ShowAsync() == ContentDialogResult.Primary && !closing && Zones.Contains(zone) && editor.IsValid)
                {
                    zone.Name = editor.Value;
                    double offset = CardScroll.VerticalOffset;
                    RebuildCards(); SaveSettings();
                    CardScroll.UpdateLayout(); CardScroll.ChangeView(null, offset, null, true);
                    if (warning.Length == 0) state.Text = "已重命名为“" + zone.DisplayName + "”。";
                }
            }
            finally { editor.Release(); RenameEditor = null; ScheduleResourceCleanup(); }
        }
    }
}
