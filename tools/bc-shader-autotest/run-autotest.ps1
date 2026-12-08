# Added by Wubarrk on 2026-12-06 for the in-game test of the pole shader swap by region (0.11.2).
# SPDX-License-Identifier: MIT
#
# run-autotest.ps1 -Maps FOLDER -Points "name,x,z,deep|ash|none;..." [-Cfg FILE] [-Api d3d11|d3d12|vulkan] [-Only LETTERS] [-Timeout SEC] [-DistDir dist-0120] [-NoPatcher] [-With ewd] [-Keep] [-Dry]
#
# Better Continents' unattended in-game test of the pole shader swap on WINDOWS, on the pattern of Fatty's tools/fatty-autotest/run-autotest.ps1.
# The real Valheim client, WINDOWED 1280 x 720, a NEW single-player world made From Config from a COPY of the folder of maps, BepInEx 5.4.2360 +
# Better Continents (the build in -DistDir) + the BCShaderAutoTest driver, with 'Pole Shader Swap (experimental)' on.
#   -Maps    the folder of maps (heightmap.png, biomemap.png + .txt, heatmap.png ...): copied into the run, never written to
#   -Points  the places to visit, in real metres (x east, z north), each with the look its region should have
#   -Cfg     a file of extra BetterContinents.cfg lines ([section] and key = value), e.g. World Size and Heightmap Amount for the maps
#   -Api     force a graphics API (the game's default otherwise)
#   -Isles "name,x,z,radius;..."  circles whose placed locations are listed by kind (a record of what there is to do there)
#   -ExpectError TEXT  a part of an error line this run is known to cause (reported, not failed)
#   -NaturalWeather  leave the weather to the world and check each place's environment (otherwise it is forced clear for the pictures)
#
# IT IS ONE HEAVY JOB (a game client): one at a time on this machine, through heavy.ps1:
#     & "$env:USERPROFILE\valheim-testbed\heavy.ps1" 12G bc-shader-client powershell -NoProfile -ExecutionPolicy Bypass -File tools\bc-shader-autotest\run-autotest.ps1 -Maps ... -Points ...
#
# What it never touches:
#   - the Steam install: the client is MIRRORED to %USERPROFILE%\valheim-testbed\autotest-bettercontinents\client-game, and BepInEx (winhttp.dll) goes only there;
#   - any Gale profile, any real save: the driver sends every character and world to <run>\saves (Utils.SetSaveDataPath) and refuses to run otherwise;
#   - the game's settings in the registry (HKCU\Software\IronGate): exported before and put back after, then compared;
#   - checked independently: every file under AppData\LocalLow\IronGate and Steam's userdata\*\892970 is hashed before and after.
# The pole shader cache (BepInEx\cache\BetterContinents\poleshaders in the private game copy) is KEPT between runs unless -FreshCache: the first run makes the copies.
#
# Exit: 0 PASS, 1 FAIL, 2 setup error (nothing run), 3 not safe to start, 4 NOT ASSESSED (did not finish, or checks skipped).
param([Parameter(Mandatory = $true)][string]$Maps, [Parameter(Mandatory = $true)][string]$Points, [string]$Cfg = "", [string]$Api = "", [string]$Only = "",
      [int]$Timeout = 2400, [string]$DistDir = "dist-0120", [switch]$NoPatcher, [string]$With = "", [switch]$NaturalWeather, [string]$ExpectError = "", [string]$Isles = "", [switch]$FreshCache, [switch]$Keep, [switch]$Dry)
$ErrorActionPreference = "Stop"

$Here = $PSScriptRoot
$Mod = (Resolve-Path "$Here\..\..").Path
$LT = (Resolve-Path "$Mod\..\libs-Tools").Path
$BepZip = "$LT\denikson-BepInExPack_Valheim-5.4.2360.zip"
$SteamClient = "C:\Program Files (x86)\Steam\steamapps\common\Valheim"
$Base = "$env:USERPROFILE\valheim-testbed\autotest-bettercontinents"
$ClientGame = "$Base\client-game"
$Pack = "$Base\pack"
$CacheKeep = "$Base\poleshader-cache"
$ModDll = "$Mod\$DistDir\plugins\BetterContinents.dll"
$DriverDll = "$Here\bin\BCShaderAutoTest.dll"
# 0.12.0: the preloader patcher is installed as a mod manager installs it (its early claim on the pole fixes then runs in a real preloader); -NoPatcher leaves it out.
# -With ewd adds the real Expand World Data 1.86.0, whose copies of the fixes Better Continents must hold.
$PatcherDll = "$Mod\$DistDir\patchers\BetterContinents.Compat.dll"
$EwdDll = "$LT\1.0\thirdparty\expand-world-2026-12-07\ExpandWorldData-1.86.0.dll"
# Expand World Data needs YamlDotNet 16 (its Thunderstore dependency): without it the plugin does not start, and nothing of it is tested (found by the server smoke).
$YamlDll = "$LT\1.0\thirdparty\expand-world-2026-12-07\YamlDotNet-16-from-BloodFury-Admin.dll"
$withEwd = $With -match "ewd"
$Version = [regex]::Match((Get-Content "$Mod\Mod.Info.cs" -Raw), 'Version = "([^"]+)"').Groups[1].Value
$Ts = Get-Date -Format yyyyMMdd-HHmmss
$Run = "$Base\runs\$Ts"
$Results = "$Run\results-rig.txt"

