$ErrorActionPreference = 'Stop'
$cli = Get-Command codex.exe -ErrorAction SilentlyContinue
if (-not $cli) {
    $location = (Get-AppxPackage OpenAI.Codex | Select-Object -First 1).InstallLocation
    if ($location) { $cli = Get-Command (Join-Path $location 'app\resources\codex.exe') }
}
if (-not $cli) { throw 'Codex CLI could not be located.' }
& $cli.Source plugin remove codex-distractor@distractor-local
if ($LASTEXITCODE -ne 0) { throw 'Close the Codex Distractor window and retry.' }
& $cli.Source plugin marketplace remove distractor-local
if ($LASTEXITCODE -ne 0) { throw 'Could not remove the local marketplace.' }
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Codex Distractor.lnk'
if (Test-Path -LiteralPath $shortcut) {
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    if ($link.TargetPath -like '*\distractor-local\codex-distractor\*\bin\Distractor.exe') {
        Remove-Item -LiteralPath $shortcut
    }
}
$review = Join-Path ([Environment]::GetFolderPath('Programs')) 'Codex Distractor - Hook Review.lnk'
if (Test-Path -LiteralPath $review) {
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($review)
    if ($link.Description -like 'Type /hooks in Codex CLI*') { Remove-Item -LiteralPath $review }
}
Write-Output 'Preferences were kept in %LOCALAPPDATA%\CodexDistractor.'
