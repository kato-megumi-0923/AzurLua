"""把 kibo.cardshot 模组截下的原图裁成角色立绘。

模组每截一张会写两个文件（同名，扩展名不同）：

    state/kibo.cardshot/raw_<时间戳>.png    3 倍超采样截图（UI 已隐藏）
    state/kibo.cardshot/raw_<时间戳>.rect   裁切范围，归一化 "x0 y0 x1 y1"（左下角原点）

裁过的会生成 .rect.done 标记，所以可以连着截好几只，最后一次性处理。

用法：
    python tools/cardshot.py                # 处理最新一张未处理的
    python tools/cardshot.py --name 粉蝶     # 同上，指定输出文件名
    python tools/cardshot.py --all          # 处理全部未处理
    python tools/cardshot.py --list         # 只看待处理列表
    python tools/cardshot.py --open         # 裁完直接打开
"""

import argparse
import os
import sys
from pathlib import Path

from PIL import Image

SRC_DIR = Path(r'E:\AzurLuaModLoader\state\kibo.cardshot')
DEFAULT_OUT = Path(r'E:\蓝色星原工具\奇波管理工具\立绘')


def pending_shots():
    shots = []
    for rect in sorted(SRC_DIR.glob('raw_*.rect')):
        if Path(str(rect) + '.done').exists():
            continue
        png = rect.with_suffix('.png')
        if png.exists() and png.stat().st_size > 0:
            shots.append((rect, png))
    shots.sort(key=lambda x: x[1].stat().st_mtime)
    return shots


def crop_one(png, rect, out_dir, name):
    x0, y0, x1, y1 = (float(v) for v in rect.read_text(encoding='utf-8').split())
    im = Image.open(png).convert('RGB')
    W, H = im.size

    box = (max(0, int(x0 * W)), max(0, int((1 - y1) * H)),
           min(W, int(x1 * W)), min(H, int((1 - y0) * H)))
    out_img = im.crop(box)

    out_dir.mkdir(parents=True, exist_ok=True)
    out_path = out_dir / f'{name}.png'
    out_img.save(out_path)
    return out_path, box, (W, H)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--name', default='')
    ap.add_argument('--out', default=str(DEFAULT_OUT))
    ap.add_argument('--all', action='store_true')
    ap.add_argument('--list', action='store_true')
    ap.add_argument('--open', action='store_true')
    args = ap.parse_args()

    if not SRC_DIR.exists():
        print(f'找不到截图目录：{SRC_DIR}\n先在游戏里启用 kibo.cardshot 模组。')
        return 1

    shots = pending_shots()
    if not shots:
        print('没有待处理的截图。')
        return 1

    if args.list:
        print(f'待处理 {len(shots)} 张：')
        for rect, png in shots:
            print(f'  {png.name}  {png.stat().st_size / 1024:.0f} KB')
        return 0

    todo = shots if args.all else shots[-1:]
    if args.name and len(todo) > 1:
        print('--name 只能配单张使用，去掉 --name 或改用单张处理。')
        return 1

    out_dir = Path(args.out)
    last = None
    for rect, png in todo:
        name = args.name.strip() or png.stem.replace('raw_', '')
        out_path, box, size = crop_one(png, rect, out_dir, name)
        Path(str(rect) + '.done').write_text('', encoding='utf-8')
        print(f'{png.name}  {size[0]}x{size[1]}  ->  {out_path.name}  {out_path.stat().st_size // 1024} KB')
        last = out_path

    if args.open and last:
        os.startfile(str(last))
    return 0


if __name__ == '__main__':
    sys.exit(main())
