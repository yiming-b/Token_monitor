# Token Monitor

See how much **Codex** and **Claude Code** usage you have left across multiple accounts. Token Monitor lives in the Windows notification area or the Mac menu bar. It shows the percentage remaining and reset time for each allowance your provider reports, such as five hours, a week, or 30 days.

[Download for Windows](https://github.com/yiming-b/Token_monitor/releases/download/v0.11.0/TokenMonitor-0.11.0-windows-x64.msi) · [Download for Mac](https://github.com/yiming-b/Token_monitor/releases/download/v0.11.0/TokenMonitor-0.11.0-macos-universal.pkg) · [Release notes and checksums](https://github.com/yiming-b/Token_monitor/releases/latest)

![Three accounts in compact view on Mac, showing example remaining percentages](docs/mac-Light.png)

## 1. Install and open the widget

| System | Install | Find the widget |
| --- | --- | --- |
| Windows x64 | Run the **MSI** and open **Token Monitor** from Start. | Click the coin inside a monitor near the clock. Check the **^** hidden icons menu if needed. |
| macOS 13+ (Apple silicon or Intel) | Run the **PKG** and open **Token Monitor** from Applications. | Click the monitor icon in the menu bar at the top of the screen. |

The app starts quietly, with no taskbar or Dock button. Both installers are unsigned. The Mac app is ad-hoc signed and has no Apple notarization. Your computer may show a warning or block installation.

**Already using Token Monitor?** Quit the running app before installing the update. Your saved cards and preferences stay on this computer.

## 2. Connect your first account

Move the pointer over the widget to reveal the controls. Click the **monitor logo at the top left → Add account**. On an empty Mac panel, you can also click **Add account** directly. On Windows, check the default Codex card first. If it already shows your account, you’re ready to go.

| Choose | What you need | What you’ll see |
| --- | --- | --- |
| **ChatGPT · Codex** | A ChatGPT account with Codex access and the Codex command-line tool | Your Codex allowances. Other ChatGPT model limits and API billing are separate. |
| **Claude Code** | A Claude subscription with Code access and the Claude Code command-line tool | Your session and weekly limits when Claude reports them. |

1. Select the provider. If the app can’t find the tool, follow the [Windows](docs/REFERENCE.md#install-the-tools-on-windows), [Mac Codex](docs/REFERENCE.md#set-up-chatgpt-and-codex-on-mac), or [Mac Claude Code](docs/REFERENCE.md#set-up-claude-code-on-mac) steps. A desktop chat app alone may lack the required tool.
2. Choose **Sign in** for that provider and finish in your browser. On Windows, you can also reuse a login already on this PC.
3. Return to Token Monitor and confirm **Add account** if prompted. Leave the display name blank to use the sign-in email when available. Repeat for another login.

<details>
<summary>Try the widget without signing in</summary>

Save [example-usage.json](https://raw.githubusercontent.com/yiming-b/Token_monitor/main/docs/example-usage.json) to your computer. Choose **Add account → Other provider** on Windows or **Add account → Local JSON** on Mac, then select the file. The example shows **76%** remaining for five hours and **39%** for the week. These values only change when the file changes.

</details>

## 3. Make it yours

The top and bottom controls hide together when you move away. Hover over a card to bring them back. Click the **logo → Settings** to change the theme, meter colors, background transparency, or refresh interval. To keep the controls visible, enable **Always show the banner and refresh controls** and save.

![Logo menu](docs/icon-menu.png) ![Appearance and refresh options in Settings](docs/settings.png)

| To do this | Use this control |
| --- | --- |
| Refresh now | Click the circular arrow or press **F5** on Windows or **⌘R** on Mac. |
| Change the schedule | Click the clock. Choose manual refresh or an interval from **1 second to 1 hour**. Providers may limit how frequently they return new data. |
| Switch layouts | Use the grid/list button. Compact tiles hide names. Hover for details. |
| Edit a card | Hover and click the pencil to rename it, change the tier label, choose a square photo, or remove the card. |
| Reorder or move | Drag a card to reorder it. Drag the banner to move the panel. |
| Keep open or hide | Pin the panel to keep it visible. **×** hides it while automatic refresh continues. |
| Update or quit | Open the logo menu. **Check for updates** checks GitHub and offers a download. Choose **Exit** or **Quit** to stop the app. |

<details>
<summary>See detailed cards and compact dark mode with sample data</summary>

![Detailed cards with sample account names, tiers and reset times](docs/preview.png)

![Compact Midnight theme](docs/compact-Midnight.png)

</details>

## Questions and feedback

- **Why is there a dash?** The provider may have omitted a limit or its reset time may have passed. Refresh to request a new reading. Token Monitor displays reported percentages, so there’s no estimated token count.
- **Why hasn’t the time changed?** The Claude timestamp is the last successful reading. If a check fails, look for a warning on the card. See [provider troubleshooting](docs/REFERENCE.md#provider-details).
- **Where is my data?** Profiles and settings stay on this computer. Removing a card leaves its login on disk. See [storage and removal](docs/REFERENCE.md#storage-and-removal).
- **Have a suggestion?** Choose **logo → Send feedback** to copy `yiming.bian1217@gmail.com` or open [GitHub Issues](https://github.com/yiming-b/Token_monitor/issues) to comment or report a bug. GitHub comments are public. Hide personal details in screenshots and never share sign-in links or credentials.

## Build and test

See the [build instructions](docs/REFERENCE.md#build-and-test) or the [coding-agent guide](docs/CONTRIBUTING.md) for example prompts, a code map, and tests using simulated accounts. Both apps share one [version number](VERSION).

Provider logos come from [Lobe Icons](https://github.com/lobehub/lobe-icons) via `@lobehub/icons-static-png` 2.13.0 ([MIT license](src/Assets/LICENSE.txt)). Brand marks belong to their respective owners.
