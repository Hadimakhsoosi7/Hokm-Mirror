# Local UMI lifecycle crash fix

## Interrupted initialization in footer chat tabs

`MobileInputField` now keeps the coroutine handle while waiting for its first
initialization frame. If a tab hides the input during that wait, `OnDisable`
stops the coroutine and clears the started guard so `OnEnable` can retry.
The handle is cleared before native creation, preserving the guard while the
native Ready callback is pending and avoiding duplicate native editors.

Without this retry, the TMP fallback can remain enabled permanently. Device
logs from the affected APK showed GameActivity's game-text input connection
opening and closing the keyboard instead of the UMI native editor.

Validation: the complete UMI runtime compiles with Android defines against
Unity 6000.3.2f1, TMP and UI references. A rebuilt APK still needs device checks
for public/clan chat, switching tabs during initialization, sending repeatedly
with the keyboard open, and explicit keyboard dismissal.

This embedded package takes precedence over the Git dependency in manifest.json.
Keep it in version control; do not move the fix into Library/PackageCache.
Original package asset GUIDs and license are preserved.

The Android crash report showed a NullPointerException in MobileInput.processData
at SET_READ_ONLY / EditText.setInputType, immediately after the Menu scene loaded.

Changes:

- Unregistered managed receivers use ID -1 and cannot send native commands or
  unregister receiver zero when an inactive field is destroyed before Start.
- Fields only send REMOVE when a native edit was created.
- Native processData ignores queued commands after its EditText is removed.
- Native Remove also removes the input from mobileInputList.

The Java source under Android~/ and the shipped Plugins/Android/Mobileinput.aar
are both patched. No separate Gradle rebuild is needed before building the game.

Validation: Android C# compilation against Unity/TMP/UI references; Java compilation
against Android SDK 35 and the original plugin classes. The regression harness in
Tests~/AndroidRemovedInput reproduces the recorded null EditText read-only crash
against the original classes.jar and passes against the patched classes.jar. It
uses small JSONObject/SparseArray test doubles, not a real Android UI; device
validation still needs both surrender and end-of-match return paths.

To run the regression, compile the three test Java files to a temporary directory
with javac. Run UmiRegression with that directory first in the classpath, followed
by the classes.jar extracted from Mobileinput.aar and the SDK android.jar.
