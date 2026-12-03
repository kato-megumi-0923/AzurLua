# kibo.cardshot — 奇波立绘截图

只读工具：在奇波详情页隐藏 UI，以 3 倍超采样截取完整角色，并把卡片屏幕范围写出来供裁切脚本使用。

## 为什么不是离屏渲染

奇波在详情页里是**实时 3D 骨骼模型**，不是 2D 立绘：没有 SpriteRenderer、没有 Spine、图集里也没有大图。

试过自己渲染，走不通：

- 手动建相机 → 全黑
- 克隆主相机再 `Render()` → 全黑
- 手动启用被禁用的 SkinnedMeshRenderer → 全黑

原因是项目用自定义 SRP（`Lens Render Pipeline`）。SRP 下 `Camera.Render()` 不生效，绘制由它自己的 `RenderPipeline.Render()` 驱动。全场景 4 个相机也都没有渲染到 RenderTexture 的。

所以只能让游戏自己渲染，再以超采样方式取像素。

## 做法

```
ScreenCapture.CaptureScreenshot(path, 3)   → 7680×4320（基础 2560×1440 的 3 倍）
```

3 倍是 Unity 原生超采样，按 3 倍密度重画一帧，不是放大插值。

截图前隐藏 UI，分五类规则：

| 类别 | 判据 |
|---|---|
| 文字 | 所有 `TextMeshProUGUI.enabled = false` |
| 装饰图标 | 精灵名黑名单 + 名称含 `icon` |
| 元素按钮 | GameObject 名 `element` / `subElement` / `elementBg` / `elementFrame` |
| 属性徽章 | 祖先链含 `cellPetTrainOption` |
| 边缘杂项 | 按屏幕矩形定位的小元素 |

**关键坑：坐标必须逐角转换。** 画布是 Screen Space - Camera，`RectTransform.position` 是世界坐标，直接当屏幕坐标用会全部错位。要用 `GetWorldCorners()` 取四角，再逐个 `RectTransformUtility.WorldToScreenPoint()`。

属性徽章那批靠尺寸和坐标都定位不到，最后是靠**层级关系**（`cellPetTrainOption` 的子孙）才一网打尽的。

## 用法

1. 模组目录放进 `<安装目录>/mods/`，管理器里启用
2. 游戏里打开奇波详情页，选中要截的奇波
3. 启用模组 → 自动隐藏 UI、截图、恢复
4. 跑裁切脚本：

```bash
python tools/cardshot.py --name 粉蝶
```

输出：`state/kibo.cardshot/raw.png`（8K 原图）+ `rect.txt`（归一化裁切范围）+ 裁切后的成品。

## 写盘与生命周期

`CaptureScreenshot` 是帧末异步写盘，固定等待不可靠：4 倍超采样可能超过 2.5 秒，
1 倍又白白多等。所以改成轮询文件大小——连续两次相同且非零才算写完，另加 12 秒保底。

隐藏的 UI 引用存在 `L_GameTpl.__cardshot_saved`。等待期内被停用或中途报错时，
`on_stop` 会补一次还原，否则界面会一直停在被隐藏的状态。

每张截图存成 `raw_<时间戳>.png` + 同名 `.rect`，不覆盖旧的。可以连着截多只，
最后 `python tools/cardshot.py --all` 一次性裁完；裁过的会写 `.rect.done` 标记。

## 已知限制

- 分辨率受卡片大小限制，裁完约 2100×1950
- 卡片金色边框会保留（角色的翅膀压在框上，裁掉会切边）
- 截图瞬间 UI 会消失约 2.5 秒
- 截图目录由 `outdir` 配置项决定，留空则用 `<安装目录>\state\kibo.cardshot`
