
using Tetra;
using Tetra.Core;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TetraServer))]
public class TetraEditor : Editor
{
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        TetraServer t = (TetraServer)target;

        if (t != null)
        {

            bool b = EditorGUILayout.Foldout(EditorPrefs.GetBool("tetra_resource", true), "Resources");
            EditorPrefs.SetBool("tetra_resource", b);

            if (b)
            {
                int number = 1;
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                foreach (var i in t.resources)
                {

                    GUILayout.Label(number.ToString() + ") " + i.Name);

                    number++;
                }
                GUILayout.EndVertical();


                GUILayout.BeginVertical();
                number = 1;
                foreach (var i in t.resources)
                {

                    GUILayout.Label(i.Value.ToString());

                    number++;
                }
                GUILayout.EndVertical();

                GUILayout.EndHorizontal();
            }


        }
        //if (TetraServer.IsOnline)
        //{
        //    if (GUILayout.Button("Copy offline data"))
        //    {
        //        EditorGUIUtility.systemCopyBuffer = TetraServer.OfflineData;
        //    }
        //}
    }
}