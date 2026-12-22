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
title_prefab = assets / 'Classic/UI/Screens/Title/Prefabs/TitleScreen.prefab'
docs = re.split(r'(?=^--- !u!)', scene, flags=re.M)
hosts = [doc for doc in docs if '  presentations:\n' in doc]
if len(hosts) != 1 or scene.count('  _kedUI: {fileID: ' + hosts[0].split()[2][1:] + '}') != 1:
    raise ValueError('Expected one scene host bound to the bootstrap')
layer = re.search(r'^  rootLayer: \{fileID: (-?\d+)\}', hosts[0], re.M)
instances = [doc for doc in docs if 'm_SourcePrefab: {fileID: 100100000, guid: ' + guid(title_prefab) in doc]
if not layer or len(instances) != 1 or 'm_TransformParent: {fileID: ' + layer[1] + '}' not in instances[0]:
    raise ValueError('Expected one title prefab instance on RootLayer')
# Only the host array counts. Other serialized references cannot supply a missing binding.
blocks = re.findall(r'^  presentations:\n((?:  - [^\n]*\n)+)', scene, re.M)
if len(blocks) != 1:
    raise ValueError('Expected one KedUIHost presentations array')
registered = re.findall(r'^  - \{fileID: 11400000, guid: ([a-f0-9]{32}), type: 2\}$', blocks[0], re.M)
if len(registered) != len(blocks[0].splitlines()) or len(set(registered)) != len(registered):
    raise ValueError('Missing or duplicate Presentation reference')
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
    body = scene
    if script.stem == 'TitleScreen':
        if 'm_Script: {fileID: 11500000, guid: ' + guid(script) in scene:
            raise ValueError('TitleScreen must not be unpacked in the scene')
        body = title_prefab.read_text(encoding='utf-8')
    if body.count('m_Script: {fileID: 11500000, guid: ' + guid(script)) != 1:
        raise ValueError(f'Missing or duplicate script link: {script}')
    spec = script.parent.parent / 'Presentation' / (key + 'Presentation.asset')
    if guid(spec) not in registered:
        raise ValueError(f'Unregistered Presentation: {spec}')
    if not any(line.strip() == 'presentationId: ' + key
               for line in spec.read_text(encoding='utf-8').splitlines()):
        raise ValueError(f'Presentation key mismatch: {spec}')

if len(registered) != len(keys):
    raise ValueError('Presentation without a matching screen')
if 'Ked.PlayScreen' not in keys:
    raise ValueError('PlayScreen is missing')
print(f'Checked {len(keys)} local screen bindings')

# Auxiliary controls are local scene references, not asset GUIDs.
controls = re.findall(r'^  controls:\n((?:    .+\n)+)', scene, re.M)
if len(controls) != 1:
    raise ValueError('Expected one Classic controls block')
targets = re.findall(r'\{fileID: (-?\d+)\}', controls[0])
ids = set(re.findall(r'^--- !u!\d+ &(-?\d+)', scene, re.M))
if not targets or len(set(targets)) != len(targets) or not set(targets).issubset(ids):
    raise ValueError('Missing or duplicate Classic control reference')
for group in ('question', 'retry', 'resolution', 'picture', 'epilogue', 'saves', 'rename',
              'voices', 'album', 'endings', 'warning'):
    if not re.search(r'^    ' + group + r':\n      root: \{fileID: -?\d+\}', controls[0], re.M):
        raise ValueError(f'Missing Classic control group: {group}')
print(f'Checked {len(targets)} auxiliary control references')
