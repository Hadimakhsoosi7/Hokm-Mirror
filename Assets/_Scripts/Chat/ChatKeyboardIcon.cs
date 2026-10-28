using UnityEngine;
using UnityEngine.UI;

// Resolution-independent outline icons used by the keyboard prefab.
public sealed class ChatKeyboardIcon : MaskableGraphic
{
    public enum Symbol { Recent, Smile, Cat, Apple, Ball, Car, Bulb, Symbols, Flag, Close, Backspace }
    public Symbol Icon;
    public float Stroke = 2.5f;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        switch (Icon)
        {
            case Symbol.Recent: Circle(mesh, .5f, .5f, .36f); Line(mesh,.5f,.75f,.5f,.5f); Line(mesh,.5f,.5f,.67f,.39f); break;
            case Symbol.Smile: Circle(mesh,.5f,.5f,.36f); Circle(mesh,.38f,.6f,.015f); Circle(mesh,.62f,.6f,.015f); Arc(mesh,.5f,.51f,.21f,205,335); break;
            case Symbol.Cat:
                Path(mesh, .2f,.55f,.17f,.85f,.36f,.73f,.64f,.73f,.83f,.85f,.8f,.55f);
                Arc(mesh,.5f,.51f,.31f,160,380); Line(mesh,.35f,.55f,.38f,.55f); Line(mesh,.62f,.55f,.65f,.55f);
                Path(mesh,.44f,.42f,.5f,.37f,.56f,.42f); break;
            case Symbol.Apple:
                Path(mesh,.5f,.7f,.33f,.77f,.18f,.67f,.18f,.45f,.29f,.2f,.45f,.16f,.5f,.22f,.55f,.16f,.71f,.2f,.82f,.45f,.82f,.67f,.67f,.77f,.5f,.7f);
                Path(mesh,.5f,.7f,.53f,.85f,.66f,.92f,.65f,.8f,.53f,.75f); break;
            case Symbol.Ball: Circle(mesh,.5f,.5f,.36f); Arc(mesh,.02f,.5f,.48f,-40,40); Arc(mesh,.98f,.5f,.48f,140,220); break;
            case Symbol.Car:
                Path(mesh,.15f,.27f,.15f,.56f,.28f,.78f,.72f,.78f,.85f,.56f,.85f,.27f,.15f,.27f);
                Line(mesh,.18f,.55f,.82f,.55f); Line(mesh,.27f,.4f,.37f,.4f); Line(mesh,.63f,.4f,.73f,.4f); Line(mesh,.25f,.27f,.25f,.15f); Line(mesh,.75f,.27f,.75f,.15f); break;
            case Symbol.Bulb:
                Arc(mesh,.5f,.63f,.25f,-40,220); Path(mesh,.31f,.47f,.4f,.32f,.6f,.32f,.69f,.47f);
                Line(mesh,.41f,.23f,.59f,.23f); Path(mesh,.45f,.16f,.55f,.16f); Line(mesh,.5f,.32f,.5f,.59f); break;
            case Symbol.Symbols:
                Path(mesh,.2f,.15f,.2f,.85f,.8f,.85f,.8f,.15f,.2f,.15f);
                Line(mesh,.28f,.64f,.44f,.64f); Line(mesh,.36f,.56f,.36f,.72f); Line(mesh,.56f,.64f,.72f,.64f);
                Line(mesh,.29f,.43f,.43f,.27f); Line(mesh,.29f,.27f,.43f,.43f); Line(mesh,.56f,.4f,.72f,.4f); Line(mesh,.56f,.3f,.72f,.3f); break;
            case Symbol.Flag: Line(mesh,.28f,.12f,.28f,.9f); Path(mesh,.28f,.82f,.47f,.88f,.72f,.8f,.72f,.5f,.47f,.58f,.28f,.52f); break;
            case Symbol.Close: Path(mesh,.24f,.62f,.5f,.36f,.76f,.62f); break;
            case Symbol.Backspace: Path(mesh,.1f,.5f,.33f,.78f,.88f,.78f,.88f,.22f,.33f,.22f,.1f,.5f); Line(mesh,.47f,.64f,.72f,.36f); Line(mesh,.47f,.36f,.72f,.64f); break;
        }
    }
    private void Circle(VertexHelper mesh, float x, float y, float radius) => Arc(mesh,x,y,radius,0,360);
    private void Arc(VertexHelper mesh, float x, float y, float radius, float from, float to)
    {
        int steps = Mathf.Max(4, Mathf.CeilToInt((to-from)/12));
        for (int i=0;i<steps;i++)
        {
            float a=Mathf.Lerp(from,to,(float)i/steps)*Mathf.Deg2Rad;
            float b=Mathf.Lerp(from,to,(float)(i+1)/steps)*Mathf.Deg2Rad;
            Line(mesh,x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius,x+Mathf.Cos(b)*radius,y+Mathf.Sin(b)*radius);
        }
    }
    private void Path(VertexHelper mesh, params float[] points)
    { for (int i=0;i+3<points.Length;i+=2) Line(mesh,points[i],points[i+1],points[i+2],points[i+3]); }
    private void Line(VertexHelper mesh, float x1,float y1,float x2,float y2)
    {
        Rect rect=GetPixelAdjustedRect(); float size=Mathf.Min(rect.width,rect.height);
        Vector2 a=rect.center+new Vector2(x1-.5f,y1-.5f)*size, b=rect.center+new Vector2(x2-.5f,y2-.5f)*size;
        Vector2 n=new Vector2(-(b-a).y,(b-a).x).normalized*Stroke*.5f;
        int index=mesh.currentVertCount;
        mesh.AddVert(a-n,color,Vector2.zero); mesh.AddVert(a+n,color,Vector2.zero);
        mesh.AddVert(b+n,color,Vector2.zero); mesh.AddVert(b-n,color,Vector2.zero);
        mesh.AddTriangle(index,index+1,index+2); mesh.AddTriangle(index,index+2,index+3);
    }
}
