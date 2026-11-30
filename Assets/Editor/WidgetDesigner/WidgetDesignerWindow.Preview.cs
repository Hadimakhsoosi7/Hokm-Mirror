using RTLTMPro;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hokm.EditorWidgets
{
    internal sealed partial class WidgetDesignerWindow
    {
        private static readonly Color GuideColor = new Color32(84, 184, 255, 255);
        private static readonly int CanvasControl = "HokmWidgetCanvas".GetHashCode();

        private GUIStyle previewTextStyle;
        private PreviewRenderUtility sdfPreview;
        private TextMeshPro sdfText;
        private Vector2 dragOrigin;
        private Rect dragBounds;
        private WidgetLayer dragLayer;
        private bool resizeLayer;
        private bool dragRecorded;

        private void DrawPreview()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
                Rect viewport = GUILayoutUtility.GetRect(1, 200, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                Vector2 layoutSize = layout.canvasSize;
                float scale = Mathf.Min(Mathf.Max(1f, viewport.width - 24f) / layoutSize.x,
                    Mathf.Max(1f, viewport.height - 24f) / layoutSize.y);
                Vector2 previewSize = layoutSize * scale;
                var canvas = new Rect(viewport.center - previewSize / 2f, previewSize);
                HandlePreviewInput(canvas, scale);
                if (Event.current.type == EventType.Repaint)
                    PaintPreview(viewport, canvas, scale);
                EditorGUILayout.LabelField("Drag layers to move them. Drop a texture or sprite to add an image.",
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void PaintPreview(Rect viewport, Rect canvas, float scale)
        {
            EditorGUI.DrawRect(viewport, EditorGUIUtility.isProSkin
                ? new Color32(27, 29, 34, 255) : new Color32(187, 190, 197, 255));
            EditorGUI.DrawRect(canvas, layout.background);
            GUI.BeginGroup(canvas);
            foreach (WidgetLayer layer in layout.layers)
            {
                if (!layer.visible)
                    continue;

                Rect bounds = ToPreview(layer.bounds, scale);
                if (layer.kind == WidgetLayerKind.Text)
                    PaintText(layer, bounds, scale);
                else if (TryGetImage(layer.PreviewImage, out Texture2D texture, out Rect imageRect))
                    PaintImage(layer, bounds, texture, imageRect);
                else if (showGuides)
                {
                    EditorGUI.DrawRect(bounds, new Color(1f, 1f, 1f, 0.06f));
                    GUI.Label(bounds, layer.label, EditorStyles.centeredGreyMiniLabel);
                }
            }
            GUI.EndGroup();

            if (showGuides && HasLayer(selectedLayer) && layout.layers[selectedLayer].visible)
            {
                Rect selected = ToPreview(layout.layers[selectedLayer].bounds, scale);
                selected.position += canvas.position;
                PaintSelection(canvas, selected);
            }
        }

        private static void PaintSelection(Rect canvas, Rect selected)
        {
            GUI.BeginGroup(canvas);
            Rect local = selected;
            local.position -= canvas.position;
            EditorGUI.DrawRect(new Rect(local.x, local.y, local.width, 1), GuideColor);
            EditorGUI.DrawRect(new Rect(local.x, local.yMax - 1, local.width, 1), GuideColor);
            EditorGUI.DrawRect(new Rect(local.x, local.y, 1, local.height), GuideColor);
            EditorGUI.DrawRect(new Rect(local.xMax - 1, local.y, 1, local.height), GuideColor);
            GUI.EndGroup();

            if (canvas.Contains(selected.max - Vector2.one))
                EditorGUI.DrawRect(ResizeHandle(selected), GuideColor);
        }

        private void PaintText(WidgetLayer layer, Rect bounds, float scale)
        {
            if (string.IsNullOrEmpty(layer.text) || bounds.width <= 0f || bounds.height <= 0f)
                return;

            if (layer.sdfFont)
            {
                PaintSdfText(layer, bounds);
                return;
            }

            previewTextStyle ??= new GUIStyle
            {
                clipping = TextClipping.Clip
            };
            previewTextStyle.font = layer.font;
            previewTextStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(layer.fontSize * scale), 1, 1024);
            previewTextStyle.fontStyle = layer.bold ? FontStyle.Bold : FontStyle.Normal;
            previewTextStyle.alignment = layer.alignment;
            previewTextStyle.normal.textColor = layer.color;
            GUI.Label(bounds, GetPreviewText(layer.text), previewTextStyle);
        }

        private void PaintSdfText(WidgetLayer layer, Rect bounds)
        {
            if (sdfPreview == null)
            {
                sdfPreview = new PreviewRenderUtility();
                Camera camera = sdfPreview.camera;
                camera.orthographic = true;
                camera.allowHDR = false;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 20f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;

                GameObject label = EditorUtility.CreateGameObjectWithHideFlags("Widget Text",
                    HideFlags.HideAndDontSave, typeof(RectTransform));
                sdfPreview.AddSingleGO(label);
                sdfText = label.AddComponent<TextMeshPro>();
                sdfText.isOrthographic = true;
                sdfText.richText = false;
                sdfText.textWrappingMode = TextWrappingModes.NoWrap;
                sdfText.overflowMode = TextOverflowModes.Overflow;
            }

            sdfText.font = layer.sdfFont;
            sdfText.fontSharedMaterial = layer.sdfFont.material;
            sdfText.fontSize = layer.fontSize;
            sdfText.fontStyle = layer.bold ? FontStyles.Bold : FontStyles.Normal;
            sdfText.color = layer.color;
            sdfText.rectTransform.sizeDelta = layer.bounds.size;
            sdfText.alignment = layer.alignment switch
            {
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
                TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
                TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
                TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
                _ => TextAlignmentOptions.Center
            };
            bool rightToLeft = TextUtils.IsRTLInput(layer.text);
            sdfText.isRightToLeftText = rightToLeft;
            sdfText.text = rightToLeft ? ShapePersian(layer.text, forRightToLeft: true) : layer.text;
            sdfText.ForceMeshUpdate();

            float previewScale = Mathf.Min(1f, 1024f / Mathf.Max(bounds.width, bounds.height));
            Vector2 previewSize = Vector2.Max(bounds.size * previewScale, Vector2.one);
            sdfPreview.BeginPreview(new Rect(Vector2.zero, previewSize), GUIStyle.none);
            Texture rendered;
            try
            {
                sdfPreview.camera.aspect = layer.bounds.width / layer.bounds.height;
                sdfPreview.camera.orthographicSize = layer.bounds.height * 0.5f;
                sdfPreview.Render(updatefov: false);
            }
            finally
            {
                rendered = sdfPreview.EndPreview();
            }
            GUI.DrawTexture(bounds, rendered, ScaleMode.StretchToFill, true);
        }

        private static string GetPreviewText(string text)
        {
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                foreach (char character in line)
                {
                    if (character < '\u0600' || character > '\u06ff')
                        continue;

                    // IMGUI draws these shaped glyphs in visual order.
                    lines[i] = ShapePersian(line.TrimEnd('\r'), forRightToLeft: false);
                    break;
                }
            }
            return string.Join("\n", lines);
        }

        private static string ShapePersian(string text, bool forRightToLeft)
        {
            var buffer = new FastStringBuilder(RTLSupport.DefaultBufferSize);
            RTLSupport.FixRTL(text, buffer, farsi: true, fixTextTags: false, preserveNumbers: true);
            if (forRightToLeft)
                buffer.Reverse();
            return buffer.ToString();
        }

        private static bool TryGetImage(Object image, out Texture2D texture, out Rect pixelRect)
        {
            if (image is Sprite sprite)
            {
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(sprite));
                if (texture)
                {
                    pixelRect = sprite.rect;
                    return true;
                }

                if (!sprite.packed)
                {
                    texture = sprite.texture;
                    pixelRect = sprite.rect;
                    return texture != null;
                }
            }

            texture = image as Texture2D;
            pixelRect = texture ? new Rect(0, 0, texture.width, texture.height) : Rect.zero;
            return texture != null;
        }

        private static void PaintImage(WidgetLayer layer, Rect destination, Texture2D texture, Rect pixels)
        {
            if (destination.width <= 0f || destination.height <= 0f || pixels.width <= 0f || pixels.height <= 0f)
                return;

            float scaleX = destination.width / pixels.width;
            float scaleY = destination.height / pixels.height;
            if (layer.imageFit == WidgetImageFit.Fit)
            {
                Vector2 size = pixels.size * Mathf.Min(scaleX, scaleY);
                destination = new Rect(destination.center - size / 2f, size);
            }
            else if (layer.imageFit == WidgetImageFit.Crop)
            {
                Vector2 size = destination.size / Mathf.Max(scaleX, scaleY);
                pixels = new Rect(pixels.center - size / 2f, size);
            }

            var uv = new Rect(pixels.x / texture.width, pixels.y / texture.height,
                pixels.width / texture.width, pixels.height / texture.height);
            Color previous = GUI.color;
            GUI.color *= layer.color;
            GUI.DrawTextureWithTexCoords(destination, texture, uv, true);
            GUI.color = previous;
        }

        private void HandlePreviewInput(Rect canvas, float scale)
        {
            int control = GUIUtility.GetControlID(CanvasControl, FocusType.Passive, canvas);
            Event current = Event.current;
            bool inside = canvas.Contains(current.mousePosition);
            Vector2 point = (current.mousePosition - canvas.position) / scale;
            if (inside && (current.type == EventType.DragUpdated || current.type == EventType.DragPerform))
            {
                HandleImageDrop(point);
                return;
            }

            Rect handle = Rect.zero;
            if (showGuides && HasLayer(selectedLayer) && layout.layers[selectedLayer].visible)
            {
                Rect selection = ToPreview(layout.layers[selectedLayer].bounds, scale);
                selection.position += canvas.position;
                if (canvas.Contains(selection.max - Vector2.one))
                {
                    handle = ResizeHandle(selection);
                    EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeUpLeft, control);
                }
            }

            if (current.type == EventType.MouseDown && current.button == 0
                && (inside || handle.Contains(current.mousePosition)))
            {
                GUI.FocusControl(null);
                resizeLayer = handle.Contains(current.mousePosition);
                if (!resizeLayer)
                    selectedLayer = FindLayerAt(point);

                if (HasLayer(selectedLayer))
                {
                    dragLayer = layout.layers[selectedLayer];
                    dragOrigin = point;
                    dragBounds = dragLayer.bounds;
                    dragRecorded = false;
                    GUIUtility.hotControl = control;
                }
                current.Use();
                Repaint();
            }
            else if (GUIUtility.hotControl == control && current.type == EventType.MouseDrag && dragLayer != null)
            {
                if (!dragRecorded)
                {
                    Undo.RegisterCompleteObjectUndo(layout, resizeLayer ? "Resize Widget Layer" : "Move Widget Layer");
                    dragRecorded = true;
                }

                var delta = point - dragOrigin;
                Rect bounds = dragBounds;
                if (resizeLayer)
                    bounds.size = Vector2.Max(bounds.size + delta, Vector2.one);
                else
                    bounds.position += delta;
                dragLayer.bounds = new Rect(Mathf.Round(bounds.x), Mathf.Round(bounds.y),
                    Mathf.Round(bounds.width), Mathf.Round(bounds.height));
                EditorUtility.SetDirty(layout);
                current.Use();
                Repaint();
            }
            else if (GUIUtility.hotControl == control && current.type == EventType.MouseUp && current.button == 0)
            {
                GUIUtility.hotControl = 0;
                dragLayer = null;
                current.Use();
            }
        }

        private void HandleImageDrop(Vector2 point)
        {
            Object[] assets = DragAndDrop.objectReferences;
            if (!System.Array.Exists(assets, asset => asset is Texture2D || asset is Sprite))
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (Event.current.type == EventType.DragUpdated)
            {
                Event.current.Use();
                return;
            }

            DragAndDrop.AcceptDrag();
            Undo.RecordObject(layout, "Drop Widget Images");
            int target = FindLayerAt(point);
            foreach (Object asset in assets)
            {
                if (!(asset is Texture2D) && !(asset is Sprite))
                    continue;

                if (HasLayer(target) && layout.layers[target].kind == WidgetLayerKind.Image)
                {
                    layout.layers[target].image = asset;
                    layout.layers[target].previewVariant = 0;
                    selectedLayer = target;
                    target = -1;
                    continue;
                }

                Vector2 size = Vector2.Min(new Vector2(96, 72), (Vector2)layout.canvasSize);
                Vector2 maxPosition = (Vector2)layout.canvasSize - size;
                Vector2 position = Vector2.Min(Vector2.Max(point - size / 2f, Vector2.zero), maxPosition);
                layout.layers.Add(new WidgetLayer
                {
                    id = UniqueId("image"), label = asset.name, kind = WidgetLayerKind.Image,
                    image = asset, bounds = new Rect(position, size)
                });
                selectedLayer = layout.layers.Count - 1;
                point += new Vector2(8, 8);
            }

            Event.current.Use();
            FinishLayerEdit(selectedLayer);
        }

        private int FindLayerAt(Vector2 point)
        {
            for (int i = layout.layers.Count - 1; i >= 0; i--)
                if (layout.layers[i].visible && layout.layers[i].bounds.Contains(point))
                    return i;
            return -1;
        }

        private static Rect ToPreview(Rect bounds, float scale) => new Rect(bounds.position * scale, bounds.size * scale);

        private static Rect ResizeHandle(Rect bounds) => new Rect(bounds.xMax - 5, bounds.yMax - 5, 10, 10);
    }
}
