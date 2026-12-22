param(
    [string]$Unity = $env:UNITY_EDITOR
)

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$logDir = Join-Path $project 'Build'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

if ([string]::IsNullOrWhiteSpace($Unity)) {
    $candidates = @(
        'C:\Unity\6000.3.31f1\Editor\Unity.exe',
        'C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe',
        'C:\Program Files\Unity\Editor\Unity.exe'
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) { $Unity = $candidate; break }
    }
}
if ([string]::IsNullOrWhiteSpace($Unity) -or -not (Test-Path -LiteralPath $Unity)) {
    Write-Host 'Unity Editor 6000.3.31f1 was not found. Pass its path: .\Build_Windows.ps1 -Unity "C:\...\Unity.exe"' -ForegroundColor Red
    exit 2
}

$log = Join-Path $logDir 'unity-build.log'
Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
Write-Host "Unity: $Unity"
Write-Host 'Starting Unity batch build for Windows x64...'
$arguments = '-batchmode -nographics -quit -projectPath "{0}" -buildTarget StandaloneWindows64 -executeMethod Shashmaty.EditorTools.ShashmatyBuild.BuildWindows -logFile "{1}"' -f $project, $log
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru -Wait
$code = $process.ExitCode

if ($code -ne 0) {
    Write-Host "Build failed (exit code $code)." -ForegroundColor Red
    if (Test-Path -LiteralPath $log) {
        $tail = Get-Content -LiteralPath $log -Tail 80
        if ($tail -match 'No valid Unity Editor license') {
            Write-Host 'REASON: Unity Hub is not signed in / no active Unity Personal license.' -ForegroundColor Yellow
            Write-Host 'Sign in to Unity Hub once (free Personal plan), then run this script again.' -ForegroundColor Yellow
        } else {
            Write-Host 'Last lines of the Unity log:' -ForegroundColor Yellow
            $tail | ForEach-Object { Write-Host $_ }
        }
    }
    exit $code
}

$exe = Join-Path $logDir 'Shashmaty\Shashmaty.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    Write-Host 'Unity exited without an error, but Shashmaty.exe was not found.' -ForegroundColor Red
    exit 3
}
Write-Host "Done: $exe" -ForegroundColor Green
exit 0
