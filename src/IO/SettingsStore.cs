using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace ScreenCurtain
{
    internal sealed class SettingsStore
    {
        private readonly string path;
        private string Backup => path + ".bak";
        private bool writable;
        internal bool Recovered { get; private set; }

        // XmlSerializer discovers the entire on-disk contract by reflection.
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Settings))]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(DefaultStyleSettings))]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(Zone))]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(CurveShape))]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(System.Drawing.Point))]
        internal SettingsStore(string path) => this.path = Path.GetFullPath(path);

        private static Settings Read(string file)
        {
            using var input = File.OpenRead(file);
            var settings = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(input);
            if (settings?.Zones == null || settings.Zones.Any(zone => !Geometry.Valid(zone)))
                throw new InvalidDataException("配置包含无效选区。");
            return settings;
        }

        internal Settings Load()
        {
            writable = false;
            Recovered = false;
            Settings settings;
            try { settings = Read(path); }
            catch (Exception error) when (error is IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException)
            {
                try
                {
                    settings = Read(Backup);
                    Recovered = true;
                }
                catch (Exception backupError) when (
                    error is (FileNotFoundException or DirectoryNotFoundException) &&
                    backupError is (FileNotFoundException or DirectoryNotFoundException))
                {
                    settings = null; // First launch, neither file exists.
                }
            }
            writable = true;
            return settings;
        }

        internal void Save(Settings settings)
        {
            if (!writable) throw new InvalidOperationException("配置尚未安全载入。");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = File.Create(temp))
                {
                    new XmlSerializer(typeof(Settings)).Serialize(output, settings);
                    output.Flush(true);
                }

                // Never rotate a damaged primary over the last readable backup.
                if (File.Exists(path))
                {
                    string previous = Recovered ? path + ".invalid-" + Guid.NewGuid().ToString("N") : Backup;
                    File.Replace(temp, path, previous);
                }
                else File.Move(temp, path);
                Recovered = false;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
