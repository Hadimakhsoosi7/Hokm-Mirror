using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Tetra;

public class DataCurve
{
    private SortedList<float, SFloat> keys = new SortedList<float, SFloat>();
    private int count = 0;
    private SFloat defaultValue = new SFloat();
    private object lockObj = new object();

    public DataCurve()
    {
        defaultValue.Value = 0;
    }
    public DataCurve(float defaultValue)
    {
        this.defaultValue.Value = defaultValue;
    }

    public float MinTime
    {
        get
        {
            if (keys.Count > 0)
                return keys.Keys[0];
            else
                return 0;
        }
    }
    public float MaxTime
    {
        get
        {
            if (keys.Count > 0)
                return keys.Keys[keys.Count - 1];
            else
                return 0;
        }
    }
    public void AddValue(float time, float value)
    {
        lock (lockObj)
        {
            keys.Remove(time);
            keys.Add(time, new SFloat(value));
            count = keys.Count;
        }
    }
    public void Remove(float time)
    {
        lock (lockObj)
        {
            if (keys.Remove(time))
                count = keys.Count;
        }
    }
    public float Evalulate(float time)
    {
        lock (lockObj)
        {
            float result = 0;
            SFloat resultValue;
            if (keys.TryGetValue(time, out resultValue))
            {
                return resultValue.Value;
            }
            else
            {
                if (count == 0)
                {
                    return defaultValue.Value;
                }
                else
                {
                    keys.Add(time, null);
                    count = keys.Count;

                    int index = keys.IndexOfKey(time);

                    if (index == count - 1) // Start-----End----(Time)
                    {
                        result = keys.Values[index - 1].Value;
                    }
                    else
                    if (index == 0)         // (Time)----Start-----End
                    {
                        result = keys.Values[index + 1].Value;
                    }
                    else                    // Start----(Time)-----End
                    {
                        float v_1 = keys.Values[index - 1].Value;
                        float v_2 = keys.Values[index + 1].Value;

                        float t_1 = keys.Keys[index - 1];
                        float t_2 = keys.Keys[index + 1];

                        result = Lerp(v_1, v_2, InverseLerp(t_1, t_2, time));
                    }

                    keys.Remove(time);
                    count = keys.Count;
                }
            }

            return result;
        }
    }
    public void Clear()
    {
        lock (lockObj)
        {
            keys.Clear();
            count = 0;
        }
    }
    private static float InverseLerp(float a, float b, float value)
    {
        float result;
        if (a != b)
        {
            result = Clamp01((value - a) / (b - a));
        }
        else
        {
            result = 0f;
        }
        return result;
    }
    private static float Lerp(float a, float b, float t)
    {
        return a + (b - a) * Clamp01(t);
    }
    private static float Clamp01(float value)
    {
        float result;
        if (value < 0f)
        {
            result = 0f;
        }
        else if (value > 1f)
        {
            result = 1f;
        }
        else
        {
            result = value;
        }
        return result;
    }
    public static DataCurve Pars(string data)
    {
        try
        {
            DataCurve _curve = new DataCurve();
            _curve = new DataCurve();

            if (data != null)
            {
                string time = "";
                string value = "";
                int c = 0;
                foreach (string s in data.Split(','))
                {
                    if (s != "")
                    {
                    L1:
                        switch (c)
                        {
                            case 0:
                                time = float.Parse(s, TetraServer.formatCultureInfo).ToString(TetraServer.formatCultureInfo);
                                c = 1;
                                break;
                            case 1:
                                value = float.Parse(s, TetraServer.formatCultureInfo).ToString(TetraServer.formatCultureInfo);
                                c = 2;
                                goto L1;
                            case 2:
                                _curve.AddValue(float.Parse(time, TetraServer.formatCultureInfo), float.Parse(value, TetraServer.formatCultureInfo));
                                c = 0;
                                break;
                        }
                    }
                }
            }
            return _curve;
        }
        catch (Exception)
        {
            throw new Exception("Bad format");
        }
    }
    public override string ToString()
    {
        lock (lockObj)
        {
            StringBuilder builder = new StringBuilder();

            foreach (KeyValuePair<float, SFloat> p in keys)
            {
                builder.Append(p.Key);
                builder.Append(",");
                builder.Append(p.Value.Value);
                builder.Append(",");
            }
            return builder.ToString();
        }
    }
}
