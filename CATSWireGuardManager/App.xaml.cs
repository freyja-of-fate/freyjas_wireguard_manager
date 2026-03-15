using System.Windows;
using CATSWireGuardManager.Services;

namespace CATSWireGuardManager
{
    public partial class App : Application
    {
        public static SettingsService Settings { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            Settings = new SettingsService();
            Settings.InitializeAppSettings();
        }
    }
}