using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;

namespace FreyjasWireGuardManager.Services
{
    public class KillSwitchService
    {
        private const string WireGuardInterfacePattern = "WireGuard";
        private const string TailscaleInterfaceName = "Tailscale";
        private const string RulePrefix = "_Killswitch";

        public bool IsEnabled()
        {
            try
            {
                var rules = GetKillSwitchRules();
                return rules.Any(r => r.Enabled);
            }
            catch
            {
                return false;
            }
        }

        public void Enable()
        {
            var vpnInterfaces = GetVpnInterfaces();
            var nonVpnInterfaces = GetNonVpnInterfaces(vpnInterfaces);

            // Allow VPN interfaces
            foreach (var iface in vpnInterfaces)
            {
                CreateOrEnableFirewallRule($"Allow {iface}", iface, "allow");
            }

            // Block non-VPN interfaces (IPv4)
            foreach (var iface in nonVpnInterfaces)
            {
                CreateOrEnableFirewallRule($"Block All {iface}", iface, "block");
            }

            // Block non-VPN interfaces (IPv6 via netsh)
            foreach (var iface in nonVpnInterfaces)
            {
                CreateOrEnableIPv6BlockRule(iface);
            }

            // Disable IPv6 on non-VPN interfaces
            DisableIPv6OnInterfaces(nonVpnInterfaces);

            // Enable Tailscale rules
            EnableTailscaleRules(true);
        }

        public void Disable()
        {
            // Disable all killswitch rules
            var rules = GetKillSwitchRules();
            foreach (var rule in rules)
            {
                RunNetSh($"advfirewall firewall set rule name=\"{rule.Name}\" new enable=no");
            }

            // Disable IPv6 block rules
            foreach (var iface in GetAllInterfaceNames())
            {
                RunNetSh($"advfirewall firewall set rule name=\"{RulePrefix} - Block All IPv6 {iface}\" new enable=no");
            }

            // Re-enable IPv6
            EnableIPv6OnInterfaces();

            // Disable Tailscale rules
            EnableTailscaleRules(false);

            // Reset firewall policy
            RunNetSh("advfirewall set allprofiles firewallpolicy blockinbound,allowoutbound");

            // Clean up state file
            var stateFilePath = AppSettings.KillSwitchStatePath;
            if (File.Exists(stateFilePath))
            {
                File.Delete(stateFilePath);
            }
        }

        public List<string> GetVpnInterfaces()
        {
            var vpnInterfaces = new List<string>();

            try
            {
                var adapters = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var adapter in adapters)
                {
                    if (adapter.Description.Contains(WireGuardInterfacePattern, StringComparison.OrdinalIgnoreCase) ||
                        adapter.Name.Contains(WireGuardInterfacePattern, StringComparison.OrdinalIgnoreCase))
                    {
                        vpnInterfaces.Add(adapter.Name);
                    }

                    if (adapter.Name.Equals(TailscaleInterfaceName, StringComparison.OrdinalIgnoreCase))
                    {
                        vpnInterfaces.Add(adapter.Name);
                    }
                }
            }
            catch { }

            return vpnInterfaces.Distinct().ToList();
        }

        public List<string> GetNonVpnInterfaces(List<string>? vpnInterfaces = null)
        {
            vpnInterfaces ??= GetVpnInterfaces();
            var nonVpn = new List<string>();

            try
            {
                var adapters = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var adapter in adapters)
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up)
                        continue;

