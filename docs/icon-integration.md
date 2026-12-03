# 奇波图标接入说明

给 box 开发用。说明图标库的结构、如何从存档数据定位到具体图标文件，以及几个容易踩的坑。

---

## 1. 数据来源

**存档导出**（由 `home.inventory` 插件生成）：

```
<安装目录>\state\home.inventory\<玩家UID>\pets.json
```

顶层结构：

```json
{
  "player_name": "...",
  "total_pets": 436,
  "unique_species": 150,
  "pets": [ { ... }, { ... } ]
}
```

每只宠物的关键字段：

| 字段 | 类型 | 说明 |
|---|---|---|
| `pet_id` | int | 物种 ID，如 `500185` |
| `name` | string | 玩家起的昵称，**不是物种名** |
| `color` | int | **配色编号 0–3，决定用哪套图标** |
| `special` | int | 星彩/特殊特效等级，**不影响图标** |
| `is_flash` | bool | 闪光特效，**不影响图标** |
| `is_color` | bool | ⚠️ 「外观特殊」总开关，**不要用来选图标**（见第 4 节） |
| `guid` | string | 个体唯一 ID |

**图标库**：

```
E:\蓝色星原工具\奇波管理工具\奇波图标\
```

同目录下有 `manifest.csv`，每张图一行，可直接查表，不必自己拼文件名。

> `total_pets` / `unique_species` 是**这名玩家自己**的数量（示例 436 / 150），和图标库的 221 个物种无关，别混用。

---

## 2. 图标文件命名

```
<图鉴号>_<pet_id>_<物种名>.png            基础配色
<图鉴号>_<pet_id>_s<配色>_<物种名>.png    异色配色
<...>_v2.png ~ _v8.png                    同配色的其余帧
```

实例：

```
171_500185_森彩灵蝶.png        基础配色（深蓝）
171_500185_s1_森彩灵蝶.png     异色 1（浅蓝）
171_500185_s2_森彩灵蝶.png     异色 2（金黄）
171_500185_s3_森彩灵蝶.png     异色 3（粉红）
171_500185_s3_森彩灵蝶_v2.png  异色 3 的第 2 帧
```

- `<图鉴号>` 可能带字母后缀，共 15 个：`11A_500748_...`、`13A_500024_s1_菜鸡.png`、`54A_500296_帕莫拉.png`
- 有 8 个物种没有图鉴号，前缀是 `0`：`0_500061_谜狼.png`、`0_500062_黯灵狼.png`
- 物种名里的 `/ \ : * ? " < > |` 已替换为 `_`
- **每套配色固定 8 帧**，`_v1` 即无后缀那张。做静态图标用第 1 帧即可，做动效用全部 8 帧

## 2.1 规模

| 项 | 数量 |
|---|---|
| 基础配色物种 | 221 |
| 异色配色套数 | 54（`s1` 46 个 / `s2` 4 个 / `s3` 4 个） |
| 文件总数 | 2200（221×8 + 54×8） |

---

## 3. 定位规则

**唯一判据是 `color`**：

```
color = 0  →  基础配色（无 _s 段）
color = N  →  _sN 配色（N = 1, 2, 3）
```

Python：

```python
import csv
from pathlib import Path

ICON_DIR = Path(r'E://蓝色星原工具//奇波管理工具//奇波图标')

def build_index():
    """(pet_id, skin) -> 首帧文件名"""
    idx = {}
    with open(ICON_DIR / 'manifest.csv', encoding='utf-8-sig') as fh:
        for row in csv.DictReader(fh):
            if row['variant'] != '1':      # CSV 里全是字符串
                continue
            idx.setdefault((int(row['pet_id']), row['skin']), row['file'])
    return idx

def icon_for(pet, idx):
    skin = str(pet['color']) if pet['color'] else ''
    return (idx.get((pet['pet_id'], skin))          # 精确匹配
            or idx.get((pet['pet_id'], '')))        # 回退基础配色
```

JavaScript：

```js
function iconFile(entry, pet) {
  const skin = pet.color ? `_s${pet.color}` : '';
  return `${entry.no}_${pet.pet_id}${skin}_${entry.name}.png`;
}
```

推荐流程：先读 `manifest.csv` 建索引，键为 `(pet_id, skin)`，再用 `pet.color` 查。这样能天然处理「该物种没有这套配色」的情况。

