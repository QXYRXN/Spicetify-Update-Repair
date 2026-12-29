# Builds "Spicetify Update & Repair" as a self-contained EXE (including the .NET runtime)
# and creates the Windows installer and SHA-256 checksum from it.
#
# Examples:
#   .\scripts\build-release.ps1 -Version 1.0.0
#   .\scripts\build-release.ps1 -Version 1.0.0 -SkipInstaller
#
# Requirements: .NET 10 SDK, Inno Setup 6 (installer only).
param(
    [string]$Version = "1.0.0",
    [string]$Publisher = "QXYRXN",
    [string]$RepoUrl = "",
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid version '$Version'. Expected a version like 1.2.3."
}
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$project = Join-Path $root 'src\SpicetifyManager\SpicetifyManager.csproj'
$publishDir = Join-Path $root 'dist\app'
$distDir = Join-Path $root 'dist'
$iss = Join-Path $root 'installer\SpicetifyUpdateRepair.iss'

# Derive the repository URL from the Git remote unless one was provided.
if (-not $RepoUrl) {
    try {
        $remote = git -C $root remote get-url origin 2>$null
        if ($remote) {
            $RepoUrl = ($remote.Trim() -replace '^git@github\.com:', 'https://github.com/' -replace '\.git$', '')
        }
    } catch { }
}
if (-not $RepoUrl) { $RepoUrl = 'https://github.com/' }

# Stop the running app (the EXE is locked otherwise).
$running = Get-Process 'SpicetifyManager' -ErrorAction SilentlyContinue
if ($running) {
    Write-Host 'The app is running and will be closed for the build ...'
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 800
}

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

Write-Host "Publishing Spicetify Update & Repair v$Version (self-contained, win-x64) ..."
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
    -p:Version=$Version -p:FileVersion="$Version.0" -p:InformationalVersion=$Version `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

if ($SkipInstaller) {
    Write-Host "Done: $publishDir"
    return
}

# Locate Inno Setup 6.
$isccCandidates = @(
    $env:ISCC_PATH,
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path $_) }
if (-not $isccCandidates) {
    throw 'Inno Setup 6 (ISCC.exe) was not found. Install it with: winget install JRSoftware.InnoSetup'
}
$iscc = $isccCandidates | Select-Object -First 1

Write-Host "Building installer with $iscc ..."
& $iscc "/DAppVersion=$Version" "/DAppPublisher=$Publisher" "/DRepoUrl=$RepoUrl" "/O$distDir" "/FSpicetify-Update-Repair-Setup-$Version" $iss
if ($LASTEXITCODE -ne 0) { throw 'The installer build failed.' }

$setup = Join-Path $distDir "Spicetify-Update-Repair-Setup-$Version.exe"
$hash = (Get-FileHash -Path $setup -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path -Leaf $setup)" | Set-Content -Path "$setup.sha256" -Encoding ASCII

$size = [math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host "Done: $setup ($size MB)"
Write-Host "SHA-256: $hash"
