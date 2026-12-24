using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AvrinGames.Palace.EditorTools
{
    public static class PalaceEditorUtil
    {
        public const string Root = "Assets/_Assets/Palace";
        public const string ItemsFolder = Root + "/Items";
        public const string ConfigPath = Root + "/PalaceConfig.asset";

        public static PalaceConfig LoadConfig() => AssetDatabase.LoadAssetAtPath<PalaceConfig>(ConfigPath);

        /// <summary>Makes a texture import as a readable sprite so alpha picking works.</summary>
        public static void EnsureSpriteImport(string path, bool readable, Vector4? border = null)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return;
            bool changed = imp.textureType != TextureImporterType.Sprite || imp.isReadable != readable || imp.mipmapEnabled;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect) changed = true;
            if (border.HasValue && imp.spriteBorder != border.Value) changed = true;
            if (!changed) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.isReadable = readable;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            if (border.HasValue) imp.spriteBorder = border.Value;
            imp.SaveAndReimport();
        }

        /// <summary>Marks a sprite's texture readable without touching its other import settings.</summary>
        public static void EnsureReadable(Sprite sprite)
        {
            if (sprite == null) return;
            var path = AssetDatabase.GetAssetPath(sprite.texture);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && !imp.isReadable)
            {
                imp.isReadable = true;
                imp.SaveAndReimport();
            }
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>Floor items first, then by sprite bottom edge, so nearer items draw on top.</summary>
        public static void SortDefaultLayout(PalaceConfig cfg)
        {
            cfg.defaultLayout = cfg.defaultLayout
                .Where(p => p.item != null)
                .OrderBy(p => p.item.isFloorItem ? 0 : 1)
                .ThenBy(p => cfg.SpriteRect(p.item, p.x, p.y, p.flip).yMax)
                .ToList();
        }

        /// <summary>Adds a copy to the default layout at the first free cell. False if the room is full.</summary>
        public static bool AddToDefaultLayout(PalaceConfig cfg, PalaceItemDefinition def)
        {
            if (!cfg.catalog.Contains(def)) cfg.catalog.Add(def);
            int n = 1;
            string uid;
            do uid = $"{def.id}_{n++}"; while (cfg.defaultLayout.Any(p => p.uid == uid));

            var layout = cfg.BuildDefaultLayout();
            if (!PalaceRules.FindFreeCell(layout, uid, def.Footprint, 0, 0, cfg.columns, cfg.rows, cfg.FootprintOf, out int x, out int y, cfg.horizontalInset))
                return false;
            cfg.defaultLayout.Add(new PalaceDefaultPlacement { uid = uid, item = def, x = x, y = y });
            SortDefaultLayout(cfg);
            EditorUtility.SetDirty(cfg);
            return true;
        }

        /// <summary>Draws the sprite over its footprint cells, like it will sit in the room.</summary>
        public static void DrawPreview(Rect area, PalaceItemDefinition def, float cell)
        {
            EditorGUI.DrawRect(area, new Color(0.13f, 0.13f, 0.13f));
            if (def == null || cell <= 0f) return;

            Rect foot = new Rect(0, 0, def.width * cell, def.height * cell);
            Rect spr = new Rect(def.spriteOffset, def.spriteSize);
            Rect all = Rect.MinMaxRect(Mathf.Min(foot.xMin, spr.xMin), Mathf.Min(foot.yMin, spr.yMin),
                Mathf.Max(foot.xMax, spr.xMax), Mathf.Max(foot.yMax, spr.yMax));
            float s = Mathf.Min((area.width - 16f) / all.width, (area.height - 16f) / all.height);
            Vector2 origin = area.center - all.center * s;
            Rect Map(Rect r) => new Rect(origin + r.position * s, r.size * s);

            var mf = Map(foot);
            EditorGUI.DrawRect(mf, new Color(0.26f, 0.83f, 0.48f, 0.3f));
            var line = new Color(0.26f, 0.83f, 0.48f, 0.9f);
            for (int i = 0; i <= def.width; i++) EditorGUI.DrawRect(new Rect(mf.x + i * cell * s, mf.y, 1, mf.height), line);
            for (int i = 0; i <= def.height; i++) EditorGUI.DrawRect(new Rect(mf.x, mf.y + i * cell * s, mf.width, 1), line);

            if (def.sprite != null)
            {
                var t = def.sprite.texture;
                var r = def.sprite.textureRect;
                GUI.DrawTextureWithTexCoords(Map(spr), t, new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height));
            }
        }
    }
}
