using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using FreyjasWireGuardManager.Services;

namespace FreyjasWireGuardManager.ViewModels
{
    public class ServerSelectionViewModel : INotifyPropertyChanged
    {
        private readonly ServerBrowser _serverBrowser;
        private ServerInfo? _selectedServer;
        private string _searchQuery = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public ServerInfo? SelectedServer
        {
            get => _selectedServer;
            set
            {
                _selectedServer = value;
                OnPropertyChanged(nameof(SelectedServer));
            }
        }

        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                _searchQuery = value;
                OnPropertyChanged(nameof(SearchQuery));
                FilterServers();
            }
        }

        // Tree structure for hierarchical view
        public ObservableCollection<ServerTreeNode> ServerTree { get; } = new();

        // Flat list for searching
        public ObservableCollection<ServerInfo> FlatServerList { get; } = new();

        public ServerSelectionViewModel() : this(@"C:\Users\nyarla\Documents\WireGuard\servers") { }

        public ServerSelectionViewModel(string serversPath)
        {
            _serverBrowser = new ServerBrowser(serversPath);
            LoadServers();
        }

        private void LoadServers()
        {
            ServerTree.Clear();
            FlatServerList.Clear();

            var tree = _serverBrowser.GetServerTree();

            // Add top-level children (countries/regions)
            foreach (var child in tree.Children)
            {
                ServerTree.Add(child);
            }

            // Also load flat list for search
            var allServers = _serverBrowser.GetAllServers();
            foreach (var server in allServers)
            {
                FlatServerList.Add(server);
            }
        }

        private void FilterServers()
        {
            FlatServerList.Clear();
            var results = _serverBrowser.SearchServers(SearchQuery);
            foreach (var server in results)
            {
                FlatServerList.Add(server);
            }
        }

        protected void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}