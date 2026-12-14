using UnityEngine;
using Unity.Mathematics;

namespace Ashen
{
    public sealed partial class FrontGame
    {
        RectTransform cityViewport;
        int selectedSite;
        float cityUpgrade=-10;
        void CloseCity()
        {
            cityViewport=null;
            lens.orthographic=false;
        }
        public void ViewCity(RectTransform frame,int site)
        {
            if(!frame)
            {
                if(cityViewport){CloseCity();lens.cullingMask=0;}
                return;
            }
            if(Phase!=3||War==null)throw new System.InvalidOperationException("База доступна только в кампании.");
            if(!cityViewport)
            {
                valley.Generate(Rules.seed,0,true);
                lens.orthographic=true;
                lens.cullingMask=gameLayers;
                cityUpgrade=-10;
            }
            selectedSite=site;
            cityViewport=frame;
        }
        public void CityBuilt()
        {
            cityUpgrade=Time.unscaledTime;
            audioFx.Cue(1);
        }
        void LateUpdate()
        {
            if(!cityViewport||Phase!=3)return;
            // Project the 3D yard into the same safe-area rectangle used by the Canvas.
            var center=RectTransformUtility.WorldToScreenPoint(null,cityViewport.position);
            var right=RectTransformUtility.WorldToScreenPoint(null,cityViewport.TransformPoint(new Vector3(cityViewport.rect.width*.5f,0,0)));
            float worldPerPixel=CityLayout.Width/math.max(1f,2*(right.x-center.x));
            lens.orthographicSize=Screen.height*.5f*worldPerPixel;
            var offset=(center-new Vector2(Screen.width,Screen.height)*.5f)*worldPerPixel;
            var look=Quaternion.Euler(CityLayout.Tilt,CityLayout.Yaw,0);
            lens.transform.SetPositionAndRotation(Vector3.up*CityLayout.FocusHeight-look*new Vector3(offset.x,offset.y,57),look);
            view.DrawCity(War,selectedSite,Time.unscaledTime,Time.unscaledTime-cityUpgrade);
        }
    }

    static class CityLayout
    {
        public const float Width=36,Tilt=50,Yaw=-35,FocusHeight=1;
        public static readonly Vector2[] Parcels={
            new Vector2(0,0),new Vector2(-11.6f,0),new Vector2(11.6f,-13.5f),
            new Vector2(11.6f,0),new Vector2(-11.6f,-13.5f),new Vector2(0,-13.5f),
            new Vector2(6.1f,13.5f),new Vector2(-6.1f,13.5f)
        };
        public static readonly Quaternion Layout=Quaternion.Euler(0,Yaw,0);
        public static Vector3 World(float x,float z,float h)=>Layout*new Vector3(x,h,z);
        public static Vector2 CanvasPoint(int i)
        {
            var p=Parcels[i];
            float radians=Tilt*Mathf.Deg2Rad;
            return new Vector2(p.x,p.y*Mathf.Sin(radians)-FocusHeight*Mathf.Cos(radians))*(780/Width);
        }
    }

    internal sealed partial class FieldView
    {
        readonly Batch[] cityBatches=new Batch[7];
        static readonly int[] Works={-1,5,6,2,4,1,-1,-1};
        Batch CityMesh(int team,int i)
        {
            if(Works[i]>=0)return batches[team*14+7+Works[i]];
            int slot=1+team*3+(i==0?0:i-5);
            return cityBatches[slot]??=new Batch((team==0?"city_s":"city_o")+i,1);
        }
        static Vector3 Yard(float x,float z,float height=.16f)=>CityLayout.World(x,z,height);
        void Street(float x,float z,float endX,float endZ)
        {
            var a=Yard(x,z);var b=Yard(endX,endZ);
            var left=Vector3.Cross(Vector3.up,b-a).normalized;
            var t=left*1.08f;
            Quad(a-t,a+t,b+t,b-t,new Color32(29,40,47,196));
            var paint=new Color32(224,151,70,208);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var offset=t*sign*.87f;
                Bar(a+offset,b+offset,.048f,paint);
            }
            for(float d=0;d<(b-a).magnitude-1;d+=1.9f)
            {
                var p=a+(b-a).normalized*d;
                Bar(p,p+(b-a).normalized*.87f,.05f,paint);
            }
        }
        public void DrawCity(CampaignState city,int selected,float time,float sinceBuild)
        {
            points.Clear();tint.Clear();uv.Clear();tris.Clear();
            var pad=cityBatches[0]??=new Batch("city_pad",8);
            int team=city.team;
            Street(-24,-6.75f,24,-6.75f);Street(-24,6.75f,24,6.75f);
            Street(-5.8f,-24,-5.8f,6.75f);Street(5.8f,-24,5.8f,6.75f);Street(0,6.75f,0,25);
            for(int i=0;i<8;i++)
            {
                var xy=CityLayout.Parcels[i];
                var p=Yard(xy.x,xy.y);
                int tier=city.FacilityLevel(i);
                var hue=i==selected?cyan:colors[team];
                var facing=Quaternion.Euler(0,180,0);
                float glow=i==selected?Mathf.Clamp01(1-sinceBuild*1.75f):0;
                Disc(p,5.6f,shadow);
                pad.Add(p,CityLayout.Layout*Quaternion.Euler(0,21,0),Vector3.one,new Vector4(0,0,0,glow));
                var floor=p+Vector3.up*.40f;
                if(i==selected)
                {
                    Ring(floor,5.05f,cyan,.10f);
                    if(sinceBuild<1)Ring(floor+Vector3.up*(sinceBuild*3),4.65f,colors[team],.13f);
                }
                if(tier==0)
                {
                    Ring(floor,2.42f,new Color32(255,200,116,200),.105f);
                    continue;
                }
                float scale=(Works[i]>=0?1.17f:.88f)+.067f*(tier-1);
                CityMesh(team,i).Add(floor,facing,Vector3.one*scale,new Vector4(0,0,time*.47f,glow*.44f));
                for(int n=1;n<tier;n++)
                {
                    var extra=floor+Yard(3.05f,1.8f-1.7f*(n-1),0);
                    batches[31].Add(extra,facing,new Vector3(.33f,.55f+.12f*n,.33f),default);
                    Disc(extra+Vector3.up*2.1f,.26f,hue);
                }
            }
            // Convoys on campaign routes are not represented by these local service vehicles.
            for(int i=0;i<2;i++)
            {
                float dir=i==0?1:-1;
                var p=Yard((Mathf.Repeat(time*2.2f+11*i,46)-23)*dir,dir*6.75f,.19f);
                batches[team*14+6].Add(p,CityLayout.Layout*Quaternion.Euler(0,dir*90,0),Vector3.one*.48f,default);
            }
            if(city.Learned(CampaignState.Flagship))
                UnitBatch(team,Match.FlagshipKind).Add(Yard(0,13.5f,.22f),Quaternion.Euler(0,167,0),Vector3.one*.75f,default);
            foreach(var batch in batches)batch.Submit(actors);
            foreach(var batch in cityBatches)batch?.Submit(actors);
            foreach(var batch in flagships)batch?.Submit(actors);
            DrawDecals();
        }
    }
}
