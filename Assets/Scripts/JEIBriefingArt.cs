using UnityEngine;
using UnityEngine.UI;

/// <summary>Vector artwork for the briefing and restoration screens, in 960 x 540 display units.
/// The corridor shares a single mesh with the page marks. No extra camera or lights.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class JEIBriefingArt : MaskableGraphic
{
    public const int Restoration = -1;
    int page;

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
    }

    public void SetPage(int value)
    {
        page = value;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var origin = new Vector2(rectTransform.rect.xMin, rectTransform.rect.yMax);
        void Vertex(Vector2 p, Color c) =>
            mesh.AddVert(new Vector3(origin.x + p.x, origin.y - p.y, 0), c, new Vector2(.5f,.5f));
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color top, Color bottom)
        {
            int i = mesh.currentVertCount;
            Vertex(a, top); Vertex(b, top); Vertex(c, bottom); Vertex(d, bottom);
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i+2, i+3, i);
        }
        void Box(float x, float y, float w, float h, Color color) =>
            Quad(new(x,y), new(x+w,y), new(x+w,y+h), new(x,y+h), color, color);
        void Glow(float x, float y, float w, float h, Color color, int sides = 36)
        {
            int center = mesh.currentVertCount;
            Vertex(new(x,y), color);
            color.a = 0;
            for (int k = 0; k <= sides; k++)
            {
                float angle = 2 * Mathf.PI * k / sides;
                Vertex(new(x + w * Mathf.Cos(angle), y + h * Mathf.Sin(angle)), color);
                if (k > 0) mesh.AddTriangle(center, center+k, center+k+1);
            }
        }

        bool warning = page == 2;
        Color ink = new Color32(9, 15, 22, 255);
        Color wall = new Color32(32, 49, 62, 255);
        Color trim = new Color32(60, 79, 92, 255);
        Color edge = new Color32(107, 135, 148, 255);
        Color light = warning ? new Color32(186, 207, 215, 255) : new Color32(255, 216, 154, 255);
        Color gold = JEICinematicUI.Accent;
        Box(0,0,960,540,ink);

        // The same stack of prints identifies both terminals.
        Box(55,41,3,24,gold); Box(55,62,27,3,gold);
        Box(62,35,27,3,gold); Box(62,35,3,23,gold);
        Box(86,35,3,23,gold); Box(62,55,27,3,gold);
        Quad(new(64,55),new(74,44),new(82,55),new(64,55),gold,gold);
        Box(79,41,3,3,gold);
        if (page == Restoration)
        {
            Glow(320,260,318,250,new Color32(32,56,69,120));
            Glow(742,266,218,246,new Color32(70,100,115,145));
            var grid = new Color32(168,192,198,22);
            for (int i = 0; i <= 10; i++)
            {
                Box(598 + 30*i,115,1,300,grid);
                Box(598,115 + 30*i,300,1,grid);
            }
            Box(54,446,852,1.5f,JEICinematicUI.Divider);
            return;
        }

        // Constant-depth slices, projected towards the far door.
        const float cx = 746, cy = 252;
        Vector2 P(float x, float y, float depth) => new(cx+x*depth, cy+y*depth);
        void Plane(float left, float right, float y, float near, float far, Color a, Color b) =>
            Quad(P(left,y,near),P(right,y,near),P(right,y,far),P(left,y,far),a,b);
        Plane(-98,98,-112,1.92f,1,ink,wall);
        Plane(-98,98,94,1,2.18f,trim,ink);
        for (int side=-1; side<=1; side+=2)
        {
            void Wall(float top, float bottom, float near, float far, Color a, Color b) =>
                Quad(P(side*98,top,near),P(side*98,top,far),P(side*98,bottom,far),P(side*98,bottom,near),a,b);
            Wall(-112,94,2.18f,1,ink,wall);
            Wall(86,94,2.18f,1,trim,ink);
            Wall(30,31,2.18f,1,edge,wall);
            for (int j=0;j<4;j++)
            {
                float f = 1f/(1f-.135f*j), n = 1f/(1f-.135f*(j+1));
                Wall(-88,86,n-.04f,f+.02f,trim,ink);
                Wall(-84,86,n-.06f,f+.035f,wall,ink);
                Wall(-76,16,n-.082f,f+.05f,edge,wall);
                Wall(-43,-39,n-.08f,f+.046f,wall,wall);
                Wall(-112,85,f+.018f,f,trim,wall);
                Plane(side*98,side*42,94,f+.02f,n-.04f,new Color32(157,200,210,48),Color.clear);
            }
        }

        for (int i=0;i<3;i++)
        {
            float z = 1/(1f-i*.126f);
            Plane(-98,98,94,z,z+.012f,ink,wall);
            Plane(-98,98,-112,z,z+.015f,wall,ink);
            Plane(-27,27,-112,z+.055f,z+.085f,edge,trim);
            Plane(-24,24,-112,z+.057f,z+.069f,light,edge);
        }
        for (int i=-2;i<=2;i++)
            Plane(39*i-.42f,39*i+.42f,94,1,2.18f,ink,ink);

        // Light spilling from the end of the corridor.
        Box(648,140,196,206,wall);
        Box(681,161,130,185,ink);
        Box(685,165,122,181,trim);
        Box(688,168,116,178,ink);
        Quad(new(693,173),new(799,173),new(799,346),new(693,346),edge,light);
        Box(693,197,106,5,wall);
        Box(cx-2,173,4,26,wall);
        Glow(cx,298,190,208,new Color(light.r,light.g,light.b,.31f));
        Quad(new(693,346),new(799,346),new(903,540),new(589,540),light,Color.clear);
        Box(693,345,106,2,JEICinematicUI.Text);
        for (int j=0;j<4;j++)
        {
            float y = 354+j*j*8;
            Glow(cx,y,62+j*23,2+j,new Color(light.r,light.g,light.b,.38f));
        }

        if (warning)
        {
            // A still silhouette with the same two telltale points of red as in play.
            Glow(cx,345,72,7,ink);
            Quad(new(733,344),new(759,344),new(814,509),new(678,509),ink,Color.clear);
            void Shape(float x1,float y1,float x2,float y2,float x3,float y3,float x4,float y4) =>
                Quad(new(x1,y1),new(x2,y2),new(x3,y3),new(x4,y4),ink,ink);
            // Hair, collar and the narrow shape of the coat against the backlight.
            Shape(741,211,750,210,756,214,736,215);
            Shape(736,215,756,214,759,221,733,222);
            Shape(733,221,759,220,761,242,731,242);
            Shape(739,237,753,237,755,247,737,247);
            Shape(735,243,755,242,766,247,725,249);
            Shape(726,248,765,246,760,269,732,269);
            Shape(732,268,760,268,767,303,725,303);
            Shape(725,248,733,248,723,283,716,282);
            Shape(717,280,723,281,721,291,717,289);
            Shape(761,248,766,247,773,281,766,282);
            Shape(767,281,773,280,772,289,768,291);
            Shape(729,302,745,302,741,340,735,340);
            Shape(747,302,761,302,756,340,750,340);
            Shape(735,339,741,339,741,345,730,345);
            Shape(750,339,756,339,760,346,750,346);
            for (int i=-1;i<=1;i+=2)
            {
                float x = cx+i*5;
                Glow(x,227,10,8,new Color32(244,27,26,143));
                Glow(x,227,5,3,new Color32(255,25,15,255));
                Box(x-1.65f,226,3.3f,1.8f,new Color32(255,168,130,255));
            }
        }

        // Feather the illustration behind the text and darken the navigation area.
        Box(516,0,54,540,ink);
        Quad(new(570,0), new(570,540), new(700,540), new(700,0), ink, Color.clear);
        Quad(new(960,0), new(960,540), new(865,540), new(865,0), ink, Color.clear);
        Box(516,0,444,84,ink);
        Quad(new(516,84), new(960,84), new(960,175), new(516,175), ink, Color.clear);
        Box(516,446,444,94,ink);
        Quad(new(516,446), new(960,446), new(960,366), new(516,366), ink, Color.clear);
        Glow(336,267,334,260,new Color32(32,56,69,123));

        Box(54,123,9,9,warning ? new Color32(247,118,95,255) : gold);
        if (page == 0) return;
        Box(54,446,852,1.5f,JEICinematicUI.Divider);
        Box(163,487,51,3,gold);
        Box(221,487,51,3,warning ? gold : JEICinematicUI.Divider);
    }
}
