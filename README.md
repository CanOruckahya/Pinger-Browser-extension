<p align="center">
  <img src="docs/assets/banner.svg" alt="Pinger v2.0 Banner" width="100%" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/version-2.0.0-2f81f7?style=for-the-badge" alt="Version 2.0.0" />
  <img src="https://img.shields.io/badge/manifest-MV3-3ecf8e?style=for-the-badge" alt="Manifest V3" />
  <img src="https://img.shields.io/badge/browsers-Chrome%20%7C%20Edge%20%7C%20Brave%20%7C%20Firefox-58a6ff?style=for-the-badge" alt="Supported Browsers" />
  <img src="https://img.shields.io/badge/platform-Windows%20Native%20Host-0078d4?style=for-the-badge" alt="Windows Native Host" />
  <a href="https://github.com/CanOruckahya/Mini-Pinger-System-Tray"><img src="https://img.shields.io/badge/Desktop%20App-Mini%20Pinger%20System%20Tray-22C55E?style=for-the-badge" alt="Mini Pinger for System Tray" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-8b9bb0?style=for-the-badge" alt="MIT License" /></a>
</p>

<p align="center">
  <strong>English</strong> | <a href="README_TR.md">Türkçe</a>
</p>

---

**Pinger** is a lightweight Manifest V3 browser extension paired with a zero-dependency Windows Native Messaging Host (Node.js with automatic PowerShell fallback). Select or right-click any IP address or hostname on any webpage to run live **ICMP Ping**, **Traceroute**, **TCP Port Checks**, and **DNS / Reverse PTR Lookups** without leaving your browser.

