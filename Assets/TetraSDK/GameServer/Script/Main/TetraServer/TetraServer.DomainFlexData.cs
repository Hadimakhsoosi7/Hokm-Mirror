using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;
using UnityEngine.Diagnostics;

namespace Tetra
{
    public partial class TetraServer
    {
        public class DomainFlexData
        {
            public string DomainName { get; set; }

            public FlexData FlexData { get; private set; }

            private FlexData ServerSyncDiffData;

            public JObject LocalSyncDiffData = new JObject();
            public void Init(JObject data)
            {
                ServerSyncDiffData = new FlexData();
                FlexData = FlexData.Pars(data, ServerSyncDiffData);
                ServerSyncDiffData.OnChange += DiffData_OnChange;
            }

            public void Update(Action action = null, UnityEngine.Object Target = null)
            {
                JObject packet = new JObject();
                //packet["type"] = "FlexData.Update";
                packet["DomainName"] = DomainName;
                packet["Diff"] = ServerSyncDiffData.ToJObject();

                if (IsOnline)
                {
                    Request("FlexData.Update", packet, (x) =>
                    {
                        //LocalSyncDiffData = Util.CombineJson(LocalSyncDiffData, (JObject)packet["Diff"]);
                        if (action != null)
                            action();

                    }, Target);
                }
                else
                {
                    LocalSyncDiffData = Util.CombineJson(LocalSyncDiffData, (JObject)packet["Diff"]);
                }

                ServerSyncDiffData.Clear();

                if (action != null)
                    flexDataDomains_forSync.Remove(DomainName);

                //Debug.Log(DomainName + " is Syncd");
            }

            private void DiffData_OnChange(string arg1, object arg2, FlexData arg3)
            {
                if (!flexDataDomains_forSync.TryGetValue(DomainName, out DomainFlexData dFD))
                {
                    flexDataDomains_forSync.Add(DomainName, this);
                }
            }
        }
    }
}