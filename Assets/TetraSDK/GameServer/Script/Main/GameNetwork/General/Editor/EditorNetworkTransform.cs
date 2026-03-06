using System.Collections;
using System.Collections.Generic;
using Tetra.GameNetwork.General;
using UnityEditor;
using UnityEngine;
namespace Tetra.GameNetwork.General
{
    [CustomEditor(typeof(NetworkTransform))]
    public class EditorNetworkTransform : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUIUtility.IconContent("d_winbtn_mac_close");
        }
    }

}