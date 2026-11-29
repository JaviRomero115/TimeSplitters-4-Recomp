param([string]$OutputDirectory=$PSScriptRoot,[switch]$PublicBuild)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Se necesita .NET Framework 4.8 para compilar el launcher.' }
$framework=Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wpf=Join-Path $framework 'WPF'
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$arguments=@(
    '/nologo','/target:winexe','/platform:x64','/optimize+',
    ('/out:'+(Join-Path $OutputDirectory 'TimeSplitters4-Launcher.exe')),
    ('/win32icon:'+(Join-Path $PSScriptRoot 'assets/launcher.ico')),
    ('/win32manifest:'+(Join-Path $PSScriptRoot 'src/app.manifest')),
    '/reference:System.dll','/reference:System.Core.dll','/reference:System.Web.Extensions.dll','/reference:System.IO.Compression.dll',
    '/reference:System.Windows.Forms.dll','/reference:Microsoft.CSharp.dll',
    ('/reference:'+(Join-Path $wpf 'PresentationCore.dll')),
    ('/reference:'+(Join-Path $wpf 'PresentationFramework.dll')),
    ('/reference:'+(Join-Path $wpf 'WindowsBase.dll')),
    '/reference:System.Xaml.dll',
    ('/resource:'+(Join-Path $PSScriptRoot 'src/MainWindow.xaml')+',MainWindow.xaml')
)
foreach($asset in 'courtyard.png','icon.png','logo.png','launcher.ico') {
    $arguments+=('/resource:'+(Join-Path $PSScriptRoot "assets/$asset")+','+$asset)
}
$artworkFiles=@(2..7 | ForEach-Object { "artwork-$_.png" }) + @('artwork-weapons.png')
$artworkArguments=@($artworkFiles | ForEach-Object {
    $name=$_
    '/resource:'+(Join-Path $PSScriptRoot "assets/$name")+','+$name
})
$arguments+=('/resource:'+(Join-Path $PSScriptRoot 'assets/locales.json')+',locales.json')
$audio=Join-Path $PSScriptRoot 'local/private-firmware/flashATRAC.pic'
if (!$PublicBuild -and (Test-Path -LiteralPath $audio)) {
    if ((Get-FileHash -LiteralPath $audio).Hash -ne '1EDF54E1323DD736B71958CA56307D536DEDC7C05CCB0DD3B2A3BE1AF5B50E30') {
        throw 'El firmware local no coincide con el archivo verificado.'
    }
    $arguments+=('/resource:'+$audio+',local-audio-firmware')
}
foreach($asset in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'assets/melee') -Filter '*.bin') {
    $arguments+=('/resource:'+$asset.FullName+',melee-'+$asset.BaseName)
}
$arguments+=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
& $compiler @arguments @artworkArguments
if ($LASTEXITCODE) { throw 'La compilación del launcher ha fallado.' }
$directArguments=@('/define:DIRECT_GAME',('/out:'+(Join-Path $OutputDirectory 'TimeSplitters4.exe')))
$directArguments+=@($arguments | Where-Object { $_ -notlike '/out:*' })
& $compiler @directArguments
if ($LASTEXITCODE) { throw 'La compilación del acceso directo al juego ha fallado.' }
foreach($name in 'requirements.json','TimeSplitters4-Launcher.exe.config','discord.json') {
    $source=Join-Path $PSScriptRoot $name
    $destination=Join-Path $OutputDirectory $name
    if ([IO.Path]::GetFullPath($source) -ne [IO.Path]::GetFullPath($destination)) {
        Copy-Item -LiteralPath $source -Destination $destination -Force
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'TimeSplitters4-Launcher.exe.config') -Destination (Join-Path $OutputDirectory 'TimeSplitters4.exe.config') -Force
Write-Host "Launcher compilado en $(Join-Path $OutputDirectory 'TimeSplitters4-Launcher.exe')"
