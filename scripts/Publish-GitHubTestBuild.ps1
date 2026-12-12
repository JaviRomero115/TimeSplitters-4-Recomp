[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$SshKey,
    [Parameter(Mandatory=$true)][string]$KnownHosts,
    [switch]$ReusePackage
)

$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$remote='git@github.com:JaviRomero115/TimeSplitters-4-Recomp.git'
$ref='refs/heads/ts4-release'
$key=(Resolve-Path -LiteralPath $SshKey).Path.Replace('\','/')
$hosts=(Resolve-Path -LiteralPath $KnownHosts).Path.Replace('\','/')
if ($key.Contains("'") -or $hosts.Contains("'")) { throw 'Unsupported SSH file path.' }
$oldSsh=$env:GIT_SSH_COMMAND
$env:GIT_SSH_COMMAND="ssh -o BatchMode=yes -o IdentitiesOnly=yes -o StrictHostKeyChecking=yes -o 'UserKnownHostsFile=$hosts' -i '$key'"

function Invoke-ReleaseGit {
    & git @args
    if ($LASTEXITCODE -ne 0) { throw "Git failed ($LASTEXITCODE)." }
}

try {
    if (!$ReusePackage) { & (Join-Path $PSScriptRoot 'Package-GitHubTestBuild.ps1') }
    $previous=Invoke-ReleaseGit ls-remote $remote $ref
    $sha=if ($previous) { ($previous -split '\s+')[0] } else { '' }
    $stage=Join-Path $root ('local/github-push-'+[Guid]::NewGuid().ToString('N'))
    $workflows=Join-Path $stage '.github/workflows'
    New-Item -ItemType Directory -Path $workflows -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $root '.github/workflows/publish-test-build.yml') -Destination $workflows
    $scripts=Join-Path $stage 'scripts'
    New-Item -ItemType Directory -Path $scripts -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $root 'scripts/Test-GitHubUpdate.ps1') -Destination $scripts
    $archive=Get-Item -LiteralPath (Join-Path $root 'dist/TS4Launcher-GitHub.zip')
    if ($archive.Length -le 90MB) {
        Copy-Item -LiteralPath $archive.FullName -Destination $stage
        $stagedArchive=@($archive.Name)
    } else {
        # GitHub limits individual Git blobs to 100 MiB. Actions rejoins these
        # parts before uploading the complete ZIP as one release asset.
        $buffer=New-Object byte[] (1MB)
        $input=[IO.File]::OpenRead($archive.FullName)
        try {
            $part=0
            $stagedArchive=@()
            while ($input.Position -lt $input.Length) {
                $partName='{0}.part-{1:D4}' -f $archive.Name,$part
                $output=[IO.File]::Create((Join-Path $stage $partName))
                try {
                    $remaining=[Math]::Min(64MB,$input.Length-$input.Position)
                    while ($remaining -gt 0) {
                        $count=$input.Read($buffer,0,[int][Math]::Min($buffer.Length,$remaining))
                        if (!$count) { throw 'The ZIP ended while staging the release.' }
                        $output.Write($buffer,0,$count)
                        $remaining-=$count
                    }
                } finally { $output.Dispose() }
                $stagedArchive+=$partName
                $part++
            }
        } finally { $input.Dispose() }
    }
    Invoke-ReleaseGit -C $stage init --quiet -b ts4-release
    Invoke-ReleaseGit -C $stage add -- .github/workflows/publish-test-build.yml scripts/Test-GitHubUpdate.ps1 @stagedArchive
    Invoke-ReleaseGit -C $stage -c 'user.name=JaviRomero115' -c 'user.email=JaviRomero115@users.noreply.github.com' commit --quiet -m 'Stage verified TS4 test build'
    Invoke-ReleaseGit -C $stage push "--force-with-lease=${ref}:$sha" $remote "HEAD:$ref"
    Invoke-ReleaseGit -C $stage rev-parse HEAD
}
finally { $env:GIT_SSH_COMMAND=$oldSsh }
