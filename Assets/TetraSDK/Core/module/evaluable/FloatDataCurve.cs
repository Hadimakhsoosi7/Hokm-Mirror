using System.Collections.Generic;

namespace Tetra.Moudule.Evaluable
{
    public class FloatDataCurve
    {
        private SortedList<float, float> keys = new SortedList<float, float>();
        private int count = 0;
        private float defaultValue = 0;
        private object lockObj = new object();
        public FloatDataCurve()
        {
            defaultValue = 0;
        }
        public FloatDataCurve(float defaultValue)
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
        public void AddValue(float time, float value)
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
        public float Evalulate(float time)
        {
            lock (lockObj)
            {
                float result = 0;
                float resultValue;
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
                        keys.Add(time, 0);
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
                            float v_1 = keys.Values[index - 1];
                            float v_2 = keys.Values[index + 1];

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
    }
}