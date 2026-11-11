using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stops TMP input fields from keeping half of an emoji (a lone UTF-16 surrogate).
/// An emoji is two chars; a characterLimit can cut it in half, and RTLTMPro then throws
/// "Found a high surrogate char without a following low surrogate" in the label update.
/// Installed automatically for every loaded scene; runtime-built fields call Protect.
/// </summary>
public static class InputSurrogateGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded += (scene, mode) => ProtectLoadedFields();
        ProtectLoadedFields();
    }

    private static void ProtectLoadedFields()
    {
        foreach (var field in Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Protect(field);
    }

    /// <summary>
    /// Only fields without their own validation: setting onValidateInput turns off TMP's
    /// characterValidation, and a validated field (digits, alphanumeric) never accepts emoji anyway.
    /// </summary>
    public static void Protect(TMP_InputField field)
    {
        if (field == null || field.onValidateInput != null ||
            field.characterValidation != TMP_InputField.CharacterValidation.None) return;
        field.onValidateInput = (text, index, added) => Validate(field.characterLimit, text, index, added);
    }

    private static char Validate(int characterLimit, string text, int index, char added)
    {
        // A high surrogate needs room for its low half, or the limit would cut the emoji.
        if (char.IsHighSurrogate(added))
            return characterLimit > 0 && index >= characterLimit - 1 ? '\0' : added;

        // A low surrogate is valid only right after a high one (its first half was not dropped).
        if (char.IsLowSurrogate(added))
            return index > 0 && index <= text.Length && char.IsHighSurrogate(text[index - 1]) ? added : '\0';

        return added;
    }
}
