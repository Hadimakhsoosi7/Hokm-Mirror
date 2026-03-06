using Newtonsoft.Json.Linq;

namespace Tetra
{
    public partial class TetraServer
    {
        public static class Firebase
        {
            public static string Token
            {
                set
                {
                    if (IsConnected)
                    {
                        if (_firebaseToken == null || _firebaseToken != value)
                        {
                            JObject packet = new JObject();

                            packet["type"] = "Firebase.SetToken";
                            packet["Data"] = new JObject();
                            packet["Data"]["Token"] = value;

                            Instance.gameConnection.Send(packet.ToString(), true, true);
                        }

                        _firebaseToken = value;
                    }

                }
                get
                {
                    return _firebaseToken;
                }
            }

        }
    }


}