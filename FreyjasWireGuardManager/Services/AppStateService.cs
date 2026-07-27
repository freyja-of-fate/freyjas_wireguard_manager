using System;
using System.IO;
using System.Text.Json;
using FreyjasWireGuardManager.Models;

namespace FreyjasWireGuardManager.Services
{
    public class AppStateService
    {
        private readonly string _stateFilePath;

        public AppStateService()
        {
            _stateFilePath = AppSettings.AppStatePath;
        }

        public AppState Load()
        {
            try
            {
                if (File.Exists(_stateFilePath))
                {
                    var json = File.ReadAllText(_stateFilePath);
                    return JsonSerializer.Deserialize<AppState>(json) ?? new AppState();
                }
            }
            catch { }

            return new AppState();
        }

        public void Save(AppState state)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_stateFilePath)!);
                var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_stateFilePath, json);
            }
            catch { }
        }

        public void Clear()
        {
            try
            {
                if (File.Exists(_stateFilePath))
                {
                    File.Delete(_stateFilePath);
                }
            }
            catch { }
        }
    }
}