using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
namespace Ashen
{
    [DisallowMultipleComponent]
    public sealed partial class FrontGame:MonoBehaviour
    {
        public BattleRules Rules;
        public int Phase{get;private set;}
        public int Team{get;private set;}
        public int Speed{get;private set;}=1;
        public int Selected{get;private set;}=-1;
        public float TimePlayed=>session.TimePlayed;
        public float Capture=>session.Capture;
        public int Owner=>session.Owner;
        public bool Contested=>session.Contested;
        public bool Won=>session.Winner==0;
        public bool Draw=>session.Winner==2;
        public int Tactic=>session.Tactic;
        public Faction Mine=>session.sides[0];
        public Faction Enemy=>session.sides[1];
        public Match Session=>session;
        Match session;
        Camera lens;
        Valley valley;
        FrontHud hud;
        FieldView view;
        FrontSound audioFx;
        readonly List<RaycastResult> hits=new List<RaycastResult>(16);
        PointerEventData pointer;
        float bank,age,zoom,targetZoom,travelled,pinch;
        Vector3 pivot,goal;
        Vector2 last;
        bool dragging,blocked;
        Quaternion rotation;
        float Framing=>math.max(1,.97f/lens.aspect);
        void Awake()
        {
            enabled=false;
            if(!Rules || !(lens=Camera.main))throw new InvalidOperationException("Укажите параметры и камеру Ashen Front.");
            Rules.Validate();
            var input=UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if(!input || !input.TryGetComponent<InputSystemUIInputModule>(out _))
                throw new InvalidOperationException("Для Canvas требуется EventSystem с InputSystemUIInputModule.");
            pointer=new PointerEventData(input);
            gameLayers=lens.cullingMask;
            valley=gameObject.AddComponent<Valley>();
            valley.Generate(Rules.seed);
            audioFx=gameObject.AddComponent<FrontSound>();
            view=new FieldView(valley,Rules.maxPerArmy);
            rotation=Quaternion.Euler(Rules.tilt,-Rules.turn,0);
            lens.orthographic=false;
            lens.fieldOfView=44;
            lens.farClipPlane=380;
            lens.nearClipPlane=.22f;
            lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(.55f,.48f,.43f);
            OpenTable();
            hud=gameObject.AddComponent<FrontHud>();
            hud.Init(this);
            enabled=true;
        }
        void OnDestroy(){session?.Dispose();view?.Dispose();}
        void OpenTable()
        {
            CloseCity();
            lens.cullingMask=gameLayers;
            War=null;Mission=-1;Defending=false;
            Phase=0;Team=0;Selected=-1;Speed=1;bank=0;
            session?.Dispose();session=new Match(Rules,0,0);
            pivot=goal=new Vector3(0,1,0);
            zoom=targetZoom=19*math.sqrt(Framing);
            Place();
        }
        public void Begin(int team)
        {
            if(team<0 || team>1)throw new ArgumentOutOfRangeException(nameof(team));
            War=null;Mission=-1;Defending=false;
            Launch(team,UnityEngine.Random.Range(0,3),Rules.seed,0);
        }
        void Launch(int team,int tactic,int seed,int climate,Freight convoy=null)
        {
            CloseCity();
            lens.cullingMask=gameLayers;
            valley.Generate(seed,climate);
            view.RefreshLandmarks();
            session.Dispose();
            view.Reset();
            Team=team;Phase=1;Speed=1;bank=0;Selected=-1;dragging=false;
            session=new Match(Rules,team,tactic,convoy);
            if(War!=null&&convoy==null)session.Deploy(War,Mission);
            session.OnShot=(s,p)=>{view.Shot(s,p,session.sides[s.side].Race); audioFx.Cue(s.kind>=3?4:3);};
            session.OnLoss=s=>{view.Loss(s.pos,s.kind,session.sides[s.side].Race);if(s.kind>=3)audioFx.Cue(4);};
            session.OnEvent=(p,e)=>{if(e==4)view.Loss(p,8,0);audioFx.Cue(e);};
            audioFx.Cue(9);
            if(convoy!=null)FrameConvoy();
            else Focus(0);
            pivot=goal;zoom=targetZoom;Place();
        }
        float escortAspect;
        void FrameConvoy()
        {
            escortAspect=lens.aspect;
            goal=new Vector3(0,0,Match.TruckZ+6);
            targetZoom=math.max(32f,20f/escortAspect);
        }
        public void Menu()
        {
            if(Escorting){DelegateEscort();return;}
            if(War!=null && Phase==1){Withdraw();return;}
            view.Reset();valley.Generate(Rules.seed);view.RefreshLandmarks();OpenTable();
        }
        public void SetSpeed(int speed){Speed=math.clamp(speed,0,3);audioFx.Cue(0);}
        public void Select(int slot){if(slot< -1||slot>8)return; Selected=slot;audioFx.Cue(0);}
        public void Focus(int spot)
        {
            float line=0;
            if(spot==1)
            {
                float front=-38,back=38;
                for(int i=0;i<session.army.Length;i++)
                {
                    var s=session.army[i];if(s.hp<=0)continue;
                    if(s.side==0)front=math.max(front,s.pos.y);else back=math.min(back,s.pos.y);
                }
                line=(front+back)*.5f;
            }
            goal=new Vector3(0,0,spot==1?line:spot==0?-38:38);
            targetZoom=(spot==1?27:37)*Framing;
        }
        public int Cost(int kind)=>session.Price(Mine,kind);
        public int TechCost(int tech)=>session.TechPrice(Mine,tech);
        public int UpgradeCost(int slot)=>slot<0?0:session.UpgradePrice(Mine,Mine.Slots[slot]);
        public int Refund(int slot)=>slot<0?0:session.Refund(Mine.Slots[slot]);
        public void Buy(int kind){if(Phase==1 && session.Order(Mine,Selected,kind))audioFx.Cue(0);}
        public void Upgrade(){if(Phase==1 && Selected>=0 && session.Order(Mine,Selected,Mine.Slots[Selected].Kind))audioFx.Cue(0);}
        public void Sell(){if(Phase==1 && Selected>0){session.Sell(Mine,Selected);audioFx.Cue(0);}}
        public void Study(int tech){if(Phase==1 && Selected>0 && session.Study(Mine,tech,Selected))audioFx.Cue(0);}
        void Place()
        {
            var angle=Phase==0?Quaternion.Euler(34,-45,0):Escorting?Quaternion.Euler(Rules.tilt,-24,0):rotation;
            lens.transform.SetPositionAndRotation(pivot-angle*Vector3.forward*zoom,angle);
        }
        Vector3 Ground(Vector2 screen)
        {
            var r=lens.ScreenPointToRay(screen);
            return r.origin-r.direction*(r.origin.y/Mathf.Min(-.01f,r.direction.y));
        }
        bool OverUI(Vector2 screen)
        {
            pointer.position=screen;hits.Clear();EventSystem.current.RaycastAll(pointer,hits);return hits.Count>0;
        }
        void Finger(Vector2 screen,bool down,bool held,bool up)
        {
            if(down){last=screen;travelled=0;dragging=true;blocked=OverUI(screen);}
            if(!dragging||blocked)return;
            if(held)
            {
                travelled+=(screen-last).magnitude;
                var delta=Ground(last)-Ground(screen);
                goal.x=math.clamp(goal.x+delta.x,-17,17);goal.z=math.clamp(goal.z+delta.z,-47,47);
                last=screen;
            }
            if(up)
            {
                dragging=false;
                if(travelled>Mathf.Max(9,Screen.width*.012f))return;
                Vector3 world=Ground(screen);
                float closest=11;
                int slot=-1;
                for(int j=0;j<9;j++)
                {
                    float sq=math.distancesq(Mine.Slots[j].Pos,new float2(world.x,world.z));
                    if(sq<closest){closest=sq;slot=j;}
                }
                Select(slot);
            }
        }
        void InputFrame()
        {
            if(hud.BlocksWorld){dragging=false;return;}
            var ts=Touchscreen.current;
            var m=Mouse.current;
            if(ts!=null && ts.touches.Count>=2 && ts.touches[0].press.isPressed && ts.touches[1].press.isPressed)
            {
                float span=Vector2.Distance(ts.touches[0].position.ReadValue(),ts.touches[1].position.ReadValue());
                if(pinch>1 && span>1)targetZoom*=pinch/span;
                dragging=false;pinch=span;
            }
            else
            {
                pinch=0;
                if(ts!=null && (ts.primaryTouch.press.isPressed||ts.primaryTouch.press.wasReleasedThisFrame))
                {
                    var f=ts.primaryTouch; Finger(f.position.ReadValue(),f.press.wasPressedThisFrame,f.press.isPressed,f.press.wasReleasedThisFrame);
                }
                else if(m!=null)
                {
                    float y=m.scroll.ReadValue().y;
                    if(y!=0)targetZoom*=y>0?.86f:1.16f;
                    var b=m.leftButton;Finger(m.position.ReadValue(),b.wasPressedThisFrame,b.isPressed,b.wasReleasedThisFrame);
                }
            }
            float maxZoom=116*Framing;
            targetZoom=math.clamp(targetZoom,7,maxZoom);
            if(targetZoom>maxZoom*.89f)goal=Vector3.zero;
        }
        void Update()
        {
            if(Phase==3)return;
            float delta=math.min(Time.unscaledDeltaTime,.15f);
            float elapsed=0;
            if(Phase==0)
            {
                age+=delta;
                targetZoom=20*math.sqrt(Framing);
                goal=Vector3.up*(lens.aspect>.95f?2.45f:1.05f)+new Vector3(.22f,0,-.22f)*math.sin(age*.29f);
            }
            if(Phase==1)
            {
                if(Escorting)
                {
                    if(!Mathf.Approximately(escortAspect,lens.aspect))FrameConvoy();
                }
                else InputFrame();
                bank+=delta*Speed;
                while(bank>=session.dt && Speed>0)
                {
                    bank-=session.dt;elapsed+=session.dt;
                    session.Tick();
                    if(session.Winner==-1)continue;
                    if(Escorting){FinishRaid(Won?RaidOutcome.Won:RaidOutcome.Lost);return;}
                    Phase=2;Selected=-1;audioFx.Cue(Won?5:6);
                    goal=new Vector3(0,0,Won&&!Defending?38:-38);targetZoom=32;
                    if(War!=null)Settle(false);
                    break;
                }
            }
            float a=1-math.exp(-11*delta);
            zoom=math.lerp(zoom,targetZoom,a);
            pivot=Vector3.Lerp(pivot,goal,a);Place();
            view.Draw(session,Selected,math.saturate(bank/session.dt),Phase==0?age:TimePlayed+bank,elapsed,Phase==0);
        }
    }
}
