#if UNITY_ANDROID
using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Hokm.EditorWidgets
{
    public sealed class DailyWinAndroidExport : IPostGenerateGradleAndroidProject
    {
        private const string Root = "Assets/Editor/WidgetDesigner/";
        private const string Provider = "com.avringames.hokm.widget.DailyWinWidget";
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string main = Path.Combine(path, "src", "main");
            if (!File.Exists(Path.Combine(main, "AndroidManifest.xml")))
                main = Path.Combine(path, "unityLibrary", "src", "main");

            var layout = AssetDatabase.LoadAssetAtPath<WidgetLayout>(Root + "Daily Win Widget.asset");
            if (!layout)
                throw new BuildFailedException("Daily Win Widget.asset is missing from Widget Designer.");

            string assets = Path.Combine(main, "assets", "hokm_daily_streak");
            Directory.CreateDirectory(assets);
            var layers = new JArray();
            foreach (WidgetLayer layer in layout.layers.Where(item => item.visible))
            {
                var config = new JObject
                {
                    ["id"] = layer.id, ["text"] = layer.text,
                    ["x"] = layer.bounds.x, ["y"] = layer.bounds.y,
                    ["width"] = layer.bounds.width, ["height"] = layer.bounds.height,
                    ["size"] = layer.fontSize, ["bold"] = layer.bold,
                    ["color"] = "#" + ColorUtility.ToHtmlStringRGBA(layer.color),
                    ["align"] = (int)layer.alignment, ["fit"] = (int)layer.imageFit,
                    ["imageLayer"] = layer.kind == WidgetLayerKind.Image
                };
                if (layer.kind == WidgetLayerKind.Image)
                {
                    config["image"] = CopyImage(layer.image, assets);
                    config["variants"] = new JArray((layer.imageVariants ?? Array.Empty<UnityEngine.Object>())
                        .Select(variant => CopyImage(variant, assets)));
                }
                else
                {
                    Font source = layer.font;
                    if (layer.sdfFont)
                    {
                        using var data = new SerializedObject(layer.sdfFont);
                        source = data.FindProperty("m_SourceFontFile")?.objectReferenceValue as Font ?? source;
                    }
                    string fontPath = source ? AssetDatabase.GetAssetPath(source) : "";
                    if (File.Exists(fontPath))
                    {
                        string name = Path.GetFileName(fontPath);
                        File.Copy(fontPath, Path.Combine(assets, name), true);
                        config["font"] = name;
                    }
                }
                layers.Add(config);
            }
            File.WriteAllText(Path.Combine(assets, "layout.json"), new JObject
            {
                ["width"] = layout.canvasSize.x, ["height"] = layout.canvasSize.y, ["layers"] = layers,
                ["background"] = "#" + ColorUtility.ToHtmlStringRGBA(layout.background)
            }.ToString(Newtonsoft.Json.Formatting.None));

            CopyTemplate("DailyWinWidget.java", Path.Combine(main, "java", "com", "avringames", "hokm", "widget"));
            CopyTemplate("hokm_daily_widget.xml", Path.Combine(main, "res", "layout"));
            CopyTemplate("hokm_daily_widget_info.xml", Path.Combine(main, "res", "xml"));
            RegisterReceiver(Path.Combine(main, "AndroidManifest.xml"));
        }

        private static string CopyImage(UnityEngine.Object asset, string destination)
        {
            if (!asset)
                return "";
            string path = AssetDatabase.GetAssetPath(asset);
            if (!File.Exists(path) || !string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Daily Win Widget images must be PNG files: " + path);
            string name = AssetDatabase.AssetPathToGUID(path) + ".png";
            File.Copy(path, Path.Combine(destination, name), true);
            return name;
        }

        private static void CopyTemplate(string name, string destination)
        {
            Directory.CreateDirectory(destination);
            File.Copy(Root + "Android/" + name + ".txt", Path.Combine(destination, name), true);
        }

        private static void RegisterReceiver(string manifest)
        {
            var document = XDocument.Load(manifest, LoadOptions.PreserveWhitespace);
            var application = document.Root.Element("application");
            if (application == null)
                throw new BuildFailedException("Daily Win Widget needs an application element in the Android library manifest.");

            if (application.Elements("receiver").Any(receiver => (string)receiver.Attribute(Android + "name") == Provider))
                return;

            application.Add(new XElement("receiver",
                new XAttribute(Android + "name", Provider),
                new XAttribute(Android + "exported", "false"),
                new XAttribute(Android + "label", "برد روزانهٔ حکم"),
                new XElement("intent-filter", new XElement("action",
                    new XAttribute(Android + "name", "android.appwidget.action.APPWIDGET_UPDATE"))),
                new XElement("meta-data", new XAttribute(Android + "name", "android.appwidget.provider"),
                    new XAttribute(Android + "resource", "@xml/hokm_daily_widget_info"))));
            document.Save(manifest);
        }
    }
}
#endif
