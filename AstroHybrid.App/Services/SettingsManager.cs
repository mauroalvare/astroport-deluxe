using System;
using System.IO;
using System.Text.Json;
using AstroHybrid.App.Models;

namespace AstroHybrid.App.Services
{
    public class SettingsManager
    {
        private readonly string _settingsPath;
        private AppSettings? _cachedSettings;

        public SettingsManager(string rootDirectory)
        {
            _settingsPath = Path.Combine(rootDirectory, "Build", "astrohybrid-settings.json");
        }

        public AppSettings Load()
        {
            if (_cachedSettings != null)
                return _cachedSettings;

            var parsed = TryLoadFile(_settingsPath) ?? TryLoadFile(_settingsPath + ".bak");
            if (parsed != null)
            {
                parsed.NormalizeRumble();
                parsed.NormalizeTrophyNotifications();
                _cachedSettings = parsed;
                return _cachedSettings;
            }

            _cachedSettings = new AppSettings();
            return _cachedSettings;
        }

        private AppSettings? TryLoadFile(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonSerializer.Deserialize(json, CoreJson.Indented.AppSettings);
            }
            catch
            {
                return null;
            }
        }

        // The interface and a background task (an update, a repair) can save at the same time.
        public void Save(AppSettings settings)
        {
            lock (_settingsPath) SaveLocked(settings);
        }

        private void SaveLocked(AppSettings settings)
        {
            _cachedSettings = settings;
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, CoreJson.Indented.AppSettings);
            var tempPath = _settingsPath + ".tmp";
            var backupPath = _settingsPath + ".bak";
            File.WriteAllText(tempPath, json);
            if (File.Exists(_settingsPath))
            {
                var destinationBackupPath = TryLoadFile(_settingsPath) != null ? backupPath : null;
                File.Replace(tempPath, _settingsPath, destinationBackupPath, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, _settingsPath);
            }
        }

        public string GetSettingsPath() => _settingsPath;
    }
}