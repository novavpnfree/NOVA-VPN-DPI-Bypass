# NOVA Roblox DPI for Windows

This package contains the upstream ByeDPI-PC desktop application, built from source for NOVA users. It is separate from the NOVA network-diagnostics app.

Upstream project: https://github.com/anomal3/ByeDPI-PC  
License: GPL-3.0. The upstream README and LICENSE are kept in the application package. The release also includes the exact upstream source archive used for that build.

## Use it for Roblox only

1. Download NOVA-ROBLOX-DPI-WINDOWS-x64.zip from the [Roblox DPI beta release](https://github.com/novavpnfree/NOVA-VPN-DPI-Bypass/releases/tag/roblox-beta-latest).
2. Extract the ZIP to a normal folder.
3. Start ByeDPI-PC.exe.
4. Open Settings and select the TUN working mode.
5. Select the byedpi engine.
6. In Applications, add the Roblox client executable, usually named RobloxPlayerBeta.exe. It is normally inside:
   %LOCALAPPDATA%\Roblox\Versions\<version-folder>\RobloxPlayerBeta.exe
7. Set the traffic filter to Only selected and make sure the Roblox rule is enabled. Leave other applications unselected.
8. Return to the main screen and start the connection. Test Roblox. If the connection becomes worse or there is no improvement, stop the app and leave it disabled.

The TUN mode may ask Windows for permission to create a virtual network adapter. Do not enable the whole-traffic mode for this Roblox test.

## What this can and cannot fix

DPI handling can help only when the connection problem is caused by traffic inspection of the connection setup. It cannot repair packet loss, weak Wi-Fi, a congested route, ISP outages, server-side Roblox problems, or a generally unstable connection. It is not a speed booster and does not guarantee lower ping.

The diagnostic app in NOVA remains unchanged. Keep this optional DPI package separate so you can compare Roblox with it stopped and running.

## Source and licenses

The application is built from the public [anomal3/ByeDPI-PC](https://github.com/anomal3/ByeDPI-PC) repository. The generated release contains:
- the upstream application and its original README and GPL-3.0 LICENSE;
- the exact source snapshot as NOVA-ROBLOX-DPI-SOURCE.zip;
- the upstream build scripts' engine license notices.
