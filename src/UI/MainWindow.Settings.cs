using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        private readonly SettingsStore store = new SettingsStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenCurtain", "settings.xml"));
        private bool settingsDirty, settingsBlocked;

        private void LoadSettings()
        {
            try
            {
                Settings settings = store.Load();
                if (store.Recovered) warning = "已从备份恢复选区，原配置已保留。";
                if (settings == null) return;
                DefaultStyle = ZoneStyle.FromZone((settings.DefaultStyle ?? new DefaultStyleSettings()).ToZone());
                PassThrough.IsOn = settings.ClickThrough;
                foreach (Zone zone in settings.Zones)
                {
                    if (zone.Number <= 0 || Zones.Any(z => z.Number == zone.Number)) zone.Number = NextNumber;
                    zone.ColorRgb = Appearance.ValidRgb(zone.ColorRgb); zone.OpacityPercent = Appearance.ValidOpacity(zone.OpacityPercent);
                    zone.CornerPercent = Math.Clamp(zone.CornerPercent, 0, 50);
                    BorderSettings.FromZone(zone).ApplyTo(zone);
                    Zones.Add(zone); Zone captured = zone;
                    Masks.Add(zone, new MaskForm(zone, settings.ClickThrough, () => SetEnabled(captured, false), ShowController, RequestExit));
                }
                Master = Zones.Count == 0;
            }
            catch
            {
                settingsBlocked = true;
                warning = "配置读取失败，已保护原文件。本次修改不会保存，请检查配置后重启。";
            }
        }

        private void SaveSettings()
        {
            if (Testing || settingsBlocked) return;
            settingsDirty = true;
            FlushSettings();
        }

        private void FlushSettings()
        {
            if (!settingsDirty || settingsBlocked || Testing) return;
            try
            {
                store.Save(new Settings
                {
                    ClickThrough = PassThrough.IsOn,
                    DefaultStyle = DefaultStyleSettings.FromStyle(DefaultStyle),
                    Zones = new List<Zone>(Zones)
                });
                settingsDirty = false;
                if (warning == SaveFailure) { warning = ""; UpdateState(); }
            }
            catch { warning = SaveFailure; UpdateState(); }
        }

        private const string SaveFailure = "选区保存失败，将在下次修改、隐藏面板或退出时重试。";
    }
}
