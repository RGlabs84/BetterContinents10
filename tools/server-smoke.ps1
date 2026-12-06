# Added by Wubarrk on 2026-12-06 for the release gate of 0.11.2.
# SPDX-License-Identifier: MIT
#
# server-smoke.ps1 [-World FOLDER] [-Wait seconds] [-DistDir dist-0112] : headless dedicated-server smoke test for Better Continents on WINDOWS.
# Ported from TortalPortal's tools/server-smoke.ps1: an isolated server copy, the winhttp doorstop pointed at a throwaway profile, never the Steam install.
#
# ALWAYS through the machine's gate, from the mod folder:
#   powershell -NoProfile -ExecutionPolicy Bypass -File $env:USERPROFILE\valheim-testbed\heavy.ps1 6G bc-server powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\server-smoke.ps1 [-World <folder>]
#
# Boots the server with BepInEx 5.4.2360 + the built plugin in a fresh profile on a COPY of a Better Continents world that a client made (-World: a folder
# worlds_local\<name> of a run of tools\bc-shader-autotest; by default the newest run's), waits for the world, lets it settle 30 s and stops it (a hidden
# Windows server cannot be sent Ctrl+C, so it is killed: the shutdown save is not checked). A dedicated server cannot make a Better Continents world by itself
# (the game's World.GetCreateWorld never raises Better Continents' "world being created" flag: seen 2026-12-06, the world came out without settings), which is
# why the world is a client's.
# Checks: the plugin loaded at its version; the world is a Better Continents world laid out to its size, with the locations' windows scaled; the pole shader swap
# (switched ON in the profile on purpose) is skipped on a machine without a screen; the world is loaded and the server is up; no error line naming Better Continents other than
# -ExpectError; the registry untouched.
# Exit 0 PASS, 1 FAIL, 4 NOT ASSESSED, 2/3 could not run.
param([string]$World = '', [int]$Wait = 600, [string]$DistDir = 'dist-0112', [string]$ExpectError = '')
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path "$PSScriptRoot\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$Steam = 'C:\Program Files (x86)\Steam\steamapps\common\Valheim dedicated server'
$Base = "$env:USERPROFILE\valheim-testbed\autotest-bettercontinents"
$Game = "$Base\server-game"
$Pack = "$Base\pack\BepInExPack_Valheim"
$Dll = "$Mod\$DistDir\plugins\BetterContinents.dll"
$Version = [regex]::Match((Get-Content "$Mod\Mod.Info.cs" -Raw), 'Version = "([^"]+)"').Groups[1].Value
$Out = "$Base\server-" + (Get-Date -Format 'yyyyMMdd-HHmmss')

foreach ($f in @($Dll, "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip", "$Steam\valheim_server.exe")) { if (-not (Test-Path $f)) { Write-Output "smoke: missing $f"; exit 2 } }
if (-not $World) { $World = Get-ChildItem "$Base\runs\*\saves\worlds_local\*" -Directory -ErrorAction SilentlyContinue | Where-Object { Test-Path "$($_.FullName)\BetterContinents" } | Sort-Object FullName | Select-Object -Last 1 -ExpandProperty FullName }
if (-not $World -or -not (Test-Path "$World\BetterContinents")) { Write-Output "smoke: no Better Continents world to load (-World: a folder worlds_local\<name> holding a BetterContinents file; run tools\bc-shader-autotest first)"; exit 2 }
$WorldName = Split-Path $World -Leaf
if (@(Get-Process valheim_server -ErrorAction SilentlyContinue).Count -gt 0) { Write-Output 'smoke: a valheim_server is already running: not starting'; exit 3 }
$newer = @(Get-ChildItem $Mod -Include *.cs -File -Recurse -Depth 2 | Where-Object { $_.FullName -notmatch '\\(tools|bin|obj|HexiumDist|share|dist[^\\]*|results|hexdist|unity|patcher|docs)\\' -and $_.LastWriteTime -gt (Get-Item $Dll).LastWriteTime })

New-Item -ItemType Directory -Force $Out, "$Out\saves\worlds_local\$WorldName" | Out-Null
robocopy $Steam $Game /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Output "smoke: copying the server failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path $Pack)) { Expand-Archive "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip" (Split-Path $Pack) -Force }
Copy-Item "$Pack\winhttp.dll", "$Pack\doorstop_config.ini" $Game -Force
robocopy $World "$Out\saves\worlds_local\$WorldName" /E /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Write-Output "smoke: copying the world failed (robocopy $LASTEXITCODE)"; exit 2 }

