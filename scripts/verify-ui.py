"""Validate local screen and presentation links before a Unity import."""
from pathlib import Path
import re


def guid(asset):
    meta = Path(str(asset) + '.meta')
    match = re.search(r'^guid: ([a-f0-9]{32})$', meta.read_text(encoding='utf-8'), re.M)
    if not match or not asset.is_file():
        raise ValueError(f'Missing asset or GUID: {asset}')
    return match[1]


assets = Path(__file__).resolve().parents[1] / 'Assets'
screens = assets / 'Classic/UI/Screens'
scene = (assets / 'Classic/Scenes/Classic.unity').read_text(encoding='utf-8')
keys = set()
for script in screens.glob('*/Scripts/*.cs'):
    source = script.read_text(encoding='utf-8-sig')
    match = re.search(r'UIViewKey\("([^"]+)"\)', source)
    # Embedded row/card widgets do not own a Presentation.
    if not match or re.search(r'class\s+\w+\s*:\s*UIBase<', source):
        continue
    key = match[1]
    if key in keys:
        raise ValueError(f'Duplicate view key: {key}')
    keys.add(key)
    if 'm_Script: {fileID: 11500000, guid: ' + guid(script) not in scene:
        raise ValueError(f'Missing script link: {script}')
    spec = script.parent.parent / 'Presentation' / (key + 'Presentation.asset')
    if guid(spec) not in scene:
        raise ValueError(f'Unregistered Presentation: {spec}')
    if not any(line.strip() == 'presentationId: ' + key
               for line in spec.read_text(encoding='utf-8').splitlines()):
        raise ValueError(f'Presentation key mismatch: {spec}')

if 'Ked.PlayScreen' not in keys:
    raise ValueError('PlayScreen is missing')
print(f'Checked {len(keys)} local screen bindings')
