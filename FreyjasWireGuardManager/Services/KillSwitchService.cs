using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NetFwTypeLib;

namespace FreyjasWireGuardManager.Services
{
    /// <summary>
    /// Manages network isolation rules via Windows Defender Firewall COM API (INetFwPolicy2)
    /// to prevent DNS and raw IP leaks when the VPN tunnel is disconnected.
    /// </summary>
    public class KillSwitchService
    {
        private const string TailscaleInterfaceName = "Tailscale";
        private const string RulePrefix = "_Killswitch";
        private const string TailscaleRuleName = "_Killswitch_Allow_Tailscale";

        private readonly INetFwPolicy2 _policy;
        private readonly SettingsService _settingsService;
        private readonly TailscaleDerpService _tailscaleService;

        // Tracks explicit user intent to avoid false re-activation when tunnel events fire
        private bool _userWantsKillSwitch = false;

        public KillSwitchService(SettingsService settingsService, TailscaleDerpService tailscaleService)
        {
            _settingsService = settingsService;
            _tailscaleService = tailscaleService;

            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2")
                ?? throw new InvalidOperationException("Windows Firewall COM API unavailable.");

            _policy = (INetFwPolicy2)Activator.CreateInstance(policyType)!;

            // Listen for live setting updates to keep firewall rules synchronized
            _settingsService.SettingsChanged += OnSettingsChanged;
        }

        /// <summary>
        /// Returns the user's intended state for the KillSwitch.
        /// </summary>
        public bool IsEnabled() => _userWantsKillSwitch;

        /// <summary>
        /// Enforces physical interface block rules and configures tunnel exception rules.
        /// </summary>
        public async Task EnableAsync()
        {
            _userWantsKillSwitch = true;
            Log("Starting KillSwitch Enable sequence...");

            // Query active adapters in a single OS call to prevent repeated NDIS enumeration overhead
            var activeAdapters = NetworkInterface.GetAllNetworkInterfaces()
                .Where(a => a.OperationalStatus == OperationalStatus.Up)
                .ToList();

            var vpnInterfaces = GetVpnInterfaces(activeAdapters);
            Log($"Discovered Active VPN Interfaces ({vpnInterfaces.Count}): {string.Join(", ", vpnInterfaces)}");

            var nonVpnInterfaces = GetNonVpnInterfaces(activeAdapters, vpnInterfaces);
            Log($"Discovered Non-VPN Interfaces ({nonVpnInterfaces.Count}): {string.Join(", ", nonVpnInterfaces)}");

            // Apply block rules to physical adapters first to ensure zero outbound packet leaks
            ApplyBlockRules(nonVpnInterfaces);

            // Only permit traffic on VPN interfaces that are actively up to avoid COM resolution timeouts
            ApplyAllowRules(vpnInterfaces);

            // Synchronize Tailscale rules based on current configuration
            await SyncTailscaleRuleStateAsync();

            Log("KillSwitch Enable sequence completed.");
        }

        /// <summary>
        /// Clears all active firewall rules managed by this service.
        /// </summary>
        public Task DisableAsync()
        {
            _userWantsKillSwitch = false;
            Log("Disabling KillSwitch rules...");

            RemoveAllKillswitchRules();

            Log("KillSwitch Disabled completely.");
            return Task.CompletedTask;
        }

        /// <summary>
        /// Identifies virtual VPN interface adapters present in active memory.
        /// </summary>
        public List<string> GetVpnInterfaces(List<NetworkInterface>? activeAdapters = null)
        {
            activeAdapters ??= NetworkInterface.GetAllNetworkInterfaces().ToList();
            var vpn = new List<string>();
            string targetVpn = AppSettings.InterfaceName;

            foreach (var adapter in activeAdapters)
            {
                if (adapter.Name.Contains(targetVpn, StringComparison.OrdinalIgnoreCase) ||
                    adapter.Description.Contains(targetVpn, StringComparison.OrdinalIgnoreCase))
                {
                    vpn.Add(adapter.Name);
                }

                if (adapter.Name.Equals(TailscaleInterfaceName, StringComparison.OrdinalIgnoreCase))
                {
                    vpn.Add(adapter.Name);
                }
            }

            return vpn.Distinct().ToList();
        }

        /// <summary>
        /// Filters physical network adapters while excluding loopbacks, virtual switches, and hypervisors.
        /// </summary>
        public List<string> GetNonVpnInterfaces(List<NetworkInterface> activeAdapters, List<string> vpnInterfaces)
        {
            var nonVpn = new List<string>();

            foreach (var adapter in activeAdapters)
            {
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                string name = adapter.Name;
                string desc = adapter.Description;

                // Exclude virtual hypervisor switches and system filter drivers to avoid COM exceptions
                if (name.Contains("vSwitch", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("vEthernet", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("VMware", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Filter", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("QoS", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("LightWeight", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("*") ||
                    name.Contains("-"))
                {
                    continue;
                }

                if (!vpnInterfaces.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    nonVpn.Add(name);
                }
            }

            return nonVpn;
        }

        private async void OnSettingsChanged()
        {
            // If the KillSwitch is running, dynamically update Tailscale rules when settings change live
            if (_userWantsKillSwitch)
            {
                Log("Settings modified while KillSwitch is active. Syncing Tailscale rule state...");
                await SyncTailscaleRuleStateAsync();
            }
        }

        private Task SyncTailscaleRuleStateAsync()
        {
            var settings = _settingsService.GetSettings();

            if (settings.TailscaleIntegration)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        Log("Fetching Tailscale IPs for live sync...");
                        var tsIps = await _tailscaleService.GetTailscaleIpsAsync();

                        // Double check user didn't turn off KillSwitch while awaiting network response
                        if (_userWantsKillSwitch)
                        {
                            ApplyTailscaleRule(tsIps);
                            Log("Tailscale rule applied/updated dynamically.");
                        }
                    }
                    catch (Exception ex)
                    {
                        Log($"[WARNING] Failed syncing Tailscale IPs: {ex.Message}");
                    }
                });
            }
            else
            {
                // Instantly purge the rule if the user toggled Tailscale integration OFF
                RemoveTailscaleRule();
                Log("Tailscale integration disabled in settings. Purged Tailscale rule.");
            }

