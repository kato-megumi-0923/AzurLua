# Optional mods

Each mod is maintained in its own repository by **horizon8964**. No mod source or implementation is included in the AzurLua repository or installer.

| Repository | Function |
|---|---|
| AzurLua-TrialParty | Three-slot local character/loadout selection |
| AzurLua-FirstPerson | First-person camera; default F7 |
| AzurLua-NoFade | Close-angle character visibility |
| AzurLua-Wardrobe | Local outfit display |
| AzurLua-UID | Local UID/name display |
| [AzurLua-Dorm](https://github.com/horizon8964/AzurLua-Dorm) | Local residency and exclusive interiors; Misha, Xiaoyu and Peipei tested |
| [AzurLua-PartsHide](https://github.com/horizon8964/AzurLua-PartsHide) | F10 part visibility editor, named presets and free camera; manager 0.2.19+ |

Download the desired ZIP from the corresponding repository and use **导入 Lua 模组** in the EXE manager. Imports start disabled; upgrades preserve existing mods and settings.

## Newly supported optional modules

- [AzurLua-Vehicles](https://github.com/horizon8964/AzurLua-Vehicles/releases/latest): select a locally installed vehicle in **模组配置**, ride, and press **T** to dismount. Requires manager 0.2.14+ for the selection UI.
- [AzurLua-Jenga](https://github.com/horizon8964/AzurLua-Jenga/releases/latest): manual mouse placement succeeds; no F9 or automatic clicking.
- [AzurLua-Wardrobe 0.1.2](https://github.com/horizon8964/AzurLua-Wardrobe/releases/tag/v0.1.2): fixes skin-specific ultimate skill slot bindings.

All module source and ZIP payloads remain in their own repositories. The loader installer has an empty mod directory on fresh installation.

AzurLua 0.2.19+ provides online updates under **获取模组 → 可更新**, preserving switches, settings and presets. NoFade 0.1.2 also prevents dorm characters fading at close camera positions. Previous module files remain in `backups/mod-updates` after updates.


## 2026-11-30 module updates

- [FirstPerson 0.1.2](https://github.com/horizon8964/AzurLua-FirstPerson/releases/tag/v0.1.2): F7 camera and F9 HUD toggle, separate custom shortcuts, optional first-person automatic HUD hiding. Requires manager 0.2.19+ for its configuration UI. Disable the old standalone hud.hide before updating.
- [UID 0.2.4](https://github.com/horizon8964/AzurLua-UID/releases/tag/v0.2.4): cached UID/name maintenance, page-event discovery and UI group adaptation reduce repeated full-tree scans; existing preferences remain intact.

Open **获取模组 → 可更新**, refresh, and update the desired modules. The loader remains 0.2.19 and its installer contains no modules.

## Kibo tooling modules

Modules for exporting pet (奇波) data, pixel icons and portrait art. Source and tooling live in a single private repository rather than one repository per module, because they share the same asset paths and exporters.

| Repository | Function |
|---|---|
| [AzurLua-Mods](https://github.com/kato-megumi-0923/AzurLua-Mods) | `home.inventory` dumps the pet roster to JSON; `kibo.iconbatch` loads every species' icon frames directly from the asset bundle, including alt-colour skins the player does not own; `kibo.iconexport` harvests icons from pages as they are browsed; `kibo.cardshot` captures full-body art from the detail page at 3x supersampling |

The icon modules depend on one non-obvious detail: the pixel icons are addressed at `UI/Texture/PetPixelIcon/`, while the pet config table advertises `UI/Icon/PetPixelIcon/`. A wrong key parks the load request instead of failing, so the correct prefix was only recoverable from a live `LFrameAnimSpriteImage.m_FramePaths`.
