import argparse
import csv
import re
import shutil
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

DEFAULT_SRC = Path(r'E:\AzurLuaModLoader\state\kibo.iconbatch\icons')
DEFAULT_NAMES = Path(r'E:\AzurLuaModLoader\state\kibo.iconprobe\allnames2.txt')
OUT_ROOT = Path(r'E:\蓝色星原工具\奇波管理工具')


def safe(s):
    return re.sub(r'[\\/:*?"<>|]', '_', s).strip()


def load_names(path):
    info = {}
    for line in path.read_text(encoding='utf-8').splitlines():
        parts = line.split('|')
        if len(parts) >= 4 and parts[0].isdigit():
            info[int(parts[0])] = {
                'name': parts[1],
                'no': (parts[2] if parts[2] != '?' else '') + parts[3],
            }
    return info


def no_sort(pid, info):
    s = info.get(pid, {}).get('no') or ''
    m = re.match(r'(\d+)', s)
    return (int(m.group(1)) if m else 10 ** 6, s)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--src', default=str(DEFAULT_SRC))
    ap.add_argument('--names', default=str(DEFAULT_NAMES))
    ap.add_argument('--out', default=str(OUT_ROOT))
    args = ap.parse_args()

    src = Path(args.src)
    info = load_names(Path(args.names))
    out_root = Path(args.out)
    out_dir = out_root / '奇波图标'
    sheet_path = out_root / '奇波图标总览.png'
    zip_path = out_root / '奇波图标-完整版.zip'

    if out_dir.exists():
        for f in out_dir.glob('*.png'):
            f.unlink()
    out_dir.mkdir(parents=True, exist_ok=True)

    rows = []
    for f in sorted(src.glob('tex_icon_pet_*.png')):
        m = re.match(r'tex_icon_pet_(\d+)(?:_s(\d+))?_(\d+)\.png$', f.name)
        if not m:
            continue
        pid, skin, var = int(m.group(1)), m.group(2), int(m.group(3))
        meta = info.get(pid, {'name': '', 'no': ''})
        prefix = f'{meta["no"]}_' if meta['no'] else ''
        skin_tag = f'_s{skin}' if skin else ''
        base = f'{prefix}{pid}{skin_tag}_{safe(meta["name"])}' if meta['name'] else f'{prefix}{pid}{skin_tag}'
        target = f'{base}.png' if var == 1 else f'{base}_v{var}.png'
        shutil.copy2(f, out_dir / target)
        with Image.open(f) as im:
            rows.append({'no': meta['no'], 'pet_id': pid, 'name': meta['name'],
                         'skin': skin or '', 'variant': var, 'file': target,
                         'w': im.width, 'h': im.height})

    rows.sort(key=lambda r: (no_sort(r['pet_id'], info), r['skin'], r['variant']))
    with (out_dir / 'manifest.csv').open('w', newline='', encoding='utf-8-sig') as fh:
        w = csv.DictWriter(fh, fieldnames=['no', 'pet_id', 'name', 'skin', 'variant', 'file', 'w', 'h'])
        w.writeheader()
        w.writerows(rows)

    try:
        font = ImageFont.truetype(r'C:\Windows\Fonts\msyh.ttc', 13)
        font_s = ImageFont.truetype(r'C:\Windows\Fonts\msyh.ttc', 11)
    except Exception:
        font = font_s = ImageFont.load_default()

    base_rows = {r['pet_id']: r for r in rows if r['variant'] == 1 and r['skin'] == ''}
    ids = sorted(base_rows, key=lambda p: no_sort(p, info))
    COLS, CELL, PAD, LABEL_H = 16, 104, 6, 32
    rows_n = (len(ids) + COLS - 1) // COLS
    W = COLS * (CELL + PAD) + PAD
    H = rows_n * (CELL + LABEL_H + PAD) + PAD + 36

    sheet = Image.new('RGB', (W, H), (246, 247, 249))
    draw = ImageDraw.Draw(sheet)
    skins = len({(r['pet_id'], r['skin']) for r in rows if r['skin']})
    draw.text((PAD + 2, 11),
              f'AzurLua 奇波图标  {len(ids)} species / {skins} alt-colour sets / {len(rows)} files',
              fill=(30, 34, 40), font=font)

    for i, pid in enumerate(ids):
        cx = PAD + (i % COLS) * (CELL + PAD)
        cy = 36 + PAD + (i // COLS) * (CELL + LABEL_H + PAD)
        e = base_rows[pid]
        with Image.open(out_dir / e['file']) as im:
            im = im.convert('RGBA')
            k = min(CELL / im.width, CELL / im.height)
            im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.Resampling.LANCZOS)
            sheet.paste(im, (cx + (CELL - im.width) // 2, cy + (CELL - im.height) // 2), im)
        label = (e['no'] + ' ' if e['no'] else '') + (e['name'] or str(pid))
        draw.text((cx, cy + CELL + 4), label[:11], fill=(40, 44, 50), font=font)
        draw.text((cx, cy + CELL + 19), str(pid), fill=(150, 155, 162), font=font_s)

    sheet.save(sheet_path)

    with zipfile.ZipFile(zip_path, 'w', compression=zipfile.ZIP_DEFLATED) as zf:
        for f in sorted(out_dir.iterdir()):
            zf.write(f, arcname=f'奇波图标/{f.name}')

    print(f'图标目录: {out_dir}  ({len(rows)} 文件)')
    print(f'物种数  : {len(ids)}   异色套数: {skins}')
    print(f'总览图  : {sheet_path}  ({sheet_path.stat().st_size/1024:.0f} KB)')
    print(f'压缩包  : {zip_path}  ({zip_path.stat().st_size/1024:.0f} KB)')


if __name__ == '__main__':
    main()
