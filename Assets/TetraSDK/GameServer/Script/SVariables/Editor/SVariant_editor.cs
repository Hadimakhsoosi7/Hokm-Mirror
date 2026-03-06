
using System.Globalization;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(SInt))]
[CanEditMultipleObjects]
public class SIntEditor : PropertyDrawer
{
   static CultureInfo provider =  CultureInfo.CreateSpecificCulture("en-US");
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect rect_name = new Rect(position.x, position.y, 150, position.height);
        Rect rect_value = new Rect(position.x , position.y, 500, position.height);

        try
        {

            property.FindPropertyRelative("EncodeValue").stringValue =
            SVariant.Encode(EditorGUI.IntField(rect_value, property.name, int.Parse(SVariant.Decode(property.FindPropertyRelative("EncodeValue").stringValue),provider)).ToString(provider));
        }
        catch
        {
            property.FindPropertyRelative("EncodeValue").stringValue = SVariant.Encode("0");
        }
    }
}


[CustomPropertyDrawer(typeof(SDouble))]
[CanEditMultipleObjects]
public class SDoubleEditor : PropertyDrawer
{
    static CultureInfo provider =  CultureInfo.CreateSpecificCulture("en-US");

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect rect_name = new Rect(position.x, position.y, 150, position.height);
        Rect rect_value = new Rect(position.x, position.y, 500, position.height);

        try
        {
            property.FindPropertyRelative("EncodeValue").stringValue =
            SVariant.Encode(EditorGUI.DoubleField(rect_value, property.name ,double.Parse(SVariant.Decode(property.FindPropertyRelative("EncodeValue").stringValue),provider)).ToString(provider));
        }
        catch
        {
            property.FindPropertyRelative("EncodeValue").stringValue = SVariant.Encode("0");
        }
    }
}


[CustomPropertyDrawer(typeof(SFloat))]
[CanEditMultipleObjects]
public class SFloatEditor : PropertyDrawer
{
    static CultureInfo provider =  CultureInfo.CreateSpecificCulture("en-US");

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect rect_name = new Rect(position.x, position.y, 150, position.height);
        Rect rect_value = new Rect(position.x, position.y, 500, position.height);

        try
        {
            property.FindPropertyRelative("EncodeValue").stringValue =
            SVariant.Encode(EditorGUI.FloatField(rect_value, property.name, float.Parse(SVariant.Decode(property.FindPropertyRelative("EncodeValue").stringValue),provider)).ToString(provider));
        }
        catch
        {
            property.FindPropertyRelative("EncodeValue").stringValue = SVariant.Encode("0");
        }
    }
}


[CustomPropertyDrawer(typeof(SString))]
[CanEditMultipleObjects]
public class SStringEditor : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect rect_name = new Rect(position.x, position.y, 150, position.height);
        Rect rect_value = new Rect(position.x, position.y, 500, position.height);
        try
        {
            property.FindPropertyRelative("EncodeValue").stringValue =
            SVariant.Encode(EditorGUI.TextField(rect_value, property.name , SVariant.Decode(property.FindPropertyRelative("EncodeValue").stringValue)));
        }
        catch
        {
            property.FindPropertyRelative("EncodeValue").stringValue = SVariant.Encode("");
        }
    }
}

[CustomPropertyDrawer(typeof(SBool))]
[CanEditMultipleObjects]
public class SBoolEditor : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect rect_name = new Rect(position.x, position.y, 150, position.height);
        Rect rect_value = new Rect(position.x, position.y, 500, position.height);

        try
        {
            property.FindPropertyRelative("EncodeValue").stringValue =
            SVariant.Encode(EditorGUI.Toggle(rect_value, property.name, bool.Parse(SVariant.Decode(property.FindPropertyRelative("EncodeValue").stringValue))).ToString());
        }
        catch
        {
            property.FindPropertyRelative("EncodeValue").stringValue = SVariant.Encode("false");
        }
    }
}

