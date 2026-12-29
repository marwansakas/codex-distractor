# Share Codex Distractor

The release ZIP contains a Codex marketplace, a prebuilt Windows x64 helper with its .NET runtime, and the source code. Each user needs a current Windows Codex installation and must review the four lifecycle hooks on their own computer.

## Install from a ZIP

1. Download and extract `CodexDistractor-1.0.0-win-x64.zip` into a permanent folder.
2. Open PowerShell in that folder. Run

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Install.ps1 -UsePrebuilt
   ```

   If Windows marks the downloaded script as blocked, review its source first and run `Unblock-File -LiteralPath .\Install.ps1` before trying again.
3. Open **Codex Distractor - Hook Review** from Start. Enter `/hooks`, review the four Distractor hooks and trust them if you accept them. Restart the Codex desktop app.
4. Open **Codex Distractor** from Start, select a window and save. Phone setup is optional. See [the setup guide](README.md).

## Publish to GitHub

1. Extract the complete release ZIP to a new folder. Open PowerShell there.
2. Create a public GitHub repository called `codex-distractor` (without a generated README). Review the extracted files and choose a license for your own source code. Third-party notices are already included.
3. With Git and the GitHub CLI installed and authenticated, run the following commands, substituting your GitHub username in the remote URL.

   ```powershell
   git init -b main
   git add .
   git add -f plugins/codex-distractor/bin
   git commit -m "Release Codex Distractor 1.0.0"
   git remote add origin https://github.com/YOUR_USERNAME/codex-distractor.git
   git push -u origin main
   ```

4. On GitHub, create a release with tag `v1.0.0` and upload the original ZIP as a release asset. Share the repository or release link.

### Install directly from your public marketplace

Windows users can install the published repository with the Codex CLI on PATH:

```powershell
codex plugin marketplace add marwansakas/codex-distractor
$installed = codex plugin add codex-distractor@distractor-local --json | ConvertFrom-Json
Start-Process -FilePath (Join-Path $installed.installedPath 'bin\Distractor.exe')
```

The marketplace appears in Codex's plugin browser. The helper opens the same settings panel as the ZIP installer. Review the hooks with `codex --no-daemon` and `/hooks`, then restart the desktop app. To create the two Start menu shortcuts, use the ZIP installer instead.

## Public plugin directory

OpenAI currently supports manual installation for plugins that use lifecycle hooks. Those plugins are ineligible for its universal public directory. The GitHub marketplace provides open distribution while preserving automatic switching.

See [OpenAI plugin packaging](https://developers.openai.com/plugins/build/plugins) and [Codex CLI marketplace commands](https://learn.chatgpt.com/docs/cli/reference).

## Updates

Publish a new version of the manifest and rebuild the Windows helper before creating a release. Git marketplace users can run `codex plugin marketplace upgrade distractor-local`, then reinstall the plugin. Users should review changed hooks before using an update.
