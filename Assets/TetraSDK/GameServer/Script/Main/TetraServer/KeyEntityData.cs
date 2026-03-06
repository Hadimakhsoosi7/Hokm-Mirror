using Newtonsoft.Json.Linq;

namespace Tetra
{
    [System.Serializable()]
    public class KeyEntityData
    {
        public string Key { get; set; }

        public string EntityGroup { get; set; }
        public string EntityName { get; set; }


        public static KeyEntityData Parse( JObject jObject)
        {
            KeyEntityData keyEntityData = new KeyEntityData();

            keyEntityData.Key = (string)jObject["Key"];
            keyEntityData.EntityGroup = (string)jObject["EntityGroup"];
            keyEntityData.EntityName = (string)jObject["EntityName"];

            return keyEntityData;
        }
    }
}