                    if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    if (adapter.Name.StartsWith("isatap", StringComparison.OrdinalIgnoreCase) ||
                        adapter.Name.StartsWith("Tunnel", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!vpnInterfaces.Contains(adapter.Name))
                    {
                        nonVpn.Add(adapter.Name);
                    }
                }
            }
            catch { }

            return nonVpn;
        }

        public List<string> GetAllInterfaceNames()
        {
            var names = new List<string>();
            try
            {
                var adapters = NetworkInterface.GetAllNetworkInterfaces();
                foreach (var adapter in adapters)
                {
                    names.Add(adapter.Name);
                }
            }
            catch { }
            return names;
        }

        private void CreateOrEnableFirewallRule(string ruleSuffix, string interfaceName, string action)
        {
            string ruleName = $"{RulePrefix} - {ruleSuffix}";
            string direction = "out";
            string actionParam = action == "allow" ? "allow" : "block";

            // Check if rule exists
            var existing = RunNetSh($"advfirewall firewall show rule name=\"{ruleName}\"");

            if (existing.Contains("Rule Name:"))
            {
                // Enable existing rule
                RunNetSh($"advfirewall firewall set rule name=\"{ruleName}\" new enable=yes");
            }
            else
            {
                // Create new rule
                RunNetSh($"advfirewall firewall add rule name=\"{ruleName}\" dir={direction} action={actionParam} interface=\"{interfaceName}\"");
            }
        }

        private void CreateOrEnableIPv6BlockRule(string interfaceName)
        {
            string ruleName = $"{RulePrefix} - Block All IPv6 {interfaceName}";

            var existing = RunNetSh($"advfirewall firewall show rule name=\"{ruleName}\"");

            if (existing.Contains("Rule Name:"))
            {
                RunNetSh($"advfirewall firewall set rule name=\"{ruleName}\" new enable=yes");
            }
            else
            {
                RunNetSh($"advfirewall firewall add rule name=\"{ruleName}\" dir=out action=block interface=\"{interfaceName}\" remoteip=::/0");
            }
        }

        private void EnableTailscaleRules(bool enabled)
        {
            try
            {
                string enableStr = enabled ? "yes" : "no";

                // Use PowerShell for Tailscale rules since they have wildcards
                var script = $@"
                    $rules = Get-NetFirewallRule -DisplayName '_TailscaleAllow-*' -ErrorAction SilentlyContinue
                    if ($rules) {{
                        $rules | Set-NetFirewallRule -Enabled {enabled.ToString().ToLower()}
                    }}
                ";

                RunPowerShell(script);
            }
            catch { }
        }

        private void DisableIPv6OnInterfaces(List<string> interfaces)
        {
            var ipv6State = new Dictionary<string, bool>();

            foreach (var iface in interfaces)
            {
                try
                {
                    var script = $@"
                        $binding = Get-NetAdapterBinding -Name '{iface}' -ComponentID ms_tcpip6 -ErrorAction SilentlyContinue
                        if ($binding -and $binding.Enabled) {{
                            Disable-NetAdapterBinding -Name '{iface}' -ComponentID ms_tcpip6
                            Write-Output 'disabled'
                        }}
                    ";

                    var result = RunPowerShell(script);
                    ipv6State[iface] = result.Contains("disabled");
                }
                catch { }
            }

            // Save state for restoration
            if (ipv6State.Count > 0)
            {
                try
                {
                    var json = System.Text.Json.JsonSerializer.Serialize(ipv6State);
                    Directory.CreateDirectory(Path.GetDirectoryName(AppSettings.KillSwitchStatePath)!);
                    File.WriteAllText(AppSettings.KillSwitchStatePath, json);
                }
                catch { }
            }
        }

        private void EnableIPv6OnInterfaces()
        {
            Dictionary<string, bool>? ipv6State = null;

            try
            {
                if (File.Exists(AppSettings.KillSwitchStatePath))
                {
                    var json = File.ReadAllText(AppSettings.KillSwitchStatePath);
                    ipv6State = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
                }
            }
            catch { }

            var allInterfaces = GetAllInterfaceNames();

            foreach (var iface in allInterfaces)
            {
                try
                {
                    bool shouldEnable = ipv6State == null || !ipv6State.ContainsKey(iface) || ipv6State[iface];

                    if (shouldEnable)
                    {
                        var script = $@"
                            Enable-NetAdapterBinding -Name '{iface}' -ComponentID ms_tcpip6 -ErrorAction SilentlyContinue
                        ";
                        RunPowerShell(script);
                    }
                }
                catch { }
            }
        }

        private List<KillSwitchRule> GetKillSwitchRules()
        {
            var rules = new List<KillSwitchRule>();

            try
            {
                var output = RunNetSh("advfirewall firewall show rule name=all");
                var lines = output.Split('\n');

                KillSwitchRule? currentRule = null;

                foreach (var line in lines)
                {
                    var trimmed = line.Trim();

                    if (trimmed.StartsWith("Rule Name:"))
                    {
                        if (currentRule != null && currentRule.Name.StartsWith(RulePrefix))
                        {
                            rules.Add(currentRule);
                        }

                        currentRule = new KillSwitchRule
                        {
                            Name = trimmed.Substring("Rule Name:".Length).Trim()
                        };
                    }
                    else if (currentRule != null)
                    {
                        if (trimmed.StartsWith("Enabled:"))
                        {
                            currentRule.Enabled = trimmed.Contains("Yes");
                        }
                        else if (trimmed.StartsWith("Direction:"))
                        {
                            currentRule.Direction = trimmed.Substring("Direction:".Length).Trim();
                        }
                        else if (trimmed.StartsWith("Action:"))
                        {
                            currentRule.Action = trimmed.Substring("Action:".Length).Trim();
                        }
                    }
                }

                if (currentRule != null && currentRule.Name.StartsWith(RulePrefix))
                {
                    rules.Add(currentRule);
                }
            }
            catch { }

            return rules;
        }

        private string RunNetSh(string arguments)
        {
            return RunCommand("netsh", arguments);
        }

        private string RunPowerShell(string script)
        {
            return RunCommand("powershell", $"-NoProfile -ExecutionPolicy Bypass -Command \"{script.Replace("\"", "\\\"")}\"");
        }

        private string RunCommand(string fileName, string arguments)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    Verb = "runas"
                };

                using var process = Process.Start(startInfo);
                if (process == null) return "";

                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return output;
            }
            catch
            {
                return "";
            }
        }
    }

    public class KillSwitchRule
    {
        public string Name { get; set; } = "";
        public bool Enabled { get; set; }
        public string Direction { get; set; } = "";
        public string Action { get; set; } = "";
    }
}