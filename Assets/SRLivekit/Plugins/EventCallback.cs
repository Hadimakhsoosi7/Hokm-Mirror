using System;
using UnityEngine;
namespace devsaeed
{
    public class EventCallbackHandler : AndroidJavaProxy
    {
        public event Action<string, string> onEventData;
        public EventCallbackHandler() : base("dev.saeed.livekit.unityplugin.EventCallbackHandler") { }
        public void onEventPass(string type, string payload)
        {
           onEventData?.Invoke(type, payload);
        }
    }
}