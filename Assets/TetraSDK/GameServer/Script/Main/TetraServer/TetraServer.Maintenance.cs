using System;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        public static class Maintenance
        {
            public static bool InMaintenance;
            public static DateTime EndDateTime = DateTime.MinValue;
            public static string Desc = "";
            public static LString LDesc = new LString();
            public static event EVENT OnStart;
            public static event EVENT OnStop;

            public static bool IsMaster { get;  set; }

            public static event EVENTSTR OnChangeMasterServer;
            internal static void StartMaintenance()
            {
                if (OnStart != null)
                    OnStart();
            }
            internal static void StopMaintenance()
            {
                if (OnStop != null)
                    OnStop();
            }
            internal static void ChangeMasterServer(string instanceId)
            {
                IsMaster = false;
                if (OnChangeMasterServer != null)
                    OnChangeMasterServer(instanceId);
            }
        }
    }


}