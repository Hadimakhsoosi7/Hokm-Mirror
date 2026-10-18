using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Adds ordered sprite object-reference keys to an AnimationClip for a UI Image.
/// Place this file in an Editor folder inside your Unity project.
/// </summary>
public class FlipbookSpriteKeyframeTool : EditorWindow
{
    [SerializeField] private AnimationClip clip;
    [SerializeField] private GameObject animationRoot;
    [SerializeField] private Image targetImage;
    [SerializeField] private Sprite[] sprites = new Sprite[0];
    [SerializeField] private int startFrame;

    private SerializedObject serializedWindow;
    private ReorderableList spriteList;
    private Vector2 scroll;

    [MenuItem("Window/Animation/Flipbook Sprite Keyframes")]
    private static void Open()
    {
        GetWindow<FlipbookSpriteKeyframeTool>("Flipbook Keys");
    }

    private void OnEnable()
    {
        BuildSpriteList();
    }

    private void BuildSpriteList()
    {
        serializedWindow = new SerializedObject(this);
        SerializedProperty spriteProperty = serializedWindow.FindProperty("sprites");
        spriteList = new ReorderableList(serializedWindow, spriteProperty, true, true, true, true);
        spriteList.drawHeaderCallback = rect =>
        {
            EditorGUI.LabelField(rect, "Flipbook Sprites (playback order) — " + spriteProperty.arraySize + " frames");
        };
        spriteList.elementHeight = EditorGUIUtility.singleLineHeight + 4f;
        spriteList.drawElementCallback = (rect, index, active, focused) =>
        {
            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            SerializedProperty element = spriteProperty.GetArrayElementAtIndex(index);
            EditorGUI.PropertyField(rect, element, new GUIContent("Sprite " + index));
        };
        spriteList.onAddCallback = list =>
        {
            spriteProperty.arraySize++;
            spriteProperty.GetArrayElementAtIndex(spriteProperty.arraySize - 1).objectReferenceValue = null;
        };
    }

    private void OnGUI()
    {
        if (serializedWindow == null || spriteList == null)
            BuildSpriteList();

        serializedWindow.Update();
        EditorGUILayout.LabelField("Create UI Image sprite keys", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Drop multiple sprites below to fill the array. They will be keyed in array order, one sprite per frame. " +
            "The start frame is zero-based; the number of keyed frames is determined by the array size.",
            MessageType.Info);

        EditorGUILayout.PropertyField(serializedWindow.FindProperty("clip"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("animationRoot"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("targetImage"));

        EditorGUILayout.Space();
        float listHeight = Mathf.Clamp(position.height * 0.38f, 140f, 260f);
        scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.Height(listHeight));
        spriteList.DoLayoutList();
        EditorGUILayout.EndScrollView();
        HandleSpriteDropArea();

        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("startFrame"), new GUIContent("Start Frame (0-based)"));

        serializedWindow.ApplyModifiedProperties();
        startFrame = Mathf.Max(0, startFrame);

        EditorGUILayout.LabelField("Frames to key", sprites.Length.ToString());
        EditorGUILayout.LabelField("Frame range", sprites.Length == 0 ? "—" : startFrame + " to " + (startFrame + sprites.Length - 1));

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!CanGenerate()))
        {
            if (GUILayout.Button("Apply Sprite Keys", GUILayout.Height(32)))
                ApplyKeys();
        }
    }

    private void HandleSpriteDropArea()
    {
        Rect dropRect = GUILayoutUtility.GetRect(0f, 48f, GUILayout.ExpandWidth(true));
        GUI.Box(dropRect, "Drop multiple Sprite assets here\n(or a sliced Sprite sheet)", EditorStyles.helpBox);

        Event current = Event.current;
        if (!dropRect.Contains(current.mousePosition))
            return;

        if (current.type == EventType.DragUpdated || current.type == EventType.DragPerform)
        {
            bool hasSprite = GetDraggedSprites().Count > 0;
            if (!hasSprite)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                List<Sprite> draggedSprites = GetDraggedSprites();
                Undo.RecordObject(this, "Add Flipbook Sprites");
                var combined = new List<Sprite>(sprites);
                combined.AddRange(draggedSprites);
                sprites = combined.ToArray();
                BuildSpriteList();
                EditorUtility.SetDirty(this);
            }
            current.Use();
        }
    }

    private static List<Sprite> GetDraggedSprites()
    {
        var result = new List<Sprite>();
        foreach (Object dragged in DragAndDrop.objectReferences)
        {
            if (dragged is Sprite sprite)
            {
                result.Add(sprite);
                continue;
            }

            // A sliced texture may be dragged as one Texture2D; add all of its Sprite sub-assets.
            if (dragged is Texture2D texture)
            {
                string assetPath = AssetDatabase.GetAssetPath(texture);
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                {
                    if (asset is Sprite subSprite)
                        result.Add(subSprite);
                }
            }
        }
        return result;
    }

    private bool CanGenerate()
    {
        if (clip == null || animationRoot == null || targetImage == null || sprites == null || sprites.Length == 0)
            return false;
        if (!targetImage.transform.IsChildOf(animationRoot.transform) && targetImage.gameObject != animationRoot)
            return false;
        foreach (Sprite sprite in sprites)
        {
            if (sprite == null)
                return false;
        }
        return true;
    }

    private void ApplyKeys()
    {
        if (!CanGenerate())
        {
            EditorUtility.DisplayDialog("Cannot create keys", "Check the clip, root, Image, and sprite array. Remove any empty sprite slots.", "OK");
            return;
        }

        string path = AnimationUtility.CalculateTransformPath(targetImage.transform, animationRoot.transform);
        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(path, typeof(Image), "m_Sprite");
        ObjectReferenceKeyframe[] existing = AnimationUtility.GetObjectReferenceCurve(clip, binding);
        float clipFrameRate = clip.frameRate > 0f ? clip.frameRate : 60f;
        var framesToReplace = new HashSet<int>();
        for (int i = 0; i < sprites.Length; i++)
            framesToReplace.Add(startFrame + i);

        var mergedKeys = new List<ObjectReferenceKeyframe>();
        if (existing != null)
        {
            foreach (ObjectReferenceKeyframe key in existing)
            {
                int keyFrame = Mathf.RoundToInt(key.time * clipFrameRate);
                if (!framesToReplace.Contains(keyFrame))
                    mergedKeys.Add(key);
            }
        }

        for (int i = 0; i < sprites.Length; i++)
        {
            mergedKeys.Add(new ObjectReferenceKeyframe
            {
                time = (startFrame + i) / clipFrameRate,
                value = sprites[i]
            });
        }
        mergedKeys.Sort((a, b) => a.time.CompareTo(b.time));

        Undo.RecordObject(clip, "Apply Flipbook Sprite Keys");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, mergedKeys.ToArray());
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(clip);
        ShowNotification(new GUIContent(sprites.Length + " sprite keys added at frame " + startFrame));
    }
}


