using System;
using System.Collections.Generic;
using UnityEngine;
namespace devsaeed.core
{
    public class MainThreadDispatcher : MonoBehaviour
    {
        private static MainThreadDispatcher _instance;
        private static readonly Queue<Action> _executionQueue = new Queue<Action>();

        public static MainThreadDispatcher Instance
        {
            get
            {
                if (_instance == null)
                {
                    // Create a new hidden GameObject
                    GameObject dispatcherObject = new GameObject("MainThreadDispatcher");
                    dispatcherObject.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;

                    // Add the MainThreadDispatcher component
                    _instance = dispatcherObject.AddComponent<MainThreadDispatcher>();

                    // Prevent the GameObject from being destroyed on scene load
                    DontDestroyOnLoad(dispatcherObject);
                }
                return _instance;
            }
        }
        public static void Init()
        {
            _instance = Instance;
        }

        /// <summary>
        /// Enqueue an action to be executed on the main thread.
        /// </summary>
        /// <param name="action">The action to execute.</param>
        public static void Enqueue(Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            lock (_executionQueue)
            {
               _executionQueue.Enqueue(action);
            }
        }

        private void Update()
        {
            lock (_executionQueue)
            {
                while (_executionQueue.Count > 0)
                {
                    var action = _executionQueue.Dequeue();
                    action.Invoke();
                }
            }
        }
    }
}