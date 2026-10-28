"""Validate the serialized clan UI without requiring a running Unity editor.

Run from the repository root: python Tests/Clan/ValidateDesignedUI.py
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PREFAB = ROOT / "Assets/_Assets/Resources/HokmClanDesigned.prefab"


def documents(path, expand_composer=True):
    matches = re.findall(
        r"--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=\n--- !u!|\Z)",
        path.read_text(encoding="utf-8-sig"), re.S,
    )
    assert len({item[1] for item in matches}) == len(matches), "Duplicate file IDs"
    result = {identity: (kind, body) for kind, identity, body in matches}
    composer_path = ROOT / 'Assets/_Assets/Prefabs/ChatComposer.prefab'
    if not expand_composer or not composer_path.exists() or path == composer_path:
        return result
    guid = re.search(r'guid: (\w+)', Path(str(composer_path) + '.meta').read_text())[1]
    source = documents(composer_path, False)
    for instance, (kind, body) in list(result.items()):
        if kind != '1001' or 'm_SourcePrefab: {fileID: 100100000, guid: ' + guid not in body:
            continue
        mapping = {}
        for host, (_, record) in result.items():
            if 'm_PrefabInstance: {fileID: ' + instance + '}' not in record:
                continue
            match = re.search(r'm_CorrespondingSourceObject: \{fileID: (\d+), guid: ' + guid, record)
            if match:
                mapping[match[1]] = host
        # Unreferenced prefab children have no stripped record in their hosts.
        # Expand them too, using IDs unique to this instance for validation only.
        for original in source:
            if original not in mapping:
                mapping[original] = instance + '000' + original
        for original, host in mapping.items():
            source_kind, source_body = source[original]
            expanded = re.sub(r'\{fileID: (\d+)\}', lambda m: '{fileID: ' + mapping.get(m[1], m[1]) + '}', source_body)
            if source_kind == '224' and '  m_Father: {fileID: 0}' in expanded:
                parent = re.search(r'm_TransformParent: \{fileID: (\d+)\}', body)[1]
                expanded = expanded.replace('  m_Father: {fileID: 0}', '  m_Father: {fileID: ' + parent + '}')
            result[host] = (source_kind, expanded)
    return result


docs = documents(PREFAB)
view = next(body for kind, body in docs.values()
            if "Assembly-CSharp::Hokm.Clans.ClanMenuView\n" in body)


def value(body, key):
    match = re.search(r"^  " + re.escape(key) + r": (.*)$", body, re.M)
    return match[1] if match else None


def reference(body, key):
    match = re.search(r"fileID: (\d+)", value(body, key) or "")
    return match[1] if match else None


def go_transform(identity):
    kind, body = docs[identity]
    game_object = identity if kind == "1" else reference(body, "m_GameObject")
    return next(i for i, (kind, body) in docs.items()
                if kind == "224" and reference(body, "m_GameObject") == game_object)


assert value(view, "DesignedLayout") == "1"
assert value(docs['7000000000000000310'][1], 'm_RaycastTarget') == '0', \
    'Decorative search text must not intercept clicks on the second result'
for identity, (kind, body) in docs.items():
    for local in re.findall(r"\{fileID: (\d+)\}", body):
        assert local == "0" or local in docs, (identity, "Dangling reference", local)
    if kind == "224":
        children = re.search(r"  m_Children:\n((?:  - .*\n)*)", body)
        if children:
            for child in re.findall(r"fileID: (\d+)", children[1]):
                assert reference(docs[child][1], "m_Father") == identity, (identity, child)
        visited = {identity}
        parent = reference(body, "m_Father")
        while parent != "0":
            assert parent not in visited, "Transform cycle"
            visited.add(parent)
            parent = reference(docs[parent][1], "m_Father")

# Every serialized view binding must point to a real object/component in the prefab.
optional = set('RefreshMembers MinimumInput VisibilityInput CancelForm FormTitle MessageTemplate ContextPanel FormFields OnlineRows ContextBox FormBanner ContextTitle EmblemRow EmblemLabel ChooseEmblem OwnMessageTemplate BannerEmblem DetailEmblem StatMembers StatType StatMinimum InformationTab BlacklistTab ShareClanButton CloseContext ContextActionTemplate'.split())
optional.update(['Status', 'Unread'])
assert not any(value(body, 'm_Name') == 'Feedback' for _, body in docs.values()), 'Feedback must be removed'
for key, identity in re.findall(r"^  (\w+): \{fileID: (\d+)\}$", view, re.M):
    if key.startswith("m_"):
        continue
    assert (identity == "0" and key in optional) or identity in docs, (key, identity)

for key, count in [("SettingsMinimumToggles", 4)]:
    array = re.search(r"  " + key + r":\n((?:  - .*\n)*)", view)
    refs = re.findall(r"fileID: (\d+)", array[1])
    assert len(refs) == count and len(set(refs)) == count, key
    groups = {reference(docs[i][1], "m_Group") for i in refs}
    assert len(groups) == 1 and "0" not in groups, key
    for identity in refs:
        assert value(docs[identity][1], "m_EditorClassIdentifier").endswith("UnityEngine.UI.Toggle")

# Form inputs must belong to their respective windows, not the old hidden form.
for input_key, panel_key in [("NameInput", "CreatePanel"), ("DescriptionInput", "CreatePanel"),
                             ("SettingsName", "FormPanel"), ("SettingsDescription", "FormPanel")]:
    current = go_transform(reference(view, input_key))
    target = go_transform(reference(view, panel_key))
    while current != "0" and current != target:
        current = reference(docs[current][1], "m_Father")
    assert current == target, (input_key, panel_key)

for key in ["MemberTemplate", "SearchTemplate"]:
    row = docs[reference(view, key)][1]
    assert value(row, "UseContextMenu") == "1", key
    for field in ["Heading", "Body", "Background"]:
        assert reference(row, field) in docs, (key, field)
    for field in (["Timestamp"] if "Message" in key else []):
        assert reference(row, field) in docs, (key, field)

assert 'GlobalMessagePrefab: {fileID: 0}' not in view
assert value(view, 'CreateMinimumToggles') == '[]'
assert value(view, 'CreateVisibilityToggles') == '[]'
for key in ['VisibilityPrevious', 'VisibilityNext', 'MinimumPrevious', 'MinimumNext']:
    assert 'UnityEngine.UI.Button' in docs[reference(view, key)][1], key
for key in ['CreateVisibilityLabel', 'CreateMinimumLabel']:
    assert 'RTLTextMeshPro' in docs[reference(view, key)][1], key
assert value(docs[reference(view, "DetailsMemberScroll")][1], "m_EditorClassIdentifier").endswith("UnityEngine.UI.ScrollRect")
blacklist = go_transform(reference(view, "BlacklistBody"))
assert any("UnityEngine.UI.ContentSizeFitter" in body and reference(body, "m_GameObject") == reference(docs[blacklist][1], "m_GameObject")
           for _, body in docs.values()), "Blacklist content cannot resize/scroll"

scene = documents(ROOT / "Assets/_Scenes/Menu.unity")
guid = re.search(r"guid: (\w+)", Path(str(PREFAB) + ".meta").read_text())[1]
instance = scene["4100500010"][1]
view_id = next(identity for identity, (_, body) in docs.items()
               if "Assembly-CSharp::Hokm.Clans.ClanMenuView\n" in body)
overrides = dict((key, (raw, identity)) for key, raw, identity in re.findall(
    r'target: \{fileID: ' + view_id + r',[^\n]*\n      propertyPath: (\S+)\n      value:([^\n]*)\n      objectReference: \{fileID: (\d+)\}', instance))
assert overrides['ScenePanels'][0].strip() == '1'
assert overrides['SettingsMinimumToggles.Array.size'][0].strip() == '0'
panel_assets = {}
for name in ['ClanPanel', 'ClanBlackListPanel', 'EditClanPanel', 'ClanConfirmationPanel', 'ClanRequestsListPanel']:
    path = ROOT / ('Assets/_Assets/Prefabs/' + name + '.prefab')
    panel_guid = re.search(r'guid: (\w+)', Path(str(path) + '.meta').read_text())[1]
    panel_assets[panel_guid] = documents(path)
for key, (_, identity) in overrides.items():
    if identity == '0':
        continue
    assert identity in scene, (key, 'Missing scene reference')
    body = scene[identity][1]
    source, source_guid = re.search(r'm_CorrespondingSourceObject: \{fileID: (\d+), guid: (\w+)', body).groups()
    assert source_guid in panel_assets and source in panel_assets[source_guid], (key, source)
for key in ['MembersPanel', 'FormPanel', 'ConfirmationPanel', 'BlacklistPanel',
            'CloseDetails', 'CloseBlacklist', 'SettingsSaveButton', 'SettingsCloseButton',
            'SettingsVisibilityPrevious', 'SettingsVisibilityNext', 'SettingsMinimumPrevious',
            'SettingsMinimumNext', 'StatMembers', 'StatType', 'StatMinimum',
            'RequestsPanel', 'RequestsButton', 'RequestsBadge', 'RequestsCount', 'CloseRequests', 'RequestRows',
            'ConfirmButton', 'CancelConfirmation', 'DetailName', 'DetailText', 'MemberRows', 'BlacklistRows']:
    assert key in overrides and overrides[key][1] != '0', key

request_prefab = ROOT / 'Assets/_Assets/Prefabs/ClanPlayerRequestItem.prefab'
request_guid = re.search(r'guid: (\w+)', Path(str(request_prefab) + '.meta').read_text())[1]
assert re.search(r'propertyPath: RequestItemPrefab\n      value:[^\n]*\n      objectReference: \{fileID: 6060574808003778769, guid: ' + request_guid, instance)
request_docs = documents(request_prefab)
for name in ['AcceptBTN', 'RejectBTN', 'PlayerName', 'AvatarImage', 'LevelNumberTXT']:
    assert any('  m_Name: ' + name + '\n' in body for _, body in request_docs.values()), name

assert overrides['SettingsName'][1] == '0', 'The authored edit panel displays a fixed clan name'
assert "guid: " + guid in instance
assert "value: HokmClanDesigned" in instance
assert "propertyPath: m_IsActive\n      value: 1" in instance
for source in re.findall(r"target: \{fileID: (\d+),", instance):
    assert source in docs, ("Scene override targets a missing prefab object", source)

for kind, body in scene.values():
    if kind == "1" and value(body, "m_Name") == "ClanMenu_Parent":
        assert value(body, "m_IsActive") == "0", "Duplicate unbound artwork is active"

composer_path = ROOT / 'Assets/_Assets/Prefabs/ChatComposer.prefab'
composer_guid = re.search(r'guid: (\w+)', Path(str(composer_path) + '.meta').read_text())[1]
for path in [PREFAB, ROOT / 'Assets/_Scenes/Menu.unity']:
    raw = path.read_text(encoding='utf-8-sig')
    assert not re.search(
        r'target: \{fileID: 4304276059821744810, guid: ' + composer_guid +
        r', type: 3\}\n\s+propertyPath: (?:m_text|originalText)\n', raw), \
        'Friendly-action label must inherit its unshaped text from the shared composer'
    assert raw.count('m_SourcePrefab: {fileID: 100100000, guid: ' + composer_guid) == 1, path
composer = documents(composer_path)
shared_view = next(body for _, body in composer.values() if 'Assembly-CSharp::ChatComposerView' in body)
assert reference(shared_view, 'Input') in composer and reference(shared_view, 'Send') in composer
for field in ['Plus', 'FriendlyMatch', 'EmojiButton']:
    button = composer[reference(shared_view, field)][1]
    assert value(button, 'm_EditorClassIdentifier').endswith('UnityEngine.UI.Button'), field
actions_panel = reference(shared_view, 'ActionsPanel')
assert actions_panel in composer  # Runtime Awake closes the designer-preview popup.
friendly_transform = next(body for kind, body in composer.values()
                          if kind == '224' and reference(body, 'm_GameObject') ==
                          reference(composer[reference(shared_view, 'FriendlyMatch')][1], 'm_GameObject'))
panel_transform = reference(friendly_transform, 'm_Father')
assert reference(composer[panel_transform][1], 'm_GameObject') == actions_panel
friendly_label = composer['4304276059821744810'][1]
assert value(friendly_label, 'originalText'), 'Friendly-action label needs source text'
typing_label = docs[reference(view, 'TypingLabel')][1]
for setting, expected in [('farsi', '1'), ('forceFix', '1'), ('fixTags', '1'), ('preserveNumbers', '0')]:
    assert value(typing_label, setting) == expected, ('Typing RTL setting', setting)
assert value(composer[reference(shared_view, 'Input')][1], 'IsManualHideControl') == '1'
assert 'm_MethodName: CloseKeyboard' not in (ROOT / 'Assets/_Scenes/Menu.unity').read_text(encoding='utf-8-sig')

print(f"PASS: {len(docs)} objects, transform hierarchy, view references, toggle groups, "
      "window inputs, row templates, blacklist scrolling, and scene prefab overrides")
