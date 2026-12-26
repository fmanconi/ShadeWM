# Publishes the self-contained exe and compiles the installer into publish\.
param([string]$Iscc = $env:ISCC)
$ErrorActionPreference = 'Stop'
if (-not $Iscc) {
    $Iscc = @((Get-Command iscc -ErrorAction SilentlyContinue).Source,
              "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
              "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
        Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if (-not $Iscc) { throw 'Inno Setup 6 not found: pass -Iscc <path to ISCC.exe> or set $env:ISCC' }
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\ShadeWM\ShadeWM.csproj'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
$out = Join-Path $root 'publish\win-x64'

dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $out
if ($LASTEXITCODE) { throw 'publish failed' }

& $Iscc "/DAppVersion=$version" "/DSourceDir=$out" (Join-Path $PSScriptRoot 'ShadeWM.iss')
if ($LASTEXITCODE) { throw 'installer build failed' }
