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
    Copy-Item -LiteralPath (Join-Path $root 'dist/TS4Launcher-GitHub.zip') -Destination $stage
    Invoke-ReleaseGit -C $stage init --quiet -b ts4-release
    Invoke-ReleaseGit -C $stage add -- .github/workflows/publish-test-build.yml scripts/Test-GitHubUpdate.ps1 TS4Launcher-GitHub.zip
    Invoke-ReleaseGit -C $stage -c 'user.name=JaviRomero115' -c 'user.email=JaviRomero115@users.noreply.github.com' commit --quiet -m 'Stage verified TS4 test build'
    Invoke-ReleaseGit -C $stage push "--force-with-lease=${ref}:$sha" $remote "HEAD:$ref"
    Invoke-ReleaseGit -C $stage rev-parse HEAD
}
finally { $env:GIT_SSH_COMMAND=$oldSsh }
