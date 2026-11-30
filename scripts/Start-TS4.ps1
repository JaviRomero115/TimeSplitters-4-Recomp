param(
    [Parameter(Mandatory=$true)][string]$Elf,
    [Parameter(Mandatory=$true)][string]$Game,
    [Parameter(Mandatory=$true)][string]$Firmware,
    [Parameter(Mandatory=$true)][string]$Patch,
    [Parameter(Mandatory=$true)][string]$StateRoot,
    [switch]$Isolated,
    [switch]$TestReturnToMenu,
    [switch]$TestRestartMatch,
    [ValidateRange(0,30)][int]$MenuWaitSeconds=0,
    [switch]$ValidateOnly
)

$ErrorActionPreference='Stop'
if ($TestReturnToMenu -and !$Isolated) { throw 'La prueba de vuelta al menú requiere -Isolated.' }
if ($TestRestartMatch -and (!$Isolated -or $TestReturnToMenu)) { throw 'Restart validation requires -Isolated and cannot be combined with -TestReturnToMenu.' }
$env:PSModulePath="$PSHOME\Modules;$env:PSModulePath"
$seconds=if ($Isolated) {95} else {$null}
$elf=[IO.Path]::GetFullPath($Elf)
$sourceGame=[IO.Path]::GetFullPath($Game)
$patch=[IO.Path]::GetFullPath($Patch)
$firmware=[IO.Path]::GetFullPath($Firmware)
$stateRoot=[IO.Path]::GetFullPath($StateRoot)
$exe=Join-Path $PSScriptRoot 'TimeSplitters4-Game.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) {
    $exe=Join-Path $PSScriptRoot 'MyGameRecomp.exe'
}
$sha=[Security.Cryptography.SHA256]::Create()
try { $viewKey=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($sourceGame+'|'+$patch))).Replace('-','').Substring(0,16) }
finally { $sha.Dispose() }
$game=Join-Path $stateRoot ('game-view-'+$viewKey)
$workDir=Join-Path $game 'USRDIR'
New-Item -ItemType Directory -Path $workDir -Force | Out-Null
$pakTarget=Join-Path $sourceGame 'USRDIR/pak'
if (!(Test-Path -LiteralPath $pakTarget -PathType Container)) { throw 'Falta la carpeta pak de tu copia de la demo.' }
$pakLink=Join-Path $workDir 'pak'
if (!(Test-Path -LiteralPath $pakLink)) {
    New-Item -ItemType Junction -Path $pakLink -Target $pakTarget | Out-Null
}
$data=Join-Path $stateRoot 'game-data'
New-Item -ItemType Directory -Path $data -Force | Out-Null
$saveLink=Join-Path $workDir 'gamedata'
if (!(Test-Path -LiteralPath $saveLink)) {
    New-Item -ItemType Junction -Path $saveLink -Target $data | Out-Null
}
$animations=Join-Path $patch 'USRDIR/ts'
if (!(Test-Path -LiteralPath $animations)) { throw 'Falta el arreglo integrado de melee. Verifica los archivos con el launcher.' }
Get-ChildItem -LiteralPath $animations -File -Recurse | ForEach-Object {
    $relative=$_.FullName.Substring($animations.Length).TrimStart('\','/')
    $target=Join-Path (Join-Path $workDir 'ts') $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    if (!(Test-Path -LiteralPath $target) -or (Get-Item -LiteralPath $target).Length -ne $_.Length) {
        Copy-Item -LiteralPath $_.FullName -Destination $target -Force
    }
}
$dataRoot=Split-Path -Parent $elf
$atrac=Join-Path $firmware 'sys\external\flashATRAC.pic'
$required=$exe,$elf,$atrac,(Join-Path $workDir 'pak\cell\fsys.pak'),
    (Join-Path $workDir 'ts\anim_cl_v21\weapons\doubleshotgun\doublesg_melee\anim.rac'),
    (Join-Path $workDir 'ts\anim_cl_v21\weapons\doubleshotgun\doublesg_arms_melee\anim.rac'),
    (Join-Path $PSScriptRoot 'libc++.dll'),(Join-Path $PSScriptRoot 'libunwind.dll')
foreach ($file in $required) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Falta $file" }
}
$sha=[Security.Cryptography.SHA256]::Create()
try { $hash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($atrac))).Replace('-','') }
finally { $sha.Dispose() }
if ($hash -ne '1EDF54E1323DD736B71958CA56307D536DEDC7C05CCB0DD3B2A3BE1AF5B50E30') {
    throw 'El archivo local flashATRAC.pic no coincide con el de la prueba.'
}
if ($ValidateOnly) {
    Write-Host "Archivos verificados. Ejecutable $exe"
    Write-Host "Datos del juego $dataRoot"
    Write-Host "Firmware local $firmware"
    exit 0
}
if (Get-Process -Name TimeSplitters4-Game,MyGameRecomp,TS4Recomp,TS4-Warp-Diagnostico,TS4-Warp-PSO -ErrorAction SilentlyContinue) {
    throw 'Ya hay una instancia de TS4 en ejecución.'
}

