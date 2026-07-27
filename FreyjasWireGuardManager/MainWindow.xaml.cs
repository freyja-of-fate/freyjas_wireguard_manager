using System.Windows;
using FreyjasWireGuardManager.ViewModels;
using FreyjasWireGuardManager.Views;

namespace FreyjasWireGuardManager
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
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
            var settingsWindow = new SettingsWindow { Owner = this };
            settingsWindow.ShowDialog();
        }
    }
}