"""把 kibo.cardshot 模组截下的 raw.png 裁成角色立绘。

模组会写入两个文件：

    state/kibo.cardshot/raw.png    3 倍超采样截图（UI 已隐藏）
    state/kibo.cardshot/rect.txt   裁切范围，归一化 "x0 y0 x1 y1"（左下角原点）

用法：
    python tools/cardshot.py                    # 输出到默认目录，文件名带时间戳
    python tools/cardshot.py --name 粉蝶        # 指定文件名
    python tools/cardshot.py --out D:\\pics     # 指定输出目录
    python tools/cardshot.py --open             # 裁完直接打开
"""

import argparse
import datetime
import os
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(r'E:\AzurLuaModLoader')
SRC_DIR = ROOT / 'state' / 'kibo.cardshot'
DEFAULT_OUT = Path(r'E:\蓝色星原工具\奇波管理工具\立绘')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--name', default='')
    ap.add_argument('--out', default=str(DEFAULT_OUT))
    ap.add_argument('--open', action='store_true')
    args = ap.parse_args()

    raw = SRC_DIR / 'raw.png'
    rect_file = SRC_DIR / 'rect.txt'
    if not raw.exists():
        print(f'找不到截图：{raw}\n先在游戏里启用 kibo.cardshot 模组。')
        return 1
    if not rect_file.exists():
        print(f'找不到裁切范围：{rect_file}')
        return 1

    x0, y0, x1, y1 = (float(v) for v in rect_file.read_text(encoding='utf-8').split())
    im = Image.open(raw).convert('RGB')
    W, H = im.size

    left, right = int(x0 * W), int(x1 * W)
    top, bottom = int((1 - y1) * H), int((1 - y0) * H)
    box = (max(0, left), max(0, top), min(W, right), min(H, bottom))
    out_img = im.crop(box)

    name = args.name.strip() or datetime.datetime.now().strftime('cardshot_%Y%m%d_%H%M%S')
    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    out_path = out_dir / f'{name}.png'
    out_img.save(out_path)

    print(f'源图   : {raw}  {W}x{H}')
    print(f'裁切框 : {box}')
    print(f'输出   : {out_path}  {out_img.width}x{out_img.height}')
    print(f'大小   : {out_path.stat().st_size / 1024:.0f} KB')

    if args.open:
        os.startfile(str(out_path))
    return 0


if __name__ == '__main__':
    sys.exit(main())