$env:PS3_DEV_FLASH=$firmware
$env:PS3_VFS_ROOT=$game
$env:TS4_STATIC_ATRAC='1'
$env:TS4_RAW_SPU_WORKERS='1'
$env:PS3_PRIO_START='1'
$env:PS3_STDIO_UNBUFFERED=$null
$env:PS3_VERBOSE='0'
$env:RSX_D3D12_WARP='0'
$env:TS4_WARP_PREVIEW=$null
$env:TS4_WARP_HALF_RES=$null
$env:TS4_WARP_QUARTER_RES=$null
$env:TS4_RADEON_CHECK='1'
$env:TS4_DIAG_NO_PRESENT='1'
$env:TS4_RADEON_PREVIEW=if ($Isolated) {'isolated'} else {'window'}
$env:TS4_RADEON_ASYNC='1'
$env:TS4_FAST_FRAME_CLOCK='1'
$env:TS4_READY_FLIP_CLOCK='1'
$env:TS4_FLIP_EVENT_WAIT='1'
$env:TS4_SRV_REUSE='1'
$env:TS4_PAD_MOUSE='1'
$env:TS4_CONTROLS_INI=Join-Path $stateRoot 'controles.ini'
$env:TS4_MENU_MUSIC=$null
$menuTrack=Join-Path $stateRoot 'menu-music.wav'
if (!$Isolated -and (Test-Path -LiteralPath $menuTrack -PathType Leaf)) {
    $env:TS4_MENU_MUSIC=$menuTrack
}
$env:TS4_NV0039='1'
$env:RSX_FP_CTRL_AUTO='1'
# Storm lighting uses the fragment constants captured for each draw.
$env:TS4_FP_LIVE_CONSTANTS='1'
$env:GCM_FIFO_SEGMENT='0x10000'
$env:TS4_DIRECT_SEGMENT_READS='1'
$env:TS4_FIFO_WAKE_ON_FLUSH='1'
$env:TS4_FIFO_PREVIEW_YIELD='1'
$env:GCM_FLIPCOUNT='1'
$env:TS4_FIFO_BOOT_LOG='1'
$env:TS4_FLIP_TIMING='1'
$env:TS4_SHADER_CACHE=$null
$shaderCache=Join-Path $stateRoot 'cache-sombreadores'
if (New-Item -ItemType Directory -Path $shaderCache -Force -ErrorAction SilentlyContinue) {
    $env:TS4_SHADER_CACHE=$shaderCache
}
$env:TS4_TEST_MAX_SECONDS=if ($Isolated) {[string]$seconds} else {$null}
$env:TS4_MENU_AUTOSTART=if ($Isolated) {[string](250+1000*$MenuWaitSeconds)} else {$null}
$env:TS4_MENU_TRACE=if ($Isolated -and ($TestReturnToMenu -or $TestRestartMatch)) {'1'} else {$null}
$env:TS4_TEST_ORDERED_BOOT='1'
$env:TS4_AUDIO_EXPLICIT_NOTIFY='1'
$env:TS4_AUDIO_REPAIR_GAPS='1'
$env:TS4_AUDIO_HYBRID_POLL='1'
$env:PS3_NO_AUDIO=$null
$env:PS3_MUTE=if ($Isolated) {'1'} else {$null}
$env:AUDIO_RATE='1'
$env:AUDIO_WAV=$null
$env:CELLMARK_DUMP=$null
$env:RSX_CAP=$null
$env:PAD_CLOCK='flips'
$env:PAD_STICK=if ($Isolated) {'128,0,155,128,430,480'} else {$null}
$env:PAD_SCRIPT=if ($Isolated) {'295:0x0200,335:0x0008,390:0x4000,490:0x0200,590:0x0200'} else {$null}
$env:PAD_FILE=$null
$env:PAD_SWEEP=$null
$env:PAD_AUTOPRESS=$null
$env:PAD_NO_KEYBOARD=$null

