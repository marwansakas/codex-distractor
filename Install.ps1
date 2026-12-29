[CmdletBinding()]
param([switch]$UsePrebuilt)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$cli = Get-Command codex.exe -ErrorAction SilentlyContinue
if (-not $cli) {
    $location = (Get-AppxPackage OpenAI.Codex | Select-Object -First 1).InstallLocation
    if ($location) { $cli = Get-Command (Join-Path $location 'app\resources\codex.exe') }
}
if (-not $cli) { throw 'Codex CLI could not be located.' }
$destination = Join-Path $PSScriptRoot 'plugins\codex-distractor\bin'
if ($UsePrebuilt) {
    if (-not (Test-Path -LiteralPath (Join-Path $destination 'Distractor.exe'))) {
        throw 'The prebuilt helper is missing. Extract the complete release ZIP or build from source.'
    }
} else {
    $null = Get-Command dotnet -ErrorAction Stop
    dotnet restore src --locked-mode --nologo
    if ($LASTEXITCODE -ne 0) { throw "Could not restore dependencies." }
    dotnet publish src -c Release --no-restore --nologo -o $destination
    if ($LASTEXITCODE -ne 0) { throw "Could not build the Windows helper." }
}
& $cli.Source plugin marketplace add $PSScriptRoot --json
if ($LASTEXITCODE -ne 0) { throw "Could not add the local marketplace." }
$plugin = & $cli.Source plugin add codex-distractor@distractor-local --json
if ($LASTEXITCODE -ne 0) { throw "Plugin installation failed. Close the settings window and retry." }
$folder = ($plugin | ConvertFrom-Json).installedPath
$target = Join-Path $folder 'bin\Distractor.exe'
if (-not (Test-Path -LiteralPath $target)) { throw "Installed helper not found." }
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Codex Distractor.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = $target
$link.WorkingDirectory = Split-Path -Parent $target
$link.Description = 'Configure Codex window switching and phone alerts'
$link.Save()
$review = Join-Path ([Environment]::GetFolderPath('Programs')) 'Codex Distractor - Hook Review.lnk'
$terminal = $shell.CreateShortcut($review)
$terminal.TargetPath = $cli.Source
$terminal.Arguments = '--no-daemon'
$terminal.WorkingDirectory = $PSScriptRoot
$terminal.Description = 'Type /hooks in Codex CLI and review the four Codex Distractor hooks'
$terminal.Save()
Write-Output "Installed $target"
Write-Output 'Open Codex Distractor from Start. In Codex CLI, review the four new hooks with /hooks.'
