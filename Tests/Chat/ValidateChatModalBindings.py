"""Validate designer-owned purchase surfaces and clan role bindings."""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def documents(path):
    source = (ROOT / path).read_text(encoding="utf-8-sig")
    return {m[1]: m[2] for m in re.finditer(
        r"^--- !u!\d+ &(\d+).*?\n(.*?)(?=^--- !u!|\Z)", source, re.M | re.S)}


scene = documents("Assets/_Scenes/Menu.unity")
for panel in ("1391968378", "2052601915", "656183865", "1798916047"):
    components = re.findall(r"component: \{fileID: (\d+)\}", scene[panel])
    animator = next(scene[c] for c in components if "Assembly-CSharp::AutoPanelAnimator" in scene[c])
    assert "suspendMobileInputs: 1" in animator, panel

close = scene["1641821947"]
assert "m_Target: {fileID: 1391968380}" in close
assert "m_MethodName: ClosePanel" in close
assert "OnBackClicked" not in close and "OnHomeClicked" not in close
assert "m_Enabled: 0" in scene["907433150"]
assert "m_Controller: {fileID: 0}" in scene["907433150"]
assert "socialBackground:\n    image: {fileID: 907433152}\n    animator: {fileID: 0}" in scene["730800078"]

member = documents("Assets/_Assets/Prefabs/ClanPlayerItem.prefab")
view = next(v for v in member.values() if "  RoleLabel:" in v)
label = re.search(r"RoleLabel: \{fileID: (\d+)\}", view)[1]
label_go = re.search(r"m_GameObject: \{fileID: (\d+)\}", member[label])[1]
assert "m_Name: PlayerOwnershipStatusTXT" in member[label_go]
assert "forceFix: 1" in member[label]
print("PASS: purchase modal input flags, premium close route, social background and clan role reference")
