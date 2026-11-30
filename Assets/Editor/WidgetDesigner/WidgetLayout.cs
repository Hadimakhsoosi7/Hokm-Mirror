using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Hokm.EditorWidgets
{
    public sealed class WidgetLayout : ScriptableObject
    {
        [SerializeField] internal Vector2Int canvasSize = new Vector2Int(360, 180);
        [SerializeField] internal Color background = new Color32(14, 34, 57, 255);
        [SerializeField] internal List<WidgetLayer> layers = new List<WidgetLayer>();
    }

    internal enum WidgetLayerKind
    {
        Text,
        Image
    }

    internal enum WidgetImageFit
    {
        Fit,
        Crop,
        Stretch
    }

    [Serializable]
    internal sealed class WidgetLayer
    {
        public string id;
        public string label;
        public WidgetLayerKind kind;
        public bool visible = true;
        public Rect bounds;
        public Color color = Color.white;

        [TextArea] public string text = "New text";
        public TMP_FontAsset sdfFont;
        public Font font;
        public int fontSize = 20;
        public bool bold;
        public TextAnchor alignment = TextAnchor.MiddleCenter;

        public UnityEngine.Object image;
        public UnityEngine.Object[] imageVariants = Array.Empty<UnityEngine.Object>();
        public int previewVariant;
        public WidgetImageFit imageFit;

        public UnityEngine.Object PreviewImage
        {
            get
            {
                if (previewVariant > 0 && imageVariants != null && previewVariant <= imageVariants.Length)
                {
                    var variant = imageVariants[previewVariant - 1];
                    if (variant is Texture2D || variant is Sprite)
                        return variant;
                }

                return image;
            }
        }

        public WidgetLayer Copy()
        {
            var copy = (WidgetLayer)MemberwiseClone();
            copy.imageVariants = imageVariants == null
                ? Array.Empty<UnityEngine.Object>() : (UnityEngine.Object[])imageVariants.Clone();
            return copy;
        }
    }
}