```js
// 建索引（manifest.csv 解析出来是字符串，variant 要转数字）
const index = new Map();
for (const row of manifest) {
  const key = `${row.pet_id}|${row.skin || ''}`;
  if (Number(row.variant) === 1 && !index.has(key)) index.set(key, row.file);
}

// 查图，带回退
function pickIcon(pet) {
  const exact = index.get(`${pet.pet_id}|${pet.color || ''}`);
  if (exact) return exact;
  return index.get(`${pet.pet_id}|`);   // 该配色不存在时退回基础配色
}
```

**回退是必要的**：不是每个物种都有全部配色，`color` 有值但对应皮肤不存在的情况必须处理。

---

## 4. 坑：`is_color` 不能用

```
color 取值      : {0: 431, 1: 4, 3: 1}   ← 真正有异色的只有 5 只
is_color = True : 35 只                   ← 多出 30 只
```

那 30 只全是星彩/闪光：

```
special=4, flash=False   25 只   （星彩浮云、星彩落星猫…）
special=5, flash=True     5 只   （星彩飞信雀…）
```

`is_color` 实际语义是「**外观特殊**」，把异色、星彩、闪光打包在一起了。用它选图标会让 30 只星彩个体错配异色图标。

**结论：选图标只看 `color`，`special` / `is_flash` / `is_color` 一律忽略。**

它们的视觉效果（描边、粒子、发光）在 3D 渲染层，不在图标贴图里 —— 图标层面无差异，这是游戏本身的行为，不是导出遗漏。

---

## 5. 图标动画（8 帧）

每套配色都是 **8 帧循环动画**，不是 8 个设计稿。`v1`（无后缀那张）是首帧。

### 5.1 参数

| 项 | 值 |
|---|---|
| 帧数 | 8 |
| 帧间隔 | **100ms**（游戏内 `m_FrameInterval = 0.1`） |
| 单帧尺寸 | 全库范围 39×37 ～ 96×96，**同一套内也逐帧不同** |
| 帧是否有差异 | 275 套里 268 套的 8 帧全不相同（其余有重复帧，照常播放即可） |

### 5.2 ⚠️ 尺寸会跳，必须固定容器

同一套配色的 8 帧，包围盒逐帧变化。例如 `500004`：

```
v1 71x93   v2 71x95   v3 65x96   v4 63x96
v5 61x95   v6 61x93   v7 67x91   v8 71x91
```

275 套里只有 **8 套**尺寸恒定，其余全部会变。直接替换 `<img src>` 而不管尺寸，图标会一边播一边抖，容器还会重排。

正确做法是**固定盒子 + `object-fit: contain`**：

```css
.pet-icon {
  width: 96px;
  height: 96px;
  object-fit: contain;        /* 各帧按比例塞进固定盒子，不跳动 */
  image-rendering: pixelated; /* 像素图放大不糊 */
}
```

### 5.3 帧路径

在首帧文件名后追加 `_v2` ～ `_v8`：

```
171_500185_s3_森彩灵蝶.png      首帧
171_500185_s3_森彩灵蝶_v2.png
...
171_500185_s3_森彩灵蝶_v8.png
```

```js
const FRAME_COUNT = 8;
const FRAME_MS = 100;

function frameList(file) {
  const stem = file.replace(/\.png$/, '');
  const list = [file];
  for (let i = 2; i <= FRAME_COUNT; i++) list.push(`${stem}_v${i}.png`);
  return list;
}
```

### 5.4 实现

`iconUrl(file)` 是你们自己的路径拼接函数，返回图标目录下的完整 URL。

HTML 上把**首帧文件名**挂在 `data-icon` 上：

```html
<img class="pet-icon" src="..." data-icon="171_500185_s3_森彩灵蝶.png" width="96" height="96">
```

核心逻辑：