            return Task.CompletedTask;
        }

        private void ApplyAllowRules(List<string> interfaces)
        {
            foreach (var iface in interfaces)
                CreateOrUpdateRule($"{RulePrefix}_Allow_{iface}", iface, allow: true);
        }

        private void ApplyBlockRules(List<string> interfaces)
        {
            foreach (var iface in interfaces)
                CreateOrUpdateRule($"{RulePrefix}_Block_{iface}", iface, allow: false);
        }

        /// <summary>
        /// Creates or updates a Windows Firewall rule targeted at a specific network interface.
        /// </summary>
        private void CreateOrUpdateRule(string name, string iface, bool allow)
        {
            Log($"Applying rule: '{name}' for target interface: '{iface}'");

            INetFwRule? rule = null;
            try { rule = _policy.Rules.Item(name); } catch { }

            bool isNew = rule == null;

            if (isNew)
            {
                Type ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule")!;
                rule = (INetFwRule)Activator.CreateInstance(ruleType)!;
            }

            rule!.Name = name;
            rule.Description = "Freyja KillSwitch Rule";
            rule.Direction = NET_FW_RULE_DIRECTION_.NET_FW_RULE_DIR_OUT;
            rule.Action = allow ? NET_FW_ACTION_.NET_FW_ACTION_ALLOW : NET_FW_ACTION_.NET_FW_ACTION_BLOCK;
            rule.Protocol = (int)NET_FW_IP_PROTOCOL_.NET_FW_IP_PROTOCOL_ANY;
            rule.Profiles = (int)NET_FW_PROFILE_TYPE2_.NET_FW_PROFILE2_ALL;

            try
            {
                rule.Interfaces = new object[] { iface };
                rule.Enabled = true;

                if (isNew)
                {
                    _policy.Rules.Add(rule);
                    Log($"Successfully added rule '{name}' to firewall policy.");
                }
            }
            catch (COMException ex) when ((uint)ex.ErrorCode == 0x80070490)
            {
                Log($"[NOTICE] Adapter '{iface}' is offline. Skipping rule creation for '{name}'.");
            }
            catch (Exception ex)
            {
                Log($"[CRITICAL] Failed adding rule '{name}': {ex.Message}");
            }
        }

        /// <summary>
        /// Configures explicit destination allow rules for Tailscale control plane and DERP relay endpoints.
        /// </summary>
        private void ApplyTailscaleRule(List<string> ips)
        {
            if (ips == null || ips.Count == 0)
            {
                Log("Tailscale IP list is empty. Skipping Tailscale rule.");
                return;
            }

            string ipCsv = string.Join(",", ips.Where(ip => !string.IsNullOrWhiteSpace(ip)));

            INetFwRule? rule = null;
            try { rule = _policy.Rules.Item(TailscaleRuleName); } catch { }

            bool isNew = rule == null;

            if (isNew)
            {
                Type ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule")!;
                rule = (INetFwRule)Activator.CreateInstance(ruleType)!;
            }

            rule!.Name = TailscaleRuleName;
            rule.Description = "Allow Tailscale DERP + control plane";
            rule.Direction = NET_FW_RULE_DIRECTION_.NET_FW_RULE_DIR_OUT;
            rule.Action = NET_FW_ACTION_.NET_FW_ACTION_ALLOW;
            rule.Protocol = (int)NET_FW_IP_PROTOCOL_.NET_FW_IP_PROTOCOL_ANY;
            rule.Profiles = (int)NET_FW_PROFILE_TYPE2_.NET_FW_PROFILE2_ALL;
            rule.InterfaceTypes = "All";
            rule.RemoteAddresses = ipCsv;
            rule.Enabled = true;

            if (isNew)
            {
                try
                {
                    _policy.Rules.Add(rule);
                    Log($"Successfully added '{TailscaleRuleName}' to firewall policy.");
                }
                catch (Exception ex)
                {
                    Log($"[CRITICAL] Failed adding '{TailscaleRuleName}': {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Collects and purges all firewall rules created under the service prefix.
        /// </summary>
        private void RemoveAllKillswitchRules()
        {
            var rulesToRemove = new List<string>();
            try
            {
                foreach (INetFwRule rule in _policy.Rules)
                {
                    if (rule.Name != null && rule.Name.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        rulesToRemove.Add(rule.Name);
                    }
                }

                foreach (var ruleName in rulesToRemove)
                {
                    try { _policy.Rules.Remove(ruleName); } catch { }
                }
            }
            catch (Exception ex)
            {
                Log($"Error removing rules: {ex.Message}");
            }
        }

        private void RemoveTailscaleRule()
        {
            try { _policy.Rules.Remove(TailscaleRuleName); } catch { }
        }

        private void Log(string message)
        {
            string formatted = $"[KillSwitchLog {DateTime.Now:HH:mm:ss.fff}] {message}";
            Debug.WriteLine(formatted);
            Console.WriteLine(formatted);
        }
    }
}