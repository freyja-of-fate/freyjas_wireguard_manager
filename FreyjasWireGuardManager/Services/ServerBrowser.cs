using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;

namespace FreyjasWireGuardManager.Services
{
    public class ServerInfo
    {
        public string Name { get; set; } = "";
        public string Country { get; set; } = "";
        public string City { get; set; } = "";
        public string ConfigPath { get; set; } = "";
        public string DisplayName { get; set; } = "";

        public override string ToString() => DisplayName.Length > 0 ? DisplayName : Name;
    }

    // Recursive tree node for the folder structure
    public class ServerTreeNode
    {
        public string Name { get; set; } = "";
        public string FullPath { get; set; } = "";
        public bool IsServer { get; set; }
        public string? ConfigPath { get; set; }
        public ObservableCollection<ServerTreeNode> Children { get; set; } = new();
        public bool IsExpanded { get; set; }

        // For display purposes
        public string Icon => IsServer ? "📡" : "📁";
    }

    public class ServerBrowser
    {
        private readonly string _serversPath;

        public ServerBrowser(string serversPath)
        {
            _serversPath = serversPath;
        }

        public ServerTreeNode GetServerTree()
        {
            var root = new ServerTreeNode
            {
                Name = "Servers",
                FullPath = _serversPath,
                IsServer = false
            };

            if (!Directory.Exists(_serversPath))
                return root;

            BuildTreeRecursive(root, _serversPath, 0);
            return root;
        }

        private void BuildTreeRecursive(ServerTreeNode parentNode, string currentPath, int depth)
        {
            // First, add any .conf files in the current directory (servers)
            var configFiles = Directory.GetFiles(currentPath, "*.conf");
            foreach (var configFile in configFiles)
            {
                var serverName = Path.GetFileNameWithoutExtension(configFile);
                var locationPath = GetRelativePath(_serversPath, Path.GetDirectoryName(configFile) ?? "");

                parentNode.Children.Add(new ServerTreeNode
                {
                    Name = serverName,
                    FullPath = configFile,
                    IsServer = true,
                    ConfigPath = configFile
                });
            }

            // Then, recursively process subdirectories
            var subDirs = Directory.GetDirectories(currentPath);
            foreach (var dir in subDirs)
            {
                var folderName = Path.GetFileName(dir);
                var folderNode = new ServerTreeNode
                {
                    Name = folderName,
                    FullPath = dir,
                    IsServer = false
                };

                BuildTreeRecursive(folderNode, dir, depth + 1);

                // Only add folder if it contains servers
                if (HasServers(folderNode))
                {
                    parentNode.Children.Add(folderNode);
                }
            }
        }

        private bool HasServers(ServerTreeNode node)
        {
            if (node.IsServer)
                return true;

            return node.Children.Any(HasServers);
        }

        private string GetRelativePath(string basePath, string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath) || !fullPath.StartsWith(basePath))
                return fullPath;

            return fullPath.Substring(basePath.Length).TrimStart(Path.DirectorySeparatorChar);
        }

        public List<ServerInfo> SearchServers(string query)
        {
            var results = new List<ServerInfo>();
            var allServers = GetAllServers();

            if (string.IsNullOrWhiteSpace(query))
                return allServers;

            query = query.ToLower();

            return allServers.Where(s =>
                s.Name.ToLower().Contains(query) ||
                s.Country.ToLower().Contains(query) ||
                s.City.ToLower().Contains(query) ||
                s.DisplayName.ToLower().Contains(query)
            ).ToList();
        }

        public List<ServerInfo> GetAllServers()
        {
            var servers = new List<ServerInfo>();

            if (!Directory.Exists(_serversPath))
                return servers;

            CollectServersRecursive(_serversPath, servers);
            return servers;
        }

        private void CollectServersRecursive(string path, List<ServerInfo> servers)
        {
            // Get config files in current directory
            var configFiles = Directory.GetFiles(path, "*.conf");
            foreach (var configFile in configFiles)
            {
                var relativePath = GetRelativePath(_serversPath, Path.GetDirectoryName(configFile) ?? "");
                var pathParts = relativePath.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

                var server = new ServerInfo
                {
                    Name = Path.GetFileNameWithoutExtension(configFile),
                    ConfigPath = configFile,
                    Country = pathParts.Length > 0 ? pathParts[0] : "",
                    City = pathParts.Length > 1 ? pathParts[^1] : "",
                    DisplayName = relativePath.Length > 0 ? $"{relativePath}/{Path.GetFileNameWithoutExtension(configFile)}" : Path.GetFileNameWithoutExtension(configFile)
                };

                servers.Add(server);
            }

            // Recurse into subdirectories
            foreach (var dir in Directory.GetDirectories(path))
            {
                CollectServersRecursive(dir, servers);
            }
        }
    }
}