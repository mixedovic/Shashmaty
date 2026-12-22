param(
    [string]$Unity = $env:UNITY_EDITOR
)

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$logDir = Join-Path $project 'Build'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

if ([string]::IsNullOrWhiteSpace($Unity)) {
    $candidates = @(
        'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe',
        'C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe',
        'C:\Unity\6000.3.31f1\Editor\Unity.exe',
        'C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe',
        'C:\Program Files\Unity\Editor\Unity.exe'
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) { $Unity = $candidate; break }
    }
}
if ([string]::IsNullOrWhiteSpace($Unity) -or -not (Test-Path -LiteralPath $Unity)) {
    Write-Host 'Unity Editor 6000.3.31f1 was not found. Pass its path: .\Build_Android.ps1 -Unity "C:\...\Unity.exe"' -ForegroundColor Red
    exit 2
}

$editorRoot = Split-Path -Parent $Unity
$androidPlayer = Join-Path $editorRoot 'Data\PlaybackEngines\AndroidPlayer'
if (-not (Test-Path -LiteralPath $androidPlayer)) {
    Write-Host 'Android Build Support is not installed for this Unity Editor.' -ForegroundColor Red
    Write-Host 'Install it in Unity Hub: Installs -> 6000.3.31f1 -> Add modules ->' -ForegroundColor Yellow
    Write-Host '  Android Build Support (with Android SDK & NDK Tools and OpenJDK).' -ForegroundColor Yellow
    Write-Host 'Then run Build_Android.ps1 again.' -ForegroundColor Yellow
    exit 4
}

$log = Join-Path $logDir 'android-unity-build.log'
Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
Write-Host "Unity: $Unity"
Write-Host 'Starting Unity batch build for Android (IL2CPP, armv7+arm64)...'
$arguments = '-batchmode -nographics -quit -projectPath "{0}" -buildTarget Android -executeMethod Shashmaty.EditorTools.ShashmatyBuild.BuildAndroid -logFile "{1}"' -f $project, $log
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru -Wait
$code = $process.ExitCode

if ($code -ne 0) {
    Write-Host "Build failed (exit code $code)." -ForegroundColor Red
    if (Test-Path -LiteralPath $log) {
        $tail = Get-Content -LiteralPath $log -Tail 100
        if ($tail -match 'No valid Unity Editor license') {
            Write-Host 'REASON: Unity Hub is not signed in / no active Unity license.' -ForegroundColor Yellow
            Write-Host 'Sign in to Unity Hub once (free Personal plan), then run this script again.' -ForegroundColor Yellow
        } elseif ($tail -match 'Android SDK|Android NDK|OpenJDK|No Android SDK') {
            Write-Host 'REASON: Android SDK/NDK/OpenJDK tools are not configured.' -ForegroundColor Yellow
            Write-Host 'In Unity Hub add Android SDK & NDK Tools and OpenJDK to the 6000.3.31f1 installation,' -ForegroundColor Yellow
            Write-Host 'or set the SDK/NDK/JDK paths in Unity Editor > Edit > Preferences > External Tools.' -ForegroundColor Yellow
        } else {
            Write-Host 'Last lines of the Unity log:' -ForegroundColor Yellow
            $tail | ForEach-Object { Write-Host $_ }
        }
    }
    exit $code
}

$apk = Join-Path $logDir 'Android\Shashmaty.apk'
if (-not (Test-Path -LiteralPath $apk)) {
    Write-Host 'Unity exited without an error, but Build\Android\Shashmaty.apk was not found.' -ForegroundColor Red
    exit 3
}
Write-Host "Done: $apk" -ForegroundColor Green
exit 0
