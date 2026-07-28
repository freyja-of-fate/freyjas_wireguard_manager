# Freyja's WireGuard Manager

A modern Windows desktop application for managing WireGuard VPN connections with an advanced, robust firewall kill-switch and Tailscale integration capabilities.

Download the latest version: [Releases](https://github.com/freyja-of-fate/freyjas_wireguard_manager/releases)

## Prerequisites
- Windows 10 or later
- .NET 6+ Desktop Runtime
- WireGuard installed (optional for tunnel creation)
- Administrator privileges for configuring Windows Firewall COM rules

## Managing Connections
- Click **Change** next to the server option to open the server tree/list selector.
- Click **Create Tunnel** to register the WireGuard service.
- Click **Connect** to start the VPN connection.
- Click **Disconnect** to stop the tunnel.
- Toggle **Kill Switch** ON to enforce network isolation and prevent unencrypted leaks.

## Kill Switch Architecture
The kill-switch logic has been rewritten to interface directly with the **Windows Defender Firewall COM API (`INetFwPolicy2`)** for high-performance and reliable state management:

- **Interface Isolation:** Dynamically enumerates active network interfaces, intelligently filtering out loopbacks, virtual switches, hypervisors, and filter drivers to isolate non-VPN physical adapters.
- **Traffic Blocking:** Automatically enforces strict outbound block rules (`_Killswitch_Block_[Interface]`) across physical connections to completely prevent raw IP and DNS leaks when the VPN tunnel goes down.
- **VPN Exception Handling:** Automatically applies and synchronizes allow rules (`_Killswitch_Allow_[Interface]`) specifically targeted to active VPN and WireGuard/Tailscale adapter interfaces.
- **Tailscale Integration & DERP Mapping:** When Tailscale integration is enabled, the app dynamically queries Tailscale's control plane and DERP relay mapping endpoint (`controlplane.tailscale.com/derpmap/default`) to construct live IP and CIDR exception rules (`_Killswitch_Allow_Tailscale`). Settings changes sync live in real-time.