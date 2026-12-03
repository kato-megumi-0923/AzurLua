"""修正旧版导出图的色彩空间重复编码。

旧版 kibo.iconexport 用 sRGB RenderTexture 承接标记为 Linear 的图集纹理，
写入时多做了一次 linear→sRGB 编码，导致整体发灰、黑边变浅：

    真实值 38  →  被编码成 111

本脚本对 RGB 施加 sRGB→linear 反变换即可还原（alpha 不变）。
新版模组已改用 RenderTextureReadWrite.Linear，不再需要跑这个。

用法：
    python tools/fix-color.py <图标目录>
原文件会先备份到 <图标目录>_raw_gamma。
"""

import shutil
import sys
from pathlib import Path

from PIL import Image


def srgb_to_linear(v):
    c = v / 255.0
    return round((((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92) * 255)


LUT = [srgb_to_linear(i) for i in range(256)]


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    src = Path(sys.argv[1])
    if not src.is_dir():
        print(f'不是目录: {src}')
        return 1

    bak = src.parent / (src.name + '_raw_gamma')
    if not bak.exists():
        bak.mkdir(parents=True)
        for f in src.glob('*.png'):
            shutil.copy2(f, bak / f.name)
        print(f'已备份 {len(list(bak.glob("*.png")))} 个文件 -> {bak}')
    else:
        print(f'备份已存在，跳过备份: {bak}')

    n = 0
    for f in sorted(src.glob('*.png')):
        im = Image.open(f).convert('RGBA')
        r, g, b, a = im.split()
        Image.merge('RGBA', (r.point(LUT), g.point(LUT), b.point(LUT), a)).save(f)
        n += 1
    print(f'已修正 {n} 个文件')
    return 0


if __name__ == '__main__':
    sys.exit(main())
