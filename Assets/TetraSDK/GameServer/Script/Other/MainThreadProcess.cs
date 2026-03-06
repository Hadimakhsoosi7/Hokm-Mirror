using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Tetra.Core
{
    public class MainThreadProcess : MonoBehaviour
    {
        public delegate void E();
        public event E onUpdate;
        public event E onApplicationQuit;


        private Queue<Action> actions = new Queue<Action>();
        private object sync = new object();
        void LateUpdate()
        {

            List<Action> clone = null;

            lock (sync)
            {
                if (actions.Count > 0)
                {
                    clone = actions.ToList();
                    actions.Clear();
                    actions.TrimExcess();

                }
            }

            if (clone != null)
            {
                foreach (Action act in clone)
                {
                    try
                    {
                        if (act != null)
                            act();
                    }
                    catch (UnityException e)
                    {
                        Debug.LogError(e);
                    }
                }
            }

            if (onUpdate != null)
                onUpdate();
        }

        public void RegisterTask(Action action)
        {
            lock (sync)
            {
                actions.Enqueue(action);
            }
        }

        void OnApplicationQuit()
        {
            if (onApplicationQuit != null)
                onApplicationQuit();

        }
    }
}