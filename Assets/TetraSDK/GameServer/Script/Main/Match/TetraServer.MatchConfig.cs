using Newtonsoft.Json.Linq;
using System;
namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class MatchConfig
        {
            public string Name { get; set; }

            public int Teams { get; set; }

            public int TeamMembers { get; set; }
            public NetworkMode NetworkMode { get; set; }
            public static MatchConfig Parse(JObject jO)
            {
                MatchConfig mc = new MatchConfig()
                {
                    Name = (string)jO["Name"],
                    Teams = (int)jO["Teams"],
                    TeamMembers = (int)jO["TeamMembers"],
                    NetworkMode = (NetworkMode)((int)jO["NetworkMode"])
                };
                return mc;
            }


        }
    }
}