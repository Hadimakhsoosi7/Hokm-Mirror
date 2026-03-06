using Newtonsoft.Json.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Tetra.Core;
namespace Tetra.Data
{
    [System.Serializable()]
    public class LString
    {
        [Multiline]
        public string Farsi = "";
        [Multiline]
        public string English = "";
        [Multiline]
        public string Arabic = "";
        [Multiline]
        public string Russian = "";
        [Multiline]
        public string Deutsch = "";
        [Multiline]
        public string French = "";
        [Multiline]
        public string Spanish = "";


        private LParam[] Params;
        public LString()
        {
        }
        public LString(string value)
        {
            Farsi = English = Arabic = Russian = value = Deutsch = value;
        }
        public void SetParam(params LParam[] Params)
        {
            this.Params = Params;
        }
        public void SetParam(params string[] Params)
        {
            this.Params = Params.Select(i => new LParam(i)).ToArray();
        }

        public string Value
        {
            get
            {
                string fStr;

                switch (TetraServer.language)
                {
                    case TetraServer.Language.Farsi:
                        fStr = Farsi;
                        break;
                    case TetraServer.Language.English:
                        fStr = English;
                        break;
                    case TetraServer.Language.Arabic:
                        fStr = Arabic;
                        break;
                    case TetraServer.Language.Russian:
                        fStr = Russian;
                        break;
                    case TetraServer.Language.Deutsch:
                        fStr = Deutsch;
                        break;
                    case TetraServer.Language.French:
                        fStr = French;
                        break;
                    case TetraServer.Language.Spanish:
                        fStr = Spanish;
                        break;

                    default:
                        fStr = "NONE";
                        break;
                }
                if (fStr == "")
                    fStr = English;

                if (Params != null)
                {
                    int index = 0;
                    foreach (LParam lp in Params)
                    {
                        fStr = fStr.Replace("[P" + index + "]", lp.value);
                        index++;
                    }
                }

                if (TetraServer.language == TetraServer.Language.Arabic || TetraServer.language == TetraServer.Language.Farsi)
                {
                    for (int i = 0; i <= 9; i++)
                        fStr = fStr.Replace((char)(48 + i), (char)(1776 + i));
                }

                fStr = fStr.Replace("[NICKNAME]", TetraServer.Nickname);

                return fStr;
            }
        }


        public static LString Parse(string data)
        {
            LString res = new LString();

            JObject jObject = JObject.Parse(data);

            res.Farsi = jObject.AsStringDef("Fa", "");
            res.English = jObject.AsStringDef("En", "");
            res.Arabic = jObject.AsStringDef("Ar", "");
            res.Russian = jObject.AsStringDef("Ru", "");
            res.Deutsch = jObject.AsStringDef("De", "");
            res.French = jObject.AsStringDef("Fr", "");
            res.Spanish = jObject.AsStringDef("Es", "");
            return res;

        }
    }
    [System.Serializable()]
    public class LParam
    {
        public string value;
        public LParam(string value)
        {
            this.value = value;
        }
    }
}