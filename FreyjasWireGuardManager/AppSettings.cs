using System;
using System.Diagnostics.Eventing.Reader;
using System.IO;

namespace FreyjasWireGuardManager.Services
{
    public static class AppSettings
    {
        private static string _configDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FreyjasWireGuardManager"
        );

        public static string WireGuardExe { get; } = @"C:\Program Files\WireGuard\wireguard.exe";

        public static string ConfigDirectory
        {
            get => _configDirectory;
            set
            {
                _configDirectory = value;
                Directory.CreateDirectory(value);
            }
        }

        public static string FWGConfigPath => Path.Combine(ConfigDirectory, "fwg.conf");
        public static string ServersPath => Path.Combine(ConfigDirectory, "servers");
        public static string InterfaceName { get; } = "fwg";

        public static string KillSwitchStatePath => Path.Combine(ConfigDirectory, "killswitch-state.json");
        public static string AppStatePath => Path.Combine(ConfigDirectory, "app-state.json");
    }
}