[CmdletBinding()]
param()

$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'Package.ps1') -Kind runtime
$dist=Join-Path $root 'dist'
$runtime=Join-Path $dist 'runtime'
$stage=Join-Path $root ('local/github-package-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
& (Join-Path $root 'build.ps1') -OutputDirectory $stage -PublicBuild
foreach ($name in 'README.md','DISCORD-SETUP.md','LICENSE','LICENSING.md','licenses') {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage -Recurse
}
[IO.File]::WriteAllText((Join-Path $stage 'github-channel.txt'),'JaviRomero115/TimeSplitters-4-Recomp')

$manifest=Get-Content -LiteralPath (Join-Path $runtime 'channel.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$launcher=Get-Item -LiteralPath (Join-Path $stage 'TimeSplitters4-Launcher.exe')
$manifest | Add-Member -NotePropertyName Launcher -NotePropertyValue ([ordered]@{
    Name=$launcher.Name; Path=$launcher.Name; Size=$launcher.Length
    Sha256=(Get-FileHash -LiteralPath $launcher.FullName).Hash.ToLowerInvariant()
})
$bundleRuntime=Join-Path $stage 'runtime'
New-Item -ItemType Directory -Path $bundleRuntime | Out-Null
foreach ($file in $manifest.Files) {
    $source=Join-Path $runtime $file.Name
    if ($file.Name -eq 'TimeSplitters4-Game.exe') {
        # The oldest ZIP updater requires this exact name in both the manifest and the archive.
        $file.Name='MyGameRecomp.exe'
        $file.Path=$file.Name
    }
    Copy-Item -LiteralPath $source -Destination (Join-Path $bundleRuntime $file.Name)
}
[IO.File]::WriteAllText((Join-Path $bundleRuntime 'release.json'),($manifest | ConvertTo-Json -Depth 6),[Text.UTF8Encoding]::new($false))
$archive=Join-Path $dist 'TS4Launcher-GitHub.zip'
Compress-Archive -LiteralPath @(Get-ChildItem -LiteralPath $stage | ForEach-Object FullName) -DestinationPath $archive -Force
Write-Host "Paquete combinado: $archive"
