using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace FreyjasWireGuardManager.Services
{
    public class TailscaleDerpService : IDisposable
    {
        private const string DerpMapUrl = "https://controlplane.tailscale.com/derpmap/default";

        private static readonly HttpClient HttpClient;

        static TailscaleDerpService()
        {
            HttpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("FreyjaWG/1.0");
        }

        public void Dispose()
        {
            // HttpClient is static; nothing to dispose here.
        }

        /// <summary>
        /// Returns all Tailscale DERP + control plane IPs.
        /// This service performs no firewall logic.
        /// </summary>
        public async Task<List<string>> GetTailscaleIpsAsync()
        {
            var ips = new HashSet<string>
            {
                "100.64.0.0/10" // Tailscale CGNAT range
            };

            var dnsCache = new Dictionary<string, IPAddress[]>();

            // Resolve control plane + login
            await ResolveHostAsync("controlplane.tailscale.com", ips, dnsCache);
            await ResolveHostAsync("login.tailscale.com", ips, dnsCache);

            try
            {
                var derpMap = await HttpClient.GetFromJsonAsync<DerpMapResponse>(
                    DerpMapUrl,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );

                if (derpMap?.Regions != null)
                {
                    foreach (var region in derpMap.Regions.Values)
                    {
                        foreach (var node in region.Nodes)
                        {
                            AddIfValid(ips, node.IPv4);
                            AddIfValid(ips, node.IPv6);

                            if (!string.IsNullOrWhiteSpace(node.HostName))
                                await ResolveHostAsync(node.HostName, ips, dnsCache);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to fetch DERP map: {ex.Message}");
            }

            return new List<string>(ips);
        }

        private static async Task ResolveHostAsync(
            string hostname,
            HashSet<string> set,
            Dictionary<string, IPAddress[]> cache)
        {
            if (cache.TryGetValue(hostname, out var cached))
            {
                foreach (var ip in cached)
                    set.Add(ip.ToString());
                return;
            }

            try
            {
                var resolved = await Dns.GetHostAddressesAsync(hostname);
                cache[hostname] = resolved;

                foreach (var ip in resolved)
                    set.Add(ip.ToString());
            }
            catch
            {
                // DNS offline or hostname unreachable
            }
        }

        private static void AddIfValid(HashSet<string> set, string ip)
        {
            if (string.IsNullOrWhiteSpace(ip))
                return;

            if (IPAddress.TryParse(ip, out _))
            {
                set.Add(ip);
                return;
            }

            if (ip.Contains('/')) // CIDR
                set.Add(ip);
        }
    }

    // JSON Models
    public class DerpMapResponse
    {
        [JsonPropertyName("Regions")]
        public Dictionary<int, DerpRegion>? Regions { get; set; }

        // Some versions use lowercase "regions"
        [JsonPropertyName("regions")]
        public Dictionary<int, DerpRegion>? RegionsLower
        {
            get => Regions;
            set => Regions = value;
        }
    }

    public class DerpRegion
    {
        [JsonPropertyName("Nodes")]
        public List<DerpNode> Nodes { get; set; } = new();
    }

    public class DerpNode
    {
        [JsonPropertyName("HostName")]
        public string HostName { get; set; } = string.Empty;

        [JsonPropertyName("IPv4")]
        public string IPv4 { get; set; } = string.Empty;

        [JsonPropertyName("IPv6")]
        public string IPv6 { get; set; } = string.Empty;
    }
}