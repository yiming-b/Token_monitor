# <img src="src/Assets/monitor.png" width="40" alt=""> Token Monitor

See how much **Codex** and **Claude Code** usage you have left across multiple accounts in one panel. Open it from the Windows system tray or Mac menu bar. Pin it while you work or use **Ninja mode** for a three-second glance.

<p align="center">
  <a href="docs/demo.mp4?raw=true"><img src="docs/demo.webp" width="800" alt="Compare Detailed and Compact views, then see how Pinned, Normal and Ninja modes work. In the demo, a cartoon ninja and the panel disappear in a puff of smoke after three seconds."></a><br>
  <a href="docs/demo.mp4?raw=true"><strong>Watch the 20-second demo with sound</strong> (MP4)</a>
</p>

**Contents** &nbsp; [Install](#install) · [What’s new](#whats-new-in-120) · [Prerequisites](#prerequisites) · [Quick start](#quick-start) · [Ninja mode](#ninja-mode) · [Views and settings](#views-and-settings) · [Other providers](#other-providers) · [Help](#help) · [Build and test](#build-and-test)

## Install

**[Token Monitor 1.2.0](https://github.com/yiming-b/Token_monitor/releases/tag/v1.2.0)** &nbsp; · &nbsp; [All releases](https://github.com/yiming-b/Token_monitor/releases) &nbsp; · &nbsp; [SHA-256 checksums](https://github.com/yiming-b/Token_monitor/releases/download/v1.2.0/SHA256SUMS.txt)

| Download | Install and open | Where to click |
| --- | --- | --- |
| **[Windows x64 · MSI](https://github.com/yiming-b/Token_monitor/releases/download/v1.2.0/TokenMonitor-1.2.0-windows-x64.msi)** | Run the installer. If needed, open **Token Monitor** from Start. | Click the Token Monitor icon near the clock. Check **^** for hidden icons. |
| **[macOS 13+ · PKG](https://github.com/yiming-b/Token_monitor/releases/download/v1.2.0/TokenMonitor-1.2.0-macos-universal.pkg)** | Run the package on Apple silicon or Intel. If needed, open **Token Monitor** from Applications. | Click the Token Monitor icon in the menu bar at the top of your screen. |

Look for the **gold coin with a magnifying glass**. Token Monitor starts quietly without a taskbar or Dock button. New profiles start in **manual refresh**, **detailed view**, and **normal mode**.

> **Can’t find the panel?** Right-click the Token Monitor icon in the Windows system tray or Mac menu bar and choose **Reset location**. On Mac, Control-click also works. The panel returns to the icon’s screen.

**Upgrading from 1.1.0 or earlier?** Save your edits, then run the matching installer above. Setup closes the installed copy and starts the new version. Your accounts and preferences stay on this computer. If an older updater fails to open the package, [download it directly](https://github.com/yiming-b/Token_monitor/releases/tag/v1.2.0).

Token Monitor checks GitHub on startup and prompts only for a newer stable version. To disable this, clear **••• → Settings → Check for updates on startup**. You can always use **••• → Check for updates**.

> Both installers are unsigned. The Mac app is ad-hoc signed and has no Apple notarization. Your operating system may warn you or block installation. See the [signing guide](docs/SIGNING.md) for the steps to verify the publisher in future builds.

## What's new in 1.2.0

- **Get a full three-second glance.** Ninja mode stays on top even if you click another window, then hides automatically. Pinned stays on top indefinitely. Normal hides when you click away.
- **Dress your ninja.** Choose from five shaded outfits and five flowing scarves. The ninja jumps into view and disappears in smoke when the panel hides. Turn off the animation to keep the same three-second glance.
- **Refresh with one click.** In manual mode, click the circular arrow to refresh all accounts. The gearshift switches to automatic refresh and becomes a clock in the same spot. The arrow replaces the old menu command.
- **Find the panel faster.** The gold coin icon adapts to light and dark system bars. The toolbar uses evenly sized, centered icons. Click the coin again to hide the panel in any mode. The separate close button is gone.
- **Preview before saving.** See changes to the theme, meter colors, transparency and clock format immediately. Cancel to restore the previous look.
- **Keep your installer.** When you confirm an update, Token Monitor verifies the download, saves it in Downloads and opens it. Existing files are preserved. Windows shows progress during update checks and downloads.

[Full release notes](https://github.com/yiming-b/Token_monitor/releases/tag/v1.2.0) · [Update guide](docs/REFERENCE.md#updating-the-app)

## Prerequisites

Install only the command-line tool for the account you want to track. Your browser handles sign-in and the tool supplies the readings. A desktop chat app alone may lack the required tool.

| Account | What you need | Installation steps |
| --- | --- | --- |
| ChatGPT | Codex access and the Codex CLI | [Windows](docs/REFERENCE.md#install-the-tools-on-windows) · [Mac](docs/REFERENCE.md#set-up-chatgpt-and-codex-on-mac) |
| Claude | A subscription with Claude Code access and the Claude Code CLI | [Windows](docs/REFERENCE.md#install-the-tools-on-windows) · [Mac](docs/REFERENCE.md#set-up-claude-code-on-mac) |

**Just exploring?** [Try a sample account](#other-providers) without a sign-in or command-line tool.

## Quick start

1. **Open the panel** from the system tray or menu bar. The toolbar stays visible while the panel is open. If Windows already shows your Codex account with readings, you can skip ahead to [views and settings](#views-and-settings).
2. **Click the three dots (•••) at the top left → Add account.** On an empty Mac panel, you can also click **Add account** directly.
3. **Choose ChatGPT · Codex or Claude Code.** Click the sign-in button and finish in your browser. Windows also lets you reuse a login already on this PC.
4. **Return to Token Monitor** and confirm **Add account** if prompted. Leave the display name blank to use the sign-in email when available. Repeat for another account.

Each percentage is the **allowance remaining** for the period shown. For example, 86% under **5 hours** means you’ve used 14% of that allowance. The periods depend on your plan. Codex reports its own limits separately from other ChatGPT features and API billing.

## Ninja mode

In normal mode, click the **window outline** at the far right of the toolbar. When it changes to a **mask**, Ninja mode is on. Click the gold coin in the tray or menu bar for a fresh three-second look at all your accounts.

| Pinned · pin | Normal · outlined window | Ninja · mask |
| :---: | :---: | :---: |
| <img src="docs/pinned.png" width="260" alt="Pinned mode with a pin"> | <img src="docs/compact-Light.png" width="260" alt="Normal mode with a window outline"> | <img src="docs/ninja.png" width="260" alt="Ninja mode with a mask"> |
| The panel stays on top until you hide it or switch modes. | Click away to hide the panel. | The panel stays on top for **three seconds**, even if you click elsewhere, then hides. |

**Customize your ninja** in **••• → Settings → Animate Ninja mode**. Pick an **Outfit** and a **Scarf** to preview the combination, then click **Save**. Animation is on by default, with a navy outfit and gold scarf. Clear the checkbox to keep the three-second check without the animation. The app also respects reduced motion on your computer. The screenshots and demo use sample accounts.

<p align="center"><img src="docs/ninja-colors.png" width="600" alt="Five example outfit and scarf combinations, from navy with gold to slate with lilac"></p>

**Refresh on click** — Clicking the tray or menu bar icon requests fresh usage in Ninja mode or when automatic refresh is on. This applies when showing or hiding the panel. For manual checks only, select normal or pinned mode and turn off automatic refresh.

## Views and settings

Click the **grid** to fit your accounts into a row of tiles. Click the **list** to bring back names and reset times.

| Windows | macOS |
| :---: | :---: |
| <img src="docs/preview.png" width="320" alt="Windows detailed view with two Codex accounts and one Claude Code account"> | <img src="docs/mac-detail.png" width="300" alt="Mac detailed view showing the plan, remaining allowance and reset times for each account"> |
| <img src="docs/compact-Midnight.png" width="320" alt="Windows compact view in the Midnight theme"> | <img src="docs/mac-Light.png" width="300" alt="Mac compact view in the Light theme"> |

The toolbar reads from left to right.

| Control | How to use it |
| --- | --- |
| **••• More** | Add an account, open Settings, check for updates, send feedback, or quit. |
| **Last refresh** | Shows the last successful check in hours and minutes. Choose a **12-hour** or **24-hour** clock in Settings. Drag this area to move the panel, even partly off the screen. |
| **Circular arrow** | Refresh all accounts immediately. This button appears to the left of the gearshift in manual mode. The mode switch stays in place when the arrow disappears. |
| **Gearshift / clock** | The gearshift means **manual** and the clock means **automatic**. Click to switch modes. Right-click (or Control-click on Mac) to choose an interval from **1 second to 1 hour**. |
| **Grid / list** | Switch between detailed and compact views. Hover over a compact tile for details. |
| **Pin / window / mask** | Cycle through [pinned, normal, and Ninja modes](#ninja-mode). |

**Hide the panel** by clicking the tray or menu bar icon again, even when pinned. Automatic refresh continues while the panel is hidden.

**Keyboard shortcuts** — Press **F5** on Windows or **⌘R** on Mac to refresh immediately in either mode.

| Manual · refresh and gearshift | Automatic · clock |
| :---: | :---: |
| <img src="docs/compact-Light.png" width="310" alt="Manual mode with a gearshift and refresh arrow"> | <img src="docs/auto.png" width="310" alt="Automatic mode with the clock switch"> |

**Preview changes** in **••• → Settings**. The widget updates as you change the theme, meter colors, transparency, or clock format. Choose **Save** to keep the changes. Cancel or close Settings to restore the previous appearance. Hover over a card and click its pencil to change the name, tier label, or photo. Drag cards to reorder them.

<details>
<summary>See the More menu and Settings window</summary>

| More menu | Appearance and refresh |
| :---: | :---: |
| <img src="docs/icon-menu.png" width="210" alt="More menu with Settings"> | <img src="docs/settings.png" width="360" alt="Theme, meter colors, transparency, ninja outfit and scarf preview, and refresh settings"> |

</details>

## Other providers

**We’ll add support for more providers soon!** For now, you can use a local JSON file. It works like a saved report. Another tool signs in to the provider and writes the latest usage to the file. Each refresh reads that file again. Without a writer, the values stay the same until you edit them.

1. Save [example-usage.json](docs/example-usage.json) using GitHub’s **Download raw file** button.
2. Choose **Add account → Other provider** on Windows or **Add account → Local JSON** on Mac. Select the saved file.
3. The example has **24% used** for five hours and **61% used** for the week. The card shows **76%** and **39%** remaining.
4. Change the first `used_percentage` from `24` to `40`, save the file, and click the **circular arrow** in manual mode. The five-hour reading changes to **60%**.

Keep passwords, API keys, and access tokens out of the file. For automatic updates, see the [file format and exporter instructions](docs/REFERENCE.md#local-usage-files).

## Help

- **A limit shows a dash.** A reading may be missing or past its reset time. Refresh to request a new one. The app waits for a confirmed value after a reset.
- **A reading looks stale.** Last refresh shows the most recent successful check across accounts. A provider may reuse a cached reading or delay an update. Check the card for a warning and see [provider troubleshooting](docs/REFERENCE.md#provider-details).
- **Where is my data?** Profiles and settings stay on this computer. Removing a card leaves its login on disk. See [storage and removal](docs/REFERENCE.md#storage-and-removal).
- **Have a suggestion?** Choose **••• → Send feedback** to copy `yiming.bian1217@gmail.com` or visit [GitHub Issues](https://github.com/yiming-b/Token_monitor/issues). Comments are public. Hide personal information in screenshots and keep sign-in links private.

## Build and test

See the [build instructions](docs/REFERENCE.md#build-and-test) or the [coding-agent guide](docs/CONTRIBUTING.md) for example prompts, a code map, and tests using simulated accounts. Both apps share one [version number](VERSION).

Provider logos come from [Lobe Icons](https://github.com/lobehub/lobe-icons) via `@lobehub/icons-static-png` 2.13.0 ([MIT license](src/Assets/LICENSE.txt)). Brand marks belong to their respective owners.
