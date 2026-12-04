import os
import argparse
import json
import hashlib
import re
from pathlib import Path
import subprocess
import zipfile
from datetime import datetime, timedelta, timezone

REPO = Path(__file__).resolve().parent
parser = argparse.ArgumentParser(description='Build an AzurLua Windows portable ZIP.')
parser.add_argument('--output-directory', type=Path, default=Path(r'E:\蓝色星原工具\奇波管理工具'))
parser.add_argument('--manager-only', action='store_true', help='Package only the manager and runtime.')
args = parser.parse_args()
OUT_DIR = args.output_directory.resolve()
OUT_MOD_ZIP = OUT_DIR / 'home.inventory.zip'
DIST_EXE = REPO / 'dist' / 'AzurLuaModManager.exe'

version_header = (REPO / 'native' / 'version.hpp').read_text(encoding='ascii')
host_version = re.search(r'AZURLUA_HOST_VERSION "([0-9.]+)"', version_header).group(1)
build_version = re.search(r'AZURLUA_BUILD_VERSION "([0-9.]+)"', version_header).group(1)
release_batch = (REPO / 'RELEASE_BATCH').read_text(encoding='ascii').strip()
if not re.fullmatch(r'r[1-9][0-9]*', release_batch):
    raise SystemExit('RELEASE_BATCH must contain a batch number such as r1.')
runtime_name = f'AzurLuaHost.{host_version}.dll'
package_timestamp = datetime.now(timezone(timedelta(hours=8))).strftime('%Y%m%d-%H%M%S')
package_version = f'{build_version}-{release_batch}-{package_timestamp}'
OUT_ZIP = OUT_DIR / f'AzurLua-Portable-{package_version}.zip'

# 便携包的所有二进制都取自本次 build.ps1 的产物与仓库源码，不再依赖任何已部署目录。
built_host = REPO / 'dist' / 'AzurLuaHost.dll'
built_proxy = REPO / 'proxy' / 'build' / 'xinput1_4.dll'
built_bridge = REPO / 'dist' / 'AzurLuaLauncherBridge.exe'
built_setup = REPO / 'dist' / 'AzurLuaLauncherSetup.exe'
for binary in (built_host, built_proxy, built_bridge, built_setup):
    if not binary.is_file():
        raise SystemExit(f'请先运行 build.ps1 构建本次改动，缺少 {binary}')
OUT_DIR.mkdir(parents=True, exist_ok=True)

# 1. 编译最新 AzurLuaModManager.exe 到 dist\（补上代理与历史代理哈希资源）
csc = os.path.join(os.environ['WINDIR'], r'Microsoft.NET\Framework64\v4.0.30319\csc.exe')
(REPO / 'dist').mkdir(parents=True, exist_ok=True)
hash_file = REPO / 'build' / 'proxy.sha256'
hash_file.parent.mkdir(exist_ok=True)
hash_file.write_text(hashlib.sha256(built_proxy.read_bytes()).hexdigest(), encoding='ascii')

cmd = [
    csc, '/nologo', '/utf8output', '/target:winexe', '/platform:x64', '/optimize+',
    f'/out:{DIST_EXE}',
    '/resource:manager\\legacy-proxies.sha256,azurlua.legacy-proxies.sha256',
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/win32icon:manager\\icons\\app.ico',
    '/win32manifest:manager\\app.manifest',
    '/resource:manager\\icons\\app.png,app_icon.png',
    'manager\\Core.cs', 'manager\\LightThemeUi.cs', 'manager\\Program.cs',
    'manager\\ManagerShell.cs', 'manager\\ModUi.cs', 'manager\\ModUiForm.cs',
    'manager\\ModCatalog.cs', 'manager\\ModUpdater.cs', 'manager\\CatalogForm.cs',
    f'/resource:{hash_file},azurlua.proxy.sha256',
]
res = subprocess.run(cmd, cwd=REPO, capture_output=True, text=True)
if res.returncode != 0:
    print(res.stdout)
    print(res.stderr)
    raise SystemExit(f'csc failed: {res.returncode}')
print('Compiled:', DIST_EXE)