function Log($text) { $line = "[rig $(Get-Date -Format HH:mm:ss)] $text"; Write-Output $line; Add-Content "$Run\rig.log" $line -Encoding utf8 }
function Check($id, $what, [bool]$ok, $why = "") {
    $line = if ($ok) { "PASS`trig`t$id $what`t" } else { "FAIL`trig`t$id $what`t$why" }
    Write-Output ($line -replace "`t", "  "); Add-Content $Results $line -Encoding utf8
}

# ---- preflight (nothing changes before these pass) ------------------------------------------------------------------------------------------------
$need = @($BepZip, "$SteamClient\valheim.exe", $DriverDll, $ModDll)
if (-not $NoPatcher) { $need += $PatcherDll }
if ($withEwd) { $need += $EwdDll; $need += $YamlDll }
if ($Cfg) { $need += $Cfg }
foreach ($f in $need) { if (-not (Test-Path $f)) { Write-Output "missing $f"; exit 2 } }
if (-not (Test-Path $Maps -PathType Container)) { Write-Output "missing the folder of maps $Maps"; exit 2 }
if ($Api -and $Api -notin @("d3d11", "d3d12", "vulkan")) { Write-Output "-Api is d3d11, d3d12 or vulkan"; exit 2 }
$newer = @(Get-ChildItem $Mod -Include *.cs -File -Recurse -Depth 2 | Where-Object { $_.FullName -notmatch '\\(tools|bin|obj|HexiumDist|share|dist[^\\]*|results|hexdist|unity|patcher|docs)\\' -and $_.LastWriteTime -gt (Get-Item $ModDll).LastWriteTime })
if ($newer.Count -gt 0) { Write-Output "the mod source is newer than $ModDll ($($newer[0].Name)): rebuild first"; exit 2 }
$newerDrv = @(Get-ChildItem "$Here\src" -Filter *.cs -File | Where-Object { $_.LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime })
if ($newerDrv.Count -gt 0) { Write-Output "the driver source is newer than $DriverDll ($($newerDrv[0].Name)): rebuild first"; exit 2 }
if ((Get-Item $ModDll).LastWriteTime -gt (Get-Item $DriverDll).LastWriteTime) { Write-Output "the mod's DLL is newer than the driver built against it: rebuild the driver"; exit 2 }
if (-not (Get-Process steam -ErrorAction SilentlyContinue)) { Write-Output "REFUSING: Steam is not running (the game cannot start SteamAPI without it)"; exit 3 }
$foreign = @(Get-Process valheim, valheim_server -ErrorAction SilentlyContinue)
if ($foreign.Count -gt 0) { Write-Output "REFUSING: a Valheim client or server is already running (pid $($foreign.Id -join ', ')): the owner may be playing, or another job is running"; exit 3 }
$freeMb = [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1024)
if ($freeMb -lt 8000) { Write-Output "REFUSING: only $freeMb MB of RAM free (the client with a big world needs several GB, plus room for the desktop)"; exit 3 }
Write-Output "Better Continents $Version ($ModDll, sha256 $((Get-FileHash $ModDll).Hash.Substring(0,12))), driver $((Get-FileHash $DriverDll).Hash.Substring(0,12)), maps $Maps, api $(if ($Api) { $Api } else { 'default' }), timeout $Timeout s, $freeMb MB free"
if ($Dry) { exit 0 }

New-Item -ItemType Directory -Force $Run, "$Run\saves", "$Run\maps" | Out-Null
New-Item -ItemType File -Force $Results | Out-Null
Log "run $Ts"

