using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra.GameNetwork.General.Core;
using UnityEditor;
using UnityEngine;

public class GameNetworkMonitor : EditorWindow
{
    [MenuItem("TetraSDK/Monitor")]
    public static void ShowWindow()
    {
        GetWindow<GameNetworkMonitor>(false, "Monitor", true);
    }
    private void Awake()
    {

    }
    float t = 0;
    long prevOutputBytes = 0;
    long prevInputBytes = 0;
    float outDelta;
    float inDelta;
    float s_outDelta;
    float s_inDelta;
    private void Update()
    {

        t += Time.unscaledDeltaTime;
        s_outDelta = Mathf.Lerp(s_outDelta, outDelta, Time.unscaledDeltaTime * 2f);
        s_inDelta = Mathf.Lerp(s_inDelta, inDelta, Time.unscaledDeltaTime * 2f);

        if (t > 1 / 60f)
        {
            t = 0;
            outDelta = (int)(GameNetworkHandler.OutputBytes - prevOutputBytes);
            prevOutputBytes = GameNetworkHandler.OutputBytes;
            outPut.Add((int)s_outDelta);
            if (outPut.Count > 100)
                outPut.RemoveAt(0);

            inDelta = (int)(GameNetworkHandler.InputBytes - prevInputBytes);
            prevInputBytes = GameNetworkHandler.InputBytes;
            inPut.Add((int)s_inDelta);
            if (inPut.Count > 100)
                inPut.RemoveAt(0);
        }
        this.Repaint();
        float t2 = Mathf.Max(inPut.Max(), outPut.Max(), 1);

        max = Mathf.Lerp(max, max, Time.unscaledDeltaTime * 5f);



    }
    private List<int> outPut = new List<int>();
    private List<int> inPut = new List<int>();
    float max = 1;
    private void OnGUI()
    {

        Handles.BeginGUI();
        Handles.color = Color.green;
        Vector3 prevPos = new Vector3(0, 0, 0);

        for (int i = 0; i < outPut.Count; i++)
        {
            Vector3 newPos = new Vector3(i + 100, -(outPut[i] / max * 100f) + 300f, 0);
            if (i == 0)
                prevPos = newPos;

            Handles.DrawLine(prevPos, newPos);
            prevPos = newPos;
        }
        Handles.color = Color.red;
        for (int i = 0; i < inPut.Count; i++)
        {
            Vector3 newPos = new Vector3(i + 100, -(inPut[i] / max * 100f) + 300f, 0);
            if (i == 0)
                prevPos = newPos;
            Handles.DrawLine(prevPos, newPos);
            prevPos = newPos;
        }

        GUILayout.Label("Out bytes " + Tetra.Core.Util.FormatBytes(GameNetworkHandler.OutputBytes));
        GUILayout.Label("In bytes " + Tetra.Core.Util.FormatBytes(GameNetworkHandler.InputBytes));

        Handles.EndGUI();
    }
    private void OnEnable()
    {

    }

}
