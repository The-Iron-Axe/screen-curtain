using System;
using System.Drawing;
using System.IO;
using System.Linq;

namespace ScreenCurtain
{
    internal static class SettingsStoreTests
    {
        internal static void Run(string directory, Action<bool, string> check)
        {
            string folder = Path.Combine(directory, "settings-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "settings.xml");
            var store = new SettingsStore(path);
            check(store.Load() == null, "Missing settings start with defaults");
            var value = new Settings { ClickThrough = true };
            var zone = Geometry.RectangleZone(Point.Empty, new Point(40, 50), Point.Empty);
            zone.Name = "原始"; zone.OpacityPercent = 0; zone.Enabled = false; zone.Number = 7;
            value.Zones.Add(zone);
            store.Save(value);
            zone.Name = "第二次"; store.Save(value);
            zone.Name = "第三次"; store.Save(value);
            check(store.Load().Zones.Single().Name == "第三次", "Saving rotates the previous valid configuration");
            var backup = File.ReadAllBytes(path + ".bak");
            File.WriteAllText(path, "<broken");
            var restored = store.Load();
            var original = restored.Zones.Single();
            check(store.Recovered && restored.ClickThrough && original.Number == 7 && original.Name == "第二次" &&
                !original.Enabled && original.OpacityPercent == 0 && original.Points.SequenceEqual(zone.Points),
                "Corrupt primary recovers names, geometry, opacity and switches from the previous save");
            check(File.ReadAllText(path) == "<broken", "Loading a backup leaves the damaged primary untouched");
            store.Save(restored);
            check(File.ReadAllBytes(path + ".bak").SequenceEqual(backup) &&
                File.ReadAllText(Directory.GetFiles(folder, "settings.xml.invalid-*").Single()) == "<broken" &&
                new SettingsStore(path).Load().Zones.Single().Name == "第二次",
                "Editing after recovery preserves both damaged data and the healthy backup");
            File.Delete(path);
            check(store.Load().ClickThrough && store.Recovered, "Missing primary also recovers from backup");
            File.WriteAllText(path, "<bad"); File.WriteAllText(path + ".bak", "<bad-backup");
            bool failed = false, blocked = false;
            try { store.Load(); } catch (InvalidOperationException) { failed = true; }
            try { store.Save(new Settings()); } catch (InvalidOperationException) { blocked = true; }
            check(failed && blocked && File.ReadAllText(path) == "<bad" && File.ReadAllText(path + ".bak") == "<bad-backup",
                "Unreadable primary and backup cannot be overwritten on exit");
            File.WriteAllText(path, "<Settings><ClickThrough>true</ClickThrough></Settings>");
            check(store.Load().ClickThrough, "Legacy settings without appearance fields remain readable");
        }
    }
}
