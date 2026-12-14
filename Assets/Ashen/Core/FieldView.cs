using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Mathematics;

namespace Ashen
{
    // One mesh per archetype. Instance data and matrix storage are reused across all frames.
    internal sealed partial class FieldView : IDisposable
    {
        sealed class Batch
        {
            static readonly int Motion=Shader.PropertyToID("_Motion");
            public readonly Mesh mesh;
            readonly Matrix4x4[] matrices;
            readonly Vector4[] animation;
            readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
            int count;
            public Batch(string name,int cap)
            {
                matrices=new Matrix4x4[cap]; animation=new Vector4[cap];
                var asset=Resources.Load<TextAsset>("Models/"+name);
                if(!asset)throw new InvalidDataException("Missing mesh "+name);
                using var data=new BinaryReader(new MemoryStream(asset.bytes));
                int n=data.ReadInt32(),m=data.ReadInt32();
                if(n<3||m<3||data.BaseStream.Length!=8+28L*n+4L*m)throw new InvalidDataException(name);
                var v=new Vector3[n];var norms=new Vector3[n];var c=new Color32[n];
                for(int i=0;i<n;i++)
                {
                    v[i]=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                    norms[i]=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                    c[i]=new Color32(data.ReadByte(),data.ReadByte(),data.ReadByte(),data.ReadByte());
                }
                var triangles=new int[m];for(int i=0;i<m;i++)triangles[i]=data.ReadInt32();
                mesh=new Mesh{name=name,vertices=v,normals=norms,colors32=c,triangles=triangles};
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
            }
            public void Add(Vector3 pos,Quaternion orientation,Vector3 scale,Vector4 data)
            {
                matrices[count]=Matrix4x4.TRS(pos,orientation,scale);animation[count++]=data;
            }
            public void Submit(Material shared)
            {
                if(count==0)return;
                props.SetVectorArray(Motion,animation);
                var rp=new RenderParams(shared){matProps=props,shadowCastingMode=ShadowCastingMode.On,receiveShadows=false};
                Graphics.RenderMeshInstanced(rp,mesh,0,matrices,count);
                count=0;
            }
        }
        readonly Batch[] batches=new Batch[32];
        readonly Batch[] convoyMeshes=new Batch[3];
        readonly Batch[] flagships=new Batch[2];
        Batch UnitBatch(int race,int kind)
        {
            if(kind!=Match.FlagshipKind)return batches[14*race+kind];
            return flagships[race]??=new Batch(race==0?"aurora":"thunder",2);
        }
        readonly Material actors,paint;
        readonly Valley valley;
        readonly Mesh decals=new Mesh{name="Ground lines, markers and bursts"};
        readonly List<Vector3> points=new List<Vector3>(32768);
        readonly List<Color32> tint=new List<Color32>(32768);
        readonly List<Vector2> uv=new List<Vector2>(32768);
        readonly List<int> tris=new List<int>(49152);
        readonly List<Prop> props=new List<Prop>();
        readonly Color32[] colors={new Color32(255,204,92,255),new Color32(255,85,48,255)};
        readonly Color32 cyan=new Color32(95,245,241,245),shadow=new Color32(13,6,11,212);
        static readonly Vector2 Plain=new Vector2(3,0);
        struct Prop { public int index; public Vector3 pos,scale;public Quaternion rot; }
        struct Effect {public Vector3 start,end;public float life,duration;public int race,unit; public bool wreck;}
        readonly Effect[] effects=new Effect[420];
        int eCursor;
        public FieldView(Valley v,int cap)
        {
            valley=v;
            if(!SystemInfo.supportsInstancing) throw new NotSupportedException("Нужно устройство с GPU Instancing.");
            actors=Resources.Load<Material>("ForgeActors");
            if(!actors || !actors.enableInstancing)
                throw new InvalidDataException("Проверьте материал ForgeActors и настройку GPU Instancing.");
            paint=new Material(Resources.Load<Shader>("GroundInk"));
            decals.MarkDynamic();
            for(int a=0;a<2;a++) for(int k=0;k<14;k++)
            {
                string name=(a==0?"s":"o")+(k<7?k.ToString():"b"+(k-7));
                batches[a*14+k]=new Batch(name,k<7?cap+430:12);
            }
            string[] bits={"rock","ruin","ore","stack"};
            for(int k=0;k<4;k++)batches[k+28]=new Batch(bits[k],90);
            RefreshLandmarks();
        }
        public void RefreshLandmarks()
        {
            props.Clear();
            var rng=new System.Random(47);
            foreach(var r in Routes.Rocks)
            {
                float size=batches[28].mesh.bounds.size.x;
                PropAt(28,r.x,r.y,0,r.z*1.87f/size);
                PropAt(29,r.x+.4f,r.y-.3f,32,.63f);
            }
            for(int j=-1;j<=1;j+=2)
            {
                for(int i=0;i<28;i++)
                {
                    float z=-60+i*4.6f,x=j*(16+rng.Next(1,8));
                    PropAt(i%5==1?29:i%7==2?31:28,x,z,rng.Next(360),.8f+.08f*rng.Next(12));
                }
                var m=Match.MineAt(j>0?0:1);
                PropAt(30,m.x,m.y,25,1.08f);
                PropAt(30,m.x-1*j,m.y-1.4f,47,.74f);
            }
            PropAt(30,0,0,6,1.13f);
            PropAt(30,.98f,-.6f,112,.78f);
        }
        void PropAt(int k,float x,float z,float yaw,float scale)
        {
            props.Add(new Prop{index=k,pos=new Vector3(x,valley.Height(x,z)-.16f,z),rot=Quaternion.Euler(0,yaw,0),scale=Vector3.one*scale});
        }
        public Vector3 At(float2 p,float add=0)=>new Vector3(p.x,valley.Height(p.x,p.y)+add,p.y);
        public void Shot(Soldier s,float2 to,int race)
        {
            if(s.kind>=4)valley.Crater(to.x,to.y,s.kind==5?2.8f:1.8f);
            float length=s.kind>=3?.26f:.14f;
            effects[eCursor++%effects.Length]=new Effect{start=At(s.pos,s.kind==5||s.kind==Match.FlagshipKind?3.1f:1.3f),end=At(to,1),race=race,unit=s.kind,life=length,duration=length};
        }
        public void Loss(float2 pos,int kind,int race)
        {
            float t=kind>=3?6:.62f;
            effects[eCursor++%effects.Length]=new Effect{start=At(pos),race=race,unit=kind,life=t,duration=t,wreck=true};
        }
        public void Reset()=>Array.Clear(effects,0,effects.Length);

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color,bool blur=false)
        {
            int i=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            for(int j=0;j<4;j++)tint.Add(color);
            if(blur){uv.Add(new Vector2(-1,-1));uv.Add(new Vector2(1,-1));uv.Add(new Vector2(1,1));uv.Add(new Vector2(-1,1));}
            else for(int j=0;j<4;j++)uv.Add(Plain);
            tris.Add(i);tris.Add(i+1);tris.Add(i+2);tris.Add(i);tris.Add(i+2);tris.Add(i+3);
        }
        void Disc(Vector3 p,float r,Color32 c)
        {
            var u=Vector3.right*r;var v=Vector3.forward*r;
            Quad(p-u-v,p+u-v,p+u+v,p-u+v,c,true);
        }
        void Bar(Vector3 a,Vector3 b,float w,Color32 col)
        {
            var r=Vector3.Cross(b-a,new Vector3(-.53f,.82f,.53f)).normalized*w;
            Quad(a-r,a+r,b+r,b-r,col);
        }
        void Ring(Vector3 p,float r,Color32 c,float thickness,float ratio=1)
        {
            int n=(int)math.ceil(48*ratio);
            for(int j=0;j<n;j++)
            {
                float t=j*Mathf.PI/24;
                var a=new Vector3(Mathf.Cos(t),0,Mathf.Sin(t));
                var b=new Vector3(Mathf.Cos(t+Mathf.PI/24),0,Mathf.Sin(t+Mathf.PI/24));
                Quad(p+a*r,p+a*(r+thickness),p+b*(r+thickness),p+b*r,c);
            }
        }
        void Pad(Vector3 p,int side,bool empty,bool selected)
        {
            if(!empty&&!selected)return;
            var c=selected?cyan:new Color32(240,210,142,202);
            if(side==1)c=new Color32(190,123,91,160);
            p.y+=.11f;
            float w=selected?2.6f:2.23f;
            for(int i=-1;i<=1;i+=2) for(int j=-1;j<=1;j+=2)
            {
                var a=p+new Vector3(w*i,0,w*j);
                Bar(a,a-Vector3.right*i*1.23f,.092f,c);Bar(a,a-Vector3.forward*j*1.23f,.092f,c);
            }
            if(empty&&side==0)
            {
                Bar(p-.66f*Vector3.right,p+.66f*Vector3.right,.13f,c);
                Bar(p-.66f*Vector3.forward,p+.66f*Vector3.forward,.13f,c);
            }
        }
        public void Draw(Match match,int selection,float blend,float tick,float elapsed,bool intro)
        {
            points.Clear();tint.Clear();uv.Clear();tris.Clear();
            foreach(var prop in props)batches[prop.index].Add(prop.pos,prop.rot,prop.scale,default);
            if(match.Escorting)DrawConvoy(match,tick);
            else DrawBases(match,selection,tick);
            DrawActors(match,blend,tick,elapsed,intro);
        }
        void DrawConvoy(Match match,float tick)
        {
            var truck=match.sides[0].Slots[0];
            int id=match.TruckModel;
            var batch=convoyMeshes[id]??=new Batch("convoy"+id,1);
            var p=At(truck.Pos);
            bool shield=match.ShieldSeconds>0;
            bool repair=match.RepairSeconds>0;
            var hue=repair?new Color32(91,243,141,255):shield?cyan:truck.Health<.33f?colors[1]:colors[0];
            Disc(p+Vector3.up*.11f,3.5f,shadow);
            Ring(p+Vector3.up*.18f,3.2f,new Color32(25,36,45,255),.23f);
            Ring(p+Vector3.up*.21f,3.2f,hue,.21f,truck.Health);
            if(shield||repair)
            {
                Ring(p+Vector3.up*.27f,3.7f+.12f*Mathf.Sin(tick*6),hue,.09f);
                Ring(p+Vector3.up*(.3f+Mathf.Repeat(tick,1)*1.8f),3.6f,cyan,.04f);
            }
            if(truck.Health<=0)p.y-=.3f;
            batch.Add(p,Quaternion.identity,Vector3.one,new Vector4(0,0,tick,repair?.42f:0));
            batch.Submit(actors);
        }
        void DrawBases(Match match,int selection,float tick)
        {
            var center=At(float2.zero,.14f);
            Ring(center,match.rules.captureRadius,new Color32(255,231,171,125),.085f);
            Ring(center,match.rules.captureRadius-.18f,colors[match.Capture>0?match.sides[0].Race:match.sides[1].Race],.17f,Mathf.Abs(match.Capture));
            for(int a=0;a<2;a++)
            {
                var f=match.sides[a];var rot=Quaternion.Euler(0,180*a,0);
                for(int j=0;j<9;j++)
                {
                    var b=f.Slots[j];var p=At(b.Pos);
                    Pad(p,a,b.Kind<0,a==0&&selection==j);
                    if(b.Kind<0)continue;
                    float q=1+.07f*(b.Level-1);
                    float height=b.Busy?math.lerp(.07f,1,b.Progress):1;
                    if(b.Health<=0)height=.15f;
                    Disc(p+Vector3.up*.12f,j==0?4.9f:3.35f,shadow);
                    batches[f.Race*14+7+b.Kind].Add(p,rot,new Vector3(q,q*height,q),new Vector4(0,0,tick*.5f,b.Busy?.23f:0));
                    if(b.Busy||b.Health<.995f)
                        Ring(p+Vector3.up*.18f,j==0?3.6f:2.53f,b.Busy?cyan:colors[1],.18f,b.Busy?b.Progress:b.Health);
                    for(int l=1;l<b.Level;l++)
                        batches[31].Add(p+rot*new Vector3(l==1?-1.6f:1.6f,0,-1.55f),rot,new Vector3(.35f,.74f,.35f),default);
                }
                for(int j=0;j<10;j++)
                {
                    var c=match.trucks[a*10+j];if(!c.visible)continue;
                    var p=At(c.pos);
                    var d=c.destination-c.origin;
                    var angle=math.degrees(math.atan2(d.x,d.y))+(c.state==2?180:0);
                    batches[f.Race*14+6].Add(p,Quaternion.Euler(0,angle,0),Vector3.one*.78f,new Vector4(0,0,tick*2,c.loading*.18f));
                    Disc(p+Vector3.up*.11f,1.45f,shadow);
                }
            }
        }
        void DrawActors(Match match,float blend,float tick,float elapsed,bool intro)
        {
            if(intro)Showcase(tick);
            else for(int i=0;i<match.army.Length;i++)
            {
                var s=match.army[i];if(s.hp<=0)continue;
                int race=match.sides[s.side].Race;
                var pos=At(math.lerp(s.prev,s.pos,blend));
                float stride=s.kind<3?1:s.kind==5?.47f:0;
                float angle=math.degrees(math.atan2(s.aim.x,s.aim.y));
                float flash=math.saturate((s.reload-s.delay+.14f)*5);
                UnitBatch(race,s.kind).Add(pos,Quaternion.Euler(0,angle,0),Vector3.one,
                    new Vector4(stride*math.saturate(s.pace/2),tick*(s.kind==5?4:10)+s.id,tick*.84f,flash));
                Disc(pos+Vector3.up*.12f,s.radius*1.65f+.3f,shadow);
                if(s.kind==Match.FlagshipKind)Ring(pos+Vector3.up*.18f,2.65f,cyan,.145f,s.hp/s.maxHp);
            }
            for(int i=0;i<effects.Length;i++)
            {
                ref var e=ref effects[i]; if(e.life<=0)continue;
                float age=e.duration-e.life;e.life-=elapsed;
                if(!e.wreck)
                {
                    float t=age/e.duration;
                    var a=Vector3.Lerp(e.start,e.end,math.max(0,t*1.6f-.5f));var b=Vector3.Lerp(e.start,e.end,t*1.6f+.14f);
                    Bar(a,b,e.unit>=3?.079f:.042f,e.race==0?new Color32(119,246,255,235):colors[0]);
                    Disc(t<.4f?e.start:e.end,.58f,new Color32(255,205,76,216));
                }
                else
                {
                    if(e.unit>=3&&e.unit<=5||e.unit==Match.FlagshipKind)
                        UnitBatch(e.race,e.unit).Add(e.start-Vector3.up*.24f,Quaternion.Euler(13,i*97,39),
                            Vector3.one*math.saturate(e.life),default);
                    float size=e.unit>=3?1.4f:.59f;
                    if(age<.45f)Ring(e.start+Vector3.up*.18f,age*size*4,new Color32(255,153,52,(byte)(210-age*440)),size*.22f);
                    for(int n=0;n<3;n++)
                    {
                        float h=age%1.18f;
                        Vector3 p=e.start+new Vector3(h*.7f+.23f*n,h*size*2+n*.37f,.3f*Mathf.Sin(i*n+h));
                        Disc(p,size*(.55f+h),age<.18f?new Color32(255,180,50,232):new Color32(46,39,42,(byte)(135*(1-h*.74f))));
                    }
                }
            }
            foreach(var batch in batches)batch.Submit(actors);
            foreach(var batch in flagships)batch?.Submit(actors);
            DrawDecals();
        }
        void DrawDecals()
        {
            decals.Clear();decals.SetVertices(points);decals.SetColors(tint);decals.SetUVs(0,uv);decals.SetTriangles(tris,0);
            Graphics.DrawMesh(decals,Matrix4x4.identity,paint,0);
        }
        void Showcase(float tick)
        {
            // The two champions and their patrols frame the mineral seam on the title screen.
            for(int r=0;r<2;r++)
            {
                int sign=r==0?-1:1;
                float aspect=(float)Screen.width/math.max(1,Screen.height);
                float spread=math.clamp(3.1f*math.sqrt(aspect/.56f),2.8f,8.8f);
                if(aspect>1.35f)spread+=2.1f;
                for(int j=0;j<7;j++)
                {
                    int k=j==0?5:j==1?4:(j-1)%3;
                    float across=sign*(j==0?spread:j==1?spread+1.8f:j==2?1.45f:2.9f+1.33f*(j-3));
                    float away=j==0?0:j==1?4.3f:j==2?3.5f:-2.6f-.4f*(j%2);
                    var p=At(new float2(across-away,across+away)*.7071068f);
                    float yaw=r==0?96:174;
                    batches[r*14+k].Add(p,Quaternion.Euler(0,yaw,0),Vector3.one,new Vector4(.08f,tick*2+j,tick*.65f,0));
                    Disc(p+Vector3.up*.13f,k>=3?2:1,shadow);
                }
            }
        }
        public void Dispose()
        {
            foreach(var b in batches) if(b!=null)UnityEngine.Object.Destroy(b.mesh);
            foreach(var b in convoyMeshes) if(b!=null)UnityEngine.Object.Destroy(b.mesh);
            foreach(var b in flagships) if(b!=null)UnityEngine.Object.Destroy(b.mesh);
            foreach(var b in cityBatches) if(b!=null)UnityEngine.Object.Destroy(b.mesh);
            UnityEngine.Object.Destroy(paint);UnityEngine.Object.Destroy(decals);
        }
    }
}
