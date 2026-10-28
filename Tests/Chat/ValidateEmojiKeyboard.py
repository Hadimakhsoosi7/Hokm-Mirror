"""Check the authored keyboard hierarchy and all local prefab references."""
import re
import json
import struct
import sys
from pathlib import Path
from ValidateUnityYaml import validate_unity_yaml

ROOT = Path(__file__).resolve().parents[2]
path = ROOT / 'Assets/_Assets/Resources/ChatEmojiKeyboard.prefab'
validate_unity_yaml(path, require_parser='--require-yaml' in sys.argv)
assert not re.search(r'\\u[dD][89a-fA-F][0-9a-fA-F]{2}', path.read_text(encoding='utf-8-sig')), \
    'YAML must encode emoji as Unicode scalars, never JSON UTF-16 surrogate escapes'
records = re.findall(r'--- !u!(\d+) &(\d+)\n(.*?)(?=\n--- !u!|\Z)', path.read_text(encoding='utf-8-sig'), re.S)
docs = {identity: (kind, body) for kind, identity, body in records}
assert len(docs) == len(records), 'Duplicate file IDs'
for identity, (kind, body) in docs.items():
    for target in re.findall(r'\{fileID: (\d+)\}', body):
        assert target == '0' or target in docs, ('Dangling reference', identity, target)
    if kind == '224':
        for child in re.findall(r'^  - \{fileID: (\d+)\}', body, re.M):
            assert 'm_Father: {fileID: ' + identity + '}' in docs[child][1]
view = next(body for _, body in docs.values() if 'Assembly-CSharp::ChatEmojiKeyboard\n' in body)
for field, expected_kind in [('Panel', '224'), ('Visibility', '225'), ('EmojiContent', '224'),
                             ('CloseButton', '114'), ('BackspaceButton', '114'), ('EmojiTab', '114'),
                             ('StickerTab', '114'), ('StickerButton', '114'), ('EmojiTemplate', '114'),
                             ('EmojiScroll', '114'), ('SectionTitle', '114'), ('CategoryBar', '1'),
                             ('StickerPacksBar', '1'), ('EmojiPage', '1'), ('StickerPage', '1'), ('StickerPicker', '114')]:
    target = re.search(r'^  ' + field + r': \{fileID: (\d+)\}', view, re.M)[1]
    assert docs[target][0] == expected_kind, field
categories = re.search(r'  Categories:\n((?:  - .*\n)+)', view)[1]
assert len(re.findall('fileID:', categories)) == 8
assert 'm_ConstraintCount: 9' in path.read_text(encoding='utf-8-sig')
assert 'm_ConstraintCount: 5' in path.read_text(encoding='utf-8-sig')
names = [re.search(r'^  m_Name: (.*)$', body, re.M)[1] for kind, body in docs.values() if kind == '1']
assert 'CloseKeyboardButton' in names and 'BackspaceButton' in names
assert 'Flags' not in names, 'The countries/flags category must be removed'
assert not any('Gif' in name or 'Search' in name for name in names)
assert len([name for name in names if name.startswith('PreviewEmoji')]) >= 18
for _, body in docs.values():
    if 'UnityEngine.UI::UnityEngine.UI.Button\n' in body:
        assert '    m_Mode: 0' in body, 'Keyboard buttons must not steal input selection'
assert (ROOT / 'Assets/_Assets/Resources/ChatStickerPlaceholder.prefab').exists()
atlas_folder = ROOT / 'Assets/_Assets/Resources/ChatEmoji'
catalog = json.loads((atlas_folder / 'Catalog.json').read_text(encoding='utf-8'))['entries']
sprite_asset = (atlas_folder / 'Twemoji.asset').read_text(encoding='utf-8')
assert len(catalog) == 265
assert len(re.findall(r'^  - m_ElementType: 2$', sprite_asset, re.M)) == len(catalog)
assert len(re.findall(r'^  - m_Index:', sprite_asset, re.M)) == len(catalog)
assert struct.unpack('>II', (atlas_folder / 'TwemojiAtlas.png').read_bytes()[16:24]) == (1024, 1024)
assert 'mainObjectFileID: 11400000' in (atlas_folder / 'Twemoji.asset.meta').read_text()
for x, y, w, h in re.findall(r'm_GlyphRect:\n      m_X: (\d+)\n      m_Y: (\d+)\n      m_Width: (\d+)\n      m_Height: (\d+)', sprite_asset):
    assert 0 <= int(x) < int(x) + int(w) <= 1024 and 0 <= int(y) < int(y) + int(h) <= 1024
