# Local UMI lifecycle crash fix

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