# 1b. 启动器桥接程序用同一份 manager 源码，必须一起重编，否则包里会混入旧逻辑
DIST_BRIDGE = REPO / 'dist' / 'AzurLuaLauncherBridge.exe'
bridge_cmd = [
    csc, '/nologo', '/utf8output', '/target:exe', '/platform:x64', '/optimize+',
    '/main:AzLua.LauncherBridge',
    f'/out:{DIST_BRIDGE}',
    '/resource:manager\\legacy-proxies.sha256,azurlua.legacy-proxies.sha256',
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/win32icon:manager\\icons\\app.ico',
    '/win32manifest:manager\\app.manifest',
    '/resource:manager\\icons\\app.png,app_icon.png',
    'manager\\Core.cs', 'manager\\LightThemeUi.cs', 'manager\\Program.cs',
    'manager\\ManagerShell.cs', 'manager\\ModUi.cs', 'manager\\ModUiForm.cs',
    'manager\\ModCatalog.cs', 'manager\\ModUpdater.cs', 'manager\\CatalogForm.cs',
    'manager\\LauncherBridge.cs',
    f'/resource:{hash_file},azurlua.proxy.sha256',
]
res = subprocess.run(bridge_cmd, cwd=REPO, capture_output=True, text=True)
if res.returncode != 0:
    print(res.stdout)
    print(res.stderr)
    raise SystemExit(f'bridge csc failed: {res.returncode}')
print('Compiled:', DIST_BRIDGE)

# 2. 准备纯净无隐私 settings.json 与使用说明
clean_settings = {
    "Game": "",
    "Launcher": "",
    "RuntimeLibrary": runtime_name,
    "Enabled": {} if args.manager_only else {"home.inventory": False},
    "ManagerHotkey": {
        "key": 45,
        "control": False,
        "alt": False,
        "shift": False
    },
    "ManagerHotkeyEnabled": True
}

mod_instructions = '点击「导入 ZIP」添加模组，勾选需要启用的模组' if args.manager_only else '在左侧列表勾选需要启用的模组（内置「奇波/家园数据导出」纯只读模组，也可点「导入 ZIP」导入其他模组）'
readme_txt = f"""AzurLua 轻量中文管理器（开箱即用绿色版 v{package_version}）
====================================================

本整合包不包含任何个人配置、游戏路径或存档数据，解压到任意纯英文或中文目录（建议避开 OneDrive 桌面）即可使用。

【3 步上手】
1. 双击运行 AzurLuaModManager.exe。
2. 点击右上角「设置」，分别选择你电脑上的：
   - 游戏本体：AzurPromilia_Game\\AzurPromilia.exe
   - 官方启动器：launcher.exe
   然后点击「保存」。
3. 回到主界面：
   - 点击「切为注入模式」（会自动把代理 DLL 和引导配置写入你的游戏目录）；
   - {mod_instructions}；
   - 点击「打开启动器」正常进游戏即可。

【已有 AzurLua 安装】
如果游戏已接入 AzurLua，保存游戏路径后直接点「启动前自检」。游戏关闭时，管理器会识别已知版本的代理，并在运行时路径不符时备份原引导配置、重新绑定到当前绿色版。无法识别的代理会保留原样。

【常用功能】
- 一键纯净/注入切换：游戏关闭时可随时切回「纯净模式」，自动清空游戏目录内的代理文件。
- 数据导出位置：启用「奇波/家园数据导出」进入大世界后，数据会导出到本目录的
  state\\home.inventory\\inventory.json 与 pets.json（默认仅导出一次，可在「模组配置」开启定时刷新）。
- 窗口置顶 / 删除模组 / 长回执滚动查看（双击回执可弹大窗）。

【卸载】
本包为绿色版，卸载即删除整个解压目录。游戏目录中的 xinput1_4.dll 与 azurlua-bootstrap.ini
请先在主界面「切为纯净模式」清理，再删除本目录；官方安装器版用户请使用安装目录中的 Uninstall.exe。

【免责声明】
本工具仅供个人本地数据统计与学习研究，使用第三方加载器相关风险请自行评估。
"""

