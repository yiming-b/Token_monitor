# Change Token Monitor with a coding agent

You can change a card, add a provider or try a different theme using a local copy. Both apps read the same local usage JSON format. Each has its own settings format, UI, provider code and build.

## Try a change without signing in

1. [Fork the repository](https://github.com/yiming-b/Token_monitor/fork) if you want to publish your version. Otherwise, a local clone is enough.
2. Open the repository folder in your coding agent. Start a branch so you can review the changes separately.
3. Give the agent one of the prompts below. Replace text in square brackets and remove the brackets.
4. Review the diff and the test output. For a UI change, ask for a screenshot in both layouts. Commit the change when you are happy with it.

```sh
git clone https://github.com/yiming-b/Token_monitor.git
cd Token_monitor
git switch -c my-widget-change
```

For a fork, substitute your fork’s URL in the clone command. The [build instructions](REFERENCE.md#build-and-test) list the SDKs. Quit the installed copy before trying another build interactively. Both builds use the same local preferences by default. You can use the simulated tests below without opening a personal profile.

## Customize the ninja

Both apps use the sprite sheets in `src/Assets/ninja-*.png`. Each outfit has a base color, a highlight and a shadow. The scarf is a separate layer, so a new outfit works with every scarf. Edit the palettes or poses in [NinjaSprites.py](../tools/NinjaSprites.py) and run `python tools/NinjaSprites.py` from the repository root with Pillow installed. Normal builds use the checked-in sheets.

For a new color, add the matching name to [Ninja.cs](../src/Ninja.cs) and [Ninja.swift](../macos/Ninja.swift). Keep existing names so saved color choices still load. Check the preview in Settings, then test opening, hiding and quickly reopening the panel with animation on and off.

## Copy this prompt to start

```text
Work in this Token Monitor checkout. Implement [describe the change in one sentence]
for [Windows, macOS, or both]. A user should be able to [describe the action]
and see [expected result]. Keep [specific behavior] working.

Read README.md and docs/CONTRIBUTING.md. Inspect the existing code and git status.
Tell me which files own this behavior, then implement the smallest complete change.
Preserve existing settings, account order, login isolation and manual refresh.
Use temporary profiles and simulated readings for tests. Do not read credentials,
use my signed-in accounts or send messages. Keep unrelated edits intact.
Add a regression test and update the user instructions. Run the available tests.
Summarize the diff, the commands you ran, anything untested and how to try it.
Keep changes local unless I explicitly ask you to publish them.
```

### Example 1 · Add a fifth theme

```text
Add a theme named Mist on Windows and macOS. Use a cool blue-gray background,
pale cards, dark slate labels, and two clearly distinct muted bars. Show it
under Settings → Theme. Reuse the existing theme preference.
Check that an older settings file still opens, existing cards repaint immediately,
the choice survives reopening, and the one-account compact view still fits.
Show the detailed and compact previews using fictional accounts.
```

### Example 2 · Add a provider from a local file

```text
Add a provider called Example AI to both account editors. Use the existing local
JSON reader and a generic icon. Make the Windows and Mac cards agree on labels,
remaining percentages and reset behavior. Start with docs/example-usage.json.
Test a single weekly allowance, a missing file, a zero balance, an invalid
percentage and an expired reset. Never turn missing data into a full allowance.
Document the file format and where to select the provider.
```

If your own tool already writes [the example format](example-usage.json), try **Other provider** on Windows or **Local JSON** on Mac first. The example displays 76% left for five hours and 39% left for the week. It has no reset dates. Edit a copy, save it, and refresh the card to try different readings.

### Example 3 · Fix a stale reading

```text
Reproduce [symptom] using a fake CLI response and a fixed clock. Test the instant
before reset, the reset itself and the first fresh response. Simulate a dropped
connection. Keep valid windows readable and do not label an expired value as
current. Check that manual refresh can recover and that a failure cannot
advance the last successful timestamp. Explain the cause before applying the fix.
```

## Where to look

| Behavior | Windows · C# and WPF | Mac · SwiftUI and AppKit |
| --- | --- | --- |
| Startup, tray and exit | [App.xaml.cs](../src/App.xaml.cs), [Tray.cs](../src/Tray.cs) | [Main.swift](../macos/Main.swift), [StatusController.swift](../macos/StatusController.swift) |
| Banner, menu and refresh schedule | [MonitorWindow.cs](../src/MonitorWindow.cs), [MonitorMenu.cs](../src/MonitorMenu.cs) | [Window.swift](../macos/Window.swift), [Monitor.swift](../macos/Monitor.swift) |
| Settings and feedback | [Editor.cs](../src/Editor.cs) | [WidgetSettings.swift](../macos/WidgetSettings.swift) |
| Cards, colors and spacing | [UsageCard.cs](../src/UsageCard.cs), [Themes.cs](../src/Themes.cs), [CardPanel.cs](../src/CardPanel.cs) | [Monitor.swift](../macos/Monitor.swift), [Window.swift](../macos/Window.swift) |
| Account setup | [AccountEditor.cs](../src/AccountEditor.cs), [Avatar.cs](../src/Avatar.cs) | [Editor.swift](../macos/Editor.swift), [Tools.swift](../macos/Tools.swift) |
| Preferences, windows and percentages | [Model.cs](../src/Model.cs) | [Usage.swift](../macos/Usage.swift), [Monitor.swift](../macos/Monitor.swift) |
| Codex, Claude and file readers | [Providers.cs](../src/Providers.cs), [ClaudeUsage.cs](../src/ClaudeUsage.cs), [ClaudeCli.cs](../src/ClaudeCli.cs) | [Providers.swift](../macos/Providers.swift), [ClaudeUsage.swift](../macos/ClaudeUsage.swift) |
| Update selection, verification and download retention | [WindowsRelease.cs](../src/WindowsRelease.cs), [MonitorMenu.cs](../src/MonitorMenu.cs) | [Updates.swift](../macos/Updates.swift) |

Follow a refresh from the schedule or button to the provider and then the card. The provider converts a reported **used** percentage to **remaining** exactly once. A reset date is optional. The card can show a single window, including a monthly allowance. A reset passing on the local clock does not establish the new balance. Ask the provider again.

## Check the work

On Windows, use the .NET 10 SDK. The second command needs an interactive desktop. It renders simulated preview PNGs under `out/`.

```powershell
dotnet run --project tests -c Release
dotnet run --project tests -c Release -- --ui --preview
```

On a Mac with Xcode command line tools and a graphical session, run the packaging script. It compiles both architectures, extracts the installer and tests the packaged app with simulated data. Check the `out/mac-*.png` previews. A fork can also run the [macOS package workflow](../.github/workflows/mac.yml). In GitHub Actions, select **macOS package → Run workflow** and choose an Intel or Apple silicon runner. Both produce a universal installer.

```sh
bash macos/package.sh
```

On either platform, review `git status --short`, `git diff --stat` and `git diff --check`. Keep personal screenshots, profile directories, tokens, CLI logs and local settings out of commits and agent prompts. For an optional Windows check against your own logged-in CLI, pass `--codex-live` or `--claude-live` after `--`. The `--updates-live` flag checks GitHub without a provider login.

The updater tests use stand-in installers to check verification, retention and duplicate filenames. [Windows setup](../tools/Installer.wxs) uses a [helper](../tools/CloseInstalledMonitor.cs) to stop the installed executable. The [Mac scripts](../macos/installer) handle replacement and launch. Test actual upgrades in a disposable environment because setup closes running copies. On Windows, `dotnet run --project tests -- --download-test` downloads and verifies the latest stable MSI, then removes that temporary copy without running it.

## If you distribute a fork

See the [signing guide](SIGNING.md) before sharing packages. Keep release tags and publishing separate from preview builds. Change the GitHub repository in both update readers and their tests before distributing your own installers. Consider distinct app and installer IDs and preference folders so the fork can coexist with the original. Change the single [VERSION](../VERSION) file at the repository root. Both app versions and both installer names come from that file. Both packaging scripts verify the version in the built app. For `1.2.3`, use the matching stable tag `v1.2.3` and upload `TokenMonitor-1.2.3-windows-x64.msi` or `TokenMonitor-1.2.3-macos-universal.pkg`. Each updater selects the highest stable version with its own package. Startup checks are on by default and can be turned off in Settings. Manual checks remain available. Installation requires confirmation.