# ---- private game copy, BepInEx, the mod, the maps ------------------------------------------------------------------------------------------------
Log "mirroring the client into $ClientGame (first time: a few GB; afterwards only what changed)"
$cacheDir = "$ClientGame\BepInEx\cache\BetterContinents\poleshaders"
if ((Test-Path $cacheDir) -and -not $FreshCache) {
    New-Item -ItemType Directory -Force $CacheKeep | Out-Null
    robocopy $cacheDir $CacheKeep /MIR /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
}
robocopy $SteamClient $ClientGame /MIR /XD BepInEx /XF winhttp.dll doorstop_config.ini /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Log "copying the client failed (robocopy $LASTEXITCODE)"; exit 2 }
if (-not (Test-Path "$Pack\BepInExPack_Valheim")) { Expand-Archive $BepZip $Pack -Force }
$bp = "$Pack\BepInExPack_Valheim"
Copy-Item "$bp\winhttp.dll", "$bp\doorstop_config.ini" $ClientGame -Force
if (Test-Path "$ClientGame\BepInEx") { Remove-Item "$ClientGame\BepInEx" -Recurse -Force }
New-Item -ItemType Directory -Force "$ClientGame\BepInEx\config", "$ClientGame\BepInEx\plugins\Wubarrk-BetterContinents", "$ClientGame\BepInEx\plugins\BCShaderAutoTest" | Out-Null
Copy-Item "$bp\BepInEx\core" "$ClientGame\BepInEx\" -Recurse -Force
Copy-Item "$bp\BepInEx\config\BepInEx.cfg" "$ClientGame\BepInEx\config\" -Force
Copy-Item $ModDll "$ClientGame\BepInEx\plugins\Wubarrk-BetterContinents\" -Force
$pdb = [IO.Path]::ChangeExtension($ModDll, ".pdb")
if (Test-Path $pdb) { Copy-Item $pdb "$ClientGame\BepInEx\plugins\Wubarrk-BetterContinents\" -Force }
if (-not $NoPatcher) { New-Item -ItemType Directory -Force "$ClientGame\BepInEx\patchers\Wubarrk-BetterContinents" | Out-Null; Copy-Item $PatcherDll "$ClientGame\BepInEx\patchers\Wubarrk-BetterContinents\" -Force; Log "the preloader patcher is installed" }
if ($withEwd) { New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\JereKuusela-Expand_World_Data" | Out-Null; Copy-Item $EwdDll "$ClientGame\BepInEx\plugins\JereKuusela-Expand_World_Data\ExpandWorldData.dll" -Force; New-Item -ItemType Directory -Force "$ClientGame\BepInEx\plugins\ValheimModding-YamlDotNet" | Out-Null; Copy-Item $YamlDll "$ClientGame\BepInEx\plugins\ValheimModding-YamlDotNet\YamlDotNet.dll" -Force; Log "Expand World Data 1.86.0 is installed beside it, with the YamlDotNet 16 it needs" }
Copy-Item $DriverDll "$ClientGame\BepInEx\plugins\BCShaderAutoTest\" -Force
if ((Test-Path $CacheKeep) -and -not $FreshCache) {
    New-Item -ItemType Directory -Force $cacheDir | Out-Null
    robocopy $CacheKeep $cacheDir /E /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
    Log "pole shader cache kept from the last run: $(@(Get-ChildItem $cacheDir -File).Count) file(s)"
} else { Log "pole shader cache: empty (the one-time patch will run)" }
$cfgLines = @("[13 BetterContinents.BiomeUpgrade]", "Pole Shader Swap (experimental) = true", "Pole Shader Regions = true", "")
if ($Cfg) { $cfgLines += Get-Content $Cfg }
Set-Content "$ClientGame\BepInEx\config\BetterContinents.cfg" $cfgLines -Encoding ascii
Copy-Item "$ClientGame\BepInEx\config\BetterContinents.cfg" "$Run\BetterContinents.cfg.before"
robocopy $Maps "$Run\maps" /E /R:2 /W:5 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Log "copying the maps failed (robocopy $LASTEXITCODE)"; exit 2 }
Log "maps copied: $((Get-ChildItem "$Run\maps" -File | ForEach-Object { $_.Name }) -join ', ')"
Get-ChildItem "$ClientGame\BepInEx\plugins" -Recurse -Filter *.dll | Get-FileHash | ForEach-Object { "$($_.Hash)  $($_.Path)" } | Set-Content "$Run\dll.sha256"

# ---- safety baseline: the real game data and the registry -----------------------------------------------------------------------------------------
$RealData = @("$env:USERPROFILE\AppData\LocalLow\IronGate") + @(Get-ChildItem "C:\Program Files (x86)\Steam\userdata" -Directory -ErrorAction SilentlyContinue | ForEach-Object { "$($_.FullName)\892970" } | Where-Object { Test-Path $_ })
function Hash-Real { $rows = foreach ($d in $RealData) { if (Test-Path $d) { Get-ChildItem $d -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object { "$((Get-FileHash $_.FullName -ErrorAction SilentlyContinue).Hash)  $($_.FullName)" } } }; @($rows | Sort-Object) }
$realBefore = Hash-Real
$realBefore | Set-Content "$Run\real-data-before.txt"
$RegKey = "HKCU\Software\IronGate"
$hadReg = $false
cmd /c "reg query `"$RegKey`" >nul 2>&1"
if ($LASTEXITCODE -eq 0) { cmd /c "reg export `"$RegKey`" `"$Run\registry-before.reg`" /y >nul 2>&1"; $hadReg = $true }
Log "safety baseline: $($realBefore.Count) real game-data file(s) hashed in $($RealData.Count) folder(s); registry $RegKey $(if ($hadReg) { 'exported' } else { 'absent' })"

# ---- the run --------------------------------------------------------------------------------------------------------------------------------------
$envNames = "SteamAppId", "BCSA_OUT", "BCSA_TIMEOUT", "BCSA_ONLY", "BCSA_SAVEDIR", "BCSA_MAPS", "BCSA_POINTS", "BCSA_VERSION", "BCSA_WEATHER", "BCSA_EXPECT_ERROR", "BCSA_ISLES", "BCSA_PATCHER", "BCSA_WITH"
$client = $null; $finished = $false
try {
    $env:SteamAppId = "892970"
    $env:BCSA_OUT = $Run
    $env:BCSA_TIMEOUT = "$Timeout"
    $env:BCSA_ONLY = $Only
    $env:BCSA_SAVEDIR = "$Run\saves"
    $env:BCSA_MAPS = "$Run\maps"
    $env:BCSA_POINTS = $Points
    $env:BCSA_VERSION = "$Version"
    $env:BCSA_WEATHER = $(if ($NaturalWeather) { "natural" } else { "" })
    $env:BCSA_EXPECT_ERROR = $ExpectError
    $env:BCSA_ISLES = $Isles
    $env:BCSA_PATCHER = $(if ($NoPatcher) { "0" } else { "1" })
    $env:BCSA_WITH = $With
    $cliArgs = @("--doorstop-enabled", "true", "--doorstop-target-assembly", "`"$ClientGame\BepInEx\core\BepInEx.Preloader.dll`"",
        "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720", "-logFile", "`"$Run\Player.log`"")
    if ($Api) { $cliArgs += "-force-$Api" }
    $client = Start-Process "$ClientGame\valheim.exe" -ArgumentList $cliArgs -WorkingDirectory $ClientGame -PassThru
    Log "started the client (pid $($client.Id)); waiting for $Run\done.txt (up to $($Timeout + 180) s)"
    $t0 = Get-Date
    $doneAt = $null
    while (-not $client.HasExited -and ((Get-Date) - $t0).TotalSeconds -lt ($Timeout + 180)) {
        if (-not $doneAt -and (Test-Path "$Run\done.txt")) { $doneAt = Get-Date; $finished = $true; Log "results written after $([int]((Get-Date) - $t0).TotalSeconds) s; letting the game quit" }
        if ($doneAt -and ((Get-Date) - $doneAt).TotalSeconds -gt 120) { Log "the game did not quit 120 s after its results: stopping it"; break }
        Start-Sleep -Seconds 2
    }
    if (-not $finished -and (Test-Path "$Run\done.txt")) { $finished = $true }
    if (-not $client.HasExited) {
        if (-not $doneAt) { Log "no results after $($Timeout + 180) s: stopping the game" }
        $client.CloseMainWindow() | Out-Null
        if (-not $client.WaitForExit(20000)) { $client.Kill(); $client.WaitForExit(10000) | Out-Null }
    }
    Log "the client exited"
}
finally {
    $ErrorActionPreference = "Continue"
    if ($client -and -not $client.HasExited) { $client.Kill() }
    foreach ($v in $envNames) { Remove-Item "Env:\$v" -ErrorAction SilentlyContinue }
    Copy-Item "$ClientGame\BepInEx\LogOutput.log" "$Run\LogOutput.log" -ErrorAction SilentlyContinue
    if (Test-Path $cacheDir) { (Get-ChildItem $cacheDir -File | ForEach-Object { "$($_.Length)`t$($_.Name)" }) | Set-Content "$Run\poleshader-cache.txt" }
    if ($hadReg) {
        cmd /c "reg export `"$RegKey`" `"$Run\registry-after-run.reg`" /y >nul 2>&1"
        $changed = [bool](Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-after-run.reg" -ErrorAction SilentlyContinue))
        cmd /c "reg delete `"$RegKey`" /f >nul 2>&1"
        cmd /c "reg import `"$Run\registry-before.reg`" >nul 2>&1"
        cmd /c "reg export `"$RegKey`" `"$Run\registry-restored.reg`" /y >nul 2>&1"
        $same = -not (Compare-Object (Get-Content "$Run\registry-before.reg") (Get-Content "$Run\registry-restored.reg"))
        Check "R92-registry" "the game's registry settings ($RegKey) are exactly as before ($(if ($changed) { 'the run wrote to them; put back from the export' } else { 'untouched' }))" $same "the restored export differs; see $Run\registry-*.reg"
    } else {
        $exists = $false; cmd /c "reg query `"$RegKey`" >nul 2>&1"; if ($LASTEXITCODE -eq 0) { $exists = $true; cmd /c "reg export `"$RegKey`" `"$Run\registry-created.reg`" /y >nul 2>&1"; cmd /c "reg delete `"$RegKey`" /f >nul 2>&1" }
        Check "R92-registry" "the game's registry settings ($RegKey) did not exist before and do not now$(if ($exists) { ' (the run created them; removed)' })" $true
    }
    $realAfter = Hash-Real
    $realAfter | Set-Content "$Run\real-data-after.txt"
    $diff = @(Compare-Object $realBefore $realAfter | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
    Check "R90-real-data" "the real game data ($($realBefore.Count) file(s) under AppData\LocalLow\IronGate and Steam Cloud's 892970) is byte-identical before and after" ($diff.Count -eq 0) ("SAFETY VIOLATION: " + (($diff | Select-Object -First 5) -join " | "))
}

# ---- report ---------------------------------------------------------------------------------------------------------------------------------------
$errs = @(Select-String -Path "$Run\LogOutput.log" -Pattern "\[(Error|Fatal)|Exception" -ErrorAction SilentlyContinue | Where-Object { $_.Line -notmatch "RESULT" -and (-not $ExpectError -or $_.Line -notmatch [regex]::Escape($ExpectError)) } | ForEach-Object { $_.Line })
if (-not $Keep) { Remove-Item "$Run\saves" -Recurse -Force -ErrorAction SilentlyContinue }
$rows = @()
if (Test-Path "$Run\results.tsv") { $rows += @(Get-Content "$Run\results.tsv" -Encoding utf8 | Select-Object -Skip 1) }
$rows += @(Get-Content $Results -Encoding utf8)
$p = @($rows | Where-Object { $_ -match "^PASS`t" }).Count
$f = @($rows | Where-Object { $_ -match "^FAIL`t" }).Count
$w = @($rows | Where-Object { $_ -match "^WARN`t" }).Count
$s = @($rows | Where-Object { $_ -match "^SKIP`t" -and $_ -notmatch "not selected" }).Count
$why = ""
if (-not $finished) { $why = "no done.txt: the run never finished" }
elseif ((Get-Content "$Run\done.txt" -Raw) -match "overall timeout|safety refusal") { $why = (Get-Content "$Run\done.txt" -Raw).Trim() }
elseif ($p + $f -eq 0) { $why = "0 checks reported a result" }
elseif ($s -gt 0) { $why = "$s check(s) were skipped" }
Write-Output ""
Write-Output "==== results ($Run\results.txt)"
if (Test-Path "$Run\results.txt") { Get-Content "$Run\results.txt" -Encoding utf8 }
Get-Content $Results -Encoding utf8 | ForEach-Object { $_ -replace "`t", "  " }
Write-Output ""
Write-Output "==== $($errs.Count) error line(s) in LogOutput.log"
$errs | Select-Object -First 30
$verdict = if ($f -gt 0) { "FAIL" } elseif ($why) { "NOT ASSESSED" } else { "PASS" }
Write-Output ""
Write-Output "==== VERDICT: $verdict  ($p pass, $f fail, $w warn, $s skipped of $($p + $f + $s) checks; $($errs.Count) error lines)"
if ($why) { Write-Output "     not assessed because: $why" }
Write-Output "screenshots: $Run\img"
Write-Output "all output: $Run"
Add-Content "$Run\results.txt" "VERDICT: $verdict" -Encoding utf8
exit $(if ($f -gt 0) { 1 } elseif ($why) { 4 } else { 0 })
