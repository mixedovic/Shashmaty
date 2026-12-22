param(
    [string]$Iscc = $env:ISCC
)

$ErrorActionPreference = 'Continue'
$project = $PSScriptRoot
$iss = Join-Path $project 'Installer\Shashmaty.iss'
$distDir = Join-Path $project 'Dist\Shashmaty-Windows'
$artifacts = Join-Path $project 'Artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null

if (-not (Test-Path -LiteralPath (Join-Path $distDir 'Shashmaty.exe'))) {
    Write-Host 'Dist\Shashmaty-Windows\Shashmaty.exe was not found. Publish the WPF build first.' -ForegroundColor Red
    exit 2
}
if (-not (Test-Path -LiteralPath $iss)) {
    Write-Host 'Installer\Shashmaty.iss was not found.' -ForegroundColor Red
    exit 2
}

if ([string]::IsNullOrWhiteSpace($Iscc)) {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        'C:\Program Files (x86)\Inno Setup 7\ISCC.exe',
        'C:\Program Files\Inno Setup 7\ISCC.exe',
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe'
    )
    foreach ($candidate in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -LiteralPath $candidate)) {
            $Iscc = $candidate
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($Iscc) -or -not (Test-Path -LiteralPath $Iscc)) {
    Write-Host 'Inno Setup compiler (ISCC.exe) was not found. Install Inno Setup 6/7 or pass -Iscc "C:\...\ISCC.exe".' -ForegroundColor Red
    exit 2
}

$version = [regex]::Match([System.IO.File]::ReadAllText($iss), '#define\s+MyAppVersion\s+"([^"]+)"').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($version)) { $version = '1.0.0' }
$installer = Join-Path $project ("Dist\Shashmaty-Setup-{0}.exe" -f $version)
$log = Join-Path $artifacts 'installer-build.log'

Write-Host "Inno Setup: $Iscc"
Write-Host "Script: $iss"
& $Iscc $iss 2>&1 | Tee-Object -FilePath $log | ForEach-Object { Write-Host $_ }
$code = $LASTEXITCODE
if ($code -ne 0) {
    Write-Host "Inno Setup build failed (exit code $code)." -ForegroundColor Red
    exit $code
}
if (-not (Test-Path -LiteralPath $installer)) {
    Write-Host "Compiler finished, but the installer was not found: $installer" -ForegroundColor Red
    exit 3
}
$info = Get-Item -LiteralPath $installer
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
Write-Host ""
Write-Host ("Done: {0}" -f $installer) -ForegroundColor Green
Write-Host ("Size: {0} bytes" -f $info.Length)
Write-Host ("SHA-256: {0}" -f $hash)
exit 0
