using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Tetra.Moudule.Evaluable
{
    public class QuaternionDataCurve
    {
        private SortedList<float, Quaternion> keys = new SortedList<float, Quaternion>();
        private int count = 0;
        private Quaternion defaultValue;
        private object lockObj = new object();

        public QuaternionDataCurve()
        {
            defaultValue = Quaternion.identity;
        }
        public QuaternionDataCurve(Quaternion defaultValue)
        {
            this.defaultValue = defaultValue;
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
        public void AddValue(float time, Quaternion value)
        {
            lock (lockObj)
            {
                keys.Remove(time);
                keys.Add(time, value);

                if (keys.Count > 100)
                    keys.RemoveAt(0);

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
        public Quaternion Evalulate(float time)
        {
            lock (lockObj)
            {
                Quaternion result;
                Quaternion resultValue;
                if (keys.TryGetValue(time, out resultValue))
                {
                    return resultValue;
                }
                else
                {
                    if (count == 0)
                    {
                        return defaultValue;
                    }
                    else
                    {
                        keys.Add(time, Quaternion.identity);
                        count = keys.Count;

                        int index = keys.IndexOfKey(time);

                        if (index == count - 1) // Start-----End----(Time)
                        {
                            result = keys.Values[index - 1];
                        }
                        else
                        if (index == 0)         // (Time)----Start-----End
                        {
                            result = keys.Values[index + 1];
                        }
                        else                    // Start----(Time)-----End
                        {
                            Quaternion v_1 = keys.Values[index - 1];
                            Quaternion v_2 = keys.Values[index + 1];

                            float t_1 = keys.Keys[index - 1];
                            float t_2 = keys.Keys[index + 1];

                            result = Quaternion.Slerp(v_1, v_2, Mathf.InverseLerp(t_1, t_2, time));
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

    }
}