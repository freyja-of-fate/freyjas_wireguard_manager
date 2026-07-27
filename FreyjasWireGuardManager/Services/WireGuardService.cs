using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace FreyjasWireGuardManager.Services
{
    public class WireGuardService
    {
        private const string WireGuardExe = @"C:\Program Files\WireGuard\wireguard.exe";
        private const string InterfaceName = "wg0";

        public bool ServiceExists()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            var services = ServiceController.GetServices();
            return services.Any(s => s.ServiceName.Equals(serviceName, StringComparison.OrdinalIgnoreCase));
        }

        public bool AdapterExists()
        {
            var adapters = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
            return adapters.Any(a => a.Name.Equals(InterfaceName, StringComparison.OrdinalIgnoreCase));
        }

        public void CreateTunnel(string configPath)
        {
            if (!File.Exists(configPath))
                throw new FileNotFoundException($"Config file not found: {configPath}");

            if (ServiceExists())
                return;

            var processInfo = new ProcessStartInfo
            {
                FileName = WireGuardExe,
                Arguments = $"/installtunnelservice \"{configPath}\"",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true
            };

            var process = Process.Start(processInfo);
            process?.WaitForExit();

            // Wait for service to be running, then stop it
            string serviceName = $"WireGuardTunnel${InterfaceName}";

            try
            {
                using var sc = new ServiceController(serviceName);
                // Wait up to 10 seconds for it to start
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10));
                // Now stop it
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
            }
            catch
            {
                // Service might not have started, ignore
            }

            // Set to manual start by default
            SetAutoStart(false);
        }

        public void RemoveTunnel()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";

            var processInfo = new ProcessStartInfo
            {
                FileName = WireGuardExe,
                Arguments = $"/uninstalltunnelservice {InterfaceName}",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true
            };

            var process = Process.Start(processInfo);
            process?.WaitForExit();
        }

        public void StopTunnel()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            using var sc = new ServiceController(serviceName);
            if (sc.Status == ServiceControllerStatus.Running)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
            }
        }

        public void StartTunnel()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            using var sc = new ServiceController(serviceName);
            if (sc.Status == ServiceControllerStatus.Stopped)
            {
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
            }
        }

        public void RestartTunnel()
        {
            StopTunnel();
            StartTunnel();
        }

        public string GetStatus()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            try
            {
                using var sc = new ServiceController(serviceName);
                return sc.Status.ToString();
            }
            catch
            {
                return "Not Installed";
            }
        }

        public bool IsRunning()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            try
            {
                using var sc = new ServiceController(serviceName);
                return sc.Status == ServiceControllerStatus.Running;
            }
            catch
            {
                return false;
            }
        }

        public bool IsAutoStartEnabled()
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            try
            {
                using var sc = new ServiceController(serviceName);
                // Use sc.exe to query start type
                var startInfo = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = $"qc \"{serviceName}\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(startInfo);
                if (process == null) return false;

                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                // Look for START_TYPE
                // AUTO_START = 2, DEMAND_START = 3, DISABLED = 4
                return output.Contains("AUTO_START") || output.Contains("START_TYPE : 2");
            }
            catch
            {
                return false;
            }
        }

        public void SetAutoStart(bool enabled)
        {
            string serviceName = $"WireGuardTunnel${InterfaceName}";
            string startType = enabled ? "auto" : "demand";

            var startInfo = new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = $"config \"{serviceName}\" start= {startType}",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true
            };

            try
            {
                using var process = Process.Start(startInfo);
                process?.WaitForExit();
            }
            catch
            {
                // Ignore errors
            }
        }

        public void SwitchServer(string serverConfigPath)
        {
            StopTunnel();
            File.Copy(serverConfigPath, AppSettings.Wg0ConfigPath, overwrite: true);
            StartTunnel();
        }
    }
}