$logs=Join-Path $stateRoot ('registros\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$stdout=Join-Path $logs 'salida.txt'
$stderr=Join-Path $logs 'errores.txt'
if ($StressTrace) {
    $trace=Join-Path $logs 'estres.ftrace'
    $env:PS3_FTRACE="0:120:$trace"
    $env:PS3_FTRACE_MIN_US='100'
    $env:PS3_FTRACE_CAP='160000'
    $env:TS4_FIFO_CPU_PROFILE='1'
    $env:PS3_SAMPLE='10'
    $env:PS3_SAMPLE_MAIN='1'
    $env:PS3_SAMPLE_DRAIN=$null
    $env:PS3_SAMPLE_RVAS=Join-Path $logs 'cpu-rvas.txt'
    Write-Host "Muestreo del hilo principal activo. La traza de esperas cubre los primeros 120 segundos."
}
$started=Get-Date
$clock=[Diagnostics.Stopwatch]::StartNew()
Write-Host 'TimeSplitters 4 (Direct3D 12). Enter pauses. Use Quit to Desktop or close the window to exit.'
if ($Isolated) { Write-Host "Prueba aislada con límite de $seconds segundos." }
$launch=@{
    FilePath=$exe
    ArgumentList='"'+$elf+'"'
    WorkingDirectory=$workDir
    WindowStyle='Hidden'
    RedirectStandardOutput=$stdout
    RedirectStandardError=$stderr
    PassThru=$true
}
$p=$null
$heartbeat=$null
$heartbeatView=$null
$device=$null
$end='salida propia'
$lastFlip=0
$lastProgress=0
$waitingMenu=$false
$menuStarted=$false
$bootAt=0
$menuReturns=0
$session=0
$sessions=@()
$verifiedDevice=$false
try {
    $env:TS4_FLIP_HEARTBEAT='Local\TS4-Flip-'+[Guid]::NewGuid().ToString('N')
    $heartbeat=[IO.MemoryMappedFiles.MemoryMappedFile]::CreateNew($env:TS4_FLIP_HEARTBEAT,4)
    $heartbeatView=$heartbeat.CreateViewAccessor(0,4,[IO.MemoryMappedFiles.MemoryMappedFileAccess]::ReadWrite)
    do {
    $session++
    if ($p) { $p.Dispose() }
    $lastFlip=0
    $lastProgress=$clock.Elapsed.TotalSeconds
    $bootAt=$lastProgress
    $device=$null
    $waitingMenu=$false
    $menuStarted=$false
    $heartbeatView.Write(0,[uint32]0)
    $stdout=Join-Path $logs $(if ($session -eq 1) {'salida.txt'} else {"salida-$session.txt"})
    $stderr=Join-Path $logs $(if ($session -eq 1) {'errores.txt'} else {"errores-$session.txt"})
    $launch.RedirectStandardOutput=$stdout
    $launch.RedirectStandardError=$stderr
    if ($Isolated -and $TestReturnToMenu) {
        $env:PAD_STICK=$null
        $env:PAD_SCRIPT=if ($session -eq 1) {$null} else {'295:0x0200,335:0x0008,390:0x4000,490:0x0200,590:0x0200'}
        $env:PAD_FILE=if ($session -eq 1) {Join-Path $stateRoot 'return-menu-pad.txt'} else {$null}
        if ($env:PAD_FILE) { [IO.File]::WriteAllText($env:PAD_FILE,'') }
        $returnTestStep=0
        $returnTestFlips=335,380,425,470,515,560,605,650,695
        $returnTestButtons='0x0008 6','0x0040 6','0x0040 6','0x0040 6','0x0040 6','0x0040 6','0x4000 6','0x0010 6','0x4000 6'
    }
    if ($Isolated -and $TestRestartMatch) {
        $env:PAD_STICK=$null
        $env:PAD_SCRIPT=$null
        $env:PAD_FILE=Join-Path $stateRoot 'restart-match-pad.txt'
        [IO.File]::WriteAllText($env:PAD_FILE,'')
        $restartTestStep=0
        $restartTestFlips=335,380,425,470,515,560,605,650
        $restartTestButtons='0x0008 6','0x0040 6','0x0040 6','0x0040 6','0x0040 6','0x4000 6','0x0010 6','0x4000 6'
    }
    $p=Start-Process @launch
    $null=$p.Handle
    while (!$p.WaitForExit(500)) {
        if ($Isolated -and $clock.Elapsed.TotalSeconds -ge $seconds) { $end='límite de la prueba'; break }
        if (!$menuStarted) {
            $menuLines=Get-Content -LiteralPath $stdout -TotalCount 80
            if ($menuLines -match '^\[TS4MainMenu\] ready$') { $waitingMenu=$true }
            if ($menuLines -match '^\[TS4MainMenu\] start$') {
                $menuStarted=$true
                $waitingMenu=$false
                $bootAt=$clock.Elapsed.TotalSeconds
                $lastProgress=$bootAt
            }
        }
        # The startup menu is software-rendered and intentionally has no D3D device or flips.
        if ($waitingMenu) { continue }
        if (!$device) {
            $device=Get-Content -LiteralPath $stdout -TotalCount 80 |
                Where-Object {$_ -match '\[D3D12\] device \(.*software=[01]'} | Select-Object -First 1
            if ($device -and $device -notmatch '\bsoftware=0\b') { throw 'A hardware Direct3D 12 adapter is required.' }
        }
        $elapsed=$clock.Elapsed.TotalSeconds
        if (!$device -and $elapsed-$bootAt -ge 12) { throw 'No compatible Direct3D 12 adapter was detected.' }
        if (![Console]::IsInputRedirected -and [Console]::KeyAvailable -and
            [Console]::ReadKey($true).Key -eq [ConsoleKey]::Q) { $end='prueba detenida con Q'; break }
        $currentFlip=$heartbeatView.ReadUInt32(0)
        if (!$currentFlip) {
            # Older executables and a failed mapping still report progress through stderr.
            $line=Get-Content -LiteralPath $stderr -Tail 512 |
                Where-Object { $_ -match '^\[flip\] [0-9]+ at ' } | Select-Object -Last 1
            if ($line -match '^\[flip\] ([0-9]+) at ') { $currentFlip=[uint32]$Matches[1] }
        }
        if ($currentFlip -gt $lastFlip) {
            $lastFlip=$currentFlip
            $lastProgress=$elapsed
        }
        if ($Isolated -and $TestReturnToMenu -and $session -eq 1 -and $returnTestStep -lt $returnTestFlips.Count -and
            $currentFlip -ge $returnTestFlips[$returnTestStep]) {
            [IO.File]::WriteAllText($env:PAD_FILE,$returnTestButtons[$returnTestStep])
            $returnTestStep++
        }
        if ($Isolated -and $TestRestartMatch -and $restartTestStep -lt $restartTestFlips.Count -and
            $currentFlip -ge $restartTestFlips[$restartTestStep]) {
            [IO.File]::WriteAllText($env:PAD_FILE,$restartTestButtons[$restartTestStep])
            $restartTestStep++
        }
        $stallLimit=if ($lastFlip -ge 100) {8} else {16}
        if ($elapsed-$lastProgress -ge $stallLimit) { $end="$stallLimit s sin fotogramas nuevos"; break }
        if ($Isolated -and $elapsed -ge $seconds) { $end='límite de la prueba'; break }
    }
    $verifiedDevice=$verifiedDevice -or [bool]($device -match '\bsoftware=0\b')
    if (!$p.HasExited) { break }
    $lastFlip=[Math]::Max([long]$lastFlip,[long]$heartbeatView.ReadUInt32(0))
    $returned=$p.ExitCode -eq 75
    $sessions+=@{Sesion=$session;Codigo=$p.ExitCode;UltimoFotograma=$lastFlip;Salida=$stdout;Errores=$stderr;VolverAlMenu=$returned}
    if ($returned) {
        $menuReturns++
        Write-Host 'Volviendo al menú principal.'
    }
    } while ($returned)
} finally {
    if ($p -and !$p.HasExited) { $p.Kill(); $p.WaitForExit() }
    $sharedProgress=0
    if ($heartbeatView) {
        $sharedProgress=$heartbeatView.ReadUInt32(0)
        $heartbeatView.Dispose()
    }
    if ($heartbeat) { $heartbeat.Dispose() }
    $env:TS4_FLIP_HEARTBEAT=$null
    $lastFlip=[Math]::Max([long]$lastFlip,[long]$sharedProgress)
}
if ($p.ExitCode -eq 87) { $end='límite interno de la prueba' }
if ($p.ExitCode -eq 86) { $end='cierre de protección' }
$result=[pscustomobject]@{
    Fin=$end
    Codigo=$p.ExitCode
    HardwareD3D12=$verifiedDevice
    RegresosAlMenu=$menuReturns
    Sesiones=$sessions
    AudioActivado=(!$Isolated)
    DuracionSeg=[math]::Round($clock.Elapsed.TotalSeconds,1)
    UltimoFotograma=$lastFlip
    ContadorCompartido=($sharedProgress -gt 0)
    EventosLiveKernel=@(Get-WinEvent -FilterHashtable @{LogName='Application';Id=1001;StartTime=$started} -ErrorAction SilentlyContinue | Where-Object Message -Match 'LiveKernelEvent').Count
    ReiniciosDePantalla=@(Get-WinEvent -FilterHashtable @{LogName='System';Id=4101;StartTime=$started} -ErrorAction SilentlyContinue).Count
}
$result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $logs 'resultado.json') -Encoding utf8
$result | Format-List
Write-Host "Registros en $logs"
if ($end -eq 'salida propia' -or $p.ExitCode -eq 86) { exit $p.ExitCode }
