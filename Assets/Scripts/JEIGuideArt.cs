using UnityEngine;
using UnityEngine.UI;

// A single static mesh in the guide's 1600 x 900 coordinate space.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class JEIGuideArt : MaskableGraphic
{
    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
        raycastTarget = false;
        canvasRenderer.cullTransparentMesh = false;
    }

    public override Texture mainTexture => Texture2D.whiteTexture;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Vector2 origin = new(rectTransform.rect.xMin, rectTransform.rect.yMax);
        Color gold = new Color32(221, 187, 133, 255);
        Color rule = new Color32(144, 165, 187, 78);
        Color red = new Color32(242, 113, 99, 255);
        void Point(Vector2 p, Color c) => mesh.AddVert(origin + new Vector2(p.x, -p.y), c, new Vector2(.5f,.5f));
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right)
        {
            int i = mesh.currentVertCount;
            Point(a, left); Point(b, right); Point(c, right); Point(d, left);
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i, i+2, i+3);
        }
        void Line(float x, float y, float u, float v, Color color, float width = 1.35f)
        {
            Vector2 p = new(x, y), q = new(u, v);
            Vector2 n = Vector2.Perpendicular(q - p).normalized * (.5f * width);
            Quad(p-n, q-n, q+n, p+n, color, color);
        }
        void Box(float x, float y, float w, float h, Color c, float weight)
        {
            Line(x,y,x+w,y,c,weight); Line(x+w,y,x+w,y+h,c,weight);
            Line(x+w,y+h,x,y+h,c,weight); Line(x,y+h,x,y,c,weight);
        }
        void Circle(float x, float y, float radius, float weight)
        {
            float a = x + radius, b = y;
            for (int i = 1; i <= 48; i++)
            {
                float t = i * Mathf.PI / 24f;
                float u = x + radius * Mathf.Cos(t), v = y + radius * Mathf.Sin(t);
                Line(a,b,u,v,gold,weight);
                a = u; b = v;
            }
        }

        // Registration mark, dividers and subtle print behind the warning.
        Line(78,45,122,45,gold,2);
        Line(76,143,1524,143,rule);
        Line(76,143,274,143,gold,2);
        Line(813,177,813,752,rule);
        Line(76,784,1524,784,rule);
        Line(76,282,765,282,rule);
        Line(76,405,765,405,rule);
        Line(76,610,765,610,rule);
        Quad(new(76,406),new(765,406),new(765,609),new(76,609),
            new Color32(148,44,41,65), new Color32(106,31,39,3));
        Line(76,406,76,609,red,3);

        // Photograph, magnifier and keyboard.
        Box(85,184,43,33,gold,2.5f);
        Line(91,178,134,178,gold,2); Line(134,177,134,211,gold,2);
        Circle(115,194,3,2);
        Line(86,210,99,197,gold,2); Line(99,197,116,215,gold,2);
        Line(110,209,118,202,gold,2); Line(118,202,127,211,gold,2);
        Circle(103,324,16,2.75f); Line(114,335,131,352,gold,4);
        Line(97,324,109,324,gold,2); Line(103,318,103,330,gold,2);
        Box(866,177,39,24,gold,2);
        for (int row=0; row<2; row++)
            for (int x=871; x<902; x+=6) Line(x,183+row*5,x+3,183+row*5,gold,2);
        Line(876,194,895,194,gold,2);

        // Architectural elevation. Thin lines and a handful of illuminated windows.
        Color draft = new Color32(143,174,202,110);
        Color faint = new Color32(124,164,202,60);
        Color lit = new Color32(239,202,139,164);
        const float cx = 1202;
        Line(858,131,1524,131,faint,1);
        for (int side=-1; side<=1; side+=2)
        {
            float X(float offset) => cx + offset*side;
            Line(X(35),41,X(203),41,draft);
            Line(X(203),41,X(279),60,draft);
            Line(X(285),60,X(35),60,draft);
            Line(X(274),60,X(274),131,draft);
            Line(X(35),42,X(35),131,draft);
            Line(X(48),60,X(48),131,draft);
            Line(X(258),60,X(258),131,draft);
            for (int k=0;k<5;k++)
            {
                float y=66+k*13;
                for(int i=0;i<12;i++)
                {
                    float x=55+i*17;
                    Color tint = (i*7+k*3+side+2)%17==0 ? lit : faint;
                    Quad(new(X(x),y), new(X(x+11),y), new(X(x+11),y+6), new(X(x),y+6),tint,tint);
                }
            }
            for (int i=0; i<9; i++)
                Line(X(185+i*2),42,X(185+i*10),59,faint,1);
            Line(X(302),44,X(302),131,faint,1);
            Line(X(296),60,X(308),60,draft,1);
            Line(X(296),131,X(308),131,draft,1);
        }
        Box(cx-35,35,70,96,draft,1.2f);
        Box(cx-26,42,52,62,draft,1.2f);
        for(int i=-1;i<=1;i++) Line(cx+13*i,42,cx+13*i,104,draft);
        for(int i=0;i<4;i++) Line(cx-26,54+i*13,cx+26,54+i*13,draft);
        Line(cx-31,110,cx+31,110,lit,2);
        Box(cx-14,114,28,17,lit,1.2f);
        Line(cx,114,cx,131,lit);
    }
}