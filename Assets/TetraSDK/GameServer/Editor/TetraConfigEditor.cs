using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Tetra;
using UnityEditor;
using UnityEngine;
[CustomEditor(typeof(TetraConfig))]
public class TetraConfigEditor : Editor
{
    CultureInfo provider =  CultureInfo.CreateSpecificCulture("en-US");
    public override void OnInspectorGUI()
    {
        // EditorGUILayout.HelpBox("dsanhdskanldsakjd", MessageType.Warning);
        GUILayout.Label("SDK Version : v" + TetraServer.SdkVersion.ToString(provider));
        base.OnInspectorGUI();
        serializedObject.Update();
        TetraConfig tetraConfig = (TetraConfig)target;
        if (double.TryParse(Application.version, NumberStyles.Float,provider,out double _out))
        {
            if (tetraConfig.Version.Value != _out)
            {
                EditorGUILayout.HelpBox("Version is not sync.", MessageType.Warning);
                if (GUILayout.Button("Version sync to ( " + _out.ToString(provider) + " )"))
                {
                    tetraConfig.Version.Value = _out;
                    serializedObject.UpdateIfRequiredOrScript();
                }
            }
            else
            {

            }
        }
        else
        {
            //GUI.color = Color.yellow;
            EditorGUILayout.HelpBox("Application version is not float ( Fix it ! )", MessageType.Warning);
        }

        GUILayout.Space(20);
        GUILayout.Label("Login token ");
        EditorGUILayout.BeginHorizontal();
        TetraServer.LoginToken = EditorGUILayout.TextField(TetraServer.LoginToken);
        if (GUILayout.Button("Clear"))
        {
            TetraServer.LoginToken = "";
            PlayerPrefs.DeleteAll();
            TetraPrefs.Clear();
        }

        EditorGUILayout.EndHorizontal();
        GUILayout.Space(20);

        if (string.IsNullOrEmpty(tetraConfig.EditorSign))
        {
            tetraConfig.EditorSign = System.Guid.NewGuid().ToString();
            serializedObject.ApplyModifiedProperties();
        }
        if (GUI.changed)
        {
            EditorUtility.SetDirty(tetraConfig);
            PlayerPrefs.Save();
            serializedObject.ApplyModifiedProperties();
        }

    }
}
