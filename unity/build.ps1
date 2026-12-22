<#
Builds the Moonbase Managed APK for PICO with one command, from a clone of this repository:

    powershell -ExecutionPolicy Bypass -File unity\build.ps1

  -Install       put it on the running PICO emulator or the connected headset, and start it (needs pico-cli)
  -Server <url>  with -Install: play on this game server instead of the public one, e.g. http://192.168.1.20:3000
  -Unity <path>  the Unity.exe to use, if it is not where Unity Hub puts it
  -Development   a development build, with a readable log
To sign with your own key, set MOONBASE_KEYSTORE, MOONBASE_KEYSTORE_PASS, MOONBASE_KEY_ALIAS and MOONBASE_KEY_PASS first.
#>
param([switch]$Install, [string]$Server, [string]$Unity, [switch]$Development)
$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot; $app = 'com.moonbasemanaged.astronaut'; $apk = Join-Path $project 'Builds\MoonbaseManaged.apk'

if (-not $Unity) {
    $hub = Join-Path $env:ProgramFiles 'Unity\Hub\Editor'
    $found = @(Get-ChildItem $hub -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^6000\.(\d+)\.' -and [int]$Matches[1] -ge 3 } | Sort-Object { [int]($_.Name -replace '^6000\.(\d+)\..*', '$1') }, Name)
    if (-not $found) { throw "No Unity 6000.3 or newer in $hub. Install one with Unity Hub (see unity\README.md), or pass -Unity <path to Unity.exe>." }
    $Unity = Join-Path $found[0].FullName 'Editor\Unity.exe' # the oldest that will do: the project was written for 6000.3
}
if (-not (Test-Path $Unity)) { throw "There is no $Unity" }
if (-not (Test-Path (Join-Path (Split-Path $Unity) 'Data\PlaybackEngines\AndroidPlayer'))) { throw "This Unity has no Android support. In Unity Hub: Installs > the cog > Add modules > Android Build Support, with OpenJDK and Android SDK & NDK Tools." }
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git is needed: Unity fetches the PICO SDK with it. https://git-scm.com' }
if (Test-Path (Join-Path $project 'Temp\UnityLockfile')) { Write-Warning 'The project looks open in Unity. Close it first if the build stops at once.' }

function Invoke-Unity([string]$Step, [string[]]$More) {
    $log = Join-Path $project "Logs\$Step.log"; New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
    Write-Host "$Step ... (log: $log)"
    $list = @('-batchmode', '-quit', '-projectPath', "`"$project`"", '-buildTarget', 'Android', '-logFile', "`"$log`"") + $More
    $p = Start-Process $Unity -ArgumentList $list -PassThru -Wait
    if ($p.ExitCode -ne 0) {
        Write-Host "`n$Step failed. What the log says:" -ForegroundColor Red
        if (Test-Path $log) { Select-String -Path $log -Pattern 'error CS\d+', 'Shader error', 'Exception:', 'BuildFailedException', 'An error occurred', 'No valid Unity', 'license' | Select-Object -First 40 | ForEach-Object { $_.Line } | Select-Object -Unique }
        throw "$Step failed (exit code $($p.ExitCode)). The whole log is $log"
    }
}
Write-Host "Unity: $Unity"
Invoke-Unity 'Setup' @('-executeMethod', 'Moonbase.EditorTools.Build.Setup')
$more = @('-executeMethod', 'Moonbase.EditorTools.Build.Apk', '-apk', "`"$apk`""); if ($Development) { $more += '-development' }
Invoke-Unity 'Build' $more
if (-not (Test-Path $apk)) { throw "Unity said it worked, but there is no $apk" }
Write-Host ("Built {0} ({1:N0} MB)" -f $apk, ((Get-Item $apk).Length / 1MB)) -ForegroundColor Green

if ($Install) {
    if (-not (Get-Command pico-cli -ErrorAction SilentlyContinue)) { throw 'pico-cli is not installed: npm install -g @picoxr/pico-cli' }
    & pico-cli app install $apk -r -g; if ($LASTEXITCODE) { throw 'Could not install it. Is the emulator running, or the headset connected?' }
    if ($Server) {
        $adb = Get-Command adb -ErrorAction SilentlyContinue; if ($adb) { $adb = $adb.Source } else { $adb = Join-Path (Split-Path $Unity) 'Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe' }
        $file = Join-Path $env:TEMP 'moonbase-server.txt'; [IO.File]::WriteAllText($file, $Server)
        & $adb shell mkdir -p "/sdcard/Android/data/$app/files"; & $adb push $file "/sdcard/Android/data/$app/files/server.txt"; if ($LASTEXITCODE) { throw 'Could not tell the app which server to use.' }
    }
    & pico-cli app launch $app
}
