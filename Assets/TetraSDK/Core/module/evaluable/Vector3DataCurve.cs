using System.Collections.Generic;
using UnityEngine;

namespace Tetra.GameNetwork.General.Core
{
    //[Serializable]
    //public class Vector3DataCurve
    //{
    //    private SortedList<float, Vector3> keys = new SortedList<float, Vector3>();
    //    private int count = 0;
    //    private Vector3 defaultValue;
    //    private object lockObj = new object();

    //    public AnimationCurve xCurve = new AnimationCurve();
    //    public AnimationCurve yCurve = new AnimationCurve();
    //    public AnimationCurve zCurve = new AnimationCurve();

    //    public Vector3DataCurve()
    //    {
    //        defaultValue = Vector3.zero;
    //    }
    //    public Vector3DataCurve(Vector3 defaultValue)
    //    {
    //        this.defaultValue = defaultValue;
    //    }

    //    public float MinTime
    //    {
    //        get
    //        {
    //            if (keys.Count > 0)
    //                return keys.Keys[0];
    //            else
    //                return 0;
    //        }
    //    }
    //    public float MaxTime
    //    {
    //        get
    //        {
    //            if (keys.Count > 0)
    //                return keys.Keys[keys.Count - 1];
    //            else
    //                return 0;
    //        }
    //    }
    //    public void AddValue(float time, Vector3 value)
    //    {
    //        xCurve.AddKey(time, value.x);
    //        yCurve.AddKey(time, value.y);
    //        zCurve.AddKey(time, value.z);

    //        //lock (lockObj)
    //        //{
    //        //    keys.Remove(time);
    //        //    keys.Add(time, value);
    //        //    count = keys.Count;
    //        //}
    //    }
    //    public void Remove(float time)
    //    {
    //        lock (lockObj)
    //        {
    //            if (keys.Remove(time))
    //                count = keys.Count;
    //        }
    //    }
    //    public Vector3 Evalulate(float time)
    //    {
    //        return new Vector3(xCurve.Evaluate(time), yCurve.Evaluate(time), zCurve.Evaluate(time));
    //        //lock (lockObj)
    //        //{
    //        //Vector3 result;
    //        //Vector3 resultValue;
    //        //if (keys.TryGetValue(time, out resultValue))
    //        //{
    //        //    return resultValue;
    //        //}
    //        //else
    //        //{
    //        //    if (count == 0)
    //        //    {
    //        //        return defaultValue;
    //        //    }
    //        //    else
    //        //    {
    //        //        keys.Add(time, Vector3.zero);
    //        //        count = keys.Count;

    //        //        int index = keys.IndexOfKey(time);

    //        //        if (index == count - 1) // Start-----End----(Time)
    //        //        {
    //        //            result = keys.Values[index - 1];
    //        //        }
    //        //        else
    //        //        if (index == 0)         // (Time)----Start-----End
    //        //        {
    //        //            result = keys.Values[index + 1];
    //        //        }
    //        //        else                    // Start----(Time)-----End
    //        //        {
    //        //            Vector3 v_1 = keys.Values[index - 1];
    //        //            Vector3 v_2 = keys.Values[index + 1];

    //        //            float t_1 = keys.Keys[index - 1];
    //        //            float t_2 = keys.Keys[index + 1];

    //        //            result = Vector3.Lerp(v_1, v_2, Mathf.InverseLerp(t_1, t_2, time));
    //        //        }

    //        //        keys.Remove(time);
    //        //        count = keys.Count;
    //        //    }
    //        //}

    //        //return result;
    //    }
    //    public void Clear()
    //    {
    //        //lock (lockObj)
    //        //{
    //        //    keys.Clear();
    //        //    count = 0;
    //        //}
    //    }

    //}
    public class Vector3DataCurve
    {
        private SortedList<float, Vector3> keys = new SortedList<float, Vector3>();
        private int count = 0;
        private Vector3 defaultValue;
        private object lockObj = new object();

        public AnimationCurve xCurve = new AnimationCurve();
        public AnimationCurve yCurve = new AnimationCurve();
        public AnimationCurve zCurve = new AnimationCurve();

        public Vector3DataCurve()
        {
            defaultValue = Vector3.zero;
        }
        public Vector3DataCurve(Vector3 defaultValue)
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
        public void AddValue(float time, Vector3 value)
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
        public Vector3 Evalulate(float time)
        {
            lock (lockObj)
            {
                Vector3 result;
                Vector3 resultValue;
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
                        keys.Add(time, Vector3.zero);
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
                            Vector3 v_1 = keys.Values[index - 1];
                            Vector3 v_2 = keys.Values[index + 1];

                            float t_1 = keys.Keys[index - 1];
                            float t_2 = keys.Keys[index + 1];

                            result = Vector3.Lerp(v_1, v_2, Mathf.InverseLerp(t_1, t_2, time));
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