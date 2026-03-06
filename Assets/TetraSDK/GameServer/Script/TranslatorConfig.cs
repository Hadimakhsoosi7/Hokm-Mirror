using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Tetra.Data;
using UnityEngine;
[CreateAssetMenu(fileName = "Translator", menuName = "Tetra/Translator")]
public class TranslatorConfig : ScriptableObject
{

    public List<Item> items = new List<Item>();
    [System.Serializable()]
    public class Item
    {
        public string key = "";
        public LString text;
    }

    public LString Get(string Key)
    {
        return items.Where(i => i.key == Key).Select(i=>i.text).FirstOrDefault();
    }
}