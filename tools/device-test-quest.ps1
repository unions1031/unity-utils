# Quest 기기 시험: APK 빌드 → 설치 → 실행 → 결과 로그("[DeviceTest]") 표시
param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.85f1\Editor\Unity.exe',
    [switch]$SkipBuild,
    [int]$WatchSeconds = 180
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8  # adb 로그의 한글
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $repoRoot 'examples/UnityUtilsDev'
$apk = Join-Path $project 'Builds/Quest/UnityUtilsDeviceTest.apk'
$package = 'com.example.unityutils.devicetest'
$adb = Join-Path (Split-Path $Unity) 'Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
if (-not (Test-Path $adb)) { $adb = 'adb' }

# 1. 기기 확인
$devices = & $adb devices | Select-String -Pattern "`tdevice$"
if (-not $devices) {
    Write-Host 'Quest가 보이지 않습니다. USB로 연결하고 헤드셋 안에서 "USB 디버깅 허용"을 누른 뒤 다시 실행하세요.' -ForegroundColor Yellow
    exit 1
}

# 2. 빌드(장면이 없으면 먼저 만듦)
if (-not $SkipBuild) {
    Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Unity } | ForEach-Object {
        Write-Host 'Unity 편집기가 이 프로젝트를 열고 있으면 빌드가 실패합니다. 편집기를 닫고 다시 실행하세요.' -ForegroundColor Yellow
    }
    $log = Join-Path $project 'Builds/quest-build.log'
    New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
    Write-Host 'APK 빌드 중(몇 분 걸립니다)...'
    $p = Start-Process -FilePath $Unity -Wait -PassThru -ArgumentList @(
        '-batchmode', '-nographics', '-quit', '-projectPath', "`"$project`"", '-buildTarget', 'Android',
        '-executeMethod', 'UnityUtils.DeviceTests.Editor.DeviceTestSetup.BuildQuest', '-logFile', "`"$log`"")
    if ($p.ExitCode -ne 0 -or -not (Test-Path $apk)) {
        Write-Host "빌드 실패. 로그: $log" -ForegroundColor Red
        exit 1
    }
}

# 3. 설치·실행
Write-Host '설치 중...'
& $adb install -r $apk
if ($LASTEXITCODE -ne 0) { Write-Host '설치 실패' -ForegroundColor Red; exit 1 }
& $adb logcat -c
& $adb shell monkey -p $package -c android.intent.category.LAUNCHER 1 | Out-Null
Write-Host '헤드셋을 쓰고 패널의 큰 버튼을 컨트롤러 레이로 눌러 주세요. 결과가 아래에 나옵니다(Ctrl+C로 끝냄).' -ForegroundColor Cyan

# 4. 결과 보기
$job = Start-Job -ScriptBlock { param($a) [Console]::OutputEncoding = [Text.Encoding]::UTF8; & $a logcat -s Unity:V } -ArgumentList $adb
$end = (Get-Date).AddSeconds($WatchSeconds)
try {
    while ((Get-Date) -lt $end) {
        Receive-Job $job | Where-Object { $_ -match '\[DeviceTest\]' } | ForEach-Object {
            $_ -replace '^.*\[DeviceTest\]', '[DeviceTest]'
        }
        Start-Sleep -Milliseconds 500
    }
}
finally {
    Stop-Job $job; Remove-Job $job
}
