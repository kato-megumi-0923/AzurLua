param([switch]$Once)
$ErrorActionPreference = 'SilentlyContinue'
$root    = 'E:\AzurLuaModLoader'
$iconDir = Join-Path $root 'state\kibo.iconexport\icons'
$status  = Join-Path $root 'status.json'
$pets    = Get-ChildItem -Path (Join-Path $root 'state\home.inventory') -Filter 'pets.json' -Recurse | Select-Object -First 1

function Get-CatalogIds {
    if (-not $pets) { return @() }
    try {
        $json = Get-Content -LiteralPath $pets.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
        return @($json.pet_catalog | Where-Object { $_.pet_id } | ForEach-Object { [string]$_.pet_id })
    } catch { return @() }
}

$catalog = Get-CatalogIds
$catSet  = @{}
foreach ($c in $catalog) { $catSet[$c] = $true }

while ($true) {
    $files = @(Get-ChildItem -LiteralPath $iconDir -Filter '*.png')
    $ids   = @($files | ForEach-Object { if ($_.Name -match '^tex_icon_pet_(\d+)_\d+') { $matches[1] } } | Sort-Object -Unique)

    $inCat  = @($ids | Where-Object { $catSet.ContainsKey($_) })
    $extra  = $ids.Count - $inCat.Count
    $total  = $catalog.Count

    $state = 'unknown'; $msg = ''
    try {
        $s = Get-Content -LiteralPath $status -Raw -Encoding UTF8 | ConvertFrom-Json
        $m = $s.mods | Where-Object { $_.id -eq 'kibo.iconexport' }
        if ($m) { $state = $m.state; $msg = $m.message }
        $rt = $s.runtime
    } catch { $rt = 'no-status' }

    $pct = 0
    if ($total -gt 0) { $pct = [math]::Round(100.0 * $inCat.Count / $total, 1) }
    $barWidth = 40
    $fill = [int]($barWidth * $pct / 100)
    $bar = ('#' * $fill).PadRight($barWidth, '.')

    Write-Host ''
    Write-Host ('  AzurLua icon harvester   ' + (Get-Date -Format 'HH:mm:ss')) -ForegroundColor Cyan
    Write-Host ('  runtime : ' + $rt + '   mod : ' + $state) -ForegroundColor DarkGray
    Write-Host ('  png     : ' + $files.Count + ' files, ' + $ids.Count + ' species (' + $extra + ' outside catalog)') -ForegroundColor White
    Write-Host ('  catalog : [' + $bar + '] ' + $pct + '%  (' + $inCat.Count + '/' + $total + ')') -ForegroundColor Green
    Write-Host ('  status  : ' + $msg) -ForegroundColor DarkGray
    Write-Host ''
    Write-Host '  keep scrolling in game; Ctrl+C to stop' -ForegroundColor DarkGray

    if ($Once) { break }
    Start-Sleep -Seconds 2
    Clear-Host
}
