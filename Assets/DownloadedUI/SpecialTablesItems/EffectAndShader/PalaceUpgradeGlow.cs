using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Draw soft, offset silhouettes behind the source geometry without sampling outside sprite UVs.
[AddComponentMenu("")]
public sealed class PalaceUpgradeGlow : BaseMeshEffect
{
    private const int Rings = 3;
    private const int Directions = 8;
    private static readonly float[] Opacity = { 0.10f, 0.06f, 0.025f };
    private float radius;
    private bool visible;

    public void Configure(float newRadius, bool newVisible)
    {
        if (Mathf.Approximately(radius, newRadius) && visible == newVisible) return;
        radius = newRadius;
        visible = newVisible;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || !visible || radius <= 0f) return;
        var source = new List<UIVertex>();
        vh.GetUIVertexStream(source);
        // Stay within the UI mesh vertex limit for unusually complex images.
        if (source.Count * (Rings * Directions + 1) >= 65000) return;
        var output = new List<UIVertex>(source.Count * (Rings * Directions + 1));
        for (int ring = Rings - 1; ring >= 0; ring--)
        {
            for (int direction = 0; direction < Directions; direction++)
            {
                Vector2 offset = Offset(ring, direction, radius);
                foreach (UIVertex original in source)
                {
                    UIVertex vertex = original;
                    vertex.position += new Vector3(offset.x, offset.y, 0f);
                    vertex.uv0.z = 1f;
                    Color color = vertex.color;
                    color.a *= Opacity[ring];
                    vertex.color = color;
                    output.Add(vertex);
                }
            }
        }
        output.AddRange(source);
        vh.Clear();
        vh.AddUIVertexTriangleStream(output);
    }

    public static void BuildSpriteMesh(Mesh mesh, Sprite sprite, float radius)
    {
        mesh.Clear();
        if (sprite == null) return;
        Vector2[] source = sprite.vertices;
        Vector2[] sourceUV = sprite.uv;
        ushort[] triangles = sprite.triangles;
        var vertices = new List<Vector3>();
        var uv = new List<Vector3>();
        var colors = new List<Color>();
        var indices = new List<int>();
        for (int ring = Rings - 1; ring >= 0; ring--)
        {
            for (int direction = 0; direction < Directions; direction++)
            {
                int start = vertices.Count;
                Vector2 offset = Offset(ring, direction, radius / sprite.pixelsPerUnit);
                for (int i = 0; i < source.Length; i++)
                {
                    vertices.Add(source[i] + offset);
                    uv.Add(new Vector3(sourceUV[i].x, sourceUV[i].y, 1f));
                    colors.Add(new Color(1f, 1f, 1f, Opacity[ring]));
                }
                foreach (ushort index in triangles) indices.Add(start + index);
            }
        }
        mesh.indexFormat = vertices.Count > 65535
            ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
    }

    private static Vector2 Offset(int ring, int direction, float radius)
    {
        float angle = (direction + ring * 0.5f) * (Mathf.PI * 2f / Directions);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * (ring + 1f) / Rings);
    }
}
