#requires -Version 7.2
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [switch]$IncludeInstaller)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$work = Join-Path $root "artifacts/$Version-$([guid]::NewGuid().ToString('N'))"
$publish = Join-Path $work 'publish'
$out = Join-Path $work 'release'
New-Item -ItemType Directory -Path $publish,$out | Out-Null
$apps = Import-PowerShellDataFile "$PSScriptRoot/Associations.psd1"

if ($IncludeInstaller) {
    # Use the same compiler locally and on the Windows runner.
    $archive = Join-Path $work 'inno.zip'
    Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg' -OutFile $archive
    if ((Get-FileHash $archive).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4') {
        throw 'Inno Setup package checksum mismatch'
    }
    Expand-Archive $archive "$work/compiler"
    $compiler = "$work/compiler/tools/ISCC.exe"

    function Write-Association([string]$app, [string]$key, [string]$name, [string]$value, [string]$flags = 'uninsdeletevalue') {
        $escaped = $value.Replace('"','""')
        'Root: HKCU; Subkey: "Software\{0}"; ValueType: string; ValueName: "{1}"; ValueData: "{2}"; Components: {3}; Flags: {4}' -f $key,$name,$escaped,$app,$flags
    }

    $registry = foreach ($app in $apps.Keys) {
        $id = "MediaSuite.$app"
        $cap = "MediaSuite\$app\Capabilities"
        $exe = '"{app}\' + $app + '\' + $app + '.exe"'
        Write-Association $app "Classes\$id" '' $app 'uninsdeletekey'
        Write-Association $app "Classes\$id\DefaultIcon" '' "$exe,0"
        Write-Association $app "Classes\$id\shell\open\command" '' ($exe + ' "%1"')
        Write-Association $app $cap 'ApplicationName' $app 'uninsdeletekey'
        Write-Association $app $cap 'ApplicationDescription' "MediaSuite $app"
        Write-Association $app $cap 'ApplicationIcon' "$exe,0"
        Write-Association $app 'RegisteredApplications' $app "Software\$cap"
        foreach ($ext in $apps[$app]) {
            Write-Association $app "$cap\FileAssociations" $ext $id
            Write-Association $app "Classes\$ext\OpenWithProgids" $id ''
        }
    }
    Set-Content "$work/Associations.iss" $registry -Encoding utf8BOM
}

function Compress-Viewer([string]$source, [string]$name) {
    [IO.Compression.ZipFile]::CreateFromDirectory($source, "$out/$name.zip", [IO.Compression.CompressionLevel]::Optimal, $false)
}

function Copy-RuntimeNotices($assets, [string]$dest, [string]$app) {
    # Use the exact runtime packs shipped by publish, even when several SDKs are installed.
    $deps = Get-Content -LiteralPath "$dest/$app.deps.json" -Raw | ConvertFrom-Json -AsHashtable
    $roots = @($assets.packageFolders.Keys) + (Join-Path (Split-Path (Get-Command dotnet).Source) 'packs')
    foreach ($name in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64') {
        $key = $deps.libraries.Keys | Where-Object { $_ -like "runtimepack.$name/*" } | Select-Object -First 1
        if (!$key) { throw "Missing runtime version for $name" }
        $version = $key.Split('/')[1]
        $pack = $roots | ForEach-Object { Join-Path $_ "$name/$version" } |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (!$pack) { throw "Missing runtime pack $name $version" }
        $prefix = $name.Split('.')[1]
        $license = Get-ChildItem -LiteralPath $pack -File | Where-Object Name -in 'LICENSE','LICENSE.TXT' | Select-Object -First 1
        if (!$license) { throw "Missing license for $name $version" }
        Copy-Item -LiteralPath $license.FullName -Destination "$dest/$prefix-LICENSE.txt"
        $notices = "$pack/THIRD-PARTY-NOTICES.TXT"
        if ($prefix -eq 'NETCore' -or (Test-Path -LiteralPath $notices)) {
            Copy-Item -LiteralPath $notices -Destination "$dest/$prefix-NOTICES.txt"
        }
    }
}

foreach ($app in $apps.Keys) {
    $dest = "$publish/$app"
    dotnet publish "$root/$app/$app.csproj" -c Release -r win-x64 --self-contained true -p:Version=$Version -p:DebugType=None -o $dest -v:q
    if ($LASTEXITCODE) { throw "Publish failed for $app" }
    foreach ($file in "$app.exe","$app.dll","coreclr.dll","PresentationFramework.dll","hostfxr.dll") {
        if (!(Test-Path -LiteralPath "$dest/$file")) { throw "$app missing $file" }
    }
    $assets = Get-Content -LiteralPath "$root/$app/obj/project.assets.json" -Raw | ConvertFrom-Json -AsHashtable
    Copy-RuntimeNotices $assets $dest $app
    if ($app -eq 'VideoViewer') {
        foreach ($file in 'Microsoft.Web.WebView2.Wpf.dll','Microsoft.Web.WebView2.Core.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt') {
            if (!(Test-Path -LiteralPath "$dest/$file")) { throw "Missing WebM playback dependency $file" }
        }
    }
    if ($app -eq 'ImageViewer') {
        if (!(Test-Path "$dest/libSkiaSharp.dll")) { throw 'Missing WebP support' }
        $skia = $assets.libraries['SkiaSharp.NativeAssets.Win32/' + (Select-Xml -Path "$root/$app/$app.csproj" -XPath "//PackageReference[@Include='SkiaSharp']").Node.Version].path
        $pkg = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $skia } | Where-Object { Test-Path $_ } | Select-Object -First 1
        Copy-Item "$pkg/LICENSE.txt" "$dest/SkiaSharp-LICENSE.txt"
        Copy-Item "$pkg/THIRD-PARTY-NOTICES.txt" "$dest/SkiaSharp-NOTICES.txt"
    }
    Compress-Viewer $dest $app
}
Compress-Viewer $publish 'MediaSuite-Portable'
if ($IncludeInstaller) {
    & $compiler /Q "/DSuiteVersion=$Version" "/DPublishDir=$publish" "/O$out" "$PSScriptRoot/MediaSuite.iss"
    if ($LASTEXITCODE) { throw 'Installer compilation failed' }
}
Get-ChildItem $out -File | Sort-Object Name | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName).Hash.ToLowerInvariant(),$_.Name
} | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
Write-Host "Release files: $out"
if ($env:GITHUB_OUTPUT) { Add-Content $env:GITHUB_OUTPUT "directory=$out" }
