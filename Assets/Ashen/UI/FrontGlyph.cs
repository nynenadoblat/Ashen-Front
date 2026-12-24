using UnityEngine;
using UI = UnityEngine.UI;

namespace Ashen
{
    // Vector marks share uGUI's white texture. They are rasterized with the canvas at the current resolution.
    public enum Insignia
    {
        Solid, Plate, Fade, Title, Rail, Sisters, Orks, Crystal, Time, Pause, Play, Eye, Close, Arrow,
        Headquarters, Mine, Barracks, Fortress, Factory, Laboratory, Foundry,
        Plus, Upgrade, Infantry, Armour, Engineering, Tech, Target, Lock, Check, Drop, Menu,
        Alloy, Hammer, Shield, Caravan, MapAdvance
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FrontGlyph : UI.MaskableGraphic
    {
        private Insignia mark;
        private Color edge;
        private UI.VertexHelper mesh;
        private Rect bounds;
        private float sx, sy;

        public Insignia Mark
        {
            get => mark;
            set { if (value != mark) { mark = value; SetVerticesDirty(); } }
        }
        public Color Edge
        {
            get => edge;
            set { if (edge != value) { edge = value; SetVerticesDirty(); } }
        }

        private void Point(float x, float y, Color tint) => mesh.AddVert(
            new Vector3(bounds.x + x * sx, bounds.y + y * sy), (Color32)tint, Vector2.zero);

        private void Quad(float a, float b, float c, float d, float e, float f, float g, float h, Color tint)
        {
            int i = mesh.currentVertCount;
            Point(a,b,tint); Point(c,d,tint); Point(e,f,tint); Point(g,h,tint);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }

        private void Box(float x, float y, float w, float h, Color tint)
            => Quad(x,y,x,y+h,x+w,y+h,x+w,y,tint);

        private void Bar(float x, float y, float x1, float y1, float thickness, Color tint)
        {
            float dx = x1-x, dy = y1-y;
            float r = thickness * .5f / Mathf.Sqrt(dx*dx + dy*dy);
            float t = dy * r, u = -dx * r;
            Quad(x-t,y-u,x1-t,y1-u,x1+t,y1+u,x+t,y+u,tint);
        }

        private void Lozenge(float x, float y, float w, float h, Color tint) =>
            Quad(x-w,y,x,y+h,x+w,y,x,y-h,tint);

        private void Chevron(float x, float y, float r, float height, float weight, Color tint)
        {
            Bar(x-r,y,x,y+height,weight,tint);
            Bar(x,y+height,x+r,y,weight,tint);
        }

        private void Ring(float radius, float thickness, Color tint)
        {
            int i = mesh.currentVertCount;
            const int n = 24;
            for (int j=0; j<n; j++)
            {
                float a = j * Mathf.PI * 2/n, x = Mathf.Cos(a), y = Mathf.Sin(a);
                Point(32+x*radius,32+y*radius,tint);
                Point(32+x*(radius-thickness),32+y*(radius-thickness),tint);
            }
            for (int j=0; j<n; j++)
            {
                int k = i+2*j, l = i+2*((j+1)%n);
                mesh.AddTriangle(k,k+1,l+1);
                mesh.AddTriangle(k,l+1,l);
            }
        }

        private static Color Shade(Color c, float k) => new Color(c.r*k,c.g*k,c.b*k,c.a);
        private void Plate(float pad, Color bot, Color top)
        {
            float x=bounds.width-pad, y=bounds.height-pad;
            float c=Mathf.Min(13, Mathf.Min(x,y)*.22f);
            int i=mesh.currentVertCount;
            Point(pad,pad,bot); Point(pad,y-c,top); Point(pad+c,y,top);
            Point(x,y,top); Point(x,pad+c,bot); Point(x-c,pad,bot);
            for (int j=2; j<6; j++) mesh.AddTriangle(i,i+j-1,i+j);
        }

        // A bespoke cut stencil. Bearing, ascender and cut positions are shared between both words.
        private void Title()
        {
            const string word="ASHENFRONT";
            sx=bounds.width/630; sy=bounds.height/76;
            for (int i=0;i<word.Length;i++)
            {
                float x=61*i+(i>=5?25:0);
                Color c=i<5 ? color : edge;
                switch(word[i])
                {
                    case 'A':
                        Quad(x,0,x+17,76,x+31,76,x+14,0,c);
                        Quad(x+25,76,x+38,76,x+55,0,x+41,0,c);
                        Box(x+17,17,19,11,c);
                        break;
                    case 'S':
                        Quad(x,42,x,65,x+14,65,x+14,38,c);
                        Quad(x,64,x+11,76,x+51,76,x+51,64,c);
                        Quad(x,42,x+7,52,x+51,33,x+44,23,c);
                        Quad(x+37,12,x+37,35,x+51,33,x+51,11,c);
                        Quad(x,0,x,12,x+51,12,x+40,0,c);
                        break;
                    case 'H':
                        Box(x,0,14,76,c); Box(x+37,0,14,76,c); Box(x+13,32,25,12,c);
                        break;
                    case 'F':
                    case 'E':
                        Box(x,0,14,76,c); Box(x+13,64,38,12,c); Box(x+13,32,30,12,c);
                        if(word[i]=='E') Box(x+13,0,38,12,c);
                        break;
                    case 'N':
                        Box(x,0,13,76,c); Box(x+39,0,13,76,c);
                        Quad(x+9,76,x+15,76,x+43,17,x+43,0,c);
                        Quad(x+9,76,x+43,0,x+37,0,x+9,59,c);
                        break;
                    case 'R':
                        Box(x,0,14,76,c);
                        Quad(x+14,64,x+14,76,x+41,76,x+51,64,c);
                        Box(x+37,41,14,23,c);
                        Quad(x+14,29,x+14,41,x+51,41,x+40,29,c);
                        Quad(x+21,32,x+36,32,x+53,0,x+37,0,c);
                        break;
                    case 'O':
                        Box(x,0,14,64,c); Box(x+37,12,14,64,c);
                        Quad(x,64,x+11,76,x+38,76,x+38,64,c);
                        Quad(x+14,0,x+14,12,x+51,12,x+40,0,c);
                        break;
                    case 'T':
                        Box(x,64,56,12,c); Box(x+21,0,14,65,c);
                        break;
                }
            }
        }

        protected override void OnPopulateMesh(UI.VertexHelper helper)
        {
            helper.Clear();
            mesh=helper;
            bounds=rectTransform.rect;
            if (bounds.width<=0 || bounds.height<=0) return;
            sx=sy=1;
            float w=bounds.width, h=bounds.height;
            Color c=color, sh=Shade(c,.67f);
            switch(mark)
            {
                case Insignia.Solid: Box(0,0,w,h,c); return;
                case Insignia.Plate:
                    Plate(0,Shade(edge,.6f),edge);
                    Plate(1.8f,Shade(c,.79f),c);
                    return;
                case Insignia.Fade:
                    var mid=Color.Lerp(c,edge,edge.a>c.a?.79f:.21f);
                    Point(0,0,c); Point(w,0,c); Point(0,h*.5f,mid); Point(w,h*.5f,mid);
                    Point(0,h,edge); Point(w,h,edge);
                    mesh.AddTriangle(0,2,3);mesh.AddTriangle(0,3,1);
                    mesh.AddTriangle(2,4,5);mesh.AddTriangle(2,5,3);
                    return;
                case Insignia.Title: Title(); return;
                case Insignia.Rail:
                    Box(0,h*.5f-1,w*.5f-19,2,c); Box(w*.5f+19,h*.5f-1,w*.5f-19,2,c);
                    Lozenge(w*.5f,h*.5f,7,7,c);
                    return;
            }
            sx=w/64; sy=h/64;
            switch(mark)
            {
                case Insignia.Sisters:
                    Ring(21,1.2f,sh);
                    Lozenge(32,35,6,27,c);
                    Lozenge(32,6,3,5,c);
                    for(int side=0;side<2;side++)
                    {
                        float x=side*64, s=1-side*2;
                        for(int j=0;j<3;j++)
                        {
                            float y=56-j*11;
                            float b=x+s*(1+5*j), end=x+24*s;
                            Quad(b,y,b+3*s,y-10,end,35-j*8,end,42-j*8,j==2?sh:c);
                        }
                    }
                    break;
                case Insignia.Orks:
                    Quad(12,36,16,54,43,58,53,38,c);
                    Quad(15,37,49,38,41,24,22,24,sh);
                    for(int side=0;side<2;side++)
                    {
                        int x=side*64, s=1-side*2;
                        Quad(x+2*s,42,x+13*s,27,x+23*s,17,x+13*s,13,c);
                        Quad(x+17*s,40,x+30*s,35,x+25*s,31,x+18*s,34,Shade(c,.18f));
                        Quad(x+21*s,25,x+29*s,14,x+26*s,6,x+22*s,7,c);
                    }
                    Quad(27,16,37,16,39,7,26,5,c); break;
                case Insignia.Crystal:
                    Quad(5,39,23,58,43,58,29,40,c);
                    Quad(5,36,29,37,29,5,28,5,sh);
                    Quad(32,40,46,57,59,40,56,40,sh);
                    Quad(32,37,59,37,33,5,32,5,c); break;
                case Insignia.Time:
                    Ring(26,5,c); Bar(32,32,32,49,5,c); Bar(31,34,45,25,5,c); break;
                case Insignia.Pause:
                    Box(13,9,13,46,c); Box(38,9,13,46,c); break;
                case Insignia.Play:
                    Quad(16,7,16,57,55,33,55,31,c); break;
                case Insignia.Eye:
                    Chevron(32,31,29,19,5,c); Chevron(32,33,29,-19,5,c);
                    Ring(11,7,c); break;
                case Insignia.Close:
                    Bar(13,13,51,51,6,c); Bar(13,51,51,13,6,c); break;
                case Insignia.Arrow:
                    Bar(21,54,43,32,7,c); Bar(43,32,21,10,7,c); break;
                case Insignia.Headquarters:
                    Box(8,9,48,6,c); Box(11,15,9,22,sh); Box(44,15,9,22,sh);
                    Quad(24,15,24,43,32,59,32,15,c);
                    Quad(32,15,32,59,40,43,40,15,sh); break;
                case Insignia.Mine:
                    Box(7,8,50,7,c); Bar(13,15,24,51,6,c); Bar(50,15,39,51,6,c);
                    Bar(20,52,45,52,6,c); Box(17,36,30,6,c);
                    Lozenge(32,25,7,8,c); break;
                case Insignia.Barracks:
                    Chevron(32,36,24,16,9,c); Chevron(32,19,24,16,9,c);
                    Lozenge(32,13,5,6,sh); break;
                case Insignia.Fortress:
                    Quad(9,54,55,54,50,24,14,24,c);
                    Quad(14,24,50,24,32,6,31,6,sh);
                    Lozenge(32,35,7,15,Shade(c,.32f)); break;
                case Insignia.Factory:
                    Box(8,11,48,15,c); Box(45,26,10,29,sh);
                    for(int j=0;j<2;j++) Quad(8+18*j,25,8+18*j,31,24+18*j,42,24+18*j,25,c);
                    break;
                case Insignia.Laboratory:
                    Box(20,51,24,6,c); Box(23,33,5,22,c); Box(36,33,5,22,c);
                    Bar(26,35,9,11,5,c); Bar(38,35,55,11,5,c);
                    Quad(7,8,19,23,45,23,57,8,c); break;
                case Insignia.Foundry:
                    Box(9,19,46,22,c); Box(5,9,54,6,c); Box(12,40,10,14,c); Box(42,40,10,14,c);
                    Lozenge(32,30,9,11,Shade(c,.2f)); break;
                case Insignia.Plus: Box(10,29,44,6,c); Box(29,10,6,44,c); break;
                case Insignia.Upgrade:
                    Chevron(32,33,21,21,6,c); Box(28,9,8,41,c); break;
                case Insignia.Infantry:
                    Lozenge(32,45,11,12,c); Quad(7,10,16,30,48,30,57,10,c);
                    Box(29,9,6,21,sh); break;
                case Insignia.Armour:
                    Ring(25,9,c); Lozenge(32,32,11,13,c); break;
                case Insignia.Engineering:
                    Bar(12,10,49,47,11,c); Quad(26,41,41,56,57,40,41,26,c); break;
                case Insignia.Tech:
                    Lozenge(32,32,23,29,c); Lozenge(32,32,12,17,Shade(c,.26f));
                    Box(3,29,58,6,c); break;
                case Insignia.Target:
                    Ring(21,5,c); Box(29,3,6,18,c); Box(29,43,6,18,c);
                    Box(3,29,18,6,c); Box(43,29,18,6,c); break;
                case Insignia.Lock:
                    Box(12,8,40,29,c); Bar(21,36,21,47,6,c); Bar(43,36,43,47,6,c);
                    Chevron(32,45,13,10,6,c); break;
                case Insignia.Check:
                    Bar(8,30,26,14,8,c); Bar(23,14,57,53,8,c); break;
                case Insignia.Drop:
                    Quad(11,6,53,6,34,57,30,57,c); break;
                case Insignia.Menu:
                    for(int j=0;j<3;j++) Box(7,12+17*j,50,6,c); break;
                case Insignia.Alloy:
                    Quad(15,34,22,48,42,48,49,34,c);
                    Quad(3,14,10,29,27,29,30,14,c);
                    Quad(34,14,37,29,54,29,61,14,c); break;
                case Insignia.Hammer:
                    Bar(10,9,36,35,11,c);
                    Quad(6,45,21,58,34,58,20,42,c);
                    Quad(18,42,34,58,53,37,42,26,c);
                    Bar(42,22,57,37,7,c); break;
                case Insignia.Shield:
                    Quad(8,47,32,58,32,5,12,25,c);
                    Quad(32,58,56,47,52,25,32,5,c);
                    Quad(32,50,48,42,45,28,32,16,Shade(c,.19f)); break;
                case Insignia.Caravan:
                    Box(4,21,34,28,c);
                    Quad(42,21,42,41,50,41,61,29,c);Box(42,21,19,9,c);
                    Lozenge(16,13,7,7,c);Lozenge(49,13,7,7,c);
                    Box(11,8,10,10,c);Box(44,8,10,10,c); break;
                case Insignia.MapAdvance:
                    for(int i=0;i<2;i++)
                    {
                        int x=9+22*i;
                        Bar(x,51,x+19,32,8,c);Bar(x+19,32,x,13,8,c);
                    }
                    break;
            }
        }
    }
}