> [!TIP]
> **Desktop Companion:** Prefer a live latency icon right in your Windows taskbar? Check out [**Mini Pinger for System Tray**](https://github.com/CanOruckahya/Mini-Pinger-System-Tray) — a lightweight `.NET 8` tray app with `Ctrl + Alt + P` flyout, always-on-top Mini Bar, and a **1-click installer** for this browser extension ([Download EXE](https://github.com/CanOruckahya/Mini-Pinger-System-Tray/releases/latest)).

## Visual Preview

<table>
  <tr>
    <td align="center" width="43%">
      <strong>Popup Console &amp; Live Latency Graph</strong><br /><br />
      <img src="docs/assets/preview-popup.svg" alt="Pinger v2.0 Popup Preview" width="100%" />
    </td>
    <td align="center" width="57%">
      <strong>In-Page Draggable Panel &amp; Recovery Alerts</strong><br /><br />
      <img src="docs/assets/preview-sidepanel.svg" alt="Pinger v2.0 Side Panel Preview" width="100%" />
    </td>
  </tr>
</table>

## Features

| Feature | Description |
| :--- | :--- |
| **ICMP Ping (`-t` / `4` / `10`)** | Real-time packet stream using `.NET NetworkInformation.Ping` (bypasses `ping.exe` stdout pipe buffering). |
| **Live Latency Sparkline & Stats** | Color-coded last-30-packet RTT chart (`<50ms`, `50–150ms`, `>150ms`, `Timeout`) plus `Sent / Loss %`, `Last`, `Avg`, and `Min / Max`. |
| **Traceroute (up to 30 hops)** | Hop-by-hop latency probing with fast non-blocking reverse DNS hostname lookup. |
| **TCP Port Scanner** | Probe custom port lists (e.g. `80,443,22,3389,8080`) with `OPEN (ms)` / `CLOSED` status. |
| **DNS & Reverse PTR Lookup** | Resolve `A` (IPv4), `AAAA` (IPv6), aliases, and reverse PTR records for IP addresses. |
| **Down & Recovery Alerts** | Fires a browser + Windows toast alert after **3+ consecutive timeouts** and when the host **recovers**. |
| **In-Page Shadow DOM Panel** | Select an IP for quick-action chips or right-click directly (`Shift + Right Click` preserves the browser's default menu). |
| **Recent Targets & Copy Summary** | Quick-access chips for the last 8 targets, optional timestamps, and one-click copy of stats + terminal log. |

## Architecture

```mermaid
flowchart LR
    A["Webpage Selection / Context Menu"] -->|content.js Shadow DOM| B["Background Worker (background.js)"]
    P["Toolbar Popup (action.html / popup.js)"] --> B
    B -->|chrome.runtime.connectNative| C["host.bat"]
    C -->|Node.js installed| D["host.js (Node.js)"]
    C -->|Node.js absent| E["host.ps1 (PowerShell Fallback)"]
    D --> F[".NET Ping / TcpClient / Dns"]
    E --> F
    F -->|4-byte length-prefixed JSON| B
    B -->|3+ timeouts / recovery| G["Windows Toast & Browser Notification"]
```

## Quick Install (3 Simple Steps)

### Step 1 — Download & Setup
Pick either method *(no Extension ID copy-pasting needed)*:

- **A) One-Line PowerShell (Fastest):** Open **PowerShell**, paste this command, and press `Enter`:
  ```powershell
  irm https://raw.githubusercontent.com/CanOruckahya/Pinger-Browser-extension/main/scripts/easy-install.ps1 | iex
  ```
- **B) ZIP Download:** Download **`Pinger-v2.0.0-EasyInstall.zip`** from [Releases](https://github.com/CanOruckahya/Pinger-Browser-extension/releases), extract it, and double-click **`EasyInstall.bat`**.

### Step 2 — Add to Browser (Chrome / Edge / Brave)
1. Open `chrome://extensions` *(or `edge://extensions`)*.
2. Turn on **Developer mode** (top right).
3. Click **Load unpacked**.
4. In the folder picker window, select the **`extension`** folder *(the path was already copied in Step 1 — just press `Ctrl + V` → `Enter` → **Select Folder**)*:
   - If installed via PowerShell: `%LOCALAPPDATA%\Pinger\extension`
   - If installed via ZIP: the extracted **`Pinger\extension`** folder *(the one containing `manifest.json`)*

### Step 3 — Use
Refresh any webpage (`F5`), select or right-click an IP/host, and pick **Pingle**, **Tracert**, **Port Tara**, or **DNS Lookup**!

<details>
<summary>Firefox Setup, Uninstall &amp; Manual Notes</summary>

1. **Firefox:** Open `about:debugging#/runtime/this-firefox` → **Load Temporary Add-on** → select [`Pinger/extension/manifest.json`](Pinger/extension/manifest.json).
2. **Uninstall:** Run [`Pinger/uninstall.bat`](Pinger/uninstall.bat) to remove all browser Native Host Registry entries.
3. **Zero dependencies:** Node.js is optional; `host.bat` uses `host.js` if `node` is installed, otherwise it automatically runs `host.ps1` via PowerShell.

</details>

## Pinger Desktop (Windows `.exe`)

A lightweight Windows system-tray companion app that sits in the bottom-right notification area:

- **Instant Bottom-Right Flyout (`Ctrl + Alt + P` or tray left-click):**
  - **Basic Mode (default):** Auto-focused IP/Host input (`Enter` to ping immediately), recent target chips, live RTT sparkline, and color-coded log.
  - **Advanced Mode:** Full **Ping (`-t` / `4` / `10`)**, **Tracert**, **TCP Port Scanner**, **DNS / Reverse PTR**, 4 live stat cards, outage/recovery toast alerts (`🔔`), and timestamped/copyable log.
  - **Pinned Mini-Widget (`📌`):** Draggable always-on-top mini bar anchored above the bottom-right taskbar with live RTT badge + quick IP input.
- **Built-in Browser Extension Setup Helper (`🧩 Eklenti Kur`):**
  - Extracts embedded `extension/` and `native-host/` files to `%LOCALAPPDATA%\Pinger`, registers HKCU NativeMessagingHosts keys for Chrome, Edge, Brave, and Firefox, copies the extension path to clipboard, and opens browser extension pages directly.
  - Optional HKCU `Run` autostart (no admin/UAC required).

### Build & Releases
- **GitHub Actions / Releases:** Automatically builds both `PingerDesktop.exe` (lightweight single-file requiring .NET 8 Desktop Runtime) and `PingerDesktop-standalone.exe` (self-contained single-file EXE).
- **Local Build (Windows):** With `.NET 8 SDK` installed, double-click [`desktop/build.bat`](desktop/build.bat) or run `.\desktop\build.ps1`.

## Project Structure

```text
Pinger-Browser-extension/
├── .github/workflows/
│   └── build-desktop.yml       # Automated Windows EXE build & test workflow
├── desktop/
│   ├── Pinger.Desktop.sln      # .NET 8 solution
│   ├── Pinger.Core/            # Target validation, metrics, async diagnostics, installer core
│   ├── Pinger.Core.Tests/      # Unit & integration tests
│   ├── Pinger.Desktop/         # WinForms tray app, flyout, mini-widget, setup helper
│   ├── build.ps1 / build.bat   # Local Windows EXE build scripts
├── docs/assets/                # README banner & UI preview SVGs
├── scripts/
│   └── easy-install.ps1        # One-line PowerShell installer
├── Pinger/
│   ├── extension/              # Manifest V3 extension (popup, background, Shadow DOM content script, icons)
│   ├── native-host/            # host.js, host.ps1, host.bat, install-host.ps1 & example manifests
│   ├── EasyInstall.bat         # Zero-prompt double-click installer
│   ├── install.bat             # CLI / custom-ID installer
│   └── uninstall.bat           # Clean Registry removal script
├── LICENSE                     # MIT License
├── README.md                   # English documentation
└── README_TR.md                # Turkish documentation
```

## Troubleshooting

| Symptom | Fix |
| :--- | :--- |
| `Native host bağlantısı koptu` | Run [`Pinger/EasyInstall.bat`](Pinger/EasyInstall.bat) or click **Kur / Onar** in Pinger Desktop, reload the extension, and refresh the page (`F5`). |
| Host missing after moving folder | Re-run [`Pinger/EasyInstall.bat`](Pinger/EasyInstall.bat) or Pinger Desktop **Kur / Onar** from the new location. |
| Need the browser's default right-click menu on an IP | Hold **`Shift` + Right-Click** on the IP/link to bypass Pinger's custom menu. |
| Enable verbose native host debug logging | Set `PINGER_DEBUG=1` in the environment before launching the browser (`Pinger/native-host/host-debug.log`). |

## License

Released under the [MIT License](LICENSE) by **Can Oruckahya**.
