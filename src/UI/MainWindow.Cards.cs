using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        private void RebuildCards()
        {
            bool retired = false;
            var active = Zones.ToHashSet();
            foreach (Zone removed in cardCache.Keys.Where(z => !active.Contains(z)).ToArray())
            {
                cards.Children.Remove(cardCache[removed].Card); cardCache.Remove(removed);
                zoneSwitches.Remove(removed); pasteButtons.Remove(removed); retired = true;
            }
            if (Zones.Count == 0)
            {
                if (emptyCard == null)
                {
                    var empty = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    var icon = Ui.Icon("\uE710", 26); icon.Foreground = Ui.Brush(0x8291a5); empty.Children.Add(icon);
                    var label = Ui.Text("还没有遮罩选区", 15, 0x44536a); label.HorizontalAlignment = HorizontalAlignment.Center; empty.Children.Add(label);
                    empty.Children.Add(Ui.Text("点击上方按钮开始框选。", 12, 0x8291a5));
                    emptyCard = new Border { Child = empty, MinHeight = 160, Background = Ui.Brush(0xffffff), BorderBrush = Ui.Brush(0xe5eaf1), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(20) };
                }
                if (!cards.Children.Contains(emptyCard)) cards.Children.Add(emptyCard);
            }
            else
            {
                if (emptyCard != null) { cards.Children.Remove(emptyCard); emptyCard = null; retired = true; }
                for (int i = 0; i < Zones.Count; i++)
                {
                    Zone zone = Zones[i];
                    var stamp = new CardStamp(zone.Number, zone.DisplayName, zone.Polygon, zone.Curve, zone.Points.Count, zone.Bounds, ZoneStyle.FromZone(zone));
                    if (!cardCache.TryGetValue(zone, out var entry) || entry.Stamp != stamp)
                    {
                        if (entry.Card != null) { cards.Children.Remove(entry.Card); retired = true; }
                        entry = (stamp, CreateZoneCard(zone, true)); cardCache[zone] = entry;
                    }
                    if (cards.Children.Count <= i || cards.Children[i] != entry.Card)
                    {
                        cards.Children.Remove(entry.Card); cards.Children.Insert(i, entry.Card);
                    }
                    if (zoneSwitches[zone].IsOn != zone.Enabled)
                    {
                        syncingSwitch = true; try { zoneSwitches[zone].IsOn = zone.Enabled; } finally { syncingSwitch = false; }
                    }
                }
            }
            UpdateState(); QueueLayoutConstraints();
            if (retired) ScheduleResourceCleanup();
        }
        private Border CreateZoneCard(Zone zone, bool interactive)
        {
            if (interactive) CardCreationCount++;
            var card = Ui.Columns(Ui.Star, Ui.Auto, Ui.Auto); card.RowSpacing = 8;
            for (int i = 0; i < 3; i++) card.RowDefinitions.Add(new RowDefinition { Height = Ui.Auto });
            var name = Ui.Text(zone.DisplayName, 15); name.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            name.Name = interactive ? "ZoneName" + zone.Number : "ProbeName";
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(name, zone.DisplayName + "，" + ShapeGeometry.Label(zone));
            name.IsDoubleTapEnabled = interactive;
            if (interactive)
            {
                ToolTipService.SetToolTip(name, "双击重命名 · 区域 " + zone.Number);
                name.DoubleTapped += async (s, e) => { e.Handled = true; await OpenRenameAsync(zone); };
            }
            var heading = Ui.Columns(Ui.Auto, Ui.Star); heading.ColumnSpacing = 8; heading.VerticalAlignment = VerticalAlignment.Center;
            Ui.Put(heading, Ui.ShapeIcon(zone), 0); Ui.Put(heading, name, 0, 1); Ui.Put(card, heading, 0);
            var enabled = new ToggleSwitch { IsOn = zone.Enabled, OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center, IsTabStop = interactive };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled, "区域 " + zone.Number + " 的独立开关");
            if (interactive)
            {
                zoneSwitches[zone] = enabled;
                enabled.Toggled += (s, e) => { if (!syncingSwitch) SetEnabled(zone, enabled.IsOn); };
            }
            Ui.Put(card, enabled, 0, 1);
            var delete = new Button { Content = Ui.Icon("\uE74D", 14), Padding = new Thickness(9), VerticalAlignment = VerticalAlignment.Center, IsTabStop = interactive };
            if (interactive) delete.Click += (s, e) => RemoveZone(zone);
            ToolTipService.SetToolTip(delete, "删除这个选区");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(delete, "删除区域 " + zone.Number); Ui.Put(card, delete, 0, 2);
            var bounds = zone.Bounds;
            Ui.Put(card, Ui.Text(bounds.Width + " × " + bounds.Height + " px  ·  (" + bounds.X + ", " + bounds.Y + ")", 12, 0x657184), 1, 0, 3);

            var actions = Ui.Columns(Ui.Star, Ui.Auto); actions.RowSpacing = 8;
            actions.RowDefinitions.Add(new RowDefinition { Height = Ui.Auto }); actions.RowDefinitions.Add(new RowDefinition { Height = Ui.Auto });
            Button SettingButton(string title, string summary, int rgb)
            {
                var content = Ui.Columns(Ui.Auto, Ui.Star); content.ColumnSpacing = 8;
                Ui.Put(content, new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Background = Ui.Brush((uint)rgb),
                    BorderBrush = Ui.Brush(0xc4cbd5), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center }, 0);
                var labels = new StackPanel { Spacing = 2 }; labels.Children.Add(Ui.Text(title, 13)); labels.Children.Add(Ui.Text(summary, 12, 0x657184));
                Ui.Put(content, labels, 0, 1);
                return new Button { Content = content, Padding = new Thickness(10, 7, 10, 7), HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, IsTabStop = interactive };
            }
            var appearance = SettingButton("外观设置", "不透明度 " + zone.OpacityPercent + "%", Appearance.ValidRgb(zone.ColorRgb));
            appearance.Name = interactive ? "Appearance" + zone.Number : "ProbeAppearance";
            if (interactive) appearance.Click += async (s, e) => await OpenAppearanceAsync(zone);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(appearance, "区域 " + zone.Number + " 的外观设置");
            ToolTipService.SetToolTip(appearance, "#" + zone.ColorRgb.ToString("X6") + " · 不透明度 " + zone.OpacityPercent + "%");
            var borderValue = BorderSettings.FromZone(zone);
            var borderButton = SettingButton("边框设置", borderValue.Enabled ? "开启 · " + borderValue.Width + " px · " + BorderSettings.StyleNames[borderValue.Style] : "关闭", borderValue.ColorRgb);
            borderButton.Name = interactive ? "Border" + zone.Number : "ProbeBorder";
            if (interactive) borderButton.Click += async (s, e) => await OpenBorderAsync(zone);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(borderButton, "区域 " + zone.Number + " 的边框设置");
            ToolTipService.SetToolTip(borderButton, "设置这个选区的边框开关、粗细、颜色和线条样式");
            var edit = Ui.Button(zone.Curve == CurveShape.None ? "编辑顶点" : "编辑形状", () => { if (interactive) BeginGeometryEdit(zone); });
            edit.Name = interactive ? "Edit" + zone.Number : "ProbeEdit";
            edit.Padding = new Thickness(10, 7, 10, 7); edit.VerticalAlignment = VerticalAlignment.Stretch; edit.IsTabStop = interactive;
            ToolTipService.SetToolTip(edit, "拖动顶点调整形状，拖动内部或使用方向键整体移动");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(edit, "编辑“" + zone.DisplayName + "”的" + (zone.Curve == CurveShape.None ? "顶点" : "形状"));
            var transfer = Ui.Columns(Ui.Star, Ui.Star); transfer.ColumnSpacing = 6;
            var copy = Ui.Button("复制", () => { if (interactive) CopyStyle(zone); });
            var paste = Ui.Button("粘贴", () => { if (interactive) PasteStyle(zone); });
            copy.Name = interactive ? "Copy" + zone.Number : "ProbeCopy"; paste.Name = interactive ? "Paste" + zone.Number : "ProbePaste";
            copy.Padding = paste.Padding = new Thickness(9, 7, 9, 7);
            copy.VerticalAlignment = paste.VerticalAlignment = VerticalAlignment.Stretch;
            copy.IsTabStop = paste.IsTabStop = interactive;
            paste.IsEnabled = copiedStyle.HasValue;
            ToolTipService.SetToolTip(copy, "复制此选区的外观及边框设置"); ToolTipService.SetToolTip(paste, "将已复制的外观及边框设置应用到此选区");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(copy, "复制区域 " + zone.Number + " 的外观及边框设置");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(paste, "粘贴外观及边框设置到区域 " + zone.Number);
            if (interactive) pasteButtons[zone] = paste;
            Ui.Put(transfer, copy, 0); Ui.Put(transfer, paste, 0, 1);
            Ui.Put(actions, appearance, 0); Ui.Put(actions, edit, 0, 1); Ui.Put(actions, borderButton, 1); Ui.Put(actions, transfer, 1, 1);
            Ui.Put(card, actions, 2, 0, 3);
            return new Border { Name = interactive ? "ZoneCard" + zone.Number : "ProbeCard", Child = card, Background = Ui.Brush(0xffffff),
                BorderBrush = Ui.Brush(0xe5eaf1), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16) };
        }
        internal bool CopyStyle(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !Zones.Contains(zone)) return false;
            copiedStyle = ZoneStyle.FromZone(zone);
            foreach (Button paste in pasteButtons.Values) paste.IsEnabled = true;
            state.Text = "已复制区域 " + zone.Number + " 的外观及边框设置。";
            return true;
        }
        internal bool PasteStyle(Zone zone)
        {
            if (closing || selecting || HasSettingsDialog || !copiedStyle.HasValue || !Masks.TryGetValue(zone, out MaskForm mask)) return false;
            copiedStyle.Value.ApplyTo(zone);
            mask.ApplyBorder(copiedStyle.Value.Border); mask.ApplyAppearance(zone.ColorRgb, zone.OpacityPercent);
            double offset = CardScroll.VerticalOffset;
            RebuildCards(); RefreshMasks(); SaveSettings();
            CardScroll.UpdateLayout(); CardScroll.ChangeView(null, offset, null, true);
            if (warning.Length == 0) state.Text = "已粘贴外观及边框设置到区域 " + zone.Number + "。";
            return true;
        }
    }
}
