using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Tetra;
public class TetraServerEditor : EditorWindow
{
    [MenuItem("TetraSDK/GameServer/server-config")]
    public static void InitServerConfig()
    {
        var config = Resources.Load<TetraConfig>("TetraConfig");

        if (config == null)
        {
            var item = CreateInstance<TetraConfig>();
            item.Port = new SInt(9339);
            item.ServerAddress = new SString("localhost");
            item.ServiceName = new SString("game_service");
            item.Version = new SDouble(1);
            AssetDatabase.CreateAsset(item, "Assets/TetraServer/GameServer/Resources/TetraConfig.asset");
            AssetDatabase.SaveAssets();
            config = Resources.Load<TetraConfig>("TetraConfig");
        }

        if (config != null)
            Selection.activeObject = config;
    }
    [MenuItem("TetraSDK/GameServer/translator-config")]
    public static void TranslatorConfig()
    {
        var config = Resources.Load<TranslatorConfig>("Translator");

        if (config == null)
        {
            var item = CreateInstance<TetraConfig>();

            AssetDatabase.CreateAsset(item, "Assets/TetraServer/GameServer/Resources/Translator.asset");
            AssetDatabase.SaveAssets();
            config = Resources.Load<TranslatorConfig>("Translator");
        }

        if (config != null)
            Selection.activeObject = config;
    }

}