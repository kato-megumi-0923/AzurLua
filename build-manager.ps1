$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Path dist -Force | Out-Null

foreach ($p in @(Get-Process -Name AzurLuaModManager -ErrorAction SilentlyContinue)) {
    $p.CloseMainWindow() | Out-Null
    if (-not $p.WaitForExit(1500)) { Stop-Process -Id $p.Id -Force }
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$refs = @(
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll'
)
$resources = @(
    '/resource:manager\legacy-proxies.sha256,azurlua.legacy-proxies.sha256',
    '/win32icon:manager\icons\app.ico',
    '/win32manifest:manager\app.manifest',
    '/resource:manager\icons\app.png,app_icon.png'
)
if(Test-Path -LiteralPath 'proxy\build\xinput1_4.dll'){
    New-Item -ItemType Directory -Path build -Force | Out-Null
    (Get-FileHash -LiteralPath 'proxy\build\xinput1_4.dll' -Algorithm SHA256).Hash | Set-Content -LiteralPath 'build\proxy.sha256' -Encoding Ascii
    $resources += '/resource:build\proxy.sha256,azurlua.proxy.sha256'
}
& $csc /nologo /utf8output /target:winexe /platform:x64 /optimize+ `
    /out:dist\AzurLuaModManager.exe @refs @resources `
    manager\Core.cs manager\LightThemeUi.cs manager\Program.cs manager\ManagerShell.cs `
    manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs `
    manager\ModUpdater.cs manager\CatalogForm.cs

if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码: $LASTEXITCODE" }
Write-Output "编译成功: $PSScriptRoot\dist\AzurLuaModManager.exe"

$target = 'E:\AzurLuaModLoader\AzurLuaModManager.exe'
if (Test-Path 'E:\AzurLuaModLoader') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'dist\AzurLuaModManager.exe') -Destination $target -Force
    Write-Output "已部署到: $target"
}
