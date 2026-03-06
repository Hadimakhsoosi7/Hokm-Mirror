using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Tetra.GameNetwork.General
{
    public static class NetworkObjectUtil
    {
        public static void NetCall(this MonoBehaviour monoBehaviour, string methodName)
        {

        }
        public static void NetCall(this MonoBehaviour monoBehaviour, string methodName, params object[] _params)
        {

        }

        public static string GetPath(Transform t, Transform networkObjectTransform)
        {
            StringBuilder stringBuilder = new StringBuilder();
            List<string> items = new List<string>();
            while (true)
            {
                if (t == null || t == networkObjectTransform)
                    break;
                items.Add(t.name);
                t = t.parent;
            }
            items.Reverse();
            foreach (var s in items)
            {
                stringBuilder.Append(s);
                stringBuilder.Append("/");
            }
            return stringBuilder.ToString().TrimEnd('/');
        }


        public static float Interpolate(float p0, double t0, float p1, double t1, double currentTime)
        {
            float tLerp = InverseLerp(t0, t1, currentTime);
            //Debug.Log(tLerp);
            return Mathf.Lerp(p0, p1, tLerp);
        }
        public static Vector3 Interpolate(Vector3 p0, double t0, Vector3 p1, double t1, double currentTime)
        {
            float tLerp = InverseLerp(t0, t1, currentTime);
            //Debug.Log(tLerp);
            return Vector3.Lerp(p0, p1, tLerp);
        }
        public static Quaternion Interpolate(Quaternion p0, double t0, Quaternion p1, double t1, double currentTime)
        {
            float tLerp = InverseLerp(t0, t1, currentTime);
            //Debug.Log(tLerp);
            return Quaternion.Slerp(p0, p1, tLerp);
        }
        public static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * Clamp01(t);
        }
        public static float InverseLerp(double a, double b, double value)
        {
            if (a != b)
            {
                return (float)Clamp01((value - a) / (b - a));
            }

            return 0f;
        }
        public static double Clamp01(double value)
        {
            if (value < 0d)
            {
                return 0d;
            }

            if (value > 1d)
            {
                return 1d;
            }

            return value;
        }
    }
}
