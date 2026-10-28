"""Check shared chat UMI bindings and native-edit/button hit rectangles."""
import re
from pathlib import Path
from ValidateGlobalClanParity import documents, reference, components, ROOT

docs = documents(ROOT / 'Assets/_Assets/Prefabs/ChatComposer.prefab')
umi = docs['810000000000000011'][1]
assert 'IsManualHideControl: 1' in umi
assert 'IsWithDoneButton: 0' in umi and 'IsWithClearButton: 0' in umi
view = next(v for _, v in docs.values() if 'Assembly-CSharp::ChatComposerView' in v)


def vector(body, key):
    return tuple(float(x) for x in re.search(key + r': \{x: ([^,]+), y: ([^}]+)\}', body).groups())


def bounds(rect):
    if rect == '810000000000000016':
        return 0, 0, 1080, 140
    body = docs[rect][1]
    x, y, width, height = bounds(reference(body, 'm_Father'))
    lo, hi = vector(body, 'm_AnchorMin'), vector(body, 'm_AnchorMax')
    size, pos, pivot = vector(body, 'm_SizeDelta'), vector(body, 'm_AnchoredPosition'), vector(body, 'm_Pivot')
    return (x + width * lo[0] + pos[0] - pivot[0] * size[0],
            y + height * lo[1] + pos[1] - pivot[1] * size[1],
            width * (hi[0] - lo[0]) + size[0], height * (hi[1] - lo[1]) + size[1])


def rect_for(component):
    go = reference(docs[component][1], 'm_GameObject')
    return next(c for c in components(docs, go) if docs[c][0] == '224')


# UMI uses the actual text's rectangle, not the entire composer or its focus scope.
native = bounds('810000000000000001')
for field in ['Send', 'Plus', 'EmojiButton', 'FriendlyMatch', 'ScrollToLatest']:
    button = reference(view, field)
    assert re.search(r'm_Navigation:\n    m_Mode: 0\n', docs[button][1]), field
    if field not in ['Send', 'Plus', 'EmojiButton']:
        continue
    b = bounds(rect_for(button))
    overlaps = min(native[0] + native[2], b[0] + b[2]) > max(native[0], b[0]) and \
        min(native[1] + native[3], b[1] + b[3]) > max(native[1], b[1])
    assert not overlaps, 'Native editor covers chat button: ' + field

package = (ROOT / 'Packages/com.mopsicus.umi/Runtime/MobileInputField.cs').read_text(encoding='utf-8-sig')
assert 'if (!IsManualHideControl && touchCount > 0)' in package
end_edit = package.split('void OnTextEditEnd(string text) {', 1)[1].split('\n        }', 1)[0]
assert 'if (!IsManualHideControl) SetFocus(false);' in end_edit
composer = (ROOT / 'Assets/_Scripts/Chat/ChatComposerView.cs').read_text(encoding='utf-8-sig')
assert 'Canvas.willRenderCanvases += SyncNativeRect' in composer
assert 'Canvas.willRenderCanvases -= SyncNativeRect' in composer
room = (ROOT / 'Assets/_Scripts/Chat/ChatRoomUI.cs').read_text(encoding='utf-8-sig')
send = room.split('private void OnSendClicked(', 1)[1].split('private void LateUpdate()', 1)[0]
assert 'activeSendBtn.interactable = false' not in send
assert 'pendingSends.TryGetValue' in send and 'current.Ticket == ticket' in send
print('PASS: shared UMI manual-focus policy, late geometry sync, native bounds clear of buttons and send click policy')
