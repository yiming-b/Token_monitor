# Setup and troubleshooting

[Back to the quick start](../README.md) · [Install on Windows](#install-the-tools-on-windows) · [Install on Mac](#set-up-chatgpt-and-codex-on-mac) · [Local usage files](#local-usage-files) · [Build and test](#build-and-test)

## Prerequisites

Token Monitor needs a **command-line tool (CLI)** for each live account you add. The browser handles sign-in. The CLI supplies the usage readings. The Token Monitor installer includes neither the provider tools nor any accounts. Install only the tools for the providers you use.

| Account | Required tool | What the card measures |
| --- | --- | --- |
| ChatGPT | Codex CLI (`codex`) and a ChatGPT login with Codex access | Codex allowances reported for that login. Other ChatGPT model limits are separate. |
| Claude | Claude Code CLI (`claude`) and a Claude subscription with Code access | Claude Code session and weekly usage, when reported. |
| Local file | A local usage JSON file from your own tool | The windows in the file |

On macOS, some ChatGPT and Claude desktop releases include the required tools. Other versions install only the chat app or download tools later. Token Monitor checks the usual command-line locations first, then supported desktop app folders. A desktop app opening successfully does not guarantee its CLI is available.

### Install the tools on Windows

Open **PowerShell**. Follow the instructions for the account you want to add.

- **ChatGPT** — Follow [OpenAI’s Windows installation steps](https://github.com/openai/codex#installation) for the Codex CLI. If you already have Node.js and npm, you can use `npm install -g @openai/codex`.
- **Claude Code** — Run `winget install Anthropic.ClaudeCode` or follow [Anthropic’s Windows instructions](https://code.claude.com/docs/en/quickstart).

Open a **new** PowerShell window. Run `codex --version` or `claude --version`. Once you see a version number, reopen Token Monitor and choose **Add account** from the **•••** menu. If Windows cannot find the command, check that your tool is available on PATH.

### Set up ChatGPT and Codex on Mac

1. To install the optional desktop app, [download ChatGPT for Mac](https://chatgpt.com/download/), open the downloaded installer, move ChatGPT to Applications if prompted, and launch it. If you already installed it, keep it.
2. In Token Monitor, choose **Add account → ChatGPT · Codex**. If **Sign in with ChatGPT** appears, skip the remaining installation steps.
3. If the tool is missing, open **Terminal** from Spotlight and run the [official Codex CLI installer](https://developers.openai.com/codex/cli).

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

## Managing accounts and the panel

The toolbar stays visible. Drag **Last refresh** to move the panel. To recover it after dragging off-screen or disconnecting a display, right-click the Windows tray icon or Mac menu bar icon and choose **Reset location**.

In **Settings**, appearance changes show up immediately in the open widget. Save commits them. Cancel, Escape or closing the window restores the saved appearance.

The button at the far right cycles through **Pinned → Normal → Ninja**. Pinned stays on top until you hide it or switch modes. Normal hides when you click away. Ninja stays on top for three seconds even when you switch apps, then hides. Reopening starts a fresh three seconds. Opening a menu or Settings pauses dismissal.

**Settings → Animate Ninja mode** controls only the character and smoke. Choose an outfit and scarf independently and use the preview next to the selectors. Reduced motion on macOS or disabled animation effects on Windows suppress the animation.

On both systems, a primary click on the tray or menu bar icon requests the same check as **Refresh now** when Ninja mode is on or an automatic interval is set. This works when opening and hiding the panel. With Ninja mode off and **Manual** selected, clicking the icon leaves readings unchanged. Right-click opens the menu without a check. If a check is already running, repeated requests wait for one follow-up check.

<img src="idle.png" width="210" alt="One Mac account in manual mode with a 12-hour clock">

<img src="compact-Light.png" width="360" alt="Three Windows accounts with the controls visible">

### Mac

- A fresh installation starts empty. Choose **Add account**, select **ChatGPT · Codex** or **Claude Code**, and click the provider’s sign-in button. If the button is missing, follow the installation steps above.
- Finish sign-in in your browser and return to Token Monitor. If needed, choose **Open browser again** or **Copy link** when available. Keep the temporary link private. After verification, click **Add account** to start usage checks. Each new account has its own profile. Repeat to add another login.
- Claude usage checks run in the background without opening an interactive Terminal. When upgrading from 0.9.2, keep your existing card and click **Refresh now** once. Signing in again is only necessary if Claude reports a login problem.
- Use the grid/list control to switch layouts. Hover to see the account name and exact reset times, and double-click a card or use its pencil to edit it. Photos are center-cropped to a 128 × 128 square. Drag cards to reorder. Use **Settings** to choose a theme and cycle the window button to the pin to keep the panel on top.
- Click the gearshift (manual) or clock (automatic) to switch modes. Control-click or right-click the switch for Settings. Click the circular arrow to the left of the gearshift to refresh immediately, or press **Command+R** in either mode.

### Upgrading from an earlier Mac version

Existing cards are preserved. If an old starter ChatGPT card was already saved, open its pencil and choose **Remove**. This removes the card without signing you out.

Older versions offered **Connect tracking** to add an optional usage line inside Claude Code, **Open Claude Code** to launch a Terminal session, and **Disconnect tracking** to remove that line. You no longer need these steps. Token Monitor checks usage automatically. If an old status line is still configured, **Edit → Previous Claude status line → Remove status line** removes Token Monitor’s line and leaves the account active. Do this before uninstalling if you enabled the old integration.

### Windows

Click the Token Monitor icon in the notification area. If it is missing, launch **Token Monitor** from the Start menu. A fresh Windows profile starts with the default Codex account and manual refresh.

- Use **Add account** in the **•••** menu to connect an account. Use the **grid/list** button beside it to switch all accounts between compact squares and detailed cards. Each compact row holds up to three accounts. Hover over a tile for the full name, plan, reset times and any warnings.
- Leave **Display name** blank to use the sign-in email reported by Codex or Claude Code. Numbered defaults such as **ChatGPT_1** become fallbacks when no email is available. Custom labels take precedence.
- Hover over a card or tab to its **pencil** to edit or remove it. Removing a card leaves the login intact. Clear the name or tier override to return to automatic detection.
- The line under the display name shows the provider and detected subscription tier when available. In **Edit**, choose a tier or type your own. This label has no effect on your actual account, billing or limits.
- Drag a card to reorder it, including between rows in compact view. Drop to save, or press Escape to cancel. With the pencil focused, use **Ctrl+Up** and **Ctrl+Down** to move by row. In compact view, **Ctrl+Left** and **Ctrl+Right** move one place.
- Choose **Choose photo…** to select a PNG, JPEG or BMP. Drag the photo and zoom to frame it, then select **Use photo** and **Save**. Only the square 128 × 128 copy is saved locally. **Reset icon** restores the provider logo.
- Click the gearshift (manual) or clock (automatic) to switch refresh modes. Right-click it to set an interval of 1–3,600 whole seconds or 1–60 whole minutes. Click the circular arrow in manual mode or press **F5** in either mode. The app checks usage at startup and after account edits. In-flight refreshes never overlap. Short intervals can trigger provider throttling.
- The default position is near the bottom right of the screen. To keep the panel above other windows, click the window mode button until you see the pin.

When a ChatGPT limit resets, **Refresh now** reopens the connection to Codex. Token Monitor retries an expired report once and displays the new balance when Codex confirms it. A delayed reset can temporarily show a dash.

The percentages reflect subscription rate limits. These limits can vary by model and plan, so the app does not infer an exact token count. A dash means the window is unavailable or has passed its reset time. After a failed check, any previous reading carries a warning and its original timestamp.

## Provider details

<img src="providers.png" width="360" alt="Choose an account provider">

### ChatGPT through Codex on Windows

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

**Last refresh** is the time of the last successful check for any account. Claude can return a cached snapshot during scheduled checks. If the CLI is offline, needs setup, or displays an unsupported format, the app keeps the last successful timestamp and marks expired limits unavailable. It never assumes an expired limit is full. The parser expects English labels for the current session and all-model weekly allowance.

#### Mac usage checks

The Mac app uses [print mode](https://code.claude.com/docs/en/cli-reference) with `--no-session-persistence --output-format json --print /usage` for the card’s own profile. It reads each available limit separately and ignores model-specific weekly limits. No interactive workspace setup is required. The app disables tools and hooks for this command.

If a check times out, check your network and refresh. If Claude rate-limits the check, wait a few minutes. If the command returns no supported limits, update the [Claude Code CLI](#set-up-claude-code-on-mac) and compare the [Claude usage page](https://claude.ai/settings/usage) for the same account. Your usual Terminal login may be different from the browser profile you added to Token Monitor.

#### Windows usage checks

From 0.9.4, Windows uses the same background [print mode](https://code.claude.com/docs/en/cli-reference) as Mac. It reads each limit separately without waiting for an interactive terminal. Upgrading preserves existing cards and Claude settings. After installation, press **F5** to request a new reading.

1. Choose **Add account → Claude Code**. Token Monitor checks for an existing sign-in using the [Claude Code CLI](https://code.claude.com/docs/en/cli-reference).
2. Select **Use my Claude Code login** to connect the account on this PC. If it's already listed, you'll see its display name. For a different account, choose **Sign in with Claude in your browser** and complete the [Claude sign-in](https://code.claude.com/docs/en/authentication). Claude's own terminal handles any fallback link or code. Cancel in the gadget to stop the sign-in.
3. Usage checks start automatically. To check again, click **Refresh now**. If a check fails, follow the message on the card. For a comparison, choose **Pencil → Open Claude Code** and run `/usage` in the matching profile.

**If you see API Usage Billing**, close that session and launch a fresh one from the card. A custom API gateway can take priority over a browser login. Token Monitor checks for a Claude subscription login and uses [session-specific settings](https://code.claude.com/docs/en/settings) for its Claude commands. These select Anthropic’s first-party endpoint and clear gateway credentials, custom headers and model overrides in the child process. Managed settings still apply. Your normal terminal and global gateway configuration stay unchanged.

<img src="claude.png" width="360" alt="Claude Code connection options">

Adding a card leaves Claude settings alone. If you also want a usage line inside Claude Code, select **Pencil → Add status line**. Token Monitor backs up existing settings and leaves custom status lines alone. **Pencil → Remove status line** removes Token Monitor’s line while keeping background refresh active.

Browser sign-in uses a separate Claude Code profile under `%LOCALAPPDATA%\TokenMonitor\Profiles`. Your usual Claude Code login stays in place. Keep profiles private. Removing a card leaves its login on disk. **Open Claude Code** starts in a dedicated workspace under `%LOCALAPPDATA%\TokenMonitor\Workspace`. To reuse a separate profile you already manage, expand **Photo and advanced options** and select its folder.

The optional integration uses [Claude Code status-line rate limits](https://code.claude.com/docs/en/statusline) and Git Bash on Windows. The command prints a compact usage summary in Claude Code and saves only window percentages and reset times to `token-monitor.json` in the profile. If your login does not provide `rate_limits`, no new snapshot is available.

To retain your current custom status line, have its script pass a copy of its original JSON input to the installed helper. In Git Bash, store the input in `payload` and run the following command.

```bash
printf '%s' "$payload" | "$LOCALAPPDATA/TokenMonitor/TokenMonitor.exe" --claude-status "$HOME/.claude" >/dev/null
```

Substitute your profile folder as needed. Once the custom script has written its first snapshot, use **Photo and advanced options → Use selected profile** to add it. Before moving the executable, turn off reporting on connected cards. Custom integrations must be removed in your script.

## Local usage files

Choose **Add account → Other provider** on Windows or **Add account → Local JSON** on Mac. Start with the [sample file](example-usage.json). A value of 24% used displays as 76% remaining.

For automatic updates, use an exporter that can read your provider’s subscription limits. The exporter handles sign-in separately. It should calculate `100 × used / limit` for each known allowance, write the JSON to a temporary file, then replace the selected file at the same path. If the provider only reports raw tokens or spending without a quota, there is no reliable remaining percentage to show. Omit unknown windows. Keep credentials in the exporter’s secure storage.

Token Monitor reads the file during scheduled and manual refreshes. It does not contact the provider for a file-backed card. Save one UTF-8 JSON object per account and keep it under 2 MB. File modification time is the snapshot time. Include either or both windows. Each `used_percentage` must be between 0 and 100. Optional `resets_at` values are Unix timestamps in seconds.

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

## Updating the app

### Version 1.2.0 and later

Token Monitor checks GitHub once at launch. Turn this off under **••• → Settings → Check for updates on startup**. The automatic check stays quiet if you’re offline or already up to date. Choose **••• → Check for updates** for a visible result.

1. Confirm a newer stable version to download the MSI for Windows or the PKG for Mac. Token Monitor checks the SHA-256 digest against the GitHub release asset. A failed check stops installation.
2. The verified installer opens from **Downloads**. Existing files are preserved. If opening fails or you cancel, you can open it again from Downloads. Token Monitor no longer deletes installers. If macOS offers to move it to the Trash, choose **Keep** to retain it.
3. Save any changes in Token Monitor before proceeding. Installation closes the installed copy for your session and can force it to quit if it stops responding. After a successful interactive installation, look for the new icon in the tray or menu bar. You can also open Token Monitor from Start or Applications.
4. First use defaults to manual refresh, detailed view and normal mode. Upgrades keep saved settings. You can hide any mode by clicking the tray or menu bar icon again.

Neither installer has a verified publisher signature. The Mac app is ad-hoc signed and has no Apple notarization. See the [signing guide](SIGNING.md).

### Upgrading from 1.1.0 or earlier

An older copy still uses its original updater. If it fails to open an installer or the download disappears, download the matching package directly from [Releases](https://github.com/yiming-b/Token_monitor/releases/latest). Quit the old app, open the downloaded package and follow the prompts. Follow your device’s software policy if installation is blocked.

## Storage and removal

**Mac** — Settings and new profiles live in `~/Library/Application Support/TokenMonitor`. Existing CLI profiles remain in their original locations. Quit and remove the app from Applications to uninstall. Removing a card or uninstalling leaves login data intact.

**Windows** — Settings, including custom names and tiers, account order, profile paths, thumbnails, position and refresh interval, live in `%LOCALAPPDATA%\TokenMonitor\settings.json`. Detected email addresses and subscription tiers stay in memory. To reset the list, close the app and move the settings file aside. To uninstall, disconnect any Claude status lines first, close the app, and uninstall Token Monitor from Windows Settings. Profiles and settings are preserved.

## Sharing feedback

Select **Send feedback** from the **•••** menu. Copy the address into your email app, or open GitHub Issues to find a discussion or start a new one. Include your operating system, app version and steps to reproduce a problem. The feedback window never sends anything automatically.

<img src="feedback.png" width="360" alt="Feedback window with email and GitHub options">

## Build and test

[VERSION](../VERSION) is the shared release number for Windows and Mac. Both packaging scripts check the version embedded in the app. Keep preview builds on a branch. Only publish when the maintainer explicitly requests a release. See the [signing guide](SIGNING.md) before generating release checksums.

On macOS with Xcode command line tools, run `bash macos/package.sh` from the repository root. It builds both architectures, creates an ad-hoc signed app, packages it and checks the extracted installer payload. The window tests require a graphical session. The [GitHub Actions workflow](../.github/workflows/mac.yml) runs the same script in two stages with simulated data. It uses an Intel host by default and checks for both Intel and Apple silicon slices in the installed app. The Mac sources are in `macos/`.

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

## Extend

Start with the [coding-agent guide](CONTRIBUTING.md) for copy-ready prompts, a map of both codebases, simulated test data and release conventions for forks.

- **Model.cs** defines accounts, settings, quota windows and normalization. Keep missing windows nullable.
- **Providers.cs** defines `IUsageReader`. Implement `Identity`, `ReadAsync` and `Dispose`, then register the provider in the factory. For any tool that writes a snapshot, the existing file reader may be enough.
- **Editor.cs** handles shared dialog controls and refresh settings. **AccountEditor.cs** handles provider choice and account setup. **Avatar.cs** draws badges and crops photos. **UsageCard.cs** draws each card.
- **MonitorWindow.cs** manages the list, timers and provider lifetimes. **CardPanel.cs** arranges cards in a list or grid. **CardDrag.cs** handles drag previews and reordering. **Themes.cs** defines theme colors and meter palettes. **ClaudeStatus.cs** handles the opt-in status line. Add fixtures and regression cases under **tests**.
