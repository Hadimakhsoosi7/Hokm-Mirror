using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;

public static class BinaryWriterUtil
{
    public static void Write(this BinaryWriter bw, Quaternion quaternion)
    {
        bw.Write(quaternion.x);
        bw.Write(quaternion.y);
        bw.Write(quaternion.z);
        bw.Write(quaternion.w);
    }
    public static void Write(this BinaryWriter bw, Vector3 vector3)
    {
        bw.Write(vector3.x);
        bw.Write(vector3.y);
        bw.Write(vector3.z);
    }
    public static Vector3 ReadVector3(this BinaryReader br)
    {
        return new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
    }
    public static Quaternion ReadQuaternion(this BinaryReader br)
    {
        return new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
    }
    public static Vector2 ReadVector2(this BinaryReader br)
    {
        return new Vector2(br.ReadSingle(), br.ReadSingle());
    }
    public static FlexData ReadFlexData(this BinaryReader br)
    {
        return FlexData.Parse(br.ReadUtf8String());
    }

    public static void Write(this BinaryWriter bw, object value)
    {
        if (value == null)
        {
            bw.Write((byte)100);
        }
        else
        if (value is bool _boolean)
        {
            bw.Write((byte)1);
            bw.Write(_boolean);
        }
        else
        if (value is int _int)
        {
            bw.Write((byte)2);
            bw.Write(_int);
        }
        else
        if (value is float _float)
        {
            bw.Write((byte)3);
            bw.Write(_float);
        }
        else
        if (value is string _string)
        {
            bw.Write((byte)4);
            var bytes = Encoding.UTF8.GetBytes(_string);
            bw.Write(bytes.Length);
            bw.Write(bytes);
        }
        else
        if (value is byte _byte)
        {
            bw.Write((byte)5);
            bw.Write(_byte);
        }
        else
        if (value is char _char)
        {
            bw.Write((byte)6);
            bw.Write(_char);
        }
        else
        if (value is double _double)
        {
            bw.Write((byte)7);
            bw.Write(_double);
        }
        else
        if (value is long _long)
        {
            bw.Write((byte)8);
            bw.Write(_long);
        }
        else
        if (value is short _short)
        {
            bw.Write((byte)9);
            bw.Write(_short);
        }
        else
        if (value is Vector3 _vector3)
        {
            bw.Write((byte)10);
            bw.Write(_vector3);
        }
        else
        if (value is Quaternion quaternion)
        {
            bw.Write((byte)11);
            bw.Write(quaternion);
        }
        else
        if (value is FlexData flexData)
        {
            bw.Write((byte)12);
            bw.Write(flexData.ToJObject().ToString(), true);
        }
        else
        {
            bw.Write((byte)200);//Unknone
        }
    }
    public static object ReadObject(this BinaryReader br)
    {
        byte _type = br.ReadByte();
        switch (_type)
        {
            case 1:
                return br.ReadBoolean();
            case 2:
                return br.ReadInt32();
            case 3:
                return br.ReadSingle();
            case 4:
                {
                    int length = br.ReadInt32();
                    byte[] data = br.ReadBytes(length);
                    return Encoding.UTF8.GetString(data);
                }
            case 5:
                return br.ReadByte();
            case 6:
                return br.ReadChar();
            case 7:
                return br.ReadDouble();
            case 8:
                return br.ReadInt64();
            case 9:
                return br.ReadInt16();
            case 10:
                return br.ReadVector3();
            case 11:
                return br.ReadQuaternion();
            case 12:
                return FlexData.Parse(br.ReadUtf8String());
            case 100:
                return null;
            default:
                return null;
        }
    }
}
