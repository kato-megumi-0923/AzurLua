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

## Fork 说明

本仓库 Fork 自原作者 **horizon8964** 的官方项目：[horizon8964/AzurLua](https://github.com/horizon8964/AzurLua)（基于 `v0.2.19`），原项目核心代码与版权归原作者所有，继续遵循原项目 [MIT](LICENSE) 开源协议。

## 本分支更新内容

1. **纯净模式 / 注入模式一键切换**
   - 管理器右上角实时展示当前状态（`● 纯净模式` / `● 注入模式` / `● 代理文件不完整`）。
   - 底部操作栏新增一键切换按钮：
     - **切为纯净模式**：从游戏目录彻底移除 `xinput1_4.dll` 与 `azurlua-bootstrap.ini`（自动备份至运行时目录下的 `proxy_stash/`），无需使用 Mod 时保持游戏目录纯净。
     - **切为注入模式**：从 `proxy_stash/` 将代理文件重新放回游戏目录，下次启动游戏即可加载 Lua 运行时。
   - 切换前自动检测游戏进程，避免游戏运行期间误操作。
2. **窗口置顶开关（点击高亮）**
   - 取消打开或按快捷键呼出管理器时的默认强制置顶。
   - 工具栏新增 **窗口置顶** 按钮，点击后按钮高亮显示为 `★ 已置顶` 并置顶窗口，再次点击即可取消置顶。
3. **管理器快捷编译脚本**
   - 新增 [build-manager.ps1](build-manager.ps1)，使用系统自带的 .NET Framework 4.x `csc.exe` 即可单独编译 `AzurLuaModManager.exe`，无需安装 Visual Studio C++ 构建工具。
