# Freyja's WireGuard Manager

A modern Windows desktop application for managing WireGuard VPN connections with built-in firewall kill-switch functionality.

Download the latest version: [Releases](https://github.com/freyja-of-fate/freyjas_wireguard_manager/releases)

Prerequisites:
- Windows 10 or later
- .NET 6+ Desktop Runtime
- WireGuard installed (optional for tunnel creation)
- Administrator privileges for firewall rules

Managing Connections:
- Click Change next to "Current Server" to select a server
- Click Create Tunnel to register the WireGuard service
- Click Connect to start the VPN connection
- Click Disconnect to stop the tunnel
- Toggle Kill Switch ON to enable automatic firewall rules

Kill Switch:
- Blocks all outbound traffic on non-VPN interfaces (IPv4)
- Blocks all IPv6 traffic on non-VPN interfaces
- Creates permanent firewall rules for WireGuard/Tailscale interfaces
- Preserves IPv6 settings for restoration when disabled
