# kibo.iconexport — 奇波图标导出

只读工具：把游戏里已经加载的奇波像素图标（`tex_icon_pet_<pet_id>_<变体>`）导出为 PNG。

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

导出目录可在管理器设置里改（`outdir`），留空则用 `<安装目录>\state\kibo.iconexport\icons`。
模组沙箱没有 `debug`/`os`，拿不到自身路径，所以路径只能由配置注入，不能自动推导。

## 色彩空间

图集纹理标记为 Linear，但默认构造的 RenderTexture 是 sRGB，写入时会多做一次
linear→sRGB 编码，结果是整体发灰、黑边变浅（真实值 38 被存成 111）。

所以 RenderTexture 必须显式指定 `RenderTextureReadWrite.Linear`：

```lua
local rt = CS.UnityEngine.RenderTexture(w, h, 0, RenderTextureFormat.ARGB32,
                                        RenderTextureReadWrite.Linear)
```

旧版本导出的文件可以用 `python tools/fix-color.py <目录>` 反变换还原。

## 资源与生命周期

每张图会临时创建 `RenderTexture` 和 `Texture2D`。`Release()` 只归还表面，托管对象必须再
`Object.Destroy()`，否则连续导出几百张会累积原生纹理（显存不释放）。

去重表 `L_GameTpl.__iconseen` 只在内存里，重启游戏后为空。所以扫描时会先查
`File.Exists`，磁盘上已有的直接标记跳过，不会重导覆盖。

停用模组时 `on_stop` 会摘掉挂在 `L_GameTpl` 上的协程句柄并清空去重表，
否则协程会一直留在游戏侧。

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
