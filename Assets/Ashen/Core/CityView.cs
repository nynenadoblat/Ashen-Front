using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Ashen
{
    public sealed partial class FrontGame
    {
        RectTransform cityViewport;
        int selectedSite=-1;
        float cityUpgrade,cityArrival,cityDistance,cityTargetDistance,cityZoomLimit;
        Vector2? cityZoomPixel;
        bool cityAll,cityZoomLocked;
        UniversalAdditionalCameraData portCamera;
        AntialiasingMode previousAA;
        bool previousPost;
        float previousFogStart,previousFogEnd;
        Vector3 cityFocus,cityGoal;
        Vector2 cityAnchor,cityLast,cityOffset;
        float cityPinch;
        bool cityPress,cityMoved,cityFirst,dragGhost;
        RectInt cityArea;
        Vector2Int dragAnchor;
        readonly CityRoads builtRoads=new CityRoads();
        readonly Vector2Int[] builtSites=new Vector2Int[8];

        void CloseCity(bool catalog=false)
        {
            if(cityViewport && portCamera)
            {
                portCamera.antialiasing=previousAA;
                portCamera.renderPostProcessing=previousPost;
                RenderSettings.fogStartDistance=previousFogStart;
                RenderSettings.fogEndDistance=previousFogEnd;
            }
            cityViewport=null;
            selectedSite=-1;
            cityPress=false;
            cityPinch=0;
            cityZoomPixel=null;
            // The building catalog temporarily hides the yard. Keep the world-space
            // distance, since the available viewport changes when the plan opens.
            cityZoomLocked=catalog && cityTargetDistance>0;
            if(!catalog)cityTargetDistance=0;
        }

        public void ViewCity(RectTransform frame,int site,bool catalog=false)
        {
            if(!frame)
            {
                if(cityViewport)lens.cullingMask=0;
                CloseCity(catalog);
                return;
            }
            if(Phase!=3||War==null)throw new System.InvalidOperationException("База доступна только в кампании.");
            var area=hud.Blueprint.Bounds(War);
            if(!cityViewport)
            {
                portCamera=lens.GetUniversalAdditionalCameraData();
                previousAA=portCamera.antialiasing;
                previousPost=portCamera.renderPostProcessing;
                previousFogStart=RenderSettings.fogStartDistance;
                previousFogEnd=RenderSettings.fogEndDistance;
                if(previousAA==AntialiasingMode.None)
                {
                    portCamera.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
                    portCamera.renderPostProcessing=true;
                }
            }
            if(!cityViewport||!cityArea.Equals(area))
            {
                cityArea=area;
                var region=CampaignState.Map[War.BaseRegion];
                valley.GenerateCity(Rules.seed+region.Seed,area,region.Biome);
                lens.cullingMask=gameLayers;
                cityUpgrade=-10;
                cityArrival=Time.unscaledTime;
                cityFirst=true;
                if(!cityZoomLocked)CityOverview();
            }
            for(int i=0;i<builtSites.Length;i++)builtSites[i]=War.CityPosition(i);
            if(!builtRoads.Plan(cityArea,builtSites,War.BuiltMask))
                throw new System.InvalidOperationException("Нет проезда к зданиям Причала.");
            cityViewport=frame;
            if(site>=0&&selectedSite!=site)FocusSite(site);
            selectedSite=site;
        }

        public void CityOverview()
        {
            cityZoomLocked=false;
            cityZoomPixel=null;
            cityAll=hud.Blueprint.Active;
            cityGoal=cityAll?new Vector3(cityArea.center.x,1.3f,cityArea.center.y):
                new Vector3(cityArea.center.x-2.3f,1.3f,cityArea.center.y-3.3f);
        }

        internal void ReturnToYard()
        {
            if(!cityZoomLocked)CityOverview();
        }

        internal void FrameBlueprint(Vector2Int point)
        {
            cityZoomPixel=null;
            cityAll=false;
            cityZoomLocked=cityTargetDistance>0;
            cityGoal=CityLayout.Site(point)+Vector3.up*1.6f;
        }

        public void FramePerimeter()
        {
            if(cityAll){CityOverview();return;}
            cityZoomLocked=false;
            cityZoomPixel=null;
            cityAll=true;
            cityGoal=new Vector3(cityArea.center.x,1.3f,cityArea.center.y);
        }

        public void CityZoom(float factor,Vector2? pixel=null)
        {
            if(cityTargetDistance<=0)return;
            cityZoomLocked=true;
            cityTargetDistance=Mathf.Clamp(cityTargetDistance*factor,14,cityZoomLimit);
            cityZoomPixel=pixel;
        }

        internal float CityDirection(Vector2Int step)
        {
            var axis=Quaternion.Inverse(rotation)*new Vector3(step.x,0,step.y);
            return Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg;
        }

        void FocusSite(int site)
        {
            cityZoomPixel=null;
            cityAll=false;
            cityGoal=CityLayout.Site(War.CityPosition(site))+Vector3.up*(site==0?2.6f:1.6f);
        }

        public Vector3 CityGroundScreen(Vector2Int cell)=>lens.WorldToScreenPoint(CityLayout.Site(cell));
        public Vector3 CitySiteScreen(int i)=>lens.WorldToScreenPoint(CityLayout.Site(War.CityPosition(i))+CityLayout.World(2,-3.5f,.2f));

        public void CityBuilt()
        {
            cityUpgrade=Time.unscaledTime;
            audioFx.Cue(1);
        }

        Vector3 CityGround(Vector2 point)
        {
            Ray ray=lens.ScreenPointToRay(point);
            return ray.GetPoint((CityLayout.GroundHeight-ray.origin.y)/Mathf.Min(-.01f,ray.direction.y));
        }

        Vector2Int PointerCell(Vector2 point)
        {
            var p=CityGround(point);
            return new Vector2Int(Mathf.RoundToInt(p.x),Mathf.RoundToInt(p.z));
        }

        void CityPointer(Vector2 screen,bool down,bool held,bool up)
        {
            if(down)
            {
                cityPress=!OverUI(screen);
                if(cityPress)cityZoomPixel=null;
                cityLast=cityAnchor=screen;
                cityMoved=false;
                dragAnchor=PointerCell(screen);
                var delta=dragAnchor-hud.Blueprint.Point;
                dragGhost=hud.Blueprint.Placing && (Mathf.Abs(delta.x)<=4 && Mathf.Abs(delta.y)<=4 ||
                    hud.Blueprint.Error==null && view.PickCity(lens.ScreenPointToRay(screen))==hud.Blueprint.Item);
            }
            if(!cityPress)return;
            if((screen-cityAnchor).magnitude>Mathf.Max(7,Mathf.Min(Screen.width,Screen.height)*.014f))cityMoved=true;
            if(held&&cityMoved)
            {
                if(dragGhost)
                {
                    var cell=PointerCell(screen);
                    if(!OverUI(screen) && cell!=dragAnchor)
                    {
                        hud.MoveBlueprint(hud.Blueprint.Point+cell-dragAnchor);
                        dragAnchor=cell;
                    }
                    return;
                }
                // The same ground point follows the finger regardless of zoom and camera tilt.
                cityGoal=cityFocus+CityGround(cityLast)-CityGround(screen);
                cityGoal.x=Mathf.Clamp(cityGoal.x,cityArea.xMin,cityArea.xMax);
                cityGoal.z=Mathf.Clamp(cityGoal.z,cityArea.yMin,cityArea.yMax);
                cityFocus=cityGoal;
                cityLast=screen;
            }
            if(!up)return;
            cityPress=false;
            if(cityMoved||OverUI(screen))return;
            if(hud.Blueprint.Placing){hud.MoveBlueprint(PointerCell(screen));return;}
            if(hud.Blueprint.Expanding)return;
            int hit=view.PickCity(lens.ScreenPointToRay(screen));
            if(hit==CityLayout.Squad)hud.OpenCitySquad();
            else if(hit>=CityLayout.Trucks)hud.PickCityTruck(hit-CityLayout.Trucks);
            else
            {
                if(hit>=0)FocusSite(hit);
                hud.PickCitySite(hit);
            }
        }

        void ReadCityInput()
        {
            var ts=Touchscreen.current;
            if(!hud.CityInput||cityFirst)
            {
                cityPress=false;
                cityPinch=0;
                return;
            }
            if(ts!=null&&ts.touches.Count>=2&&ts.touches[0].press.isPressed&&ts.touches[1].press.isPressed)
            {
                var a=ts.touches[0].position.ReadValue();
                var b=ts.touches[1].position.ReadValue();
                cityPress=false;
                if(cityPinch==0&&(OverUI(a)||OverUI(b)))cityPinch=-1;
                if(cityPinch<0)return;
                float span=Vector2.Distance(a,b);
                if(cityPinch>1&&span>1)CityZoom(cityPinch/span,(a+b)*.5f);
                cityPinch=span;
                return;
            }
            cityPinch=0;
            if(ts!=null&&(ts.primaryTouch.press.isPressed||ts.primaryTouch.press.wasReleasedThisFrame))
            {
                var touch=ts.primaryTouch;
                CityPointer(touch.position.ReadValue(),touch.press.wasPressedThisFrame,touch.press.isPressed,touch.press.wasReleasedThisFrame);
            }
            else if(Mouse.current!=null)
            {
                var m=Mouse.current;
                var p=m.position.ReadValue();
                var key=m.leftButton;
                float scroll=m.scroll.ReadValue().y;
                if(scroll!=0&&!OverUI(p))CityZoom(scroll>0?.85f:1/.85f,p);
                CityPointer(p,key.wasPressedThisFrame,key.isPressed,key.wasReleasedThisFrame);
            }
        }

        float PerimeterDistance(Vector2 size,Vector2 offset,float focal)
        {
            var inverse=Quaternion.Inverse(rotation);
            float distance=0;
            // Fit the near and far corners between the HUD edges, including the wall tops.
            for(int i=0;i<8;i++)
            {
                var p=inverse*new Vector3((cityArea.width*.5f+2)*((i&1)==0?-1:1),
                    (i&2)==0?-1.3f:3.7f,(cityArea.height*.5f+2)*((i&4)==0?-1:1));
                // Projected displacement from the viewport centre is (f*x - offset*z)/(distance+z).
                float x=Mathf.Abs(focal*p.x-offset.x*p.z)*2/size.x;
                float y=Mathf.Abs(focal*p.y-offset.y*p.z)*2/size.y;
                distance=Mathf.Max(distance,Mathf.Max(x,y)-p.z);
            }
            return distance;
        }

        void LateUpdate()
        {
            if(!cityViewport||Phase!=3)return;
            ReadCityInput();
            if(!cityViewport||Phase!=3)return;
            // Frame only the free portion of the screen. The world continues under the HUD.
            var rect=cityViewport.rect;
            Vector2 min=RectTransformUtility.WorldToScreenPoint(null,cityViewport.TransformPoint(rect.min));
            Vector2 max=RectTransformUtility.WorldToScreenPoint(null,cityViewport.TransformPoint(rect.max));
            Vector2 size=Vector2.Max(max-min,Vector2.one);
            float step=cityFirst?1:1-Mathf.Exp(-10*Time.unscaledDeltaTime);
            float focal=Screen.height*.5f/Mathf.Tan(lens.fieldOfView*.5f*Mathf.Deg2Rad);
            var offset=(max+min-new Vector2(Screen.width,Screen.height))*.5f;
            float growth=(cityArea.width-38)+(cityArea.height-38);
            float distance=cityAll?PerimeterDistance(size,offset,focal):
                focal*Mathf.Max((47+growth*.55f)/size.x,(36+growth*.45f)/size.y);
            cityZoomLimit=Mathf.Min(lens.farClipPlane-60,distance*(cityAll?1.2f:1.6f));
            if(!cityZoomLocked)
            {
                if(selectedSite>=0)distance*=Mathf.Min(.51f,22f/Mathf.Max(cityArea.width,cityArea.height));
                cityTargetDistance=Mathf.Clamp(distance,14,lens.farClipPlane-60);
            }
            cityDistance=Mathf.Lerp(cityDistance,cityTargetDistance,step);
            // The battle fog is measured from the camera. Keep it behind the walls at full zoom-out.
            float fogShift=Mathf.Max(0,cityDistance+35-previousFogStart);
            RenderSettings.fogEndDistance=previousFogEnd+fogShift;
            RenderSettings.fogStartDistance=previousFogStart+fogShift;
            cityOffset=Vector2.Lerp(cityOffset,offset,step);
            cityFocus=Vector3.Lerp(cityFocus,cityGoal,step);
            cityFirst=false;
            var anchor=cityZoomPixel.HasValue?CityGround(cityZoomPixel.Value):default;
            var ray=new Vector3(cityOffset.x/focal,cityOffset.y/focal,1);
            lens.transform.SetPositionAndRotation(cityFocus-rotation*ray*cityDistance,rotation);
            if(cityZoomPixel.HasValue)
            {
                var shift=anchor-CityGround(cityZoomPixel.Value);
                shift.x=Mathf.Clamp(cityFocus.x+shift.x,cityArea.xMin,cityArea.xMax)-cityFocus.x;
                shift.z=Mathf.Clamp(cityFocus.z+shift.z,cityArea.yMin,cityArea.yMax)-cityFocus.z;
                shift.y=0;
                cityGoal+=shift;
                cityFocus+=shift;
                lens.transform.position+=shift;
                if(Mathf.Abs(cityDistance-cityTargetDistance)<.001f)cityZoomPixel=null;
            }
            float now=Time.unscaledTime;
            view.DrawCity(War,selectedSite,now,now-cityUpgrade,now-cityArrival,builtRoads,hud.Blueprint);
        }
    }

    static class CityLayout
    {
        public const int Trucks=8,Squad=11;
        public const float GroundHeight=.16f;
        public static readonly Quaternion Layout=Quaternion.identity;
        public static Vector3 World(float x,float z,float h)=>new Vector3(x,h,z);
        public static Vector3 Site(Vector2Int p)=>World(p.x,p.y,GroundHeight);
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

        // GPU-instanced actors do not have GameObjects or colliders. Keep their oriented
        // bounds from the displayed frame and resolve the closest object on pointer-up.
        struct CityTarget
        {
            public int id;
            public Bounds box;
            public Matrix4x4 inverse;
        }
        readonly CityTarget[] cityTargets=new CityTarget[64];
        int cityCount;
        void Target(int id,Vector3 p,Quaternion q,Bounds box)
        {
            cityTargets[cityCount++]=new CityTarget{id=id,box=box,inverse=Matrix4x4.TRS(p,q,Vector3.one).inverse};
        }
        void Actor(int id,Batch batch,Vector3 p,Quaternion q,float scale,Vector4 animation)
        {
            batch.Add(p,q,Vector3.one*scale,animation);
            var b=batch.mesh.bounds;
            Target(id,p,q,new Bounds(b.center*scale,b.size*scale));
        }
        public int PickCity(Ray ray)
        {
            float nearest=float.PositiveInfinity;
            int best=-1;
            for(int i=0;i<cityCount;i++)
            {
                ref var t=ref cityTargets[i];
                var local=new Ray(t.inverse.MultiplyPoint3x4(ray.origin),t.inverse.MultiplyVector(ray.direction));
                if(t.box.IntersectRay(local,out float distance)&&distance<nearest)
                {
                    nearest=distance;
                    best=t.id;
                }
            }
            return best;
        }

        static Vector3 Yard(float x,float z,float height=.16f)=>CityLayout.World(x,z,height);
        static Quaternion Facing(float yaw)=>CityLayout.Layout*Quaternion.Euler(0,yaw,0);
        static readonly Color32 ochre=new Color32(230,164,79,207),steel=new Color32(62,77,87,246);
        void Pennant(Vector3 p,int team,float time,float height)
        {
            // Wind ripples along a cloth strip beneath a brass finial.
            var pole=p+Vector3.up*height;
            Bar(p,pole,.074f,steel);
            Bar(pole,pole+Vector3.up*.24f,.11f,ochre);
            var cloth=team==0?new Color32(155,29,58,255):new Color32(216,65,28,255);
            var trim=team==0?colors[0]:new Color32(30,35,38,255);
            var a=pole-Vector3.up*.13f;
            for(int k=1;k<=7;k++)
            {
                float s=k/7f;
                float wind=Mathf.Sin(time*4.5f+p.z-s*5.4f);
                var b=pole+Yard(1.78f*s,wind*s*.28f,-.13f+s*(wind*.11f-.22f));
                var bottom=b-Vector3.up*(k==7?.69f:.98f);
                Quad(a,b,bottom,a-Vector3.up*.98f,k==2?trim:cloth);
                Bar(a,b,.042f,trim);
                a=b;
            }
        }

        void Entrance(int team,float time,int gate)
        {
            for(int j=0;j<7;j++)
            {
                float x=.72f+.36f*j;
                Bar(Yard(x,gate+.3f),Yard(x+.32f,gate+1.1f),.092f,ochre);
            }
            for(int i=0;i<2;i++)
            {
                var p=Yard(i==0?-1.25f:5.25f,gate-1,3.1f);
                Pennant(p,team,time,2.7f);
                var lamp=p+Yard(0,-.6f,.04f);
                Disc(lamp,.52f,new Color32(255,147,62,154));
                Disc(lamp,.21f,new Color32(255,238,149,255));
            }
        }

        void Berths(CampaignState city,float time,float age,CityRoads roads)
        {
            // Each bay belongs to a specific convoy. A truck away from home leaves
            // a vacant marked berth, still selectable to inspect its route.
            for(int i=0;i<city.lines.Length;i++)
            {
                var c=city.lines[i];
                var p=Yard(-15.8f+3*i,-10.2f,.2f);
                var id=CityLayout.Trucks+i;
                var x=Yard(1.42f,0,0);
                var z=Yard(0,2.55f,0);
                Quad(p-x-z,p+x-z,p+x+z,p-x+z,new Color32(33,43,50,204));
                Bar(p-x-z,p-x+z,.06f,ochre);
                Bar(p+x-z,p+x+z,.06f,ochre);
                Bar(p-x+z,p+x+z,.07f,ochre);
                if(!city.CaravansUnlocked)continue;
                Target(id,p,CityLayout.Layout,new Bounds(Vector3.zero,new Vector3(2.9f,.4f,5.1f)));
                bool home=c.From<0?city.BaseRegion==0:c.path[c.step]==city.BaseRegion;
                for(int k=0;k<=i;k++)
                {
                    float dx=(k-i*.5f)*.46f;
                    Bar(p+Yard(dx,-2.46f,.01f),p+Yard(dx,-1.95f,.01f),.115f,home?cyan:ochre);
                }
                if(!home)continue;
                // The transfer was already settled on the map. This only shows the
                // final approach, and neither moves the cargo nor advances a turn.
                var heading=CityLayout.Layout;
                if(c.To==city.BaseRegion&&c.delivered>0)
                {
                    float travel=age*5.5f-i*6.7f;
                    if(travel<12f-EntryLength)continue;
                    var pos=Arrival(roads,i,p,travel);
                    var aim=Arrival(roads,i,p,travel+.65f)-Arrival(roads,i,p,travel-.65f);
                    if(aim.sqrMagnitude>.001f)heading=Quaternion.LookRotation(aim);
                    p=pos;
                }
                var truck=convoyMeshes[i]??=new Batch("convoy"+i,1);
                Disc(p,2,shadow);
                Actor(id,truck,p,heading,.73f,new Vector4(0,0,time,0));
                truck.Submit(actors);
            }
            if(city.FacilityLevel(7)>0)
            {
                var store=CityLayout.Site(city.CityPosition(7));
                int piles=Mathf.Min(4,(city.ore[0]+49)/50);
                for(int i=0;i<piles;i++)
                    batches[30].Add(store+Yard(-2.2f+1.38f*i,-3.1f,.34f),Facing(13+83*i),Vector3.one*.36f,default);
            }
        }

        void Muster(CampaignState city,float time,CityRoads roads,bool preview)
        {
            int team=city.team;
            var yard=Yard(6.8f,-3);
            var x=Yard(1.98f,0,0);
            var z=Yard(0,3.45f,0);
            Quad(yard-x-z,yard+x-z,yard+x+z,yard-x+z,new Color32(31,47,56,144));
            Bar(yard-x-z,yard-x+z,.072f,ochre);
            Bar(yard+x-z,yard+x+z,.072f,ochre);
            Target(CityLayout.Squad,yard,CityLayout.Layout,new Bounds(Vector3.up*.7f,new Vector3(4,1.4f,6.8f)));
            for(int row=0;row<3;row++)
            {
                int group=row==2?1:0;
                float power=city.Gear(group,0)+city.Gear(group,1);
                float scale=(team==0?.77f:.69f)+.04f*power;
                for(int k=0;k<3;k++)
                {
                    float pulse=Mathf.Sin(time*1.85f+.8f*k+2.2f*row);
                    var p=yard+Yard((k-1)*1.25f,2.02f-row*1.35f,.03f);
                    Disc(p,.85f,shadow);
                    Actor(CityLayout.Squad,UnitBatch(team,row),p,Facing(191+4*pulse),scale,
                        new Vector4(.038f,time*2+row+k,0,0));
                }
            }
            int chassis=city.Gear(2,0)+city.Gear(2,1);
            var tank=yard+Yard(.3f,-3.28f,.035f);
            Disc(tank,1.65f,shadow);
            Actor(CityLayout.Squad,UnitBatch(team,3),tank,Facing(192),.74f+.045f*chassis,
                new Vector4(0,0,.25f*Mathf.Sin(time*.8f),0));
            if(preview)return;
            for(int i=0;i<2;i++)
            {
                float d=time*1.45f+i*1.48f;
                var p=Patrol(roads,d);
                var delta=Patrol(roads,d+.1f)-p;
                var heading=delta.sqrMagnitude>.00001f?Quaternion.LookRotation(delta):Quaternion.identity;
                Disc(p,.74f,shadow);
                Actor(CityLayout.Squad,UnitBatch(team,0),p,heading,.64f,new Vector4(.78f,time*8+i,0,0));
            }
            if(city.Learned(CampaignState.Flagship))
            {
                var p=CityLayout.Site(city.CityPosition(6))+Vector3.up*3.8f;
                Actor(CityLayout.Squad,UnitBatch(team,Match.FlagshipKind),p,Facing(205),.65f,default);
            }
        }

        void District(CampaignState city,int i,bool chosen,float time,float sinceBuild,CityDraft draft)
        {
            bool ghost=draft.Item==i;
            int team=city.team;
            int tier=city.FacilityLevel(i);
            if(ghost && draft.Error!=null)ghost=false;
            if(!ghost && tier==0)return;
            var p=CityLayout.Site(ghost?draft.Point:city.CityPosition(i));
            float radius=3.8f;
            // Directional contact shadow on the yard, also visible at low URP shadow quality.
            var fall=Yard(1.96f,-.49f,.015f);
            Disc(p+fall*(i==0?1.95f:1.52f),radius+1.44f,new Color32(26,12,23,195));
            Disc(p,radius+1.4f,shadow);
            Target(i,p,CityLayout.Layout,new Bounds(Vector3.up*.25f,new Vector3(8,.6f,8)));
            var floor=p+Vector3.up*.38f;
            if(chosen)
            {
                Ring(floor,radius+.11f,cyan,.12f);
                if(sinceBuild<1)Ring(floor+Vector3.up*(sinceBuild*3),radius,colors[team],.13f);
            }
            float glow=ghost?.27f:chosen?Mathf.Clamp01(1-sinceBuild*1.75f):0;
            var pad=cityBatches[0]??=new Batch("city_pad",8);
            pad.Add(p,Facing(0),new Vector3(.98f,1,.98f),new Vector4(0,0,0,glow));
            float scale=(Works[i]>=0?1.38f:i==0?1.02f:.95f)+.04f*Mathf.Max(0,tier-1);
            var facing=Facing(i==3||i==6||i==7?90:180);
            Actor(i,CityMesh(team,i),floor,facing,scale,new Vector4(0,0,time*.47f,glow*.44f));
            if(i==0)
            {
                Pennant(floor+Yard(-2.9f,-3.28f,0),team,time,4.45f);
                Pennant(floor+Yard(2.9f,-3.28f,0),team,time,4.45f);
            }
            for(int n=1;n<tier;n++)
            {
                var extra=floor+Yard(radius-.7f,1.8f-1.7f*(n-1),0);
                batches[31].Add(extra,facing,new Vector3(.33f,.55f+.12f*n,.33f),default);
                Disc(extra+Vector3.up*2.1f,.26f,chosen?cyan:colors[team]);
            }
            if(i==2)
            {
                var vent=floor+Yard(-2.7f,1.8f,0);
                batches[31].Add(vent,facing,Vector3.one*.82f,default);
                for(int j=0;j<6;j++)
                {
                    float t=Mathf.Repeat(time*.33f+j/6f,1);
                    var smoke=vent+Yard(2*t,.42f*Mathf.Sin(5*t+time),3.77f+3.1f*t);
                    Disc(smoke,.44f+t*.94f,new Color32(44,41,44,(byte)(139*(1-t))));
                }
            }
        }

        static readonly Color32 blueprintColor=new Color32(85,237,218,245),conflict=new Color32(255,84,53,250);
        void DrawPlan(CampaignState city,CityDraft draft)
        {
            RectInt bounds=draft.Bounds(city);
            if(draft.Expanding)
            {
                var old=city.CityBounds;
                switch(draft.Direction)
                {
                    case 0:bounds.yMin=old.yMax;break;
                    case 1:bounds.xMin=old.xMax;break;
                    case 2:bounds.yMax=old.yMin;break;
                    case 3:bounds.xMax=old.xMin;break;
                }
                Quad(Yard(bounds.xMin,bounds.yMin),Yard(bounds.xMax,bounds.yMin),
                     Yard(bounds.xMax,bounds.yMax),Yard(bounds.xMin,bounds.yMax),new Color32(242,178,64,103));
            }
            var ink=draft.Expanding?new Color32(255,204,101,140):new Color32(142,214,215,69);
            for(int x=bounds.xMin;x<=bounds.xMax;x+=2)
                Bar(Yard(x,bounds.yMin),Yard(x,bounds.yMax),.047f,ink);
            for(int y=bounds.yMin;y<=bounds.yMax;y+=2)
                Bar(Yard(bounds.xMin,y),Yard(bounds.xMax,y),.047f,ink);
            if(!draft.Placing)return;
            var tint=draft.Error==null?blueprintColor:conflict;
            var p=CityLayout.Site(draft.Point)+Vector3.up*.54f;
            Vector3 right=Vector3.right*4,up=Vector3.forward*4;
            var a=p-right-up;var b=p+right-up;var c=p+right+up;var d=p-right+up;
            Quad(a,b,c,d,new Color32(tint.r,tint.g,tint.b,98));
            Bar(a,b,.13f,tint);Bar(b,c,.13f,tint);Bar(c,d,.13f,tint);Bar(d,a,.13f,tint);
            for(int i=0;i<4;i++)
            {
                var corner=p+(i%2==0?up:-up)+(i<2?right:-right);
                Bar(corner,corner+Vector3.up*1.3f,.12f,tint);
            }
            if(draft.Error==null)
            {
                var path=draft.Roads.Path(draft.Item);
                var entry=CityLayout.Site(path[path.Count-1])+Vector3.up*.08f;
                Ring(entry,.75f,tint,.15f);
            }
            else
            {
                Bar(a,c,.13f,conflict);
                Bar(b,d,.13f,conflict);
            }
        }

        public void DrawCity(CampaignState city,int selected,float time,float sinceBuild,float age,CityRoads built,CityDraft draft)
        {
            points.Clear();tint.Clear();uv.Clear();tris.Clear();
            cityCount=0;
            var roads=draft.Placing&&draft.Error==null?draft.Roads:built;
            DrawOutcrops(city,roads,draft);
            DrawStreets(city,roads,draft.Active,time);
            Entrance(city.team,time,draft.Bounds(city).yMin);
            if(city.CaravansUnlocked)Target(CityLayout.Trucks+1,Yard(-7.65f,draft.Bounds(city).yMin-2.4f,1.9f),
                Quaternion.identity,new Bounds(Vector3.zero,new Vector3(4.45f,3.9f,4.2f)));
            for(int i=0;i<8;i++)District(city,i,selected==i,time,sinceBuild,draft);
            if(draft.Active)DrawPlan(city,draft);
            if(selected>=0||draft.Placing&&draft.Error==null)
                MarkAccess(roads.Path(draft.Placing?draft.Item:selected),time);
            Berths(city,time,draft.Active?999:age,roads);
            Muster(city,time,roads,draft.Active);
            foreach(var batch in batches)batch.Submit(actors);
            foreach(var batch in cityBatches)batch?.Submit(actors);
            foreach(var batch in flagships)batch?.Submit(actors);
            DrawDecals();
        }
    }
}
