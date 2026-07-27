using System.IO;
using System.Windows;
using Microsoft.Win32;
using FreyjasWireGuardManager.Services;

namespace FreyjasWireGuardManager.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly WireGuardService _wgService = new();
        private bool _isLoading = true;

        public SettingsWindow()
        {
            InitializeComponent();
            LoadSettings();
            _isLoading = false;
        }

        private void LoadSettings()
        {
            var settings = App.Settings.GetSettings();
            var path = settings.ConfigDirectory ?? AppSettings.ConfigDirectory;
            ConfigPathText.Text = path;
            ConfigPathText.ToolTip = path;

            // Load auto-start setting
            if (_wgService.ServiceExists())
            {
                AutoStartCheckBox.IsEnabled = true;
                AutoStartCheckBox.IsChecked = _wgService.IsAutoStartEnabled();
            }
            else
            {
                AutoStartCheckBox.IsEnabled = false;
                AutoStartCheckBox.IsChecked = false;
            }
        }

        private void OnChangeClick(object sender, RoutedEventArgs e)
        {
            var currentPath = AppSettings.ConfigDirectory;

            var dialog = new OpenFolderDialog
            {
                Title = "Select WireGuard Config Folder",
                InitialDirectory = Directory.Exists(currentPath) ? currentPath : null
            };

            if (dialog.ShowDialog() == true)
            {
                var newPath = dialog.FolderName;

                // Create subdirectories
                Directory.CreateDirectory(newPath);
                Directory.CreateDirectory(Path.Combine(newPath, "servers"));

                App.Settings.SetConfigDirectory(newPath);

                ConfigPathText.Text = newPath;
                ConfigPathText.ToolTip = newPath;

                MessageBox.Show("Config directory changed. Please restart the application for changes to take full effect.",
                               "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnAutoStartChecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            if (_wgService.ServiceExists())
            {
                _wgService.SetAutoStart(true);
                App.Settings.SetAutoStartOnBoot(true);
            }
        }

        private void OnAutoStartUnchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            if (_wgService.ServiceExists())
            {
                _wgService.SetAutoStart(false);
                App.Settings.SetAutoStartOnBoot(false);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}