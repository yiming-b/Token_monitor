# Token Monitor

A small Windows x64 desktop gadget for tracking the percentage of your five-hour and weekly usage allowances **remaining**. Each card shows one account. A reset countdown appears when the provider reports a reset time. Hover over it for the local date and time.

![Example gadget with two accounts and simulated readings](docs/preview.png)

*Example readings from the UI test.*

## Start

Open **Token Monitor** from the desktop shortcut. The gadget starts with the default Codex profile named **ChatGPT_1** and a one-minute refresh interval.

- Click the **pencil** to rename an account, change its source, or remove it from the list. Removing a card leaves the login intact.
- Click **Add account** for another signed-in profile or a local snapshot. Use a distinct profile folder per account on the same provider. The display name is only a label.
- Click the **clock** to choose manual mode or an interval of 1–3,600 whole seconds or 1–60 whole minutes. Click the circular arrow or press **F5** at any time. Manual mode reads once on open and after account edits. In-flight refreshes never overlap. Very short intervals can trigger provider throttling.
- Drag the dark title bar to move the gadget. The pin toggles always-on-top. Closing the window stops polling.

The percentages reflect subscription rate limits. These limits can vary by model and plan, so the app does not infer an exact token count. A dash means the window is unavailable or has passed its reset time. After a failed check, any previous reading carries a warning and its original timestamp.

## Connect accounts

### ChatGPT through Codex

Sign in to the Codex desktop app or CLI with your ChatGPT account. Leave the profile folder blank for the default login. For a second login, point the card at its own signed-in `CODEX_HOME` directory. To set one up with a CLI on PATH, run the following in a separate PowerShell window and sign in to that account.

```powershell
$env:CODEX_HOME = Join-Path $HOME '.codex-second'
New-Item -ItemType Directory -Force -Path $env:CODEX_HOME
codex login
```

The gadget asks the local [Codex app server](https://developers.openai.com/codex/app-server/) for `account/rateLimits/read`. It recognizes 300- and 10,080-minute windows by duration. These are **Codex limits** for the ChatGPT login. Other ChatGPT products and API billing are outside this view. A plan may expose only one window. The reader reuses a local app-server process per profile. No model prompt is sent.

### Claude Code

1. Choose **Add account → Claude Code**. Leave the profile blank for the default, or select a separate `CLAUDE_CONFIG_DIR` folder.
2. Select **Connect status line**, review the destination, confirm, then **Save**. This optional step edits that profile's `settings.json` immediately, backing up an existing file next to it. It will refuse to replace a custom status line.
3. Start Claude Code in a trusted project and use it normally. Refresh the gadget after Claude reports usage. The card shows the snapshot time. Polling faster cannot make Claude Code produce new readings.

The integration uses [Claude Code status-line rate limits](https://code.claude.com/docs/en/statusline) and Git Bash on Windows. The command prints a compact usage summary in Claude Code and saves only window percentages and reset times to `token-monitor.json` in the profile. If your login does not provide `rate_limits`, no new snapshot is available.

To retain your current custom status line, have its script pass a copy of its original JSON input to the installed helper. In Git Bash, with the input already stored in `payload`:

```bash
printf '%s' "$payload" | "$LOCALAPPDATA/TokenMonitor/TokenMonitor.exe" --claude-status "$HOME/.claude" >/dev/null
```

Substitute your profile folder as needed. Before removing a connected card or moving the executable, use **Edit → Disconnect** to remove the command installed by this copy. Custom integrations must be removed in your script.

### Local JSON

Choose a JSON file updated by another tool. File modification time is the snapshot time. Include either or both windows. Each `used_percentage` must be between 0 and 100. Optional `resets_at` values are Unix timestamps in seconds.

```json
{
  "five_hour": { "used_percentage": 14, "resets_at": 1893456000 },
  "seven_day": { "used_percentage": 52 }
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

Close the running app before reinstalling. The installer publishes to `out`, copies the executable to `%LOCALAPPDATA%\TokenMonitor` and creates a desktop shortcut. If the SDK is outside PATH, prepend its folder for the current terminal session. The test runner requires no test framework. The optional `--live` flag makes two read-only checks with the default Codex login. The `--ui` test uses a temporary local file. The `--preview` flag writes simulated readings to `out/preview.png`.

Settings, including names, paths, position and refresh interval, live in `%LOCALAPPDATA%\TokenMonitor\settings.json`. The gadget uses the providers' existing sessions and stores no login credentials. To reset it, close the app and move the settings file aside. To uninstall, disconnect any Claude status lines first, close the app, and remove the shortcut and installed folder.

## Extend

- **Model.cs** defines accounts, settings, quota windows and normalization. Keep missing windows nullable.
- **Providers.cs** defines `IUsageReader`. Implement `ReadAsync` and `Dispose`, then register the provider in the factory. For any tool that writes a snapshot, the existing file reader may be enough.
- **Editor.cs** handles account and schedule dialogs. Keep provider choices aligned with the `Source` enum and labels. **UsageCard.cs** draws each card.
- **MonitorWindow.cs** manages the list, timers and provider lifetimes. **ClaudeStatus.cs** handles the opt-in status line. Add fixtures and regression cases under **tests**.
