# Token Monitor

A small Windows x64 desktop gadget for tracking **remaining usage** across accounts. Cards adapt to the windows each provider reports, including five-hour, weekly and 30-day allowances. Hover over a reset countdown for the local date and time.

![Compact three-account layout with simulated readings](docs/compact-Light.png)

![Compact view in Midnight](docs/compact-Midnight.png)

![Detailed view with simulated readings](docs/preview.png)

*Example readings from the UI test.*

## Start

Open **Token Monitor** from the desktop shortcut. The gadget starts with the default Codex profile and a one-minute refresh interval.

- Use **+ Add** in the title bar to connect an account. Use the **grid/list** button beside it to switch all accounts between compact squares and detailed cards. Each compact row holds up to three accounts. Hover over a tile for the full name, plan, reset times and any warnings.
- Choose **Light**, **Midnight**, **Forest** or **Plum** from the palette button in the title bar. The gadget remembers your theme and view after you close it.
- Leave **Display name** blank to use the sign-in email reported by Codex or Claude Code. Numbered defaults such as **ChatGPT_1** become fallbacks when no email is available. Custom labels take precedence.
- Hover over a card or tab to its **pencil** to edit or remove it. Removing a card leaves the login intact. Clear the name or tier override to return to automatic detection.
- The line under the display name shows the provider and detected subscription tier when available. In **Edit**, choose a tier or type your own. This label has no effect on your actual account, billing or limits.
- Drag a card to reorder it, including between rows in compact view. Drop to save, or press Escape to cancel. With the pencil focused, use **Ctrl+Up** and **Ctrl+Down** to move by row. In compact view, **Ctrl+Left** and **Ctrl+Right** move one place.
- Choose **Choose photo…** to select a PNG, JPEG or BMP. Drag the photo and zoom to frame it, then select **Use photo** and **Save**. Only the square 128 × 128 copy is saved locally. **Reset icon** restores the provider logo.
- Click the **clock** at the bottom to choose manual mode or an interval of 1–3,600 whole seconds or 1–60 whole minutes. Click the circular arrow or press **F5** at any time. Manual mode reads once on open and after account edits. In-flight refreshes never overlap. Very short intervals can trigger provider throttling.
- Drag the dark title bar to move the gadget. The pin toggles always-on-top. Closing the window stops polling.

The percentages reflect subscription rate limits. These limits can vary by model and plan, so the app does not infer an exact token count. A dash means the window is unavailable or has passed its reset time. After a failed check, any previous reading carries a warning and its original timestamp.

## Connect accounts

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

For the first reading, click **Open Claude Code**, enter `/usage` in the new terminal, then refresh the gadget. Once a reading arrives, the button disappears from the card. Use **Pencil → Open Claude Code** for future updates. This reads subscription limits without sending a model prompt.

The time beside Refresh indicates when Claude last reported usage. With multiple Claude accounts, it shows the oldest reading. Hover there for each account’s local date and time. The gadget caches Claude login details in memory for five minutes so short refresh intervals do not start the CLI on every check.

1. Choose **Add account → Claude Code**. Token Monitor checks for an existing sign-in using the [Claude Code CLI](https://code.claude.com/docs/en/cli-reference).
2. Select **Use my Claude Code login** to connect the account on this PC. If it's already listed, you'll see its display name. For a different account, choose **Sign in with Claude in your browser** and complete the [Claude sign-in](https://code.claude.com/docs/en/authentication). Claude's own terminal handles any fallback link or code. Cancel in the gadget to stop the sign-in.
3. Use **Open Claude Code** on the new card to start the matching account, run `/usage`, then refresh. The gadget never sends prompts on your behalf.

**If you see API Usage Billing**, close that session and launch a fresh one from the card. A custom API gateway can take priority over a browser login. Token Monitor checks for a Claude subscription login and uses [session-specific settings](https://code.claude.com/docs/en/settings) for its Claude commands. These select Anthropic’s first-party endpoint and clear gateway credentials, custom headers and model overrides in the child process. Managed settings still apply. Your normal terminal and global gateway configuration stay unchanged. Refreshing the gadget rereads the last local snapshot.

![Claude Code connection options](docs/claude.png)

Connecting enables a usage line in Claude Code. Token Monitor backs up existing settings and leaves custom status lines alone. To disable it, select **Pencil → Turn off usage reporting**. This takes effect immediately.

Browser sign-in uses a separate Claude Code profile under `%LOCALAPPDATA%\TokenMonitor\Profiles`. Your usual Claude Code login stays in place. Keep profiles private. Removing a card leaves its login on disk. **Open Claude Code** starts in a dedicated workspace under `%LOCALAPPDATA%\TokenMonitor\Workspace`. To reuse a separate profile you already manage, expand **Photo and advanced options** and select its folder.

The integration uses [Claude Code status-line rate limits](https://code.claude.com/docs/en/statusline) and Git Bash on Windows. The command prints a compact usage summary in Claude Code and saves only window percentages and reset times to `token-monitor.json` in the profile. If your login does not provide `rate_limits`, no new snapshot is available.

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

Use Windows x64 with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The published executable requires the .NET 10 Windows Desktop Runtime. From the repository root:

```powershell
dotnet run --project src
dotnet run --project tests -- --ui --preview
dotnet run --project tests -- --live
.\tools\Install.ps1
```

Close the running app before reinstalling. The installer publishes to `out`, copies the executable to `%LOCALAPPDATA%\TokenMonitor` and creates a desktop shortcut. If the SDK is outside PATH, prepend its folder for the current terminal session. The test runner requires no test framework. The optional `--live` flag checks Claude Code sign-in locally and makes two read-only checks with the default Codex login. Add `--profiles` alongside `--live` to check additional Codex accounts saved in the gadget. The `--ui` tests use temporary profiles and simulated sign-in. The `--preview` flag writes simulated readings to `out/preview.png`.

Settings, including custom names and tiers, account order, profile paths, thumbnails, position and refresh interval, live in `%LOCALAPPDATA%\TokenMonitor\settings.json`. Detected email addresses and subscription tiers stay in memory. To reset the list, close the app and move the settings file aside. To uninstall, disconnect any Claude status lines first, close the app, and remove the shortcut and executable. Keep any Codex profiles you still use.

Provider logos come from [Lobe Icons](https://github.com/lobehub/lobe-icons) via `@lobehub/icons-static-png` 2.13.0 ([MIT license](src/Assets/LICENSE.txt)). Brand marks belong to their respective owners.

## Extend

- **Model.cs** defines accounts, settings, quota windows and normalization. Keep missing windows nullable.
- **Providers.cs** defines `IUsageReader`. Implement `Identity`, `ReadAsync` and `Dispose`, then register the provider in the factory. For any tool that writes a snapshot, the existing file reader may be enough.
- **Editor.cs** handles shared dialog controls and refresh settings. **AccountEditor.cs** handles provider choice and account setup. **Avatar.cs** draws badges and crops photos. **UsageCard.cs** draws each card.
- **MonitorWindow.cs** manages the list, timers and provider lifetimes. **CardPanel.cs** arranges cards in a list or grid. **CardDrag.cs** handles drag previews and reordering. **Themes.cs** defines theme colors and the picker. **ClaudeStatus.cs** handles the opt-in status line. Add fixtures and regression cases under **tests**.
