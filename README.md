# Wi-Fi Radar

A floating Windows widget for measuring Wi-Fi signal, finding a better spot, and checking whether a slow connection starts at your local gateway.

## Build and run

Use 64-bit Windows with .NET Framework 4.8, Windows PowerShell, and curl.exe. No NuGet packages are required. In the repository folder, run the following commands.

```powershell
.\BuildAndTest.ps1 -BuildOnly
.\WiFiRadar.exe
```

The widget opens near the top-right corner. Drag it to move it, use the pin to keep it on top, or double-click to collapse it. The tray icon restores a hidden widget.

## What to try

- **Live** shows signal strength and the traffic currently passing through the Wi-Fi adapter. Select **Test internet** to measure speed and latency. **Last test** shows the latest result for this access point.
- **Find a spot** lets you mark positions on a grid and compare readings. Dots are measured values. Shading estimates coverage nearby.
- **Tools** opens the dashboard, nearby radar, network diagnostics, connection manager, history, and theme controls. The radar represents strength, not physical direction.
- **Smart Connect** asks before joining open Wi-Fi. Automatic reconnection and roaming are separate, optional settings for eligible secured profiles saved in Windows. Switching networks can interrupt calls.

## Privacy and testing

The app stores settings and test history under `%LOCALAPPDATA%\WiFiSpotRadar`. Data can include network names, access point identifiers, and spot labels. Windows may require location access for Wi-Fi scans.

Internet tests send synthetic data to Cloudflare. Diagnostics can contact the local gateway, Cloudflare, Google, and Microsoft's connectivity check. A missing ping reply alone does not establish that a connection is offline.

Run `.\BuildAndTest.ps1` without arguments to build and run the tests. Use an interactive Windows desktop with a connected Wi-Fi adapter and internet access. Tests include live measurements and write local screenshots that may display nearby network names. Git ignores these captures and local build outputs.
