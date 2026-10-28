"""Verify the exact SocialPanel page is a complete copy of ClanChatPanel."""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def documents(path):
    source = path.read_text(encoding='utf-8-sig')
    rows = re.findall(r'^--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=^--- !u!|\Z)', source, re.M | re.S)
    assert len(rows) == len({k for _, k, _ in rows})
    return {k: (kind, body) for kind, k, body in rows}


clan = documents(ROOT / 'Assets/_Assets/Resources/HokmClanDesigned.prefab')
global_path = ROOT / 'Assets/_Assets/Resources/SocialGlobalChatPanel.prefab'
page = documents(global_path)
page_guid = re.search(r'guid: (\w+)', Path(str(global_path) + '.meta').read_text())[1]
scene = documents(ROOT / 'Assets/_Scenes/Menu.unity')
root, rect = '7000000000000000292', '7000000000000000293'
for key, (kind, actual) in page.items():
    if key in ['9914000000', '9914000001']:
        continue
    expected_kind, expected = clan[key]
    expected = re.sub(r'\{fileID: (\d+)\}', lambda m: m[0] if m[1] in page or m[1] == '0' else '{fileID: 0}', expected)
    if key == root:
        expected = expected.replace('m_Name: ClanChatPanel', 'm_Name: GlobalChatPanel')
        actual = actual.replace('  - component: {fileID: 9914000000}\n', '')
    if key == '7000000000000000150':
        actual = actual.replace('  - component: {fileID: 9914000001}\n', '')
    if kind == '1' and ('m_Name: ClansTabHeader\n' in expected or 'm_Name: BGTouchablePanel\n' in expected):
        expected = expected.replace('m_IsActive: 1', 'm_IsActive: 0')
    assert kind == expected_kind and actual.strip() == expected.strip(), key

# Follow the actual SocialFooterUI reference, not a similarly named popup.
social = scene['4200600000'][1]
assert 'globalPage: {fileID: 1107983698}' in social
assert 'm_CorrespondingSourceObject: {fileID: ' + root + ', guid: ' + page_guid in scene['1107983698'][1]
assert 'm_TransformParent: {fileID: 3000000301}' in scene['9914100000'][1]
assert 'm_SourcePrefab: {fileID: 100100000, guid: ' + page_guid in scene['9914100000'][1]
# IDs can exist and still reference the wrong Unity component type. Validate
# the binding that previously pointed Composer at an AspectRatioFitter.
driver = page['9914000000'][1]
composer_id = re.search(r'^  Composer: \{fileID: (\d+)\}', driver, re.M)[1]
assert 'Assembly-CSharp::ChatComposerView' in page[composer_id][1], 'Composer must reference ChatComposerView'
adapter_id = re.search(r'^  Adapter: \{fileID: (\d+)\}', driver, re.M)[1]
assert 'Assembly-CSharp::ChatScrollerController' in page[adapter_id][1]
shared = documents(ROOT / 'Assets/_Assets/Prefabs/ChatComposer.prefab')
composer_source = re.search(r'm_CorrespondingSourceObject: \{fileID: (\d+),', page[composer_id][1])[1]
assert 'Assembly-CSharp::ChatComposerView' in shared[composer_source][1]
for field, type_name in [('Input', 'UMI.MobileInputField'), ('Send', 'UnityEngine.UI.Button')]:
    target = re.search(r'^  ' + field + r': \{fileID: (\d+)\}', shared[composer_source][1], re.M)[1]
    assert type_name in shared[target][1], (field, target)
for body in [b for _, b in page.values()]:
    for local in re.findall(r'\{fileID: (\d+)\}', body):
        assert local == '0' or local in page, local
print(f'PASS: exact SocialPanel/GlobalChatPanel binding; {len(page) - 2} clan source objects/components copied in full')
