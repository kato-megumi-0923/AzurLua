# kibo.iconexport — 奇波图标导出

只读工具：把游戏里已经加载的奇波像素图标导出为 PNG。

图标名有两种形式，都要匹配：

```
tex_icon_pet_<pet_id>_<变体>          基础皮肤
tex_icon_pet_<pet_id>_s<皮肤>_<变体>  带皮肤（异色/特殊个体）
```

只匹配前一种会漏掉所有异色个体——同一个物种的基础皮肤是蓝色，异色个体是粉色，
两种配色是**两张不同的图**，不是染色。

## 为什么是运行时导出

游戏的资源包（`AzurPromilia_Data/.res`）是 Unity 2022.3 的 ArchiveStorage 加密封装，离线解包需要密钥。本工具不碰加密，而是让游戏自己加载资源，再从内存里的 `Sprite` 取像素：

```
Resources.FindObjectsOfTypeAll(Sprite)   取全部已加载精灵（含未显示）
  → 按 ^tex_icon_pet_\d+_\d+$ 过滤
  → RenderTexture + Blit + ReadPixels    绕过 DXT5/BC 压缩不可读
  → ImageConversion.EncodeToPNG
  → File.WriteAllBytes
```

## 关键限制

**页面关闭后游戏会卸载图标。** 所以必须在卡片显示期间抓取，不能「翻完再收」。

**图鉴里的黑影是真图 + 染色**（`Image.color = 0.25,0.26,0.24`），导出的原始纹理是彩色的，比游戏里看到的更完整。只有「未知奇波」占位（`tex_icon_pet_001/002/003`）才是假图。

## 用法

1. 把本目录放进 `<安装目录>/mods/`
2. 在管理器里启用
3. 打开图鉴/仓库，逐页停留 2–3 秒
4. 图标写入 `<安装目录>/state/kibo.iconexport/icons/`

导出目录写死在 `main.lua` 的 `local dir = [[...]]`，路径不同时改这一行。

## 色彩空间

图集纹理标记为 Linear，但默认构造的 RenderTexture 是 sRGB，写入时会多做一次
linear→sRGB 编码，结果是整体发灰、黑边变浅（真实值 38 被存成 111）。

所以 RenderTexture 必须显式指定 `RenderTextureReadWrite.Linear`：

```lua
local rt = CS.UnityEngine.RenderTexture(w, h, 0, RenderTextureFormat.ARGB32,
                                        RenderTextureReadWrite.Linear)
```

旧版本导出的文件可以用 `python tools/fix-color.py <目录>` 反变换还原。

## 性能

每 0.2 秒处理 1 张（5 张/秒）。协程分片是为了避开运行时的 100 ms 回调预算——一次性批量导出会被强制中断。

奇波图标是 96×96 独立纹理，单张耗时 1–2 ms；如果改成批量导出，`ReadPixels` 的 GPU→CPU 同步会明显掉帧。

## 后续处理

```bash
python tools/pack-icons.py     # 重命名（NO._pet_id_名称.png）+ 总览图 + 打包
python tools/check-icons.py    # 增量检查：新增多少、还缺哪些（按 NO. 升序）
```

`pack-icons.py` 依赖 `state/kibo.iconprobe/allnames.txt`（`id|名称|iconographyNum|后缀`），
用一次性探针从 `L_GameTpl:getPetTpl()` 的 `getName` / `iconographyNum` 取得。
