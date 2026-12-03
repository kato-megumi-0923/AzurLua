# kibo.iconbatch — 奇波图标批量导出

只读：直接枚举游戏里的全部物种，主动加载每种皮肤的全部帧并导出 PNG。不需要翻页，也不需要拥有对应个体。

## 为什么能绕过「未拥有」

之前 `LoadAssetSync` 返回的操作对象永远停在 `Pending`，一度以为引擎封死了未拥有资产的读取。真正的原因是**路径前缀写错了**：

```
配置表 petPixelIcon : UI/Icon/PetPixelIcon/tex_icon_pet_500185_1.png   ← 错
实际资源路径        : UI/Texture/PetPixelIcon/tex_icon_pet_500185_1.png
```

`UI/Icon/` 不存在，加载请求就一直挂着不报错。换成 `UI/Texture/` 后立即完成。

真实路径是从 UI 组件的 `LFrameAnimSpriteImage.m_FramePaths` 里读出来的——游戏自己加载图标时会把完整路径填进去。

## 皮肤命名

```
tex_icon_pet_<id>_<帧>            基础配色
tex_icon_pet_<id>_s<皮肤>_<帧>    异色配色，皮肤号对应存档里的 color 值
```

每个物种基础配色有 8 帧；异色皮肤也各有 8 帧。不存在的皮肤会被跳过（请求挂起但不报错）。

## 枚举物种

```lua
local all = L_GameTpl:getPetTpl():getAllTpl()
-- 返回按 id 作键的表：all[500001] = row，不是数组
```

## 流程

每个批次分三步：

| 阶段 | 动作 |
|---|---|
| 1 | 只请求首帧（基础 + `s1..sN`），用来判断这套皮肤到底存不存在 |
| 2 | 对已确认存在的皮肤补齐 2..8 帧 |
| 3 | 导出并推进游标 |

先探首帧再补帧，省掉绝大部分无效请求：不存在的皮肤只留 1 个挂起请求，而不是 8 个。
实测总请求从 10320 降到 3215。

每批默认只处理 5 个物种。单次 `DoString` 要在同一帧里连发数十次加载、做完所有回读和 PNG 编码，
而单次回调有 100ms 预算——批次开太大会掉帧甚至被中断。

分批只摊平卡顿，已加载的纹理仍会累积。所以每隔 `unload_every` 批（默认 8）调一次
`Resources.UnloadUnusedAssets()` 回收；设为 0 可关闭。

`maxskin` 是**异色套数上限**，0 表示只导基础配色，4 表示额外尝试 `s1..s4`。

## 产物

默认输出 `<安装目录>\state\kibo.iconbatch\icons`，文件名与游戏资源同名，
配合 `tools/pack-icons.py` 重命名为 `NO._pet_id_名称.png`。