assert '"Emoji"' not in path.read_text(encoding='utf-8') and '"Sticker"' not in path.read_text(encoding='utf-8')
glyphs = re.findall(r'm_Metrics:\n      m_Width: (\d+)\n      m_Height: (\d+)\n      m_HorizontalBearingX: (\d+)\n      m_HorizontalBearingY: [\d.]+\n      m_HorizontalAdvance: (\d+)', sprite_asset)
assert len(glyphs) == len(catalog)
assert all(int(advance) > int(width) and int(bearing) > 0 for width, _, bearing, advance in glyphs)
unicode_values = {int(index): int(code) for code, index in re.findall(r'm_Unicode: (\d+)\n    m_GlyphIndex: (\d+)', sprite_asset)}
assert all(unicode_values[e['index']] == ord(e['emoji'].replace('\ufe0f', '')) for e in catalog)
picker = next(body for _, body in docs.values() if 'Assembly-CSharp::ChatStickerPicker\n' in body)
for field in ['Content', 'PackBar', 'ItemTemplate', 'RecentButton', 'SectionList', 'Status']:
    identity = re.search(r'^  ' + field + r': \{fileID: (\d+)\}', picker, re.M)[1]
    assert identity in docs, field
identity = re.search(r'^  ItemTemplate: \{fileID: (\d+)\}', picker, re.M)[1]
go = re.search(r'm_GameObject: \{fileID: (\d+)\}', docs[identity][1])[1]
assert 'm_IsActive: 0' in docs[go][1]
pack_tabs = re.search(r'  PackTabs:\n((?:  - [^\n]*(?:\n|$))+)', picker)[1]
assert len(re.findall('fileID:', pack_tabs)) == 4
assert not any('Assembly-CSharp::ChatKeyboardIcon' in b or 'UnityEngine.UI::UnityEngine.UI.RawImage' in b for _, b in docs.values())
scrolls = [i for i, (k, b) in docs.items() if 'UnityEngine.UI::UnityEngine.UI.ScrollRect\n' in b]
assert len(scrolls) == 2, 'One continuous ScrollRect for emojis and one for stickers'
section_lists = [(i,b) for i,(_,b) in docs.items() if 'Assembly-CSharp::ChatKeyboardSectionList\n' in b]
assert len(section_lists) == 2
all_sections = []
for identity, body in section_lists:
    columns = int(re.search(r'^  Columns: (\d+)', body, re.M)[1])
    ids = re.findall(r'fileID: (\d+)', re.search(r'  Sections:\n((?:  - [^\n]*(?:\n|$))+)', body)[1])
    assert len(ids) == (8 if columns == 9 else 5)
    scroll_go = re.search(r'm_GameObject: \{fileID: (\d+)\}', body)[1]
    scroll = next(b for _,b in docs.values() if 'UnityEngine.UI::UnityEngine.UI.ScrollRect\n' in b and 'm_GameObject: {fileID: '+scroll_go+'}' in b)
    content = re.search(r'^  m_Content: \{fileID: (\d+)\}', scroll, re.M)[1]
    content_go = re.search(r'm_GameObject: \{fileID: (\d+)\}', docs[content][1])[1]
    assert any('UnityEngine.UI::UnityEngine.UI.VerticalLayoutGroup\n' in b and 'm_GameObject: {fileID: '+content_go+'}' in b for _,b in docs.values())
    for section_id in ids:
        section = docs[section_id][1]
        all_sections.append(section)
        assert 'Assembly-CSharp::ChatKeyboardSection\n' in section
        section_go = re.search(r'm_GameObject: \{fileID: (\d+)\}', section)[1]
        section_rect = next(b for k,b in docs.values() if k == '224' and 'm_GameObject: {fileID: '+section_go+'}' in b)
        assert 'm_Father: {fileID: '+content+'}' in section_rect, 'Every section must be in the same scroll content'
        for field in ['Heading', 'Grid', 'Empty']:
            target = re.search(r'^  '+field+r': \{fileID: (\d+)\}', section, re.M)[1]
            assert target in docs
        grid = docs[re.search(r'^  Grid: \{fileID: (\d+)\}', section, re.M)[1]][1]
        assert 'm_ConstraintCount: '+str(columns) in grid
assert len(all_sections) == 13
assert sum('PurchasePanel: {fileID: 0}' not in section for section in all_sections) == 4
gameplay_database = ROOT / 'Assets/_Scripts/QuickChat/StickerDatabase.asset'
database_guid = re.search(r'guid: (\w+)', Path(str(gameplay_database) + '.meta').read_text())[1]
shared_catalog = (ROOT / 'Assets/_Assets/Resources/ChatStickerCatalog.asset').read_text(encoding='utf-8')
gameplay_scene = (ROOT / 'Assets/_Scenes/GameScene - Copy.unity').read_text(encoding='utf-8-sig')
assert 'Database: {fileID: 11400000, guid: ' + database_guid in shared_catalog
assert 'stickerDatabase: {fileID: 11400000, guid: ' + database_guid in gameplay_scene
database = gameplay_database.read_text(encoding='utf-8-sig')
assert re.findall(r'^  - packId: (.*)$', database, re.M) == ['Pepe', 'MrBean', 'Friends', 'Zombie']
assert re.findall(r'^    isPremium: (\d+)$', database, re.M) == ['1'] * 4
assert len(re.findall(r'^    - id: ', database, re.M)) == 48
print(f'PASS: keyboard layout, {len(docs)} serialized objects, category/tab controls, grids, masks and local references')
