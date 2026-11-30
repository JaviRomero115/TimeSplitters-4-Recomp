[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$Bundle,
    [Parameter(Mandatory=$true)][string]$ExpectedVersion,
    [Parameter(Mandatory=$true)][string]$ExpectedLauncherHash
)

$ErrorActionPreference='Stop'
$fixture=Join-Path $env:RUNNER_TEMP ('ts4-update-'+[guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $Bundle -DestinationPath $fixture
$launcher=Join-Path $fixture 'TimeSplitters4-Launcher.exe'
$initialHash=(Get-FileHash -LiteralPath $launcher).Hash
$native=Join-Path $fixture 'runtime/TimeSplitters4-Game.exe'
if (!(Test-Path -LiteralPath $native)) { $native=Join-Path $fixture 'runtime/MyGameRecomp.exe' }
$env:TS4_CONTROLS_INI=Join-Path $fixture 'previous-controls.ini'
$menu=Start-Process -FilePath $native -ArgumentList '--menu-self-test' -WindowStyle Hidden -PassThru
if (!$menu.WaitForExit(15000)) { $menu.Kill(); throw 'The packaged native runtime timed out.' }
if ($menu.ExitCode -ne 0) { throw "The packaged native runtime could not start ($($menu.ExitCode))." }

Add-Type -AssemblyName System.IO.Compression
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($launcher))
$coreType=$assembly.GetType('TS4Launcher.LauncherCore', $true)
$constructor=$coreType.GetConstructor([type[]]@([string]))
$core=$constructor.Invoke([object[]]@([string]$fixture))
$previous=$core.Installed().Version
$release=$core.ReadChannel()
if ($release.Version -ne $ExpectedVersion -or $release.Launcher.Sha256 -ne $ExpectedLauncherHash) {
    throw 'The installed launcher did not resolve the published release.'
}

$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$archive=$coreType.GetMethod('OpenUpdateBundle',$flags).Invoke($core,[object[]]@($release))
try {
    if (!$archive) { throw 'The launcher did not download the release ZIP.' }
    $status=[Action[string]]{ param([string]$message) }
    $coreType.GetMethod('Install',$flags).Invoke($core,[object[]]@($release,$status,$archive))
    $core.VerifyRuntime()
    if ($core.Installed().Version -ne $ExpectedVersion) { throw 'The installed runtime did not advance to the published build.' }
    $stage=$assembly.GetType('TS4Launcher.LauncherUpdate',$true).GetMethod('Stage',
        [Reflection.BindingFlags]'Static,NonPublic')
    $updatedExe=$stage.Invoke($null,[object[]]@($core,$release,$archive))
    if ((Get-FileHash -LiteralPath $updatedExe).Hash -ne $ExpectedLauncherHash) { throw 'Launcher update hash mismatch.' }
} finally {
    if ($archive) { $archive.Dispose() }
}

if ($initialHash -ne $ExpectedLauncherHash) {
    $previousProcess=Start-Process -FilePath $env:ComSpec -ArgumentList '/d /c exit' -WindowStyle Hidden -Wait -PassThru
    $apply=Start-Process -FilePath $updatedExe -ArgumentList "--apply-launcher-update $($previousProcess.Id) $ExpectedLauncherHash" -WindowStyle Hidden -PassThru
    if (!$apply.WaitForExit(25000)) { $apply.Kill(); throw 'Launcher replacement timed out.' }
    try {
        if ($apply.ExitCode -ne 0 -or (Get-FileHash -LiteralPath $launcher).Hash -ne $ExpectedLauncherHash) {
            throw 'The download could not replace the previous launcher.'
        }
        if ((Get-FileHash -LiteralPath (Join-Path (Split-Path -Parent $updatedExe) 'previous.exe')).Hash -ne $initialHash) {
            throw 'The previous launcher backup is invalid.'
        }
    } finally {
        Get-Process -Name 'TimeSplitters4-Launcher' -ErrorAction SilentlyContinue | Where-Object Path -eq $launcher | Stop-Process
    }
}

$updatedAssembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($launcher))
$updatedCoreType=$updatedAssembly.GetType('TS4Launcher.LauncherCore', $true)
$updatedCore=$updatedCoreType.GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$fixture))
$completeRelease=$updatedCore.ReadChannel()
if ($completeRelease.Version -ne $ExpectedVersion -or
    'SDL2.dll' -notin $completeRelease.Files.Name -or 'SDL2-LICENSE.txt' -notin $completeRelease.Files.Name) {
    throw 'The replacement launcher did not resolve the complete runtime.'
}
if (!$updatedCore.SameBuild($completeRelease, $updatedCore.Installed())) {
    $updatedCore.Install($completeRelease, $status)
}
$updatedCore.VerifyRuntime()

$installed=Get-Content -LiteralPath (Join-Path $fixture 'local/user/launcher.json') -Raw | ConvertFrom-Json
$native=Join-Path $installed.InstalledFolder 'TimeSplitters4-Game.exe'
if (!(Test-Path -LiteralPath $native)) { $native=Join-Path $installed.InstalledFolder 'MyGameRecomp.exe' }
$env:TS4_CONTROLS_INI=Join-Path $fixture 'updated-controls.ini'
$menu=Start-Process -FilePath $native -ArgumentList '--menu-self-test' -WindowStyle Hidden -PassThru
if (!$menu.WaitForExit(15000)) { $menu.Kill(); throw 'The downloaded native runtime timed out.' }
if ($menu.ExitCode -ne 0) { throw "The downloaded runtime could not start ($($menu.ExitCode))." }
Write-Host "Verified authenticated GitHub update $previous -> $ExpectedVersion, including both native dependencies and the new launcher."
