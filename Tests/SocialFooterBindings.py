"""Validate the gathering footer's scene bindings: python Tests/SocialFooterBindings.py."""
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
scene = (root / "Assets/_Scenes/Menu.unity").read_text(encoding="utf-8-sig")
items = re.findall(r"--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=\n--- !u!|\Z)", scene, re.S)
assert len(items) == len({i for _, i, _ in items}), "Duplicate scene IDs"
docs = {i: (kind, body) for kind, i, body in items}


def ref(identity, key):
    return re.search(r"^  " + key + r": \{fileID: (\d+)\}", docs[identity][1], re.M)[1]


def name(identity):
    return re.search(r"^  m_Name: (.*)$", docs[identity][1], re.M)[1]


controller = "4200600000"
for identity in map(str, range(4200600000, 4200600009)):
    body = docs[identity][1]
    game_object = ref(identity, "m_GameObject")
    assert "  - component: {fileID: " + identity + "}" in docs[game_object][1]
    for target in re.findall(r"\{fileID: (\d+)\}", body):
        assert target == "0" or target in docs, (identity, "Missing local reference", target)

for key, expected in [("globalPage", "GlobalChatPanel"), ("voicePage", "GlobalVoiceChatPanel"),
                       ("friendsPage", "FriendsTabPanel"), ("requestsPanel", "FriendRequestsPanel")]:
    assert name(ref(controller, key)) == expected, key

for key in ["globalTab", "friendsTab", "openVoice", "backToChat", "requestsButton"]:
    identity = ref(controller, key)
    assert "UnityEngine.UI.Button" in docs[identity][1], key
    assert "m_Calls: []" in docs[identity][1], "Conflicting persistent button action"

# The existing chat transport, message renderer, composer and keyboard now share the same page.
chat = ref(controller, "chat")
assert ref(chat, "globalChatPanel") == ref(controller, "globalPage")
assert ref(chat, "socialFooter") == controller
assert ref(chat, "globalAdapter") == "682199519"
assert ref(chat, "globalSendButton") == "1661631637"
assert ref(chat, "globalMessageInput") == ref(controller, "globalMessageInput")
assert ref("682199519", "scroller") == "626217040"
assert ref("2058257386", "chatMobileInput") == ref(chat, "globalMessageInput")
assert "m_Target: {fileID: 2058257386}" in docs["682199517"][1]

voice = ref(controller, "voiceLobby")
assert ref(voice, "voicePanel") == ref(controller, "voicePage")
assert ref(voice, "contentContainer") == "2130634075"
assert ref(voice, "btnCreateVoiceChat") == "1321343421"
assert ref(voice, "panelAnimator") == "0", "Modal animation must not close the embedded page later"

search = "4200600007"
assert name(ref(search, "friendsList")) == "MyFriendsParent"
assert name(ref(search, "resultsPanel")) == "SearchResultsScrollView"
assert ref(search, "m_GameObject") != ref(search, "resultsPanel"), "Search cannot disable its own controller"
assert ref("4200600006", "m_GameObject") == ref(search, "friendsList")
assert ref("4200600008", "m_GameObject") == ref(controller, "requestsPanel")
assert ref("4200600008", "badgeText") == ref(controller, "requestsCount")
assert ref("1634482458", "closeButton") == "87957470"
assert "m_IsActive: 0" in docs[ref(search, "resultsPanel")][1]
assert "m_IsActive: 1" in docs[ref(search, "friendsList")][1]
print("PASS: footer navigation, global chat/keyboard, voice room list/create, friends/search, request modal/close/badge")