# 3. 组装载荷。全部来自仓库与 dist，避免发布旧二进制。
files_to_pack = [
    (DIST_EXE, 'AzurLuaModManager.exe'),
    (built_host, runtime_name),
    (built_bridge, 'AzurLuaLauncherBridge.exe'),
    (built_setup, 'AzurLuaLauncherSetup.exe'),
    (REPO / 'LICENSE', 'LICENSE'),
    (REPO / 'runtime' / 'bootstrap.lua', 'runtime/bootstrap.lua'),
    (built_proxy, 'proxy_stash/xinput1_4.dll'),
    (REPO / 'catalog' / 'mods.json', 'catalog/mods.json'),
    (REPO / 'launcher' / 'integration.js', 'launcher/integration.js'),
    (REPO / 'vendor' / 'lua' / 'LICENSE', 'licenses/Lua.txt'),
    (REPO / 'vendor' / 'minhook' / 'LICENSE.txt', 'licenses/MinHook.txt'),
]
mod_files = ('mod.ini', 'main.lua', 'config.ui.json', 'README.md')
if not args.manager_only:
    mod_dir = REPO / 'mods' / 'home.inventory'
    if not mod_dir.is_dir():
        mod_dir = REPO.parent / 'AzurLua-Mods' / 'mods' / 'home.inventory'
    if not mod_dir.is_dir():
        raise SystemExit(f'找不到 home.inventory 模组目录：{mod_dir}')
    files_to_pack.extend((mod_dir / name, f'mods/home.inventory/{name}') for name in mod_files)

for src, _ in files_to_pack:
    if not Path(src).is_file():
        raise SystemExit(f'Missing required file: {src}')

# 4. 打包纯净开箱即用整合包 ZIP
prefix = 'AzurLua-Portable'
with zipfile.ZipFile(OUT_ZIP, 'x', compression=zipfile.ZIP_DEFLATED) as zf:
    for src, arc in files_to_pack:
        zf.write(src, arcname=f'{prefix}/{arc}')
    zf.writestr(f'{prefix}/settings.json', json.dumps(clean_settings, ensure_ascii=False, indent=2))
    zf.writestr(f'{prefix}/使用说明.txt', readme_txt.encode('utf-8-sig'))

# 5. 同步打包单插件 home.inventory.zip
if not args.manager_only:
    with zipfile.ZipFile(OUT_MOD_ZIP, 'w', compression=zipfile.ZIP_DEFLATED) as zf:
        for fn in mod_files:
            zf.write(mod_dir / fn, arcname=f'home.inventory/{fn}')
    print(f'Packed {OUT_MOD_ZIP}: {OUT_MOD_ZIP.stat().st_size/1024:.1f} KB')

# 6. 隐私与完整性校验
required = {
    f'{prefix}/launcher/integration.js',
    f'{prefix}/catalog/mods.json',
    f'{prefix}/runtime/bootstrap.lua',
    f'{prefix}/{runtime_name}',
    f'{prefix}/proxy_stash/xinput1_4.dll',
}
with zipfile.ZipFile(OUT_ZIP, 'r') as zf:
    assert zf.testzip() is None, 'Corrupt ZIP payload'
    names = zf.namelist()
    print(f'Packed {OUT_ZIP}: {len(names)} files, {OUT_ZIP.stat().st_size/1024:.1f} KB')
    for n in names:
        assert not any(bad in n.lower() for bad in ('state/', 'logs/', 'backups/', 'status.json', 'azurlua-bootstrap.ini', 'catalog-cache', 'install-manifest')), f'Privacy leak: {n}'
        print(' ', n)
    missing = required - set(names)
    assert not missing, f'Missing payload: {sorted(missing)}'
    assert hashlib.sha256(zf.read(f'{prefix}/proxy_stash/xinput1_4.dll')).hexdigest() == hash_file.read_text().strip(), 'Proxy hash mismatch'
    assert zf.read(f'{prefix}/{runtime_name}') == built_host.read_bytes(), 'Host DLL differs from dist'
    assert zf.read(f'{prefix}/runtime/bootstrap.lua') == (REPO / 'runtime' / 'bootstrap.lua').read_bytes(), 'Bootstrap differs from repo'
    assert json.loads(zf.read(f'{prefix}/settings.json'))['RuntimeLibrary'] == runtime_name, 'RuntimeLibrary mismatch'
    assert not any('Uninstall.exe' in n for n in names), 'Portable layout must not ship the installer-only Uninstall.exe'
    if args.manager_only:
        assert not any(n.startswith(f'{prefix}/mods/') for n in names), 'Manager package must not ship private mods'
print('All payload checks passed.')
print(f'PORTABLE_ZIP={OUT_ZIP}')
