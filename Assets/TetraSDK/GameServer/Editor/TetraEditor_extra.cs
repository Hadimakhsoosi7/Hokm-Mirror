
using Tetra;
using Tetra.Core;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer (typeof(Property))]
[CanEditMultipleObjects]
public class PropertyEditor : PropertyDrawer
{
	public override void OnGUI (Rect position, SerializedProperty property, GUIContent label)
	{
		Rect rect_a = new Rect (position.x, position.y, 100, position.height);
		Rect rect_b = new Rect (position.x + 60, position.y, 200, position.height);

		Rect rect_c = new Rect (position.x + 220, position.y, 100, position.height);

		EditorGUI.TextField (rect_a, property.FindPropertyRelative ("name").stringValue);

		string[] str = property.FindPropertyRelative ("type").enumDisplayNames;
		int str_index = property.FindPropertyRelative ("type").enumValueIndex;
		if (str [str_index] == "Curve") {
			AnimationCurve curve = new AnimationCurve ();
			string data = property.FindPropertyRelative ("data").stringValue;
			string time = "";
			string value = "";
			int c = 0;
			foreach (string s in data.Split(',')) {
				if (s != "") {
					L1:
					switch (c) {
					case 0:
						time = float.Parse (s, TetraServer.formatCultureInfo).ToString (TetraServer.formatCultureInfo);
						c = 1;
						break;
					case 1:
						value = float.Parse (s, TetraServer.formatCultureInfo).ToString (TetraServer.formatCultureInfo);
						c = 2;
						goto L1;
					case 2:
						curve.AddKey (new Keyframe (float.Parse (time, TetraServer.formatCultureInfo), float.Parse (value, TetraServer.formatCultureInfo), 0, 0));
						c = 0;
						break;
					}
				}
			}
			Util.SetCurveLinear (curve);

			EditorGUI.CurveField (rect_b, curve);
		} else
			EditorGUI.TextField (rect_b, property.FindPropertyRelative ("data").stringValue);

		EditorGUI.TextField (rect_c, str [str_index]);



	}
}