using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    internal sealed partial class FieldView
    {
        // Street furniture is scenery. It never consumes a site or participates in picking.
        enum StreetProp { Lamp, Freight, Drums, Container }
        struct Roadside
        {
            public StreetProp kind;
            public Vector2 position;
            public Vector2 towardRoad;
            public float margin;
        }
        readonly List<Roadside> roadside=new List<Roadside>(48);
        readonly Vector2Int[] streetCenters=new Vector2Int[8];
        RectInt streetBounds;
        int streetMask=-1;
        static readonly Color32 Iron=new Color32(76,73,70,255);
        static readonly Color32 Rim=new Color32(192,165,121,255);
        static readonly Color32 Case=new Color32(187,122,64,255);
        static readonly Color32 LampGlow=new Color32(255,161,51,88);
        static readonly Color32 LampCore=new Color32(255,222,149,255);
        static readonly Color32 CastShadow=new Color32(29,17,24,103);

        void DrawStreetFurniture(CampaignState city,CityRoads roads,float time)
        {
            // Only re-evaluate clearances when the physical layout changes.
            int mask=city.BuiltMask;
            bool changed=mask!=streetMask||!streetBounds.Equals(city.CityBounds);
            for(int i=0;i<streetCenters.Length;i++)
            {
                Vector2Int center=city.CityPosition(i);
                if(center!=streetCenters[i])changed=true;
                streetCenters[i]=center;
            }
            if(changed)
            {
                streetMask=mask;
                streetBounds=city.CityBounds;
                FurnishStreets(roads);
            }
            FreightBays(city,time);
            for(int i=0;i<roadside.Count;i++)
            {
                var prop=roadside[i];
                Vector3 p=Yard(prop.position.x,prop.position.y);
                switch(prop.kind)
                {
                    case StreetProp.Lamp:
                        LampPost(p,Yard(prop.towardRoad.x,prop.towardRoad.y,0),time+i);
                        break;
                    case StreetProp.Container:
                        ContainerBox(p,Mathf.Abs(prop.towardRoad.x)>.5f);
                        break;
                    case StreetProp.Freight:
                        PackingCase(p+Yard(-.44f,0,0),Case);
                        PackingCase(p+Yard(.44f,0,0),Rim);
                        PackingCase(p+Yard(-.44f,0,.73f),Case);
                        break;
                    case StreetProp.Drums:
                        FuelDrum(p+Yard(-.31f,.15f,0));
                        FuelDrum(p+Yard(.31f,-.15f,0));
                        break;
                }
            }
        }

        void FurnishStreets(CityRoads roads)
        {
            roadside.Clear();
            // Cargo at the dispatch office can give way to an expanded industrial yard.
            PlaceProp(roads,new Vector2(-6.76f,-9.35f),Vector2.left,StreetProp.Freight,.93f);
            PlaceProp(roads,new Vector2(-6.84f,-11.44f),Vector2.left,StreetProp.Drums,.66f);
            for(int i=0;i<roads.Nodes.Count&&roadside.Count<34;i++)
            {
                Vector2 a=roads.Nodes[i],b=roads.Parents[i];
                var delta=b-a;
                float length=delta.magnitude;
                if(length<3f)continue;
                var across=new Vector2(delta.y,-delta.x)/length;
                int lamps=Mathf.Max(1,Mathf.RoundToInt(length/7));
                for(int k=0;k<lamps;k++)
                {
                    Vector2 at=a+delta*((k+.5f)/lamps);
                    Vector2 side=(i+k)%2==0?across:-across;
                    if(!PlaceProp(roads,at+side*1.77f,-side,StreetProp.Lamp,.31f))
                        PlaceProp(roads,at-side*1.77f,side,StreetProp.Lamp,.31f);
                }
                if(length<5)continue;
                var kind=i%3==0?StreetProp.Container:i%3==1?StreetProp.Drums:StreetProp.Freight;
                float margin=kind==StreetProp.Container?1.05f:kind==StreetProp.Drums?.66f:.93f;
                var center=a+delta*.35f;
                if(!PlaceProp(roads,center+across*2.5f,-across,kind,margin))
                    PlaceProp(roads,center-across*2.5f,across,kind,margin);
            }
        }

        bool PlaceProp(CityRoads roads,Vector2 p,Vector2 direction,StreetProp kind,float margin)
        {
            float clearance=margin+1.1f;
            if(p.x<streetBounds.xMin+clearance||p.x>streetBounds.xMax-clearance||
               p.y<streetBounds.yMin+clearance||p.y>streetBounds.yMax-clearance)return false;
            if(p.x>=-17.6f-margin&&p.x<=-8.2f+margin&&p.y>=-13-margin&&p.y<=-7.4f+margin)return false;
            if(p.x>=4.5f-margin&&p.x<=9.4f+margin&&p.y>=-7-margin&&p.y<=.7f+margin)return false;
            if(Mathf.Abs(p.x-2)<3.6f+margin&&p.y<streetBounds.yMin+2.75f+margin)return false;
            for(int i=0;i<streetCenters.Length;i++)
            {
                if((streetMask&(1<<i))==0)continue;
                Vector2 d=p-streetCenters[i];
                if(Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y))<4.12f+margin)return false;
            }
            for(int i=0;i<roads.Nodes.Count;i++)
            {
                var a=roads.Nodes[i];var b=roads.Parents[i];
                float r=1.33f+margin;
                if(p.x>=Mathf.Min(a.x,b.x)-r&&p.x<=Mathf.Max(a.x,b.x)+r&&
                   p.y>=Mathf.Min(a.y,b.y)-r&&p.y<=Mathf.Max(a.y,b.y)+r)return false;
            }
            foreach(var other in roadside)
            {
                float gap=kind==StreetProp.Lamp&&other.kind==kind?4.85f:other.margin+margin+.15f;
                if((p-other.position).sqrMagnitude<gap*gap)return false;
            }
            roadside.Add(new Roadside{position=p,towardRoad=direction,kind=kind,margin=margin});
            return true;
        }

        // These small, flat-shaded solids share the existing yard decal mesh and
        // material. The fixed quarter view exposes the front, east and top faces.
        static Color32 StreetShade(Color32 c,float scale)=>
            new Color32((byte)(c.r*scale),(byte)(c.g*scale),(byte)(c.b*scale),255);
        void StreetBox(Vector3 p,float width,float depth,float height,Color32 color)
        {
            var x=Yard(width*.5f,0,0);
            var z=Yard(0,depth*.5f,0);
            var up=Vector3.up*height;
            var a=p-x-z;var b=p+x-z;var c=p+x+z;var d=p-x+z;
            Quad(a,b,b+up,a+up,StreetShade(color,.76f));
            Quad(b,c,c+up,b+up,StreetShade(color,.49f));
            Quad(a+up,b+up,c+up,d+up,color);
        }

        void PackingCase(Vector3 p,Color32 color)
        {
            Disc(p,.8f,CastShadow);
            StreetBox(p,.82f,.82f,.72f,color);
            for(int s=-1;s<=1;s+=2)
                StreetBox(p+Yard(.25f*s,0,0),.075f,.85f,.737f,new Color32(233,200,142,255));
        }

        void ContainerBox(Vector3 p,bool alongZ)
        {
            var color=alongZ?new Color32(158,77,49,255):new Color32(90,119,123,255);
            Disc(p,1.42f,CastShadow);
            StreetBox(p,alongZ?1.02f:2,alongZ?2:1.02f,.91f,color);
            for(int j=-4;j<=4;j++)
            {
                Color32 trim=Mathf.Abs(j)==4?Iron:StreetShade(color,.86f);
                StreetBox(p+Yard(alongZ?0:j*.23f,alongZ?j*.23f:0,0),
                    alongZ?1.06f:.082f,alongZ?.082f:1.06f,.94f,trim);
            }
            StreetBox(p+Vector3.up*.94f,.45f,.29f,.015f,Rim);
        }

        void FuelDrum(Vector3 p)
        {
            Disc(p,.52f,CastShadow);
            var rim=p+Vector3.up*.78f;
            for(int i=0;i<8;i++)
            {
                float angle=i*(Mathf.PI/4);
                var a=Yard(.28f*Mathf.Cos(angle),.28f*Mathf.Sin(angle),0);
                var b=Yard(.28f*Mathf.Cos(angle+Mathf.PI/4),.28f*Mathf.Sin(angle+Mathf.PI/4),0);
                if(i==0||i>=5)
                {
                    Quad(p+a,p+b,rim+b,rim+a,StreetShade(Case,.56f+.13f*(7-i%4-4)));
                    for(int j=0;j<2;j++)
                    {
                        var band=p+Vector3.up*(.12f+j*.47f);
                        var top=band+Vector3.up*.08f;
                        Quad(band+a,band+b,top+b,top+a,Iron);
                    }
                }
                Quad(rim,rim+a,rim+b,rim,Rim);
            }
            Disc(rim+Yard(.1f,0,.01f),.1f,Iron);
        }

        void LampPost(Vector3 p,Vector3 direction,float time)
        {
            var cap=p+Vector3.up*2.62f;
            var end=cap+direction*.47f;
            var foot=p+direction*.71f;
            var shaft=Yard(.07f,0,0);
            var cast=Yard(1.19f,-.72f,0);
            Quad(p-shaft,p+shaft,p+shaft+cast,p-shaft+cast,CastShadow);
            Disc(p,.53f,CastShadow);
            Disc(foot,1.74f,new Color32(255,160,74,41));
            Disc(foot,.94f,new Color32(255,181,94,32));
            StreetBox(p,.43f,.43f,.41f,Iron);
            StreetBox(p+Vector3.up*.39f,.44f,.44f,.14f,Curb);
            StreetBox(p+Vector3.up*.53f,.132f,.132f,2.11f,Iron);
            Bar(cap,end,.085f,Iron);
            StreetBox(end-Vector3.up*.22f,.33f,.33f,.23f,LampCore);
            StreetBox(end,.39f,.39f,.1f,Iron);
            var lens=end-Vector3.up*.105f;
            float radius=.68f+.026f*Mathf.Sin(time*2);
            Disc(lens,radius*1.48f,LampGlow);
            Disc(lens,radius,new Color32(255,178,69,129));
            Disc(lens,.28f,LampCore);
        }

        void FreightBays(CampaignState city,float time)
        {
            Pave(Yard(-15.8f,-12.78f),Yard(-9.8f,-12.78f),.62f,RoadGutter);
            for(int i=0;i<3;i++)
            {
                float x=-15.8f+3*i;
                var truck=city.lines[i];
                bool occupied=truck.From<0||truck.path[truck.step]==0;
                var stop=Yard(x,-7.53f);
                Disc(stop,.83f,CastShadow);
                StreetBox(stop,2.38f,.29f,.28f,Iron);
                for(int k=-2;k<=2;k++)
                    StreetBox(stop+Yard(k*.44f,0,.008f),.21f,.31f,.285f,Curb);
                // A pair of running lights guides arrivals to each marked berth.
                for(int s=-1;s<=1;s+=2)
                {
                    var guide=Yard(x+1.21f*s,-13.01f,.18f);
                    var color=occupied?cyan:ochre;
                    float pulse=.38f+.13f*Mathf.Sin(time*3-i);
                    Disc(guide,pulse,new Color32(color.r,color.g,color.b,84));
                    Disc(guide,.13f,color);
                }
            }
            for(int i=0;i<4;i++)
            {
                var p=Yard(-17.3f+3*i,-7.72f,.2f);
                StreetBox(p,.23f,.23f,.73f,Iron);
                StreetBox(p+Vector3.up*.42f,.25f,.25f,.16f,Curb);
                StreetBox(p+Vector3.up*.73f,.26f,.26f,.11f,LampCore);
                Disc(p+Vector3.up*.79f,.41f,LampGlow);
            }
        }
    }
}