```js
const FRAME_COUNT = 8;
const FRAME_MS = 100;

const cache = new Map();       // 文件名 -> 已解码的 Image
const timers = new WeakMap();  // img 元素 -> interval id

function frameList(file) {
  const stem = file.replace(/\.png$/, '');
  return Array.from({ length: FRAME_COUNT }, (_, i) =>
    i === 0 ? file : `${stem}_v${i + 1}.png`);
}

// 预载并解码；缺帧的会被过滤掉，不会 404 卡住播放
async function preload(file) {
  const frames = frameList(file);
  await Promise.all(frames.map(async f => {
    if (cache.has(f)) return;
    const img = new Image();
    img.src = iconUrl(f);
    try {
      await img.decode();      // 解码完成再播放，避免闪白
      cache.set(f, img);
    } catch {
      /* 该帧不存在，跳过 */
    }
  }));
  return frames.filter(f => cache.has(f));
}

async function play(el, file) {
  stop(el);
  const frames = await preload(file);
  if (frames.length < 2) return;        // 帧不全就不播
  let i = 0;
  el.src = iconUrl(frames[0]);
  timers.set(el, setInterval(() => {
    i = (i + 1) % frames.length;
    el.src = iconUrl(frames[i]);
  }, FRAME_MS));
}

function stop(el) {
  const t = timers.get(el);
  if (t) {
    clearInterval(t);
    timers.delete(el);
  }
  const first = el.dataset.icon;
  if (first) el.src = iconUrl(first);   // 回到首帧
}

// 绑定
el.addEventListener('click', () => play(el, el.dataset.icon));
el.addEventListener('mouseleave', () => stop(el));
```

**同时只允许一个在播**（列表里连点多个图标时必需）：

```js
let playing = null;

function playOnly(el, file) {
  if (playing && playing !== el) stop(playing);
  playing = el;
  play(el, file);
}
```

React 版本：

```jsx
function PetIcon({ file, size = 96 }) {
  const ref = useRef(null);
  useEffect(() => () => stop(ref.current), []);   // 卸载时清理定时器

  return (
    <img
      ref={ref}
      src={iconUrl(file)}
      data-icon={file}
      className="pet-icon"
      style={{ width: size, height: size }}
      onClick={e => playOnly(e.currentTarget, file)}
      onMouseLeave={e => stop(e.currentTarget)}
    />
  );
}
```

### 5.5 要点

- **必须清理定时器**：`mouseleave` 和组件卸载都要清，否则会有一堆 interval 同时在跑
- **懒预加载**：2200 张全预载没必要，首次点击时再载那一套的 8 帧（每张 1–3 KB）
- **别用 CSS 雪碧图**：8 张是独立文件，没有拼图
- **只播一次**：把回调改成

  ```js
  i += 1;
  if (i >= frames.length) { clearInterval(timers.get(el)); timers.delete(el); return; }
  el.src = iconUrl(frames[i]);
  ```

- 如果换 `src` 仍能看到闪白（个别机器上解码慢），改成**预先挂 8 个 `<img>` 叠在一起、切换 `display`**，代价是单个图标 8 个 DOM 节点

---

## 6. 其他注意点

**昵称不是物种名。** `name` 是玩家起的名字（「粉蝶」「小蝶」都可能对应 `500185 森彩灵蝶`）。物种名请从 `manifest.csv` 的 `name` 列取。

**图鉴号可能重复。** 同一物种的不同个体图鉴号相同，属正常。

**有 8 个物种不在图鉴里。** 图标库 221 个物种，图鉴 213 个 —— 多出来的 8 个（`500061`、`500062`、`500063`、`500071`、`500234`、`500426` 等）图鉴号前缀为 `0`，存档里能遇到但图鉴不显示。

**物种在图标库里找不到时**（比如游戏更新加了新物种），`pickIcon` 会返回 `undefined`，要显示占位图，别直接塞进 `src`。

**A 形态是独立物种。** 共 15 个（`11A`、`13A`、`54A`、`184A`…），各有独立的 `pet_id`，不是基础物种的皮肤。

---

## 7. 验收清单

- [ ] `color=0` 的宠物显示基础图标
- [ ] `color=3` 的粉蝶（`500185`）显示粉色版 `171_500185_s3_森彩灵蝶.png`
- [ ] 星彩个体（如 `500399` 星彩浮云，`color=0`）显示基础图标，**不是**异色
- [ ] 物种无对应配色时回退到基础图标，不显示裂图
- [ ] 昵称相同的两只宠物（如「粉蝶」「小蝶」）都能正确取图
- [ ] 点击图标开始播放 8 帧动画，帧间隔约 100ms
- [ ] 播放过程中图标**不抖动、容器不重排**
- [ ] 鼠标移出后回到首帧并停止
- [ ] 快速反复移入移出，不会出现多套动画叠加（定时器已清理）
- [ ] 连续点击多个图标，前一个会停下，不会同时播
- [ ] 图标库里没有的物种显示占位图，不出现裂图
