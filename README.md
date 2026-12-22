# Token Monitor

Check how much **Codex** and **Claude Code** usage you have left across your accounts. Token Monitor lives in the Windows system tray or the Mac menu bar. Pin it while you work, or turn on **Ninja mode** for a three-second glance.

<p align="center">
  <a href="https://github.com/yiming-b/Token_monitor/raw/refs/heads/main/docs/demo.mp4"><img src="docs/demo.webp" width="234" alt="Ten-second demo showing Codex and Claude Code usage, followed by a three-second glance in Ninja mode"></a><br>
  <a href="https://github.com/yiming-b/Token_monitor/raw/refs/heads/main/docs/demo.mp4">Download the 10-second demo with sound (MP4)</a>
</p>

**Contents** &nbsp; [Install](#install) · [Prerequisites](#prerequisites) · [Quick start](#quick-start) · [Ninja mode](#ninja-mode) · [Views and settings](#views-and-settings) · [Other providers](#other-providers) · [Help](#help) · [Build and test](#build-and-test)

## Install

**[Token Monitor 1.0.1](https://github.com/yiming-b/Token_monitor/releases/tag/v1.0.1)** &nbsp; · &nbsp; [All releases](https://github.com/yiming-b/Token_monitor/releases) &nbsp; · &nbsp; [SHA-256 checksums](https://github.com/yiming-b/Token_monitor/releases/download/v1.0.1/SHA256SUMS.txt)

| Download | Install and open | Where to click |
| --- | --- | --- |
| **[Windows x64 · MSI](https://github.com/yiming-b/Token_monitor/releases/download/v1.0.1/TokenMonitor-1.0.1-windows-x64.msi)** | Run the installer. Open **Token Monitor** from Start. | Click the monitor icon near the clock. Check **^** for hidden icons. |
| **[macOS 13+ · PKG](https://github.com/yiming-b/Token_monitor/releases/download/v1.0.1/TokenMonitor-1.0.1-macos-universal.pkg)** | Run the package. Open **Token Monitor** from Applications on Apple silicon or Intel. | Click the monitor icon in the menu bar at the top of your screen. |

The app starts quietly with no taskbar or Dock button. Your cards and preferences stay on this computer.

**Upgrading from 1.0.0 or earlier?** Quit the running copy and run the downloaded installer once. Starting with 1.0.1, choose **logo → Check for updates** and confirm the download. Token Monitor verifies the package, quits, and opens the system installer. Finish or cancel the installation and close the installer. Token Monitor then removes its temporary download and reopens.

> Both installers are unsigned. The Mac app is ad-hoc signed and has no Apple notarization. Your operating system may warn you or block installation.

## Prerequisites

Install only the command-line tool for the account you want to track. Your browser handles sign-in and the tool supplies the readings. A desktop chat app alone may lack the required tool.

| Account | What you need | Installation steps |
| --- | --- | --- |
| ChatGPT | Codex access and the Codex CLI | [Windows](docs/REFERENCE.md#install-the-tools-on-windows) · [Mac](docs/REFERENCE.md#set-up-chatgpt-and-codex-on-mac) |
| Claude | A subscription with Claude Code access and the Claude Code CLI | [Windows](docs/REFERENCE.md#install-the-tools-on-windows) · [Mac](docs/REFERENCE.md#set-up-claude-code-on-mac) |

**Just exploring?** [Try a sample account](#other-providers) without a sign-in or command-line tool.

## Quick start

1. **Open the panel** from the system tray or menu bar. Hover over it to reveal the controls. If Windows already shows your Codex account with readings, you can skip ahead to [views and settings](#views-and-settings).
2. **Click the monitor logo at the top left → Add account.** On an empty Mac panel, you can also click **Add account** directly.
3. **Choose ChatGPT · Codex or Claude Code.** Click the sign-in button and finish in your browser. Windows also lets you reuse a login already on this PC.
4. **Return to Token Monitor** and confirm **Add account** if prompted. Leave the display name blank to use the sign-in email when available. Repeat for another account.

Each percentage is the **allowance remaining** for the period shown. For example, 86% under **5 hours** means you’ve used 14% of that allowance. The periods depend on your plan. Codex reports its own limits separately from other ChatGPT features and API billing.

## Ninja mode

Hover over the panel and click the **mask** beside the grid/list button. The highlighted mask means Ninja mode is on. The panel hides after **three seconds**. Click the tray or menu bar icon whenever you want another look.

Each opening starts a fresh three seconds. Click the mask again to turn Ninja mode off, or click **Pin** to keep the panel open.

**Refresh on click** — Clicking the system tray or menu bar icon requests a fresh reading when Ninja mode is on or refresh is automatic. This applies whether the click shows or hides the panel. To check usage only on demand, turn Ninja mode off and choose **Manual**. The refresh arrow still works.

<p align="center"><img src="docs/ninja.png" width="400" alt="Compact panel with the Ninja mask highlighted between the view switch and pin"></p>

## Views and settings

| Detailed view · account names and reset times | Compact view · the same accounts in less space |
| :---: | :---: |
| <img src="docs/preview.png" width="330" alt="Detailed view with three sample accounts"> | <img src="docs/compact-Light.png" width="330" alt="Compact light theme"><br><br><img src="docs/compact-Midnight.png" width="330" alt="Compact Midnight theme"> |

*Previews use simulated accounts. Click any image to see it at full size.*

| To do this | Use this control |
| --- | --- |
| Change layout | Click the grid/list button. Hover over a compact tile for account details. |
| Change the appearance | Open **logo → Settings**. Choose a theme, meter colors, and background transparency. Enable **Always show the banner and refresh controls** to keep both bars visible. |
| Refresh now | Click the circular arrow or press **F5** on Windows or **⌘R** on Mac. |
| Set the schedule | Click the clock. Choose manual refresh or an interval from **1 second to 1 hour**. Providers may limit how often they report new data. |
| Edit or reorder | Hover over a card and click the pencil to change its name, tier label, or photo. Drag cards to reorder. Drag the banner to move the panel. |
| Hide, update, or quit | **×** hides the panel. The logo menu offers **Check for updates** and **Exit** or **Quit**. |

<details>
<summary>See the logo menu and Settings window</summary>

| Logo menu | Appearance and refresh |
| :---: | :---: |
| <img src="docs/icon-menu.png" width="210" alt="Logo menu with Settings"> | <img src="docs/settings.png" width="360" alt="Theme, meter colors, transparency, and refresh settings"> |

</details>

## Other providers

**We’ll add support for more providers soon!** For now, you can use a local JSON file. It works like a saved report. Another tool signs in to the provider and writes the latest usage to the file. Each refresh reads that file again. Without a writer, the values stay the same until you edit them.

1. Save [example-usage.json](docs/example-usage.json) using GitHub’s **Download raw file** button.
2. Choose **Add account → Other provider** on Windows or **Add account → Local JSON** on Mac. Select the saved file.
3. The example has **24% used** for five hours and **61% used** for the week. The card shows **76%** and **39%** remaining.
4. Change the first `used_percentage` from `24` to `40`, save the file, and click **Refresh**. The five-hour reading changes to **60%**.

Keep passwords, API keys, and access tokens out of the file. For automatic updates, see the [file format and exporter instructions](docs/REFERENCE.md#local-usage-files).

## Help

- **A limit shows a dash.** A reading may be missing or past its reset time. Refresh to request a new one. The app waits for a confirmed value after a reset.
- **The Claude timestamp hasn’t changed.** It shows the last successful reading. Check the card for a warning and see [provider troubleshooting](docs/REFERENCE.md#provider-details).
- **Where is my data?** Profiles and settings stay on this computer. Removing a card leaves its login on disk. See [storage and removal](docs/REFERENCE.md#storage-and-removal).
- **Have a suggestion?** Choose **logo → Send feedback** to copy `yiming.bian1217@gmail.com` or visit [GitHub Issues](https://github.com/yiming-b/Token_monitor/issues). Comments are public. Hide personal information in screenshots and keep sign-in links private.

## Build and test

See the [build instructions](docs/REFERENCE.md#build-and-test) or the [coding-agent guide](docs/CONTRIBUTING.md) for example prompts, a code map, and tests using simulated accounts. Both apps share one [version number](VERSION).

Provider logos come from [Lobe Icons](https://github.com/lobehub/lobe-icons) via `@lobehub/icons-static-png` 2.13.0 ([MIT license](src/Assets/LICENSE.txt)). Brand marks belong to their respective owners.
