using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using FreyjasWireGuardManager.Services;

namespace FreyjasWireGuardManager.Views
{
    public partial class SettingsWindow : Window
    {
        private readonly WireGuardService _wgService;
        private readonly SettingsService _settings;
        private bool _isLoading = true;

        public SettingsWindow(
            WireGuardService wgService,
            SettingsService settings)
        {
            _wgService = wgService;
            _settings = settings;

            InitializeComponent();
            LoadSettings();
            _isLoading = false;
        }

        private void LoadSettings()
        {
            var settings = _settings.GetSettings();
            var path = settings.ConfigDirectory ?? AppSettings.ConfigDirectory;

            ConfigPathText.Text = path;
            ConfigPathText.ToolTip = path;

            // Load Tailscale setting
            TailscaleCheckBox.IsChecked = settings.TailscaleIntegration;

            // Load theme selection
            var currentTheme = settings.ThemeName;
            ThemeComboBox.SelectedItem = ThemeComboBox.Items
                .Cast<ComboBoxItem>()
                .FirstOrDefault(item => item.Content.ToString()!.Equals(currentTheme, StringComparison.OrdinalIgnoreCase));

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

                _settings.SetConfigDirectory(newPath);

                ConfigPathText.Text = newPath;
                ConfigPathText.ToolTip = newPath;

                MessageBox.Show("Config directory changed. Please restart the application for changes to take full effect.",
                               "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading) return;

            if (ThemeComboBox.SelectedItem is ComboBoxItem selectedItem && selectedItem.Content is string themeName)
            {
                // 1. Swap the theme styles globally right away
                ThemeService.ApplyTheme(themeName);

                // 2. Save preference to json via your settings service
                var settings = _settings.GetSettings();
                settings.ThemeName = themeName;
                _settings.Save(settings);
            }
        }

        private void OnTailscaleChecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _settings.SetTailscaleIntegration(true);
        }

        private void OnTailscaleUnchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;
            _settings.SetTailscaleIntegration(false);
        }

        private void OnAutoStartChecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            if (_wgService.ServiceExists())
            {
                _wgService.SetAutoStart(true);
                _settings.SetAutoStartOnBoot(true);
            }
        }

        private void OnAutoStartUnchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading) return;

            if (_wgService.ServiceExists())
            {
                _wgService.SetAutoStart(false);
                _settings.SetAutoStartOnBoot(false);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}