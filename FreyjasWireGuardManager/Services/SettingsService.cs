using System;
using System.IO;
using System.Text.Json;

namespace FreyjasWireGuardManager.Services
{
    public class AppSettingsModel
    {
        public string? ConfigDirectory { get; set; }
        public bool AutoStartOnBoot { get; set; } = false;
        public bool TailscaleIntegration { get; set; } = true;
        public string ThemeName { get; set; } = "Dark";
        public bool KillSwitch { get; set; } = false;
    }

    public class SettingsService
    {
        private const string SettingsFileName = "settings.json";
        private readonly string _settingsFilePath;
        private AppSettingsModel _settings;

        public event Action? SettingsChanged;

        public SettingsService()
        {
            var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var appFolder = Path.Combine(appDataPath, "FreyjasWireGuardManager");
            Directory.CreateDirectory(appFolder);
            _settingsFilePath = Path.Combine(appFolder, SettingsFileName);
            _settings = Load();
        }

        public AppSettingsModel Load()
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    var json = File.ReadAllText(_settingsFilePath);
                    return JsonSerializer.Deserialize<AppSettingsModel>(json) ?? new AppSettingsModel();
                }
            }
            catch { }

            return new AppSettingsModel();
        }

        public void Save(AppSettingsModel settings)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_settingsFilePath, json);
                _settings = settings;
                UpdateAppSettings();
                SettingsChanged?.Invoke();
            }
            catch { }
        }

        public AppSettingsModel GetSettings()
        {
            return _settings;
        }

        public bool IsConfigDirectorySet()
        {
            return !string.IsNullOrWhiteSpace(_settings.ConfigDirectory) &&
                   Directory.Exists(_settings.ConfigDirectory);
        }

        public void SetConfigDirectory(string path)
        {
            _settings.ConfigDirectory = path;
            Save(_settings);
        }

        public void SetAutoStartOnBoot(bool enabled)
        {
            _settings.AutoStartOnBoot = enabled;
            Save(_settings);
        }

        public void SetTailscaleIntegration(bool enabled)
        {
            _settings.TailscaleIntegration = enabled;
            Save(_settings);
        }

        public void SetKillSwitch(bool enabled)
        {
            _settings.KillSwitch = enabled;
            Save(_settings);
        }


        public void InitializeAppSettings()
        {
            UpdateAppSettings();
        }

        private void UpdateAppSettings()
        {
            if (!string.IsNullOrWhiteSpace(_settings.ConfigDirectory))
            {
                AppSettings.ConfigDirectory = _settings.ConfigDirectory;
            }
        }
    }
}