"""Check that the global composer and its actual scroll tree inherit clan settings."""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def documents(path):
    rows = re.findall(r'--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=\n--- !u!|\Z)', path.read_text(encoding='utf-8-sig'), re.S)
    assert len(rows) == len({i for _, i, _ in rows}), 'Duplicate scene file IDs'
    return {i: (kind, body) for kind, i, body in rows}


def reference(body, field):
    return re.search(r'^  ' + field + r': \{fileID: (\d+)\}', body, re.M)[1]


clan = documents(ROOT / 'Assets/_Assets/Resources/HokmClanDesigned.prefab')
scene = documents(ROOT / 'Assets/_Scenes/Menu.unity')
adapter = scene['682199519'][1]
assert reference(adapter, 'scroller') == '0'
scroll = reference(adapter, 'standardScroll')
content = reference(adapter, 'standardContent')
assert 'UnityEngine.UI::UnityEngine.UI.ScrollRect' in scene[scroll][1]
assert reference(scene[scroll][1], 'm_Content') == content
for field in ['m_Horizontal', 'm_Vertical', 'm_MovementType', 'm_Elasticity', 'm_Inertia',
              'm_DecelerationRate', 'm_ScrollSensitivity', 'm_HorizontalScrollbarVisibility',
              'm_VerticalScrollbarVisibility', 'm_HorizontalScrollbarSpacing', 'm_VerticalScrollbarSpacing']:
    pattern = r'^  ' + field + r': (.*)$'
    assert re.search(pattern, scene[scroll][1], re.M)[1] == re.search(pattern, clan['7000000000000000153'][1], re.M)[1], field


def components(docs, go):
    return re.findall(r'component: \{fileID: (\d+)\}', docs[go][1])


def transform(docs, go):
    return next(i for i in components(docs, go) if docs[i][0] == '224')


mapping = {}


def pair(original, target):
    mapping[original] = target
    a, b = components(clan, original), components(scene, target)
    assert len(a) == len(b)
    mapping.update(zip(a, b))
    ar, br = transform(clan, original), transform(scene, target)
    ac = re.findall(r'^  - \{fileID: (\d+)\}', clan[ar][1], re.M)
    bc = re.findall(r'^  - \{fileID: (\d+)\}', scene[br][1], re.M)
    assert len(ac) == len(bc)
    for x, y in zip(ac, bc):
        pair(reference(clan[x][1], 'm_GameObject'), reference(scene[y][1], 'm_GameObject'))


global_go = reference(scene[scroll][1], 'm_GameObject')
pair('7000000000000000150', global_go)
for original, target in mapping.items():
    kind, expected = clan[original]
    expected = re.sub(r'\{fileID: (\d+)\}', lambda m: '{fileID: ' + mapping.get(m[1], m[1]) + '}', expected)
    if original == '7000000000000000150':
        expected = expected.replace('m_Name: Scroll View', 'm_Name: GlobalMessageScroll')
    if original == '7000000000000000151':
        expected = re.sub(r'^  m_Father:.*$', '  m_Father: {fileID: 682199515}', expected, flags=re.M)
    assert kind == scene[target][0] and expected.strip() == scene[target][1].strip(), (original, target)
for docs, instance in [(clan, '8905000010'), (scene, '8905000020')]:
    body = docs[instance][1]
    mods = body[body.index('    m_Modifications:'):body.index('    m_RemovedComponents:')]
    if docs is clan:
        clan_mods = mods
    else:
        assert mods == clan_mods, 'Global composer instance must use the clan overrides'
assert 'm_Enabled: 0' in scene['2058257386'][1], 'Competing legacy keyboard adjuster still enabled'
assert 'm_Enabled: 0' in scene['682199518'][1], 'Legacy soft/oversized mask still active'
print(f'PASS: global/clan composer parity and {len(mapping)} matching scroll objects/components')
