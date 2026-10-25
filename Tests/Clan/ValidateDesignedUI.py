"""Validate the serialized clan UI without requiring a running Unity editor.

Run from the repository root: python Tests/Clan/ValidateDesignedUI.py
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PREFAB = ROOT / "Assets/_Assets/Resources/HokmClanDesigned.prefab"


def documents(path):
    matches = re.findall(
        r"--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=\n--- !u!|\Z)",
        path.read_text(encoding="utf-8-sig"), re.S,
    )
    assert len({item[1] for item in matches}) == len(matches), "Duplicate file IDs"
    return {identity: (kind, body) for kind, identity, body in matches}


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
for key, identity in re.findall(r"^  (\w+): \{fileID: (\d+)\}$", view, re.M):
    if key.startswith("m_"):
        continue
    assert identity != "0" and identity in docs, (key, identity)

for key, count in [("CreateMinimumToggles", 4), ("SettingsMinimumToggles", 4),
                   ("CreateVisibilityToggles", 3)]:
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

for key in ["MessageTemplate", "OwnMessageTemplate", "MemberTemplate", "SearchTemplate"]:
    row = docs[reference(view, key)][1]
    assert value(row, "UseContextMenu") == "1", key
    for field in ["Heading", "Body", "Actions", "ActionTemplate", "Background"]:
        assert reference(row, field) in docs, (key, field)
    for field in (["Timestamp"] if "Message" in key else []):
        assert reference(row, field) in docs, (key, field)

assert reference(view, "MessageTemplate") != reference(view, "OwnMessageTemplate")
assert value(docs[reference(view, "DetailsMemberScroll")][1], "m_EditorClassIdentifier").endswith("UnityEngine.UI.ScrollRect")
blacklist = go_transform(reference(view, "BlacklistBody"))
assert any("UnityEngine.UI.ContentSizeFitter" in body and reference(body, "m_GameObject") == reference(docs[blacklist][1], "m_GameObject")
           for _, body in docs.values()), "Blacklist content cannot resize/scroll"

scene = documents(ROOT / "Assets/_Scenes/Menu.unity")
guid = re.search(r"guid: (\w+)", Path(str(PREFAB) + ".meta").read_text())[1]
instance = scene["4100500010"][1]
assert "guid: " + guid in instance
assert "value: HokmClanDesigned" in instance
assert "propertyPath: m_IsActive\n      value: 1" in instance
for source in re.findall(r"target: \{fileID: (\d+),", instance):
    assert source in docs, ("Scene override targets a missing prefab object", source)

for kind, body in scene.values():
    if kind == "1" and value(body, "m_Name") == "ClanMenu_Parent":
        assert value(body, "m_IsActive") == "0", "Duplicate unbound artwork is active"

print(f"PASS: {len(docs)} objects, transform hierarchy, view references, toggle groups, "
      "window inputs, row templates, blacklist scrolling, and scene prefab overrides")
