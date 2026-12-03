import json, re, shutil, zipfile, csv
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

SRC = Path(r'E:\AzurLuaModLoader\state\kibo.iconexport\icons')
NAMES = Path(r'E:\AzurLuaModLoader\state\kibo.iconprobe\allnames.txt')
OUT_ROOT = Path(r'E:\蓝色星原工具\奇波管理工具')
OUT_DIR = OUT_ROOT / '奇波图标'
SHEET = OUT_ROOT / '奇波图标总览.png'
ZIP = OUT_ROOT / '奇波图标-完整版.zip'

def safe(s):
    return re.sub(r'[\\/:*?"<>|]', '_', s).strip()

info = {}
for line in NAMES.read_text(encoding='utf-8').splitlines():
    parts = line.split('|')
    if len(parts) >= 4 and parts[0].isdigit():
        pid = int(parts[0])
        no = (parts[2] if parts[2] != '?' else '') + parts[3]
        info[pid] = {'name': parts[1], 'no': no}

def no_sort(pid):
    s = info.get(pid, {}).get('no') or ''
    m = re.match(r'(\d+)', s)
    return (int(m.group(1)) if m else 10 ** 6, s)

if OUT_DIR.exists():
    for f in OUT_DIR.glob('*.png'):
        f.unlink()
OUT_DIR.mkdir(parents=True, exist_ok=True)

rows = []
for f in sorted(SRC.glob('tex_icon_pet_*.png')):
    m = re.match(r'tex_icon_pet_(\d+)(?:_s(\d+))?_(\d+)\.png$', f.name)
    if not m:
        continue
    pid, skin, var = int(m.group(1)), m.group(2), int(m.group(3))
    meta = info.get(pid, {'name': '', 'no': ''})
    prefix = f'{meta["no"]}_' if meta['no'] else ''
    skin_tag = f'_s{skin}' if skin else ''
    base = f'{prefix}{pid}{skin_tag}_{safe(meta["name"])}' if meta['name'] else f'{prefix}{pid}{skin_tag}'
    target = f'{base}.png' if var == 1 else f'{base}_v{var}.png'
    shutil.copy2(f, OUT_DIR / target)
    with Image.open(f) as im:
        rows.append({'no': meta['no'], 'pet_id': pid, 'name': meta['name'], 'skin': skin or '', 'variant': var,
                     'file': target, 'w': im.width, 'h': im.height})

rows.sort(key=lambda r: (no_sort(r['pet_id']), r['variant']))
with (OUT_DIR / 'manifest.csv').open('w', newline='', encoding='utf-8-sig') as fh:
    w = csv.DictWriter(fh, fieldnames=['no', 'pet_id', 'name', 'skin', 'variant', 'file', 'w', 'h'])
    w.writeheader()
    w.writerows(rows)

try:
    font = ImageFont.truetype(r'C:\Windows\Fonts\msyh.ttc', 13)
    font_s = ImageFont.truetype(r'C:\Windows\Fonts\msyh.ttc', 11)
except Exception:
    font = font_s = ImageFont.load_default()

ids = sorted({r['pet_id'] for r in rows}, key=no_sort)
by_id = {r['pet_id']: r for r in rows if r['variant'] == 1}
COLS, CELL, PAD, LABEL_H = 16, 104, 6, 32
rows_n = (len(ids) + COLS - 1) // COLS
W = COLS * (CELL + PAD) + PAD
H = rows_n * (CELL + LABEL_H + PAD) + PAD + 36

sheet = Image.new('RGB', (W, H), (246, 247, 249))
draw = ImageDraw.Draw(sheet)
draw.text((PAD + 2, 11),
          f'AzurLua 奇波图标  {len(ids)} species / {len(rows)} files  ·  sorted by NO.',
          fill=(30, 34, 40), font=font)

for i, pid in enumerate(ids):
    cx = PAD + (i % COLS) * (CELL + PAD)
    cy = 36 + PAD + (i // COLS) * (CELL + LABEL_H + PAD)
    e = by_id.get(pid)
    if e:
        with Image.open(OUT_DIR / e['file']) as im:
            im = im.convert('RGBA')
            k = min(CELL / im.width, CELL / im.height)
            im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.Resampling.LANCZOS)
            sheet.paste(im, (cx + (CELL - im.width) // 2, cy + (CELL - im.height) // 2), im)
        label = (info.get(pid, {}).get('no') or '') + ' ' + (e['name'] or str(pid))
    else:
        draw.rectangle([cx, cy, cx + CELL - 1, cy + CELL - 1], outline=(220, 90, 90), width=1)
        label = 'MISSING'
    draw.text((cx, cy + CELL + 4), label[:11], fill=(40, 44, 50), font=font)
    draw.text((cx, cy + CELL + 19), str(pid), fill=(150, 155, 162), font=font_s)

sheet.save(SHEET)

with zipfile.ZipFile(ZIP, 'w', compression=zipfile.ZIP_DEFLATED) as zf:
    for f in sorted(OUT_DIR.iterdir()):
        zf.write(f, arcname=f'奇波图标/{f.name}')

print(f'图标目录: {OUT_DIR}  ({len(rows)} 文件)')
print(f'总览图  : {SHEET}  ({SHEET.stat().st_size/1024:.0f} KB)')
print(f'压缩包  : {ZIP}  ({ZIP.stat().st_size/1024:.0f} KB)')
print(f'物种数  : {len(ids)}')
