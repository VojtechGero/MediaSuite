#requires -Version 7.2
param([Parameter(Mandatory)][string]$Directory, [switch]$TestInstaller)
$ErrorActionPreference = 'Stop'
$apps = Import-PowerShellDataFile "$PSScriptRoot/Associations.psd1"
$workspace = [IO.Directory]::CreateTempSubdirectory('MediaSuite-').FullName

function Test-Viewer([string]$folder, [string]$app) {
    $exe = Join-Path $folder "$app.exe"
    $process = Start-Process -FilePath $exe -WorkingDirectory $folder -PassThru -WindowStyle Hidden
    try {
        if (!$process.WaitForInputIdle(20000) -or $process.WaitForExit(1500)) { throw "$app did not start" }
        $process.Refresh()
        $core = $process.Modules | Where-Object ModuleName -eq 'coreclr.dll' | Select-Object -First 1
        if (!$core -or (Split-Path $core.FileName) -ne $folder) { throw "$app did not load its bundled runtime" }
        Write-Host "Started $app with its bundled runtime"
    } finally {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}

function Invoke-Setup([string]$exe, [string[]]$options) {
    $p = Start-Process -FilePath $exe -ArgumentList (@('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-') + $options) -Wait -PassThru -WindowStyle Hidden
    if ($p.ExitCode -ne 0) { throw "Setup failed ($($p.ExitCode))" }
}

try {
    foreach ($name in @('MediaSuite-Portable','ImageViewer','VideoViewer','AudioPlayer')) {
        $dest = Join-Path $workspace $name
        [IO.Compression.ZipFile]::ExtractToDirectory("$Directory/$name.zip", $dest)
        if ($name -eq 'MediaSuite-Portable') {
            foreach ($app in $apps.Keys) { Test-Viewer "$dest\$app" $app }
        } else { Test-Viewer $dest $name }
    }

    if (!$TestInstaller) { return }
    if ($env:GITHUB_ACTIONS -ne 'true' -or $env:HOST_KIND -ne 'github-hosted') {
        throw 'Installer tests require a fresh GitHub-hosted runner.'
    }
    $setup = "$Directory\MediaSuite-Setup.exe"
    $install = "$env:LOCALAPPDATA\Programs\MediaSuite"
    if (Test-Path $install) { throw 'Existing installation found' }
    Invoke-Setup $setup @('/COMPONENTS=ImageViewer')
    if (!(Test-Path "$install\ImageViewer\ImageViewer.exe") -or (Test-Path "$install\VideoViewer") -or (Test-Path "$install\AudioPlayer")) { throw 'Component selection failed' }
    Invoke-Setup $setup @('/COMPONENTS=ImageViewer,VideoViewer,AudioPlayer','/TASKS=desktopicon')
    foreach ($app in $apps.Keys) {
        Test-Viewer "$install\$app" $app
        $cap = Get-ItemPropertyValue 'HKCU:\Software\RegisteredApplications' -Name $app
        foreach ($ext in $apps[$app]) {
            if ((Get-ItemPropertyValue "HKCU:\$cap\FileAssociations" -Name $ext) -ne "MediaSuite.$app") { throw "Missing $ext" }
        }
        $command = (Get-Item "HKCU:\Software\Classes\MediaSuite.$app\shell\open\command").GetValue('')
        if ($command -ne ('"{0}\{1}\{1}.exe" "%1"' -f $install,$app)) { throw "Invalid launch command: $command" }
    }
    Invoke-Setup "$install\unins000.exe" @()
    foreach ($app in $apps.Keys) {
        if ((Test-Path "$install\$app\$app.exe") -or (Test-Path "HKCU:\Software\Classes\MediaSuite.$app")) { throw "Uninstall failed for $app" }
    }
} finally {
    # Only the new temporary directory created by this run contains extracted test files.
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')
    if ((Split-Path $workspace) -eq $tempRoot -and (Split-Path $workspace -Leaf) -like 'MediaSuite-*') {
        Remove-Item -LiteralPath $workspace -Recurse -Force
    }
}
