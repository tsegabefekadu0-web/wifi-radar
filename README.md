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

- **Live** shows signal strength and current Wi-Fi usage in Mbps across all apps. An idle connection can show almost zero usage even when it has plenty of available bandwidth.
- **Test internet** opens full-screen gauges. A short test transfer supplies each preview. A larger transfer supplies the saved result. Other apps can compete for bandwidth, but their bytes are excluded from the test. The dashboard closes when testing ends. Press **Esc** to exit early while the test continues. **Last test** shows the result for this access point, including estimates and unavailable measurements.
- **Spot radar** starts automatically and keeps running with the widget hidden or collapsed. Walk slowly in any clear direction. The compact widget shows changes of four signal points or more. An up arrow suggests continuing in your current direction. A down arrow suggests turning back. A steady reading gives no directional information. The app cannot see your movement, measure distant locations or determine a bearing from a stationary scan.
- The radar filters the connected signal with three-reading medians and clears the peak on connection changes. It requests a nearby scan about every 15 seconds during normal monitoring. The strongest nearby access point is reported separately and may belong to another network. No network is joined by the radar. **Pause** stops the search until you resume or restart the app. **Back to widget** leaves it running.
- **Timed walk** automatically compares your starting point and four nearby spots. Carry the laptop two steps in each indicated direction. Hold still for each reading and return to the start between moves. Use **Pause** for extra time or **Skip** for a blocked path.
- The walk uses the median of five signal readings per spot. Optionally rank by download speed instead (up to 45 MB for five internet tests, saved in History). The guide favors staying put unless the improvement reaches four signal points or exceeds 10% in speed.
- **Find Spot** lets you mark positions on a grid and compare readings. Dots are measured values. Shading estimates coverage nearby.
- **Tools** opens the dashboard, nearby radar, network diagnostics, connection manager, history, and theme controls. The radar represents strength, not physical direction.
- **Smart Connect** asks before joining open Wi-Fi. Automatic reconnection and roaming are separate, optional settings for eligible secured profiles saved in Windows. Switching networks can interrupt calls.

## Privacy and testing

The app stores settings and test history under `%LOCALAPPDATA%\WiFiSpotRadar`. Data can include network names, access point identifiers, and spot labels. Windows may require location access for Wi-Fi scans.

Internet tests use up to 9 MB of payload per run. Two parallel Cloudflare downloads share one timing window from first response byte to final completion. Timed-out downloads with usable data are labeled estimates. The upload excludes connection setup and includes server acknowledgment. Diagnostics can contact the local gateway, Cloudflare, Google, and Microsoft's connectivity check. A missing ping reply alone does not establish that a connection is offline.

Run `.\BuildAndTest.ps1` without arguments to build and run the tests. Use an interactive Windows desktop with a connected Wi-Fi adapter and internet access. Tests include live measurements and write local screenshots that may display nearby network names. Git ignores these captures and local build outputs.
