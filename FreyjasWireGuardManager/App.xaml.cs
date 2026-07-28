using System.Windows;
using FreyjasWireGuardManager.Services;
using FreyjasWireGuardManager.ViewModels;

namespace FreyjasWireGuardManager
{
    public partial class App : Application
    {
        public static SettingsService Settings { get; private set; } = null!;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Construct services
            Settings = new SettingsService();
            var tailscale = new TailscaleDerpService();
            var killSwitch = new KillSwitchService(Settings, tailscale);
            var wg = new WireGuardService();
            var appState = new AppStateService();

            // Construct MainWindow with services
            var mainWindow = new MainWindow(wg, Settings)
            {
                DataContext = new MainViewModel(wg, killSwitch, appState)
            };

            mainWindow.Show();
        }
    }
}