import json, re, glob
from pathlib import Path

ICONS = Path(r'E:\AzurLuaModLoader\state\kibo.iconexport\icons')
STATE = Path(r'E:\AzurLuaModLoader\state\kibo.iconexport\_check_state.json')
NUMS = Path(r'E:\AzurLuaModLoader\state\kibo.iconprobe\numbers.txt')
PETS = glob.glob(r'E:\AzurLuaModLoader\state\home.inventory\*\pets.json')

cat = set()
if PETS:
    d = json.load(open(PETS[0], encoding='utf-8'))
    cat = {int(it['pet_id']) for it in (d.get('pet_catalog') or []) if isinstance(it, dict) and 'pet_id' in it}

num = {}
label = {}
if NUMS.exists():
    for line in NUMS.read_text(encoding='utf-8').splitlines():
        parts = line.split('|')
        if len(parts) >= 3 and parts[0].isdigit():
            pid = int(parts[0])
            num[pid] = parts[1] + parts[2]
            label[pid] = parts[3] if len(parts) > 3 else ''

files = list(ICONS.glob('tex_icon_pet_*.png'))
ids = set()
for p in files:
    m = re.match(r'tex_icon_pet_(\d+)_\d+', p.name)
    if m:
        ids.add(int(m.group(1)))

in_cat = cat & ids
missing = sorted(cat - ids)
extra = sorted(ids - cat)

prev_ids = set()
if STATE.exists():
    try:
        prev_ids = set(json.loads(STATE.read_text(encoding='utf-8')).get('ids', []))
    except Exception:
        prev_ids = set()
new = sorted(ids - prev_ids)

def no_key(pid):
    s = num.get(pid)
    if not s:
        return (10 ** 6, 0)
    m = re.match(r'(\d+)', s)
    return (int(m.group(1)) if m else 10 ** 6, 0)

missing.sort(key=no_key)

pct = 100.0 * len(in_cat) / len(cat) if cat else 0
print(f'文件 {len(files)}  物种 {len(ids)}  目录内 {len(in_cat)}/{len(cat)} ({pct:.1f}%)  目录外 {len(extra)}')
print(f'新增 +{len(new)}' + (f'  {new}' if new else ''))
print()
if missing:
    print(f'还缺 {len(missing)} 个（按 NO. 升序）:')
    for pid in missing:
        n = num.get(pid, '?')
        print(f'  NO.{n:<6} {label.get(pid, "") or "?"}  ({pid})')
else:
    print('还缺 0  已齐')

STATE.write_text(json.dumps({'ids': sorted(ids)}), encoding='utf-8')
