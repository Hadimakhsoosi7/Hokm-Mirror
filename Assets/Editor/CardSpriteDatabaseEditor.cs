using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CardSpriteDatabase))]
public class CardSpriteDatabaseEditor : Editor
{
    public override void OnInspectorGUI()
    {
        CardSpriteDatabase db = (CardSpriteDatabase)target;
        serializedObject.Update();

        EditorGUILayout.PropertyField(serializedObject.FindProperty("cardBack"));
        EditorGUILayout.Space(10);

        if (GUILayout.Button("Generate 52 Card Entries"))
        {
            db.GenerateEntries();
            EditorUtility.SetDirty(db);
            serializedObject.Update();
        }

        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("Cards", EditorStyles.boldLabel);

        SerializedProperty cardsProp = serializedObject.FindProperty("cards");

        for (int i = 0; i < cardsProp.arraySize; i++)
        {
            SerializedProperty entry = cardsProp.GetArrayElementAtIndex(i);
            SerializedProperty nameProp = entry.FindPropertyRelative("name");
            SerializedProperty spriteProp = entry.FindPropertyRelative("sprite");

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(nameProp.stringValue, GUILayout.Width(150));
            EditorGUILayout.PropertyField(spriteProp, GUIContent.none);
            EditorGUILayout.EndHorizontal();
        }

        serializedObject.ApplyModifiedProperties();
    }
}
