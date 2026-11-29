param(
    [Parameter(Mandatory=$true)][string]$Executable,
    [Parameter(Mandatory=$true)][string]$RuntimeDirectory,
    [string]$Notes='',
    [string]$NotesFile=''
)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if (!$NotesFile) { $NotesFile=Join-Path $repo 'assets/release-notes.json' }
$localizedNotes=Get-Content -LiteralPath $NotesFile -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($language in @('es','en','pt','fr','it')) {
    if ([string]::IsNullOrWhiteSpace($localizedNotes.$language)) { throw "Faltan novedades traducidas: $language" }
}
if ($Notes -and $Notes -notin @($localizedNotes.es,$localizedNotes.en,$localizedNotes.pt,$localizedNotes.fr,$localizedNotes.it)) {
    throw 'Actualiza las cinco traducciones en assets/release-notes.json o indica -NotesFile antes de publicar novedades nuevas.'
}
if (!$Notes) { $Notes=$localizedNotes.en }
$local=Join-Path $repo 'local'
New-Item -ItemType Directory -Path $local -Force | Out-Null
$sources=[ordered]@{
    'TimeSplitters4-Game.exe'=[IO.Path]::GetFullPath($Executable)
    'libc++.dll'=(Join-Path $RuntimeDirectory 'libc++.dll')
    'libunwind.dll'=(Join-Path $RuntimeDirectory 'libunwind.dll')
    'SDL2.dll'=(Join-Path $RuntimeDirectory 'SDL2.dll')
    'SDL2-LICENSE.txt'=(Join-Path $repo 'licenses/SDL2.txt')
    'Start-TS4.ps1'=(Join-Path $PSScriptRoot 'Start-TS4.ps1')
}
$hashes=@{}
foreach($name in $sources.Keys) {
    if (!(Test-Path -LiteralPath $sources[$name] -PathType Leaf)) { throw "Falta $name" }
    $hashes[$name]=(Get-FileHash -LiteralPath $sources[$name] -Algorithm SHA256).Hash.ToLowerInvariant()
}
$channel=Join-Path $local 'channel.json'
if (Test-Path -LiteralPath $channel) {
    $previous=Get-Content -LiteralPath $channel -Raw | ConvertFrom-Json
    $same=$previous.Files.Count -eq $sources.Count
    foreach($language in @('es','en','pt','fr','it')) {
        if (!$previous.NotesLocalized -or $previous.NotesLocalized.$language -cne $localizedNotes.$language) { $same=$false }
    }
    if ($previous.Notes -cne $Notes) { $same=$false }
    foreach($name in $sources.Keys) {
        $entry=$previous.Files | Where-Object Name -eq $name
        if (!$entry -or $entry.Sha256 -ne $hashes[$name] -or
            !(Test-Path -LiteralPath (Join-Path $local $entry.Path))) { $same=$false }
    }
    if ($same) { Write-Host "El canal de pruebas ya contiene $($previous.Version)"; return }
}
$version=(Get-Date -Format 'yyyy.MM.dd.HHmmss')+'-'+$hashes['TimeSplitters4-Game.exe'].Substring(0,8)
$builds=Join-Path $local 'builds'
New-Item -ItemType Directory -Path $builds -Force | Out-Null
$folder=Join-Path $builds $version
New-Item -ItemType Directory -Path $folder | Out-Null
$files=foreach($name in $sources.Keys) {
    $destination=Join-Path $folder $name
    Copy-Item -LiteralPath $sources[$name] -Destination $destination
    $hash=(Get-FileHash -LiteralPath $destination).Hash.ToLowerInvariant()
    if ($hash -ne $hashes[$name]) { throw "La copia de $name no pasó la verificación." }
    [ordered]@{Name=$name;Path=("builds/$version/$name");Sha256=$hash;Size=(Get-Item -LiteralPath $destination).Length}
}
$release=[ordered]@{Schema=1;Version=$version;Notes=$Notes;NotesLocalized=$localizedNotes;Files=@($files)}
$json=$release | ConvertTo-Json -Depth 5
[IO.File]::WriteAllText((Join-Path $folder 'release.json'),$json,[Text.UTF8Encoding]::new($false))
$stage=$channel+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
[IO.File]::WriteAllText($stage,$json,[Text.UTF8Encoding]::new($false))
if (Test-Path -LiteralPath $channel) { [IO.File]::Replace($stage,$channel,[NullString]::Value) }
else { [IO.File]::Move($stage,$channel) }
Write-Host "Canal del launcher actualizado a $version"
