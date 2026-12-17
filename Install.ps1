# Run from PowerShell after restoring the solution. Only the current user is registered.
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'Programs\MediaSuite'
$apps = @{
    ImageViewer = @('.jpg','.jpeg','.jfif','.png','.webp','.gif','.bmp','.tif','.tiff','.ico')
    VideoViewer = @('.mp4','.m4v','.wmv','.avi','.mov','.mkv','.webm','.mpg','.mpeg')
}

foreach ($name in $apps.Keys) {
    $project = Join-Path $PSScriptRoot "$name\$name.csproj"
    $folder = Join-Path $root $name
    dotnet publish $project -c Release --no-restore -o $folder -v:q
    if ($LASTEXITCODE -ne 0) { throw "Cannot publish $name. Close the app and restore dependencies first." }
}

function Set-MediaSuiteValue([string]$key, [string]$name, [string]$value) {
    [Microsoft.Win32.Registry]::SetValue("HKEY_CURRENT_USER\Software\$key", $name, $value)
}

foreach ($name in $apps.Keys) {
    $exe = Join-Path $root "$name\$name.exe"
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing $exe" }
    $id = "MediaSuite.$name"
    $cap = "MediaSuite\$name\Capabilities"
    Set-MediaSuiteValue "Classes\$id" '' $name
    Set-MediaSuiteValue "Classes\$id\DefaultIcon" '' ('"{0}",0' -f $exe)
    Set-MediaSuiteValue "Classes\$id\shell\open\command" '' ('"{0}" "%1"' -f $exe)
    Set-MediaSuiteValue $cap 'ApplicationName' $name
    Set-MediaSuiteValue $cap 'ApplicationDescription' "MediaSuite $name"
    Set-MediaSuiteValue $cap 'ApplicationIcon' ('"{0}",0' -f $exe)
    foreach ($ext in $apps[$name]) {
        Set-MediaSuiteValue "$cap\FileAssociations" $ext $id
        Set-MediaSuiteValue "Classes\$ext\OpenWithProgids" $id ''
    }
    Set-MediaSuiteValue 'RegisteredApplications' $name "Software\$cap"
    Write-Output "$name installed at $exe"
}
# Tell Explorer to refresh its file type cache. Windows keeps the user's existing defaults.
Add-Type -Namespace MediaSuite -Name Shell -MemberDefinition @"
[System.Runtime.InteropServices.DllImport("shell32.dll")]
public static extern void SHChangeNotify(int change, uint flags, System.IntPtr item1, System.IntPtr item2);
"@
[MediaSuite.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
