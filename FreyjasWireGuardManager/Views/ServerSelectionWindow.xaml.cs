using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using FreyjasWireGuardManager.Services;
using FreyjasWireGuardManager.ViewModels;

namespace FreyjasWireGuardManager.Views
{
    public partial class ServerSelectionWindow : Window
    {
        public ServerInfo? SelectedServer { get; private set; }

        public ServerSelectionWindow()
        {
            InitializeComponent();
            DataContext = new ServerSelectionViewModel();

            if (DataContext is ServerSelectionViewModel vm)
            {
                vm.PropertyChanged += OnViewModelPropertyChanged;
            }
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ServerSelectionViewModel.SearchQuery))
            {
                var vm = DataContext as ServerSelectionViewModel;
                bool isSearching = !string.IsNullOrWhiteSpace(vm?.SearchQuery);

                TreeContainer.Visibility = isSearching ? Visibility.Collapsed : Visibility.Visible;
                ListContainer.Visibility = isSearching ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void OnTreeViewSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is ServerTreeNode node && node.IsServer)
            {
                var vm = DataContext as ServerSelectionViewModel;
                if (vm != null)
                {
                    vm.SelectedServer = new ServerInfo
                    {
                        Name = node.Name,
                        ConfigPath = node.ConfigPath ?? "",
                        DisplayName = node.FullPath
                    };
                }
            }
        }

        private void OnBackClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void OnSelectClick(object sender, RoutedEventArgs e)
        {
            var viewModel = DataContext as ServerSelectionViewModel;
            if (viewModel?.SelectedServer != null)
            {
                SelectedServer = viewModel.SelectedServer;
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("Please select a server.", "No Selection",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}