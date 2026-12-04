# AzurLua

> [!WARNING]
> **重要免责声明 / IMPORTANT DISCLAIMER**
>
> **本项目仅用于学习、研究与技术交流，为非官方项目。使用风险由使用者自行承担。**
>
> 风险包括但不限于：**账号警告、限制或封禁，游戏崩溃、卡顿或无法启动，进度、配置或文件损坏与丢失，模组冲突、版本不兼容，以及由此产生的其他损失。**
>
> 作者及维护者不保证项目的安全性、稳定性、兼容性或持续可用性；在适用法律允许的最大范围内，**不对上述后果及相关损失承担责任**。使用前请自行了解并遵守适用法律、游戏用户协议及平台规则，备份重要数据。
>
> **Educational and research purposes only. Unofficial project; use at your own risk. No warranty or liability to the fullest extent permitted by applicable law.** See [完整免责声明 / Full disclaimer](DISCLAIMER.md).

**Lua mod loader and EXE manager for Azur Promilia, with an optional online mod catalog.**

Author: **horizon8964** · Version **0.2.19** · Windows x64 · [MIT](LICENSE)

The **AzurLua repository and installer contain no mods**. Mod sources and ZIP releases belong in each mod’s separate repository. Install optional mods separately as ZIP files. The manager remains a standalone Windows EXE and supports enabling, disabling, importing, configuring and safely reloading Lua modules.

## 绿色版发布规则

AzurLua 的 GitHub Releases 始终只保留最新一条已发布的绿色版。先上传新包，下载核对 SHA-256 并确认新 Release 已发布，然后删除上一条 Release，保留历史 Git 标签。

绿色包名使用 `AzurLua-Portable-<版本>-<yyyyMMdd-HHmmss>.zip`，Release 标签使用 `v<版本>-<yyyyMMdd-HHmmss>`。时间戳取打包时的北京时间（UTC+8）。从与 GitHub 同步的干净 `main` 分支执行以下脚本，自动构建、验证、发布并清理旧 Release。

```powershell
.\tools\publish-portable.ps1 -Notes '本次发布的更新说明'
```

脚本会把 `-Notes` 同时写入 README 的版本更新日志和 GitHub Release。发布包包含管理器和运行时，模组从独立仓库获取。

## 版本更新日志

<!-- release-changelog -->

### v0.2.19-20261204-233946

- 模组列表支持拖动和 Ctrl+↑/↓ 排序，重开管理器后保留顺序。拖动时显示浮动卡片和插入线，并支持边缘滚动。
- 统一浮动卡片与列表的字体渲染，减少鼠标划过模组行时的重绘闪烁。
- 改进管理器提权失败时的回退行为，并记录启动和退出诊断日志。
- 发布 Windows x64 绿色包，解压后即可打开管理器。模组可按需单独导入。

## Fork 说明

本仓库 Fork 自原作者 **horizon8964** 的官方项目：[horizon8964/AzurLua](https://github.com/horizon8964/AzurLua)（基于 `v0.2.19`），原项目核心代码与版权归原作者所有，继续遵循原项目 [MIT](LICENSE) 开源协议。

## 本分支更新内容

1. **全新极简浅色风 UI 重构 & 高 DPI 锐利渲染**
   - 采用极浅冷灰画布 + 纯白圆角卡片 + 自绘无表头模组列表与彩色状态胶囊，彻底取代旧版深色原生控件与白色表头。
   - 启用 Per-Monitor V2 高 DPI 感知，高分屏下字体、边框与圆角按原生像素清晰渲染。
   - 左列表 + 右详情双栏布局，将路径配置、自检、快捷键、接入启动器、日志、卸载等低频项统一收纳进「设置与工具」弹窗，并重写了风格统一的自绘浅色提示弹窗。
2. **纯净模式 / 注入模式一键切换**
   - 顶部状态卡片实时展示当前状态（`● 纯净模式` / `● 注入模式` / `● 代理文件不完整`）与运行时连接信息。
   - **切为纯净模式**：确认游戏目录中的文件属于 AzurLua 后移除代理 DLL 与引导 INI，并在运行时目录的 `proxy_stash/` 保留可恢复的代理 DLL。纯净模式下，自检会提示如何重新启用注入。
   - **切为注入模式**：从 `proxy_stash/` 放回代理 DLL，并写入指向当前管理器的引导配置。
   - **启动前自检**：游戏关闭时可识别已知版本的 AzurLua 代理，备份旧引导配置并修复运行时路径。引导配置按 Windows INI 接口支持的 UTF-16 LE 编码写入，可使用中文路径。
   - 切换前自动检测游戏进程，避免游戏运行期间误操作。
3. **窗口置顶开关（点击高亮）**
   - 取消打开或按快捷键呼出管理器时的默认强制置顶。
   - 右上角新增 **窗口置顶** 按钮，点击后高亮显示为 `★ 已置顶` 并置顶窗口，再次点击即可取消置顶。
4. **定制蓝原配色几何流线 M 应用图标**
   - 内置多分辨率圆角透明图标（`manager/icons/app.ico`、`app.png`），统一应用于 EXE 文件、窗口标题栏、任务栏、托盘与界面左上角品牌区。
5. **管理器快捷编译脚本**
   - 新增 [build-manager.ps1](build-manager.ps1)，使用系统自带的 .NET Framework 4.x `csc.exe` 即可单独编译 `AzurLuaModManager.exe`，无需安装 Visual Studio C++ 构建工具。
