# Token Monitor

A desktop gadget for **Windows x64** and **macOS 13 or later** (Apple silicon and Intel). Cards show remaining usage across accounts and adapt to the windows each provider reports, including five-hour, weekly and 30-day allowances.

Token Monitor starts quietly. Click the icon in the **Windows notification area** (check the hidden icons arrow) or the **Mac menu bar** to open the panel. Launching the app again also opens it. There is no separate taskbar or Dock button.

- Hover over the account list to reveal the banner. Click the **coin inside a monitor** at the top left to open the menu. Windows users can also press **F10**. Move away to hide the banner. The view switch, pin and close button stay together on the right.
- In the icon menu, **Add account** connects a provider, **Theme** changes the colors, and **Settings** opens the refresh interval. **Send feedback** opens a draft in your mail app addressed to [yiming.bian1217@gmail.com](mailto:yiming.bian1217@gmail.com). Review it before sending.
- **Check for updates** asks GitHub for the newest stable installer for your platform. If a newer release is available, confirm to download it in your browser. The check sends no account data. Quit the app before running the installer.
- Click the tray or menu bar icon again, use **×**, or press **Esc** to hide the panel. Click away to dismiss it when unpinned. Refresh continues in the background.
- Right-click the icon for **Show Token Monitor**, **Refresh now** or **Quit Token Monitor**. On a Mac, Control-click also opens this menu. Quit before installing an update.
- The compact panel fits one tile for one account, two across for two, and a 2 × 2 grid for four. Other counts use three columns and add rows as needed. Large lists scroll. In the smallest layout, use the same icon menu and the clock for refresh settings.

[Customize Token Monitor with a coding agent](docs/CONTRIBUTING.md) · [Try a sample account file](docs/example-usage.json)

![Compact two-account layout with the banner hidden](docs/idle.png)

![Compact three-account layout with simulated readings](docs/compact-Light.png)

![Compact view in Midnight](docs/compact-Midnight.png)

![Detailed view with simulated readings](docs/preview.png)

*Windows previews use simulated readings.*

## Prerequisites

Token Monitor needs a **command-line tool (CLI)** for each live account you add. The browser handles sign-in. The CLI supplies the usage readings. The Token Monitor installer includes neither the provider tools nor any accounts. Install only the tools for the providers you use.

| Account | Required tool | What the card measures |
| --- | --- | --- |
| ChatGPT | Codex CLI (`codex`) and a ChatGPT login with Codex access | Codex allowances reported for that login. Other ChatGPT model limits are separate. |
| Claude | Claude Code CLI (`claude`) and a Claude subscription with Code access | Claude Code session and weekly usage, when reported. |
| Gemini or another provider | A local usage JSON file from your own tool | The windows in the file |

On macOS, some ChatGPT and Claude desktop releases include the required tools. Other versions install only the chat app or download tools later. Token Monitor checks the usual command-line locations first, then supported desktop app folders. A desktop app opening successfully does not guarantee its CLI is available.

### Set up ChatGPT and Codex on Mac

