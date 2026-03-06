using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
[System.Serializable]
public class SVariant
{
    protected static CultureInfo provider = CultureInfo.CreateSpecificCulture("en-US");
#if !UNITY_EDITOR
    static System.Random _Random = new System.Random();
        static int seed;
#endif
    public string EncodeValue;
    public static string Encode(string Value, int rnd = -1)
    {
        if (Value == null)
            return null;
        else
        {
            if (rnd == -1)
            {
#if UNITY_EDITOR
                rnd = Mathf.Abs(Value.GetHashCode()) % 999;
#else
                if (seed > 99999)
                {
                    _Random = new System.Random();
                    seed = 0;
                }
                rnd = _Random.Next(0, 1000);
                seed++;
#endif

            }

            byte[] bytesPayload = System.Text.Encoding.UTF8.GetBytes(Value);
            int payloadLenght = bytesPayload.Length;
            for (int i = 0; i < payloadLenght; i++)
            {
                byte b = bytesPayload[i];
                b += (byte)((i + rnd) % 254);
                bytesPayload[i] = b;
            }

            string encode = System.Convert.ToBase64String(bytesPayload);

            return "v2_" + rnd.ToString("000") + encode;
        }
    }
    public static string Decode(string EncodeData)
    {
        if (EncodeData == null)
            return null;
        else
        {
            if (EncodeData.StartsWith("v2_"))//Version 2
            {
                int rnd = int.Parse(EncodeData.Substring(3, 3));
                string payload = EncodeData.Substring(6, EncodeData.Length - 6);
                byte[] bytesPayload = System.Convert.FromBase64String(payload);
                int payloadLenght = bytesPayload.Length;
                for (int i = 0; i < payloadLenght; i++)
                {
                    byte b = bytesPayload[i];
                    b -= (byte)((i + rnd) % 254);
                    bytesPayload[i] = b;
                }
                return System.Text.Encoding.UTF8.GetString(bytesPayload);
            }
            else
            {
                return System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(EncodeData));
            }
        }
    }

}
[System.Serializable]
public class SInt : SVariant
{
    private int _value;
    public SInt(int Value = 0)
    {
        EncodeValue = Encode(Value.ToString(provider));
    }
    public int Value
    {
        get
        {
            return int.Parse(Decode(EncodeValue), provider);
        }
        set
        {
            _value = value;
            EncodeValue = Encode(value.ToString(provider));
        }
    }
    public override string ToString()
    {
        return Value.ToString();
    }
}

[System.Serializable]
public class SFloat : SVariant
{
    private float _value;
    public SFloat(float Value = 0)
    {
        EncodeValue = Encode(Value.ToString(provider));
    }
    public float Value
    {
        get
        {
            return float.Parse(Decode(EncodeValue), provider);
        }
        set
        {
            _value = value;
            EncodeValue = Encode(value.ToString(provider));
        }
    }
    public override string ToString()
    {
        return Value.ToString();
    }
}
[System.Serializable]
public class SDouble : SVariant
{
    private double _value;
    public SDouble(double Value = 0)
    {

        EncodeValue = Encode(Value.ToString(provider));
    }
    public double Value
    {
        get
        {
            return double.Parse(Decode(EncodeValue), provider);
        }
        set
        {
            _value = value;
            EncodeValue = Encode(value.ToString(provider));
        }
    }
    public override string ToString()
    {
        return Value.ToString();
    }
}
[System.Serializable]
public class SString : SVariant
{
    private string _value;
    public SString(string Value = "")
    {
        EncodeValue = Encode(Value);
    }
    public string Value
    {
        get
        {
            if (EncodeValue == null)
                return null;
            else
                return Decode(EncodeValue);
        }
        set
        {
            _value = value;
            if (value == null)
                EncodeValue = null;
            else
                EncodeValue = Encode(value);
        }
    }
    public override string ToString()
    {
        return Value.ToString();
    }
}

[System.Serializable]
public class SBool : SVariant
{
    private bool _value;
    public SBool(bool Value = false)
    {
        EncodeValue = Encode(Value.ToString());
    }
    public bool Value
    {
        get
        {
            return bool.Parse(Decode(EncodeValue));
        }
        set
        {
            _value = value;
            EncodeValue = Encode(value.ToString());
        }
    }
    public override string ToString()
    {
        return Value.ToString();
    }
}