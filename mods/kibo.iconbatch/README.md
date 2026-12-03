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

分批处理，每批请求 N 个物种的基础帧 + `s1..s4` 的帧，等待后导出本批范围内已就绪的精灵。
分批是为了控制峰值显存——一次请求全部会把几千张 96×96 纹理同时压进内存。

## 产物

默认输出 `<安装目录>\state\kibo.iconbatch\icons`，文件名与游戏资源同名，
配合 `tools/pack-icons.py` 重命名为 `NO._pet_id_名称.png`。
