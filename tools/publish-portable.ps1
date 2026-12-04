param(
    [Parameter(Mandatory=$true)]
    [ValidateNotNullOrEmpty()]
    [string]$Notes
)

$ErrorActionPreference = 'Stop'
$repo = 'kato-megumi-0923/AzurLua'

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$Command failed with exit code $LASTEXITCODE."
    }
}

function Merge-DailyChangelog([string]$Contents, [string]$Tag, [string]$Notes) {
    if ($Tag -notmatch '^v\d+\.\d+\.\d+-(\d{4})(\d{2})(\d{2})-\d{6}$') {
        throw 'The release tag is missing its packaging date.'
    }
    $heading = "### $($Matches[1])-$($Matches[2])-$($Matches[3])"
    $version = '`' + $Tag + '`'
    $marker = '<!-- release-changelog -->'
    if (-not $Contents.Contains($marker) -or $Contents.Contains($version)) {
        throw 'README changelog is missing its marker or already contains this version.'
    }

    $newline = if ($Contents.Contains("`r`n")) { "`r`n" } else { "`n" }
    $blank = $newline * 2
    $dailyNotes = $Notes.Trim() -replace '\r?\n', $newline
    $dayLine = [regex]::Escape($heading)
    $section = [regex]::Match($Contents,
        ('(?ms)^' + $dayLine + '\r?\n\r?\n`v[^\r\n]+`\r?\n\r?\n(?<notes>.*?)(?=^### \d{4}-\d{2}-\d{2}\r?$|^</details>)'))
    if ($section.Success) {
        $previous = $section.Groups['notes'].Value.Trim()
        if ($previous -eq $dailyNotes -or $previous.EndsWith($blank + $dailyNotes, [StringComparison]::Ordinal)) {
            $dailyNotes = $previous
        } else {
            $dailyNotes = $previous + $blank + $dailyNotes
        }
        $Contents = $Contents.Remove($section.Index, $section.Length).Insert(
            $section.Index, $heading + $blank + $version + $blank + $dailyNotes + $blank)
    } else {
        if ([regex]::IsMatch($Contents, '(?m)^' + $dayLine + '\r?$')) {
            throw 'The existing daily changelog has an unexpected format.'
        }
        $Contents = $Contents.Replace($marker, $marker + $blank + $heading + $blank + $version + $blank + $dailyNotes)
    }
    return @{ Text = $Contents; Notes = $dailyNotes }
}

Push-Location -LiteralPath (Join-Path $PSScriptRoot '..')
try {
    $commit = Invoke-Checked git @('rev-parse', 'HEAD')
    $branch = Invoke-Checked git @('branch', '--show-current')
    $changes = @(Invoke-Checked git @('status', '--porcelain'))
    $remote = Invoke-Checked git @('ls-remote', "https://github.com/$repo.git", 'refs/heads/main')
    if ($branch -ne 'main' -or $changes.Count -ne 0 -or ($remote -split '\s+')[0] -ne $commit) {
        throw 'Publish from a clean main checkout that matches the GitHub main branch.'
    }

    & .\build.ps1
    $output = Join-Path $PWD.Path 'release'
    $packageOutput = @(Invoke-Checked python @('.\build-portable-zip.py', '--manager-only', '--output-directory', $output))
    $packageOutput | Write-Host
    $zip = ($packageOutput | Where-Object { $_ -like 'PORTABLE_ZIP=*' }) -replace '^PORTABLE_ZIP=', ''
    $asset = [IO.Path]::GetFileName($zip)
    if ($asset -notmatch '^AzurLua-Portable-(\d+\.\d+\.\d+-\d{8}-\d{6})\.zip$') {
        throw 'The portable build did not return a timestamped archive.'
    }
    $tag = 'v' + $Matches[1]
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    $oldTags = @(Invoke-Checked gh @('api', '--paginate', "repos/$repo/releases", '--jq', '.[] | select(.draft == false) | .tag_name'))

    $readme = Join-Path $PWD.Path 'README.md'
    $encoding = [Text.UTF8Encoding]::new($false)
    $contents = [IO.File]::ReadAllText($readme, $encoding)
    $changelog = Merge-DailyChangelog -Contents $contents -Tag $tag -Notes $Notes
    [IO.File]::WriteAllText($readme, $changelog.Text, $encoding)
    $proxyHistory = Join-Path $PWD.Path 'manager\legacy-proxies.sha256'
    $proxyHash = (Get-FileHash -LiteralPath 'proxy\build\xinput1_4.dll' -Algorithm SHA256).Hash.ToLowerInvariant()
    $knownProxies = @([IO.File]::ReadAllLines($proxyHistory, $encoding))
    if ($knownProxies -notcontains $proxyHash) {
        [IO.File]::WriteAllLines($proxyHistory, [string[]]($knownProxies + $proxyHash), $encoding)
    }
    Invoke-Checked git @('commit', '-m', "chore: record release $tag", '--', 'README.md', 'manager/legacy-proxies.sha256')
    $commit = Invoke-Checked git @('rev-parse', 'HEAD')
    Invoke-Checked git @('push', "https://github.com/$repo.git", 'HEAD:refs/heads/main')

    Invoke-Checked gh @('release', 'create', $tag, $zip, '--repo', $repo, '--target', $commit,
        '--title', "AzurLua $tag", '--notes', "$($changelog.Notes)`n`nSHA-256: $hash", '--draft')

    $verification = Join-Path $output ('verify-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $verification | Out-Null
    $downloaded = Join-Path $verification $asset
    try {
        Invoke-Checked gh @('release', 'download', $tag, '--repo', $repo, '--pattern', $asset, '--dir', $verification)
        if ((Get-FileHash -LiteralPath $downloaded -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) {
            throw 'The uploaded asset does not match the local ZIP.'
        }
    } finally {
        if (Test-Path -LiteralPath $downloaded) { Remove-Item -LiteralPath $downloaded }
        Remove-Item -LiteralPath $verification
    }

    Invoke-Checked gh @('release', 'edit', $tag, '--repo', $repo, '--draft=false', '--latest')
    $release = Invoke-Checked gh @('release', 'view', $tag, '--repo', $repo, '--json', 'isDraft,url,assets') | ConvertFrom-Json
    if ($release.isDraft -or -not ($release.assets | Where-Object { $_.name -eq $asset -and $_.state -eq 'uploaded' })) {
        throw 'The new release or its asset is not published.'
    }
    foreach ($oldTag in $oldTags) {
        Invoke-Checked gh @('release', 'delete', $oldTag, '--repo', $repo, '--yes')
    }
    $publishedTags = @(Invoke-Checked gh @('api', '--paginate', "repos/$repo/releases", '--jq', '.[] | select(.draft == false) | .tag_name'))
    if ($publishedTags.Count -ne 1 -or $publishedTags[0] -ne $tag) {
        throw 'Expected exactly one published release.'
    }
    Write-Output $release.url
} finally {
    Pop-Location
}
