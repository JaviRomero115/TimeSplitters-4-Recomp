param()
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
$notes=Get-Content -LiteralPath (Join-Path $repo 'assets/release-notes.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($language in @('es','en','pt','fr','it')) {
    if ([string]::IsNullOrWhiteSpace($notes.$language)) { throw "Falta traduccion de novedades: $language" }
}
$channel=Join-Path $repo 'local/channel.json'
if (!(Test-Path -LiteralPath $channel)) { return }
$release=Get-Content -LiteralPath $channel -Raw -Encoding UTF8 | ConvertFrom-Json
$release.Notes=$notes.en
$release | Add-Member -NotePropertyName NotesLocalized -NotePropertyValue $notes -Force
$targets=@($channel)
$configPath=Join-Path $repo 'local/user/launcher.json'
if (Test-Path -LiteralPath $configPath) {
    $config=Get-Content -LiteralPath $configPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($config.InstalledFolder) {
        $folder=[IO.Path]::GetFullPath($config.InstalledFolder)
        $allowed=[IO.Path]::GetFullPath((Join-Path $repo 'local/installed'))+[IO.Path]::DirectorySeparatorChar
        $manifest=Join-Path $folder 'release.json'
        if ($folder.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $manifest)) {
            $installed=Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($installed.Version -eq $release.Version) { $targets+=$manifest }
        }
    }
}
foreach($target in $targets) {
    $value=Get-Content -LiteralPath $target -Raw -Encoding UTF8 | ConvertFrom-Json
    $value.Notes=$notes.en
    $value | Add-Member -NotePropertyName NotesLocalized -NotePropertyValue $notes -Force
    $stage=Join-Path (Split-Path -Parent $target) ('.notes-'+[Guid]::NewGuid().ToString('N').Substring(0,8)+'.tmp')
    try {
        [IO.File]::WriteAllText($stage,($value | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
        [IO.File]::Replace($stage,$target,[NullString]::Value)
    } finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage } }
}
Write-Host 'Novedades del launcher actualizadas sin duplicar la compilacion del juego.'
