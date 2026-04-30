using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

[ExecuteAlways]
[RequireComponent(typeof(SplineContainer))]
public class SplineBuilderFromTransforms : MonoBehaviour
{
    [Header("🔵 Start Point")]
    [SerializeField] public Transform startPoint;

    [Header("🟢 Middle/Control Point")]
    [SerializeField] public Transform middlePoint;

    [Header("🔴 End Point")]
    [SerializeField] public Transform endPoint;

    [Header("⚙️ Advanced Settings")]
    [Range(0, 1)]
    public float middleCurveIntensity = 0.5f;

    public bool autoUpdateInEditor = true;
    public bool createSmoothCurves = true;

    [Header("🎮 Runtime Settings")]
    public bool updateEveryFrame = false;

    // Outputs
    [HideInInspector]
    public SplineContainer splineContainer;

    [HideInInspector]
    public Spline currentSpline;

    void OnEnable()
    {
        if (splineContainer == null)
            splineContainer = GetComponent<SplineContainer>();

        if (splineContainer == null)
            splineContainer = gameObject.AddComponent<SplineContainer>();

        currentSpline = splineContainer.Spline;
        BuildSpline();
    }

    void OnValidate()
    {
        if (autoUpdateInEditor && !Application.isPlaying)
        {
#if UNITY_EDITOR
            EditorApplication.delayCall += () => {
                if (this != null && splineContainer != null)
                    BuildSpline();
            };
#endif
        }
    }

    void Update()
    {
        if (Application.isPlaying && updateEveryFrame)
        {
            BuildSpline();
        }
        // Update in editor if transforms move
        else if (!Application.isPlaying && autoUpdateInEditor)
        {
            if (transform.hasChanged ||
               (startPoint != null && startPoint.hasChanged) ||
               (middlePoint != null && middlePoint.hasChanged) ||
               (endPoint != null && endPoint.hasChanged))
            {
                BuildSpline();

                if (startPoint) startPoint.hasChanged = false;
                if (middlePoint) middlePoint.hasChanged = false;
                if (endPoint) endPoint.hasChanged = false;
                transform.hasChanged = false;
            }
        }
    }

    public void BuildSpline()
    {
        if (startPoint == null || middlePoint == null || endPoint == null) return;

        currentSpline.Clear();

        // تبدیل مختصات جهانی به محلی
        Vector3 localStart = transform.InverseTransformPoint(startPoint.position);
        Vector3 localMid = transform.InverseTransformPoint(middlePoint.position);
        Vector3 localEnd = transform.InverseTransformPoint(endPoint.position);

        // ایجاد گره‌ها
        currentSpline.Add(new BezierKnot(localStart));
        currentSpline.Add(new BezierKnot(localMid));
        currentSpline.Add(new BezierKnot(localEnd));

        // تنظیم حالت مماس همه گره‌ها (از جمله گره ۱) روی AutoSmooth
        currentSpline.SetTangentMode(0, TangentMode.AutoSmooth);
        currentSpline.SetTangentMode(1, TangentMode.AutoSmooth);
        currentSpline.SetTangentMode(2, TangentMode.AutoSmooth);
    }


    Vector3 CalculateActualMiddlePoint()
    {
        if (startPoint == null || middlePoint == null || endPoint == null) return Vector3.zero;

        Vector3 directPath = Vector3.Lerp(startPoint.position, endPoint.position, 0.5f);
        return Vector3.Lerp(directPath, middlePoint.position, middleCurveIntensity);
    }


    public Vector3 GetPointOnSpline(float t)
    {
        if (startPoint == null || endPoint == null) return Vector3.zero;

        // Quadratic Bezier
        Vector3 p0 = startPoint.position;
        Vector3 p1 = CalculateActualMiddlePoint();
        Vector3 p2 = endPoint.position;

        float u = 1 - t;
        float tt = t * t;
        float uu = u * u;

        Vector3 point = uu * p0;
        point += 2 * u * t * p1;
        point += tt * p2;

        return point;
    }

    public Vector3 EvaluateSplinePosition(float t)
    {
        if (currentSpline != null && currentSpline.Count >= 2)
        {
            return currentSpline.EvaluatePosition(t);
        }
        return GetPointOnSpline(t);
    }
}

// =============== Editor Script ===============
#if UNITY_EDITOR
[CustomEditor(typeof(SplineBuilderFromTransforms))]
public class SplineBuilderFromTransformsEditor : Editor
{
    SplineBuilderFromTransforms builder;
    bool showPreview = true;
    bool showAdvanced = false;

