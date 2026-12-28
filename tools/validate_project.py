"""Validate versioned Unity asset identities and project wiring; not an editor run."""
from pathlib import Path
import json
import re

root=Path(__file__).resolve().parents[1]
guids={}
for asset in (root/'Assets').rglob('*'):
    if asset.suffix=='.meta': continue
    meta=Path(str(asset)+'.meta')
    assert meta.is_file(), f'Missing metadata: {asset}'
    match=re.search(r'^guid: ([0-9a-f]{32})$',meta.read_text(),re.M)
    assert match, f'Invalid metadata: {meta}'
    assert match[1] not in guids, 'Duplicate asset identity'
    guids[match[1]]=asset
for path in (root/'Assets').rglob('*.asmdef'): json.loads(path.read_text())
manifest=json.loads((root/'Packages/manifest.json').read_text())
assert 'com.unity.ugui' in manifest['dependencies']
assert 'com.unity.test-framework' in manifest['dependencies']
scene=(root/'Assets/Scenes/ParcelCascade.unity').read_text()
script=re.search(r'm_Script:.*guid: ([0-9a-f]{32})',scene)[1]
assert guids[script].name=='ParcelGame.cs', 'Scene script is not the game bootstrap'
assert 'Assets/Scenes/ParcelCascade.unity' in (root/'ProjectSettings/EditorBuildSettings.asset').read_text()
assert 'UnityEngine' not in (root/'Assets/ParcelCascade/Core/GameSession.cs').read_text()
print(f'Project wiring passed: {len(guids)} stable asset identities; scene, assemblies and packages declared')
