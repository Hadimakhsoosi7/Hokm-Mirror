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
# Expand the new SocialPanel page as Unity resolves its prefab instance. Stable
# scene references remain aliases of objects inside this complete clan copy.
embedded = documents(ROOT / 'Assets/_Assets/Resources/SocialGlobalChatPanel.prefab')
embedded_guid = re.search(r'guid: (\w+)', (ROOT / 'Assets/_Assets/Resources/SocialGlobalChatPanel.prefab.meta').read_text())[1]
embedded_map = {k: str(9930000000 + i) for i, k in enumerate(embedded)}
for scene_id, (_, body) in list(scene.items()):
    match = re.search(r'm_CorrespondingSourceObject: \{fileID: (\d+), guid: ' + embedded_guid, body)
    if match:
        embedded_map[match[1]] = scene_id
for original, (kind, body) in embedded.items():
    body = re.sub(r'\{fileID: (\d+)\}', lambda m: '{fileID: ' + embedded_map.get(m[1], m[1]) + '}', body)
    if original == '7000000000000000293':
        body = body.replace('m_Father: {fileID: 0}', 'm_Father: {fileID: 3000000301}')
    scene[embedded_map[original]] = (kind, body)


def components(docs, go):
    return re.findall(r'component: \{fileID: (\d+)\}', docs[go][1])


def transform(docs, go):
    return next(i for i in components(docs, go) if docs[i][0] == '224')


def verify_scroll(adapter_id, parent):
    adapter = scene[adapter_id][1]
    assert reference(adapter, 'scroller') == '0'
    scroll = reference(adapter, 'standardScroll')
    content = reference(adapter, 'standardContent')
    assert 'UnityEngine.UI::UnityEngine.UI.ScrollRect' in scene[scroll][1]
    assert reference(scene[scroll][1], 'm_Content') == content
    mapping = {}

    def pair(original, target):
        mapping[original] = target
        a, b = components(clan, original), components(scene, target)
        if original == '7000000000000000150':
            b = [x for x in b if x != adapter_id]
        assert len(a) == len(b), (original, target, a, b)
        for x, y in zip(a, b):
            mapping[x] = y
        ac = re.findall(r'^  - \{fileID: (\d+)\}', clan[transform(clan, original)][1], re.M)
        bc = re.findall(r'^  - \{fileID: (\d+)\}', scene[transform(scene, target)][1], re.M)
        assert len(ac) == len(bc), (original, target)
        for x, y in zip(ac, bc):
            pair(reference(clan[x][1], 'm_GameObject'), reference(scene[y][1], 'm_GameObject'))

    inner_go = reference(scene[scroll][1], 'm_GameObject')
    outer_rect = reference(scene[transform(scene, inner_go)][1], 'm_Father')
    pair('7000000000000000228', reference(scene[outer_rect][1], 'm_GameObject'))
    for original, target in mapping.items():
        kind, expected = clan[original]
        expected = re.sub(r'\{fileID: (\d+)\}', lambda m: '{fileID: ' + mapping.get(m[1], m[1]) + '}', expected)
        actual = scene[target][1]
        if original == '7000000000000000150':
            if adapter_id != '682199519':
                expected = expected.replace('m_Name: Scroll View', 'm_Name: GlobalMessageScroll')
            actual = actual.replace('  - component: {fileID: ' + adapter_id + '}\n', '')
        if original == '7000000000000000229':
            expected = re.sub(r'^  m_Father:.*$', '  m_Father: {fileID: ' + parent + '}', expected, flags=re.M)
        assert kind == scene[target][0] and expected.strip() == actual.strip(), (original, target)
    return len(mapping)

count = verify_scroll('682199519', '1107983699') + verify_scroll('255596891', '1457387331')
clan_instance = clan['8905000010'][1]
clan_mods = clan_instance[clan_instance.index('    m_Modifications:'):clan_instance.index('    m_RemovedComponents:')]
for instance in [embedded_map['8905000010'], '9912000000']:
    body = scene[instance][1]
    mods = body[body.index('    m_Modifications:'):body.index('    m_RemovedComponents:')]
    assert mods == clan_mods, 'Global composer must be an exact clan instance copy: ' + instance
for obsolete in ['2058257386', '4500800001', '682199518', '626217038']:
    assert obsolete not in scene, 'Legacy global component was retained: ' + obsolete
assert 'm_PrefabInstance: {fileID: 9912000000}' in scene['644948942'][1]
assert 'm_PrefabInstance: {fileID: 9912000000}' in scene['2096553315'][1]
print(f'PASS: both global composers are clan copies; {count} matching scroll objects/components; legacy global controls deleted')

composer = documents(ROOT / 'Assets/_Assets/Prefabs/ChatComposer.prefab')
send_go = reference(composer['810000000000000021'][1], 'm_GameObject')
groups = [composer[k][1] for k in components(composer, send_go) if composer[k][0] == '225']
assert len(groups) == 1, 'Send CanvasGroup must exist in the prefab, without ClanMenuView adding it at runtime'
assert 'm_IgnoreParentGroups: 1' in groups[0] and 'm_Interactable: 1' in groups[0] and 'm_BlocksRaycasts: 1' in groups[0]
source = (ROOT / 'Assets/_Scripts/Chat/ChatComposerView.cs').read_text(encoding='utf-8-sig')
assert 'GetComponent<CanvasGroup>() ??' not in source, 'Unity missing-component objects do not support null-coalescing checks'
print('PASS: shared composer owns the Send CanvasGroup; no clan-only initialization dependency')
