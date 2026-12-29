# Codex Distractor for Windows

Choose a window to use while Codex is busy. Receive alerts on your PC, phone, or both. The settings window can stay closed after you save.

## Download and install

**[Download the latest Windows release](https://github.com/marwansakas/codex-distractor/releases/latest)**

Requires a Windows 10 (build 19041 or later) or Windows 11 x64 computer and a current Codex desktop installation with lifecycle hooks. The prebuilt release includes its own .NET runtime.

1. Download `CodexDistractor-1.0.0-win-x64.zip` from the release assets and extract it into a permanent folder.
2. Open PowerShell in the extracted folder. Run the installer.

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Install.ps1 -UsePrebuilt
   ```

   If Windows blocks the downloaded script, review its contents and run `Unblock-File -LiteralPath .\Install.ps1` before running the installer again.

3. Follow the first-use steps below.

### Install directly from Codex CLI

With the Codex CLI available on PATH, run:

```powershell
codex plugin marketplace add marwansakas/codex-distractor
$installed = codex plugin add codex-distractor@distractor-local --json | ConvertFrom-Json
Start-Process -FilePath (Join-Path $installed.installedPath 'bin\Distractor.exe')
```

Review the hooks by running `codex --no-daemon` and entering `/hooks`. Restart the desktop app. The ZIP installation method also creates the Start menu shortcuts.

## First use

1. Open **Codex Distractor - Hook Review** from Windows Start. It opens the Codex CLI. Type `/hooks` and press Enter. Review and trust just the four commands from `codex-distractor@distractor-local` if you accept them. They pass Codex events to the installed Windows helper. Codex skips untrusted hooks. Close the CLI and restart the desktop app after review.
2. Open your distraction window, then **Codex Distractor** from Start. Select **Refresh** if needed. Choose the window, enter a delay of 0–300 seconds and choose a PC mode. **Alerts only** leaves your current window in place while the prompt runs.
3. Optionally enable **Pause media on return** and approval alerts. Choose **Save settings**. The defaults are a five-second delay, alerts only, Abrupt on PC, phone off, approval alerts on, and media pause off.
4. Try a new prompt that lasts longer than the delay. Leave the Codex desktop window in front until the switch. A status line in the panel reports recent activity. **Test PC alert** previews the selected completion behavior. In Abrupt mode this brings Codex forward.
5. To suspend all automation, clear **Enabled** and save. Manual test buttons preview your current selections even before saving.

## Alerts

| Mode | This PC | Phone |
| --- | --- | --- |
| Off | No window switching, media pause or PC alerts | No requests to ntfy |
| Quiet | Switch away after the delay. Show a silent corner banner for seven seconds. Click to return. | Low priority. May appear only in the notification drawer. |
| Abrupt | Switch away, then play the system alert and request focus for Codex. If blocked, show a central return button for 15 seconds. | Urgent priority. Sound, vibration and pop-ups depend on the phone and its settings. |

**Set up phone** uses [ntfy](https://docs.ntfy.sh/subscribe/phone/) over the internet. Bluetooth and Windows Phone Link are unnecessary. The devices can use different networks.

1. Install ntfy on Android or iPhone. Allow notifications.
2. Open **Set up phone** on the PC. On Android scan the QR with a scanner supporting ntfy links. On either platform, tap **+** in ntfy, use the default server `ntfy.sh` and subscribe to the exact topic shown. The topic starts with `cd-`.
3. Click **Use this topic**, choose a phone mode, then **Send test**. Check receipt on the phone and **Save settings**. Server acceptance alone does not confirm delivery. If alerts seem missing, check connectivity, notification permissions, battery settings and Focus / Do Not Disturb.
4. To replace a shared topic, choose **New topic**, subscribe on your phone, use it and save. Unsubscribe from the old topic in ntfy.

The topic is a random, unlisted address on a public service. Anyone who knows it can read and publish there. Keep it and the QR private. The service can see the network address, timing and fixed completion, approval or test message and may cache messages. The plugin never sends prompt text, responses, filenames or window titles to ntfy. See [ntfy priorities](https://docs.ntfy.sh/publish/#message-priority).

## Behavior and limitations

- The picker targets an existing Windows window, including minimized windows. Open the app yourself first. After a restart, the helper tries the saved title and then a single matching window of that application. Avoid multiple indistinguishable windows.
- Switching starts only when Codex or ChatGPT is in front. A manual change of focus during the delay cancels that switch. Short prompts still get a completion alert. Abrupt returns to the originating desktop window when available. It cannot select a particular conversation inside a window. Hooks also apply to local Codex CLI turns.
- Windows may [restrict foreground activation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow). Use the offered switch button if needed. Full-screen apps and the lock screen can obscure banners. Auto-pause requires a supported Windows media session identifiable by app. It skips ambiguous matches. Browsers can expose media from another tab in the same app.
- Approval alerts come from Codex's PermissionRequest hook. The plugin never grants or rejects permission. With alerts enabled this cancels pending switches and keeps you in Codex after returning for approval. A cancelled turn gets no completion push. A different Stop hook that extends a turn may cause an early alert.
- The helper receives hook JSON locally and keeps only a hashed turn identifier, time, window metadata and flags for coordination. Temporary turn files are removed on completion or interruption. Stale ones expire on a subsequent submission after seven days. Preferences, including the topic and selected window title, and the latest status are under `%LOCALAPPDATA%\CodexDistractor`.
- The plugin runs on demand, with no startup service or inbound listener. A blocked network request times out after eight seconds. The panel reports delivery errors.

## Build and maintenance

Use Windows 10 build 19041 or later, the .NET 9 SDK and Windows Desktop Runtime, PowerShell and a Codex installation with [plugin hooks](https://learn.chatgpt.com/docs/hooks). Run `.\Install.ps1` from PowerShell in this folder. It builds the helper, registers this folder as a local marketplace, installs the plugin and creates two Start menu shortcuts. Keep the folder in place. Close the settings panel before reinstalling. Review changed hooks after updates. If the CLI shortcut becomes outdated after a Codex update, run `codex` from a terminal with the CLI on PATH and use `/hooks`, or rerun the installer.

Run `dotnet run --project tests -c Release` for local tests with a simulated phone receiver. Run `python tests/check_hooks.py` with Codex CLI on PATH to inspect the four hooks and trust state. No test sends real phone messages.

To remove the plugin, close the panel, run `.\Uninstall.ps1` and restart Codex. The uninstaller preserves local preferences. Remove the ntfy subscription on your phone if you no longer need it.

You may download and use Codex Distractor on your Windows computers. Third-party components are covered by the notices included in the release. See [publishing and updates](PUBLISHING.md) for maintainers.
