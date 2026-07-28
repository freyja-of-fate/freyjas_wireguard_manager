using System.Windows;
using FreyjasWireGuardManager.Services;
using FreyjasWireGuardManager.ViewModels;
using FreyjasWireGuardManager.Views;

namespace FreyjasWireGuardManager
{
    public partial class MainWindow : Window
    {
        private readonly WireGuardService _wgService;
        private readonly SettingsService _settings;

        public MainWindow(WireGuardService wgService, SettingsService settings)
        {
            InitializeComponent();
            _wgService = wgService;
            _settings = settings;
        }

        private void OnSelectServerClick(object sender, RoutedEventArgs e)
        {
            var viewModel = DataContext as MainViewModel;

            if (viewModel != null && viewModel.Status == "Running")
            {
                MessageBox.Show("Disconnect first.", "Cannot Change Server", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var serverWindow = new ServerSelectionWindow { Owner = this };

            if (serverWindow.ShowDialog() == true && serverWindow.SelectedServer != null)
            {
                viewModel?.SetServer(serverWindow.SelectedServer);
            }
        }

        private void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new SettingsWindow(_wgService, _settings)
            {
                Owner = this
            };
            settingsWindow.ShowDialog();
        }
    }
}