$Prof = "$Out\profile"
foreach ($d in 'BepInEx\plugins\Wubarrk-BetterContinents', 'BepInEx\patchers', 'BepInEx\config') { New-Item -ItemType Directory -Force "$Prof\$d" | Out-Null }
Copy-Item "$Pack\BepInEx\core" "$Prof\BepInEx\" -Recurse
Copy-Item "$Pack\BepInEx\config\BepInEx.cfg" "$Prof\BepInEx\config\"
Copy-Item $Dll "$Prof\BepInEx\plugins\Wubarrk-BetterContinents\"
$cfgLines = @('[13 BetterContinents.BiomeUpgrade]', 'Pole Shader Swap (experimental) = true', 'Pole Shader Regions = true', '')
Set-Content "$Prof\BepInEx\config\BetterContinents.cfg" $cfgLines -Encoding ascii

$RegKey = 'HKCU\Software\IronGate'
cmd /c "reg export `"$RegKey`" `"$Out\registry-before.reg`" /y >nul 2>&1"
$used = @(Get-NetUDPEndpoint -ErrorAction SilentlyContinue | ForEach-Object LocalPort)
$Port = @(2564, 2566, 2568, 2570) | Where-Object { $used -notcontains $_ -and $used -notcontains ($_ + 1) } | Select-Object -First 1
if (-not $Port) { Write-Output 'smoke: ports 2564-2571 are all in use'; exit 3 }
"date $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); DLL sha256 $((Get-FileHash $Dll).Hash.ToLower()); port $Port; world copied from $World" | Set-Content "$Out\run.txt"

$env:SteamAppId = '892970'
$p = Start-Process -FilePath "$Game\valheim_server.exe" -WorkingDirectory $Game -PassThru -WindowStyle Hidden -ArgumentList @(
  '--doorstop-enabled', 'true', '--doorstop-target-assembly', "`"$Prof\BepInEx\core\BepInEx.Preloader.dll`"",
  '-nographics', '-batchmode', '-name', 'BCSmoke', '-port', "$Port", '-world', $WorldName, '-password', 'bcsmoke12345',
  '-public', '0', '-savedir', "`"$Out\saves`"", '-logFile', "`"$Out\console.log`"")