1. To install the optional desktop app, [download ChatGPT for Mac](https://chatgpt.com/download/), open the downloaded installer, move ChatGPT to Applications if prompted, and launch it. If you already installed it, keep it.
2. In Token Monitor, choose **Add account → ChatGPT · Codex**. If **Sign in with ChatGPT** appears, skip the remaining installation steps.
3. If the tool is missing, open **Terminal** from Spotlight and run the [official Codex CLI installer](https://learn.chatgpt.com/docs/codex/cli).

   ```sh
   curl -fsSL https://chatgpt.com/codex/install.sh | sh
   ```

4. Open a new Terminal window, run `codex --version` and check for a version number. In Token Monitor click **Check again**, then **Sign in with ChatGPT**.

### Set up Claude Code on Mac

1. If you want Claude Desktop, [download Claude for Mac](https://claude.com/download), open the installer, move Claude to Applications if prompted, launch it and open the **Code** tab. Wait for any setup to finish. You can also install Claude Code directly in Terminal without the desktop app.
2. Choose **Add account → Claude Code** in Token Monitor. If **Sign in with Claude** appears, the required CLI was found.
3. If the tool is missing, open **Terminal** and run the [official Claude Code installer](https://code.claude.com/docs/en/quickstart).

   ```sh
   curl -fsSL https://claude.ai/install.sh | bash
   ```

4. When installation finishes, open a new Terminal window and run `claude --version`. Return to Token Monitor, click **Check again**, then **Sign in with Claude**.

### If the Mac app still cannot find a tool

- Click **Check again** after installation. No restart is required. The installer commands are also available to copy from the account editor. Token Monitor never runs them automatically.
- In a new Terminal, run `command -v codex` or `command -v claude`. If there is no result, follow the provider’s installer instructions above. A tool bundled only inside a desktop app may work in Token Monitor without being on Terminal’s search path.
- Finder can use a different search path from Terminal. Token Monitor also checks `~/.local/bin`, Homebrew, common npm and nvm folders, ChatGPT and Codex under Applications or ~/Applications, and the versioned Claude Code folders under `~/Library/Application Support/Claude/claude-code`. If a custom shell alias is the only way to run the tool, use the standalone installer.

## Install Token Monitor

Open [Releases](https://github.com/yiming-b/Token_monitor/releases/latest). Quit an older copy before installing. The release includes SHA-256 checksums.

- **Windows** — Run the [Windows x64 MSI](https://github.com/yiming-b/Token_monitor/releases/download/v0.10.0/TokenMonitor-0.10.0-windows-x64.msi). It installs the app and its .NET runtime for your user, with shortcuts on the desktop and in Start. The MSI has no publisher signature. Windows may show a warning.
- **Mac** — Run the [universal PKG](https://github.com/yiming-b/Token_monitor/releases/download/v0.10.0/TokenMonitor-0.10.0-macos-universal.pkg) and open **Token Monitor** from Applications. The app is ad-hoc signed. The installer is unsigned and the app is not Apple-notarized, so macOS may block installation or launch. Follow your device's software policy. If necessary, build from source below.

Profiles and preferences stay local to each computer.

## Mac quick start

![Mac compact preview with simulated readings](docs/mac-Light.png)

- A fresh installation starts empty. Choose **Add account**, select **ChatGPT · Codex** or **Claude Code**, and click the provider’s sign-in button. If the button is missing, follow the installation steps above.
- Finish sign-in in your browser and return to Token Monitor. If needed, choose **Open browser again** or **Copy link** when available. Keep the temporary link private. After verification, click **Add account** to start usage checks. Each new account has its own profile. Repeat to add another login.
- Claude usage checks run in the background without opening an interactive Terminal. When upgrading from 0.9.2, keep your existing card and click **Refresh** once. Signing in again is only necessary if Claude reports a login problem.
- Drag the title or the space between the logo and view switch in narrow layouts to move the panel. Your position is remembered. Right-click the menu bar icon and choose **Reset panel position** to return it below the icon.
- Use the grid/list control to switch layouts. Hover to see the account name and exact reset times, and double-click a card or use its pencil to edit it. Photos are center-cropped to a 128 × 128 square. Drag cards to reorder. Use the icon menu to choose a theme and the pin to keep the window on top.
- Use the clock for manual refresh or a 1–3,600 second interval. Click the arrow or press **Command+R** to refresh now.
- Settings and new profiles live in `~/Library/Application Support/TokenMonitor`. Existing CLI profiles remain in their original locations. Quit and remove the app from Applications to uninstall. Removing a card or uninstalling leaves login data intact.

### Upgrading from an earlier Mac version

Existing cards are preserved. If an old starter ChatGPT card was already saved, open its pencil and choose **Remove**. This removes the card without signing you out.

Older versions offered **Connect tracking** to add an optional usage line inside Claude Code, **Open Claude Code** to launch a Terminal session, and **Disconnect tracking** to remove that line. You no longer need these steps. Token Monitor checks usage automatically. If an old status line is still configured, **Edit → Previous Claude status line → Remove status line** removes Token Monitor’s line and leaves the account active. Do this before uninstalling if you enabled the old integration.

## Windows quick start

Start **Token Monitor** from the desktop or Start menu, then click its notification area icon. The gadget starts with the default Codex profile and a one-minute refresh interval.

- Use **Add account** in the icon menu to connect an account. Use the **grid/list** button beside it to switch all accounts between compact squares and detailed cards. Each compact row holds up to three accounts. Hover over a tile for the full name, plan, reset times and any warnings.
- Choose **Light**, **Midnight**, **Forest** or **Plum** from **Theme** in the icon menu. The gadget remembers your theme and view after you close it.
- Leave **Display name** blank to use the sign-in email reported by Codex or Claude Code. Numbered defaults such as **ChatGPT_1** become fallbacks when no email is available. Custom labels take precedence.
- Hover over a card or tab to its **pencil** to edit or remove it. Removing a card leaves the login intact. Clear the name or tier override to return to automatic detection.
- The line under the display name shows the provider and detected subscription tier when available. In **Edit**, choose a tier or type your own. This label has no effect on your actual account, billing or limits.
- Drag a card to reorder it, including between rows in compact view. Drop to save, or press Escape to cancel. With the pencil focused, use **Ctrl+Up** and **Ctrl+Down** to move by row. In compact view, **Ctrl+Left** and **Ctrl+Right** move one place.
- Choose **Choose photo…** to select a PNG, JPEG or BMP. Drag the photo and zoom to frame it, then select **Use photo** and **Save**. Only the square 128 × 128 copy is saved locally. **Reset icon** restores the provider logo.
- Click the **clock** at the bottom to choose manual mode or an interval of 1–3,600 whole seconds or 1–60 whole minutes. Click the circular arrow or press **F5** at any time. Manual mode reads once on open and after account edits. In-flight refreshes never overlap. Very short intervals can trigger provider throttling.
- The panel opens near the bottom right of the screen. Drag the title bar to move it. Pin it to keep it visible while working in other apps.

When a ChatGPT limit resets, **Refresh** reopens the connection to Codex. Token Monitor retries an expired report once and displays the new balance when Codex confirms it. A delayed reset can temporarily show a dash.

The percentages reflect subscription rate limits. These limits can vary by model and plan, so the app does not infer an exact token count. A dash means the window is unavailable or has passed its reset time. After a failed check, any previous reading carries a warning and its original timestamp.

## Windows account setup

![Choose an account provider](docs/providers.png)

### ChatGPT through Codex

Choose **Add account → ChatGPT · Codex**. Select **Sign in with ChatGPT** and finish in your browser. The gadget starts [Codex login](https://developers.openai.com/codex/auth/) in a separate `CODEX_HOME` below `%LOCALAPPDATA%\TokenMonitor\Profiles`. Codex manages that profile's login credentials. Keep these folders private. Removing the card leaves the profile on disk.

You can also reuse the default profile if it isn't already listed or browse to a signed-in Codex folder. To set up a folder manually with the CLI on PATH, run the following in a separate PowerShell window.

```powershell
$env:CODEX_HOME = Join-Path $HOME '.codex-second'
New-Item -ItemType Directory -Force -Path $env:CODEX_HOME
codex login
```

The gadget asks the local [Codex app server](https://developers.openai.com/codex/app-server/) for `account/rateLimits/read`. These are **Codex limits** for the ChatGPT login. Other ChatGPT products and API billing are outside this view. The app labels each window by its reported duration and shows the plan when available. For example, a profile with a single 43,200-minute allowance gets one full-width **30 days** bar. Two allowances appear side by side, shortest first. The reader reuses a local app-server process per profile. No model prompt is sent.

### Claude Code

Startup and manual refresh run Claude Code’s built-in [`/usage` command](https://code.claude.com/docs/en/commands) for a signed-in subscription. The app keeps command output in memory. Automatic refresh checks for newer status-line readings at the selected interval and normally runs the CLI usage check at most once every five minutes, or after a reported reset.

The time beside Refresh indicates when Claude last reported usage. With multiple Claude accounts, it shows the oldest reading. If the CLI is offline, needs setup, or displays an unsupported format, the app keeps the last successful timestamp and marks expired limits unavailable. It never assumes an expired limit is full. The parser expects English labels for the current session and all-model weekly allowance.

#### Mac usage checks

The Mac app uses [print mode](https://code.claude.com/docs/en/cli-reference) with `--no-session-persistence --output-format json --print /usage` for the card’s own profile. It reads each available limit separately and ignores model-specific weekly limits. No interactive workspace setup is required. The app disables tools and hooks for this command.

If a check times out, check your network and refresh. If Claude rate-limits the check, wait a few minutes. If the command returns no supported limits, update the [Claude Code CLI](#set-up-claude-code-on-mac) and compare the [Claude usage page](https://claude.ai/settings/usage) for the same account. Your usual Terminal login may be different from the browser profile you added to Token Monitor.

#### Windows usage checks

From 0.9.4, Windows uses the same background [print mode](https://code.claude.com/docs/en/cli-reference) as Mac. It reads each limit separately without waiting for an interactive terminal. Upgrading preserves existing cards and Claude settings. Quit the old version, install the MSI, reopen Token Monitor and press **F5**.

1. Choose **Add account → Claude Code**. Token Monitor checks for an existing sign-in using the [Claude Code CLI](https://code.claude.com/docs/en/cli-reference).
2. Select **Use my Claude Code login** to connect the account on this PC. If it's already listed, you'll see its display name. For a different account, choose **Sign in with Claude in your browser** and complete the [Claude sign-in](https://code.claude.com/docs/en/authentication). Claude's own terminal handles any fallback link or code. Cancel in the gadget to stop the sign-in.
3. Usage checks start automatically. To check again, click **Refresh**. If a check fails, follow the message on the card. For a comparison, choose **Pencil → Open Claude Code** and run `/usage` in the matching profile.

**If you see API Usage Billing**, close that session and launch a fresh one from the card. A custom API gateway can take priority over a browser login. Token Monitor checks for a Claude subscription login and uses [session-specific settings](https://code.claude.com/docs/en/settings) for its Claude commands. These select Anthropic’s first-party endpoint and clear gateway credentials, custom headers and model overrides in the child process. Managed settings still apply. Your normal terminal and global gateway configuration stay unchanged.

![Claude Code connection options](docs/claude.png)

Adding a card leaves Claude settings alone. If you also want a usage line inside Claude Code, select **Pencil → Add status line**. Token Monitor backs up existing settings and leaves custom status lines alone. **Pencil → Remove status line** removes Token Monitor’s line while keeping background refresh active.

Browser sign-in uses a separate Claude Code profile under `%LOCALAPPDATA%\TokenMonitor\Profiles`. Your usual Claude Code login stays in place. Keep profiles private. Removing a card leaves its login on disk. **Open Claude Code** starts in a dedicated workspace under `%LOCALAPPDATA%\TokenMonitor\Workspace`. To reuse a separate profile you already manage, expand **Photo and advanced options** and select its folder.

The optional integration uses [Claude Code status-line rate limits](https://code.claude.com/docs/en/statusline) and Git Bash on Windows. The command prints a compact usage summary in Claude Code and saves only window percentages and reset times to `token-monitor.json` in the profile. If your login does not provide `rate_limits`, no new snapshot is available.

To retain your current custom status line, have its script pass a copy of its original JSON input to the installed helper. In Git Bash, with the input already stored in `payload`:

```bash
printf '%s' "$payload" | "$LOCALAPPDATA/TokenMonitor/TokenMonitor.exe" --claude-status "$HOME/.claude" >/dev/null
```

Substitute your profile folder as needed. Once the custom script has written its first snapshot, use **Photo and advanced options → Use selected profile** to add it. Before moving the executable, turn off reporting on connected cards. Custom integrations must be removed in your script.

### Gemini and other providers

Choose **Gemini** for a Gemini logo or **Other provider** for a generic icon. Both options require local JSON. There is no live Gemini sign-in in this version.

Choose a JSON file updated by another tool. File modification time is the snapshot time. Include either or both windows. Each `used_percentage` must be between 0 and 100. Optional `resets_at` values are Unix timestamps in seconds.

```json
{
  "five_hour": { "used_percentage": 14, "resets_at": 1893456000 },
  "seven_day": { "used_percentage": 52 }
}
```

For other tiers, provide one or two windows with positive durations in minutes. Optional fields `email` (or `display_name`) and `subscription_tier` work with either file format.

```json
{
  "email": "alex@example.com",
  "subscription_tier": "Pro",
  "windows": [
    { "duration_minutes": 1440, "used_percentage": 20 },
    { "duration_minutes": 43200, "used_percentage": 36 }
  ]
}
```

## Build and test

[VERSION](VERSION) is the shared release number for Windows and Mac. Both packaging scripts check the version embedded in the app. Tag the matching commit with a leading `v` and put both installers and `SHA256SUMS.txt` on the same GitHub release.

On macOS with Xcode command line tools, run `bash macos/package.sh` from the repository root. It builds both architectures, creates an ad-hoc signed app, packages it and checks the extracted installer payload. The window tests require a graphical session. The [GitHub Actions workflow](.github/workflows/mac.yml) runs the same script in two stages with simulated data. It uses an Intel host by default and checks for both Intel and Apple silicon slices in the installed app. The Mac sources are in `macos/`.

Windows development requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). For a self-contained MSI, install WiX 4 and run the packaging script from the repository root.

```powershell
dotnet run --project src
dotnet run --project tests -- --ui --preview
dotnet run --project tests -- --updates-live
dotnet run --project tests -- --codex-live
dotnet run --project tests -- --claude-live
dotnet run --project tests -- --live
dotnet tool install --global wix --version 4.0.6
.\tools\Package-Windows.ps1
```

Packages are written to `out`. If the SDK is outside PATH, prepend its folder for the current terminal session. The test runner requires no test framework. Use `--updates-live` to query GitHub, `--codex-live` for two checks of the default Codex profile and `--claude-live` for two read-only usage checks with the first saved Claude card or the default login when there is no saved card. The optional `--live` flag checks Claude Code sign-in locally and makes two read-only checks with the default Codex login. Add `--profiles` alongside `--live` to check additional Codex accounts saved in the gadget. The `--ui` tests use temporary profiles and simulated sign-in. The `--preview` flag writes simulated readings to `out/preview.png`.

Windows settings, including custom names and tiers, account order, profile paths, thumbnails, position and refresh interval, live in `%LOCALAPPDATA%\TokenMonitor\settings.json`. Detected email addresses and subscription tiers stay in memory. To reset the list, close the app and move the settings file aside. To uninstall, disconnect any Claude status lines first, close the app, and uninstall Token Monitor from Windows Settings. Profiles and settings are preserved.

Provider logos come from [Lobe Icons](https://github.com/lobehub/lobe-icons) via `@lobehub/icons-static-png` 2.13.0 ([MIT license](src/Assets/LICENSE.txt)). Brand marks belong to their respective owners.

## Extend

Start with the [coding-agent guide](docs/CONTRIBUTING.md) for copy-ready prompts, a map of both codebases, simulated test data and release conventions for forks.

- **Model.cs** defines accounts, settings, quota windows and normalization. Keep missing windows nullable.
- **Providers.cs** defines `IUsageReader`. Implement `Identity`, `ReadAsync` and `Dispose`, then register the provider in the factory. For any tool that writes a snapshot, the existing file reader may be enough.
- **Editor.cs** handles shared dialog controls and refresh settings. **AccountEditor.cs** handles provider choice and account setup. **Avatar.cs** draws badges and crops photos. **UsageCard.cs** draws each card.
- **MonitorWindow.cs** manages the list, timers and provider lifetimes. **CardPanel.cs** arranges cards in a list or grid. **CardDrag.cs** handles drag previews and reordering. **Themes.cs** defines theme colors and the picker. **ClaudeStatus.cs** handles the opt-in status line. Add fixtures and regression cases under **tests**.
