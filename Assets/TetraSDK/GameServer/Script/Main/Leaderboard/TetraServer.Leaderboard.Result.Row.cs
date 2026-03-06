using Newtonsoft.Json.Linq;

namespace Tetra
{
    public partial class TetraServer
    {
        public partial class Leaderboard
        {
            public partial class Result
            {
                public class Row 
                {
                    public int Rank { get; set; }
                    public AccountInfo Info { get; set; }
                    public ClanInfo ClanInfo { get; set; }
                    public float Score { get; set; }
                    public int Delta { get; set; }


                    public static Row Parse(JObject jObject)
                    {

                        Row r = new Row();

                        r.Rank = (int)jObject["Rank"];
                        if (jObject["Info"].HasValues)
                            r.Info = AccountInfo.Parse((JObject)jObject["Info"]);

                        if (jObject["ClanInfo"].HasValues)
                            r.ClanInfo = ClanInfo.Parse((JObject)jObject["ClanInfo"]);

                        r.Score = (float)jObject["Score"];
                        r.Delta = (int)jObject["Delta"];
                        return r;
                    }
                }
            }
        }
    }
}