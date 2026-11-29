param([Parameter(Mandatory=$true)][ValidateSet('launcher','runtime')][string]$Kind)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$dist=Join-Path $repo 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
if ($Kind -eq 'launcher') {
    $publicBuild=Join-Path $repo 'local/public-launcher'
    & (Join-Path $repo 'build.ps1') -OutputDirectory $publicBuild -PublicBuild
    $files='TimeSplitters4-Launcher.exe','TimeSplitters4-Launcher.exe.config','TimeSplitters4.exe','TimeSplitters4.exe.config','requirements.json','discord.json','README.md','DISCORD-SETUP.md','LICENSE','LICENSING.md','licenses'
    foreach($name in $files) {
        if (!(Test-Path -LiteralPath (Join-Path $repo $name))) { throw "Falta $name. Ejecuta build.ps1 primero." }
    }
    $archive=Join-Path $dist 'TS4Launcher.zip'
    $paths=@($files | ForEach-Object {
        if ($_ -like '*.exe' -or $_ -like '*.exe.config') { Join-Path $publicBuild $_ }
        else { Join-Path $repo $_ }
    })
    Compress-Archive -LiteralPath $paths -DestinationPath $archive -Force
} else {
    $local=Join-Path $repo 'local'
    $release=Get-Content -LiteralPath (Join-Path $local 'channel.json') -Raw | ConvertFrom-Json
    $allowed='TimeSplitters4-Game.exe','libc++.dll','libunwind.dll','Start-TS4.ps1','SDL2.dll','SDL2-LICENSE.txt'
    if ($release.Schema -ne 1 -or $release.Files.Count -ne $allowed.Count -or
        (Compare-Object $allowed @($release.Files.Name))) { throw 'Manifiesto de runtime inválido.' }
    foreach($file in $release.Files) {
        if ($file.Name -notin $allowed) { throw 'El paquete contiene un archivo inesperado.' }
        $source=[IO.Path]::GetFullPath((Join-Path $local $file.Path))
        $root=[IO.Path]::GetFullPath((Join-Path $local 'builds'))+[IO.Path]::DirectorySeparatorChar
        if (!$source.StartsWith($root,[StringComparison]::OrdinalIgnoreCase) -or
            (Get-FileHash -LiteralPath $source).Hash -ne $file.Sha256) { throw 'No se pudo verificar el archivo del runtime.' }
    }
    $archive=Join-Path $dist ('TS4Runtime-'+$release.Version+'.zip')
    $archiveFiles=@($release.Files | ForEach-Object {Join-Path $local $_.Path}) + @((Join-Path $repo 'licenses'), (Join-Path $repo 'LICENSE'), (Join-Path $repo 'LICENSING.md'))
    Compress-Archive -LiteralPath $archiveFiles -DestinationPath $archive -Force
    $public=[ordered]@{Schema=1;Version=$release.Version;Notes=$release.Notes;NotesLocalized=$release.NotesLocalized;Files=@(
        $release.Files | ForEach-Object {[ordered]@{Name=$_.Name;Path=$_.Name;Sha256=$_.Sha256;Size=$_.Size}}
    )}
    $runtime=Join-Path $dist 'runtime'
    New-Item -ItemType Directory -Path $runtime -Force | Out-Null
    foreach($file in $release.Files) {
        Copy-Item -LiteralPath (Join-Path $local $file.Path) -Destination (Join-Path $runtime $file.Name) -Force
    }
    [IO.File]::WriteAllText((Join-Path $runtime 'channel.json'),($public | ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
}
Write-Host "Paquete preparado en $archive"
