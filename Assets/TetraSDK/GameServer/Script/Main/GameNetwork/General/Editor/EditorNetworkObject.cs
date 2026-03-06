using System.Collections;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.GameNetwork.General;
using UnityEditor;
using UnityEngine;
namespace Tetra.GameNetwork.General
{
    [CustomEditor(typeof(NetworkObject))]
    public class EditorNetworkObject : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            string address = serializedObject.FindProperty("ResourceAddress").stringValue;

            string addressNew = Tetra.Core.EditorUtil.FindResourceAddress(target);

            if (!string.IsNullOrEmpty(addressNew))
            {
                if (address != addressNew)
                {
                    serializedObject.FindProperty("ResourceAddress").stringValue = addressNew;
                    serializedObject.FindProperty("ResourceHashAddress").intValue = Util.CalculateHash(addressNew);

                    serializedObject.ApplyModifiedProperties();
                }
            }
            else
            {
                serializedObject.FindProperty("ResourceHashAddress").intValue = 0;
            }
            // serializedObject.FindProperty("AutoOwner").boolValue = EditorGUILayout.Toggle("AutoOwner", serializedObject.FindProperty("AutoOwner").boolValue);

            if (GUI.changed)
                serializedObject.ApplyModifiedProperties();
        }


    }

}