Write-Output "smoke: server pid $($p.Id), port $Port, waiting up to ${Wait}s"
$ready = $false; $t0 = Get-Date
while (-not $p.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt $Wait) {
  Start-Sleep -Seconds 5
  if (Select-String -Path "$Out\console.log" -Pattern 'Game server connected' -Quiet -ErrorAction SilentlyContinue) {
    $ready = $true; Write-Output "smoke: the world is loaded after ~$([int]((Get-Date) - $t0).TotalSeconds) s; letting the server settle 30 s"; Start-Sleep -Seconds 30; break
  }
}
$exitedEarly = $p.HasExited
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force; Start-Sleep -Seconds 3 }
Remove-Item Env:\SteamAppId -ErrorAction SilentlyContinue
cmd /c "reg export `"$RegKey`" `"$Out\registry-after.reg`" /y >nul 2>&1"
$regDiff = @(Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-after.reg") | ForEach-Object { $_.InputObject })
$regKeys = @($regDiff | Where-Object { $_ -match '^"' } | ForEach-Object { ($_ -split '=')[0].Trim('"') } | Sort-Object -Unique)
$regForeign = @($regKeys | Where-Object { $_ -notmatch '^(unity\.player_session|unity_connect\.)' })
if ($regDiff.Count -gt 0) { cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"; cmd /c "reg import `"$Out\registry-before.reg`" >nul 2>&1" }
cmd /c "reg export `"$RegKey`" `"$Out\registry-restored.reg`" /y >nul 2>&1"
$regRestored = -not (Compare-Object (Get-Content "$Out\registry-before.reg") (Get-Content "$Out\registry-restored.reg"))

$log = "$Prof\BepInEx\LogOutput.log"
$L = if (Test-Path $log) { Get-Content $log -Encoding utf8 } else { @() }
Copy-Item $log "$Out\LogOutput.log" -ErrorAction SilentlyContinue
$allErrs = @($L | Where-Object { $_ -match '\[(Error|Fatal)|Exception|NullReference' })
$expected = @($allErrs | Where-Object { $ExpectError -and $_ -match [regex]::Escape($ExpectError) })
$errs = @($allErrs | Where-Object { $_ -match 'BetterContinents|Better Continents|Pole shader' -and -not ($ExpectError -and $_ -match [regex]::Escape($ExpectError)) })
Write-Output "==== $($allErrs.Count) error / exception line(s): $($errs.Count) naming Better Continents, $($expected.Count) expected"
$allErrs | Group-Object | ForEach-Object { "  $($_.Count)x $($_.Name.Substring(0, [Math]::Min(220, $_.Name.Length)))" } | Select-Object -First 12

$loaded = @($L | Where-Object { $_ -match "Loading \[Better Continents $([regex]::Escape($Version))\]" }).Count
$layout = @($L | Where-Object { $_ -match 'The world is laid out to its size' }) | Select-Object -First 1
$scaled = [bool]($layout -match 'their distances from the centre are x')
$noGfx = @($L | Where-Object { $_ -match 'Pole shader swap: no graphics device \(dedicated server\); skipped' }).Count
$patching = @($L | Where-Object { $_ -match 'Pole shader swap: (patching|made|the copy of)' }).Count
$regionsLine = @($L | Where-Object { $_ -match 'Pole shader regions: this world' }).Count
$usesBC = @($L | Where-Object { $_ -match '\[BetterContinents\] Version \d+' }).Count
$placed = @(Select-String -Path "$Out\console.log" -Pattern 'Game server connected' -ErrorAction SilentlyContinue).Count

$why = ''
if (-not (Test-Path $log)) { $why = 'no BepInEx log: BepInEx never started' }
elseif ($exitedEarly) { $why = 'the server exited by itself before it was stopped' }
elseif (-not $ready) { $why = "the world was not loaded within ${Wait}s" }
$checks = @(
  @("plugin $Version loaded on the dedicated server", ($loaded -eq 1)),
  @("the server reads the world's Better Continents settings ($usesBC 'Version' line(s) of the settings' printout; world $WorldName)", ($usesBC -ge 1)),
  @("the world is laid out to its size: $layout", [bool]$layout),
  @('the locations'' distance windows are scaled to the world (no Expand World Data here)', $scaled),
  @("the pole shader swap, switched on in the profile, is skipped without a screen ($noGfx 'no graphics device' line(s), $patching patch or load line(s))", ($noGfx -ge 1 -and $patching -eq 0)),
  @("the world's regions are recognised on the server too ($regionsLine line(s))", ($regionsLine -ge 1)),
  @("the world is loaded and the server is up ($placed 'Game server connected' line(s))", ($placed -ge 1)),
  @("0 error / exception lines naming Better Continents ($($errs.Count); $($expected.Count) expected; $($allErrs.Count - $errs.Count - $expected.Count) other)", ($errs.Count -eq 0)),
  @("registry $RegKey exactly as before ($(if ($regKeys.Count) { "the run wrote $($regKeys -join ', '); put back" } else { 'untouched' }))", $regRestored),
  @("registry: no player setting written ($(if ($regForeign.Count) { $regForeign -join ', ' } else { 'only Unity session bookkeeping' }))", ($regForeign.Count -eq 0))
)
$nf = 0
foreach ($c in $checks) { if (-not $c[1]) { $nf++ }; Write-Output ("{0}  {1}" -f $(if ($c[1]) { 'PASS' } else { 'FAIL' }), $c[0]) }
$v = if ($nf -gt 0) { 'FAIL' } elseif ($why) { 'NOT ASSESSED' } else { 'PASS' }
Write-Output "==== VERDICT: $v  ($nf failed of $($checks.Count) checks; ready=$ready)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output '     note: the shutdown save is not checked on Windows (the hidden server is killed)'
if ($newer.Count) { Write-Output "     WARNING: source is newer than the tested DLL (e.g. $(@($newer)[0].Name))" }
Write-Output "all output: $Out"
exit $(switch ($v) { 'PASS' { 0 } 'FAIL' { 1 } default { 4 } })