    void OnEnable()
    {
        builder = (SplineBuilderFromTransforms)target;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        if (builder.startPoint == null || builder.middlePoint == null || builder.endPoint == null)
        {
            EditorGUILayout.HelpBox("Please assign all 3 Transform points (Start, Middle, End) to build the spline.", MessageType.Warning);
            return;
        }

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("🎯 Quick Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("📐 Reset Positions"))
        {
            Undo.RecordObject(builder.startPoint, "Reset Start");
            Undo.RecordObject(builder.middlePoint, "Reset Middle");
            Undo.RecordObject(builder.endPoint, "Reset End");

            builder.startPoint.position = Vector3.zero;
            builder.middlePoint.position = new Vector3(2, 2, 0);
            builder.endPoint.position = new Vector3(4, 0, 0);
            builder.middleCurveIntensity = 0.5f;

            builder.BuildSpline();
            EditorUtility.SetDirty(builder);
        }

        if (GUILayout.Button("🔄 Force Rebuild"))
        {
            builder.BuildSpline();
            EditorUtility.SetDirty(builder);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("🎨 Make Straight Line"))
        {
            Undo.RecordObject(builder, "Make Straight Line");
            builder.middleCurveIntensity = 0f;
            builder.BuildSpline();
            EditorUtility.SetDirty(builder);
        }

        if (GUILayout.Button("🌀 Make Sharp Curve"))
        {
            Undo.RecordObject(builder, "Make Sharp Curve");
            builder.middleCurveIntensity = 1f;
            builder.BuildSpline();
            EditorUtility.SetDirty(builder);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(5);

        showAdvanced = EditorGUILayout.Foldout(showAdvanced, "⚙️ Advanced Curve Settings");
        if (showAdvanced)
        {
            EditorGUILayout.HelpBox(
                "Tip: For more professional curves, you can modify the AutoSetTangents function in code.\n" +
                "High Intensity = more bend towards the middle point.",
                MessageType.Info
            );
        }

        showPreview = EditorGUILayout.Foldout(showPreview, "📊 Preview Information");
        if (showPreview)
        {
            float totalDistance = Vector3.Distance(builder.startPoint.position, builder.endPoint.position);
            float middleOffset = Vector3.Distance(
                Vector3.Lerp(builder.startPoint.position, builder.endPoint.position, 0.5f),
                builder.middlePoint.position
            );

            EditorGUILayout.HelpBox(
                $"📏 Start to End Distance: {totalDistance:F2}\n" +
                $"📍 Middle Point Offset from Direct Path: {middleOffset:F2}\n" +
                $"⚡ Curve Intensity: {builder.middleCurveIntensity * 100}%\n" +
                $"🎲 Spline Knot Count: {(builder.currentSpline != null ? builder.currentSpline.Count : 0)}",
                MessageType.Info
            );
        }

        EditorGUILayout.HelpBox(
            "💡 Tip: To view the spline in Scene View:\n" +
            "• Select the GameObject holding this script\n" +
            "• Use the Move Tool (W) to move the assigned Transform points\n" +
            "• Green curve = Spline path\n" +
            "• Dotted lines = Guide lines",
            MessageType.Info
        );
    }

    void OnSceneGUI()
    {
        if (builder == null) return;
        if (builder.startPoint == null || builder.middlePoint == null || builder.endPoint == null) return;

        // Start Point
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.cyan;
        Vector3 newStart = Handles.FreeMoveHandle(
            builder.startPoint.position,
            0.3f,
            Vector3.zero,
            Handles.SphereHandleCap
        );
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder.startPoint, "Move Start Point");
            builder.startPoint.position = newStart;
            builder.BuildSpline();
        }
        Handles.Label(builder.startPoint.position + Vector3.up * 0.4f, "🔵 START", EditorStyles.boldLabel);

        // Middle Point
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.yellow;
        Vector3 newMiddle = Handles.FreeMoveHandle(
            builder.middlePoint.position,
            0.3f,
            Vector3.zero,
            Handles.SphereHandleCap
        );
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder.middlePoint, "Move Middle Point");
            builder.middlePoint.position = newMiddle;
            builder.BuildSpline();
        }
        Handles.Label(builder.middlePoint.position + Vector3.up * 0.4f, "🟡 CONTROL", EditorStyles.boldLabel);

        // End Point
        EditorGUI.BeginChangeCheck();
        Handles.color = Color.red;
        Vector3 newEnd = Handles.FreeMoveHandle(
            builder.endPoint.position,
            0.3f,
            Vector3.zero,
            Handles.SphereHandleCap
        );
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder.endPoint, "Move End Point");
            builder.endPoint.position = newEnd;
            builder.BuildSpline();
        }
        Handles.Label(builder.endPoint.position + Vector3.up * 0.4f, "🔴 END", EditorStyles.boldLabel);

        // Guide lines
        Handles.color = Color.gray;
        Handles.DrawDottedLine(builder.startPoint.position, builder.middlePoint.position, 4f);
        Handles.DrawDottedLine(builder.middlePoint.position, builder.endPoint.position, 4f);

        // Spline path
        if (builder.currentSpline != null && builder.currentSpline.Count >= 2)
        {
            Handles.color = Color.green;
            Vector3 prevPoint = builder.startPoint.position;

            for (int i = 1; i <= 100; i++)
            {
                float t = i / 100f;
                Vector3 point = builder.GetPointOnSpline(t);
                Handles.DrawLine(prevPoint, point, 3f);
                prevPoint = point;
            }

            // Intermediate nodes
            Handles.color = new Color(0, 1, 0, 0.3f);
            for (int i = 1; i <= 20; i++)
            {
                float t = i / 20f;
                Vector3 point = builder.GetPointOnSpline(t);
                Handles.SphereHandleCap(0, point, Quaternion.identity, 0.08f, EventType.Repaint);
            }
        }

        SceneView.RepaintAll();
    }
}
#endif
