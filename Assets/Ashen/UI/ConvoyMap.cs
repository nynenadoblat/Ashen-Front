using System;
using UnityEngine;

namespace Ashen
{
    public sealed partial class FrontHud
    {
        // A road pin is exact. Its attached vehicle plate may move aside to keep the
        // station, name and other trucks readable on a narrow screen.
        struct RoadPoint
        {
            public Vector2 pin,plate,bend;
        }

        sealed class Marker
        {
            public RectTransform plate,vehicle,tether,arrow;
            public FrontGlyph frame,strip,warning,tip;
            public bool active;
            public int length;
            // Two samples per link, including the longest possible return + reload.
            public readonly RoadPoint[] track=new RoadPoint[4*(CampaignState.Map.Length-1)+1];
        }

        readonly Marker[] fleet=new Marker[3];
        readonly Vector2[] stations=new Vector2[CampaignState.Map.Length];
        float convoyDuration,convoyElapsed;
        int convoySpan;
        float ConvoySecondsRemaining=>Mathf.Max(0,convoyDuration-convoyElapsed);

        void DrawConvoys()
        {
            for(int i=0;i<stations.Length;i++)stations[i]=Coords(i);
            var traffic=Fill(bodyMap,"Convoys");
            // Changing transforms in this child canvas need not re-batch the atlas.
            // Region symbols and names stay above all moving graphics.
            traffic.gameObject.AddComponent<Canvas>();
            traffic.SetSiblingIndex(nodeRects[0].GetSiblingIndex());
            for(int i=0;i<fleet.Length;i++)
            {
                var m=fleet[i]=new Marker();
                m.tether=Line(traffic,0,0,1,3,Paper).rectTransform;
                m.arrow=Area(traffic,"Heading"+i,0,0,38,38);
                Glyph(m.arrow,Insignia.Play,0,0,43,43,Ink);
                m.tip=Glyph(m.arrow,Insignia.Play,0,0,32,32,Paper);
            }
            for(int i=0;i<fleet.Length;i++)
            {
                var m=fleet[i];
                m.plate=Area(traffic,"Convoy"+i,0,0,80,46);
                m.frame=InkShape(m.plate,Insignia.Plate,Ink,Steel);
                m.vehicle=Rover(m.plate,i,0,2,i==1?76:86).rectTransform;
                m.strip=Line(m.plate,0,-20,47,5,Frost);
                m.warning=Glyph(m.plate,Insignia.Target,28,13,29,29,Paper);
            }
        }

        // Even indices are depots, odd indices are the intervening ambush points.
        // In one turn a vehicle can cross zero and make another loaded trip.
        static int PlotTrip(Freight c,Marker m,Vector2[] sites)
        {
            int end=c.step*2+(c.pending?1:0);
            int start=c.hasTrace?c.traceStart*2+(c.traceResumed?1:0):end;
            int length=c.hasTrace&&c.traceReloaded?start+end:Math.Abs(end-start);
            bool inbound=c.hasTrace&&c.traceReturn;
            for(int n=0;n<=length;n++)
            {
                int k=inbound?Math.Abs(start-n):start+n;
                int a=k/2;
                var p=sites[c.path[a]];
                if((k&1)!=0)p=(p+sites[c.path[a+1]])*.5f;
                m.track[n].pin=p;
            }
            return length;
        }

        void RefreshConvoys()
        {
            convoySpan=0;
            for(int i=0;i<fleet.Length;i++)
            {
                var m=fleet[i];
                var c=War.lines[i];
                m.active=c.From>=0;
                m.plate.gameObject.SetActive(m.active);
                m.tether.gameObject.SetActive(m.active);
                m.arrow.gameObject.SetActive(m.active);
                if(!m.active)continue;
                m.length=PlotTrip(c,m,stations);
                convoySpan=Math.Max(convoySpan,m.length);
                bool blocked=c.Blocked(War);
                bool alert=c.pending||blocked;
                bool selected=page==1 && i==truckId;
                var hue=alert?Ember:selected?Paper:i==0?Amber:i==1?Copper:Sea;
                Paint(m.frame,alert?Hex(0x652A1B):selected?Slate:Ink,hue);
                m.strip.color=m.tip.color=hue;
                m.tether.GetComponent<FrontGlyph>().color=Alpha(hue,.84f);
                m.warning.Mark=blocked?Insignia.Lock:Insignia.Target;
                m.warning.gameObject.SetActive(alert);
            }
            // Place parked trucks first. A passing vehicle cannot dislodge one
            // that never moved, including a second convoy awaiting a decision.
            for(int n=0;n<=convoySpan;n++)
            for(int i=0;i<fleet.Length;i++)
            {
                var m=fleet[i];
                if(!m.active||n>m.length)continue;
                m.track[n].plate=PlatePosition(m.track[n].pin,i,n);
                if(n>0)m.track[n-1].bend=Clearance(m.track[n-1].plate,m.track[n].plate,i,n);
                m.track[n].bend=Vector2.zero;
            }
            if(convoySpan==0)convoyDuration=convoyElapsed=0;
            RenderConvoys();
        }

        Vector2 PlatePosition(Vector2 pin,int id,int n)
        {
            // Search only on board refresh. With three vehicles the closest free
            // place is normally directly above the stop, then the two flanks.
            float best=float.MaxValue;
            Vector2 chosen=pin;
            for(int dx=-4;dx<=4;dx++)
            for(int dy=-4;dy<=4;dy++)
            {
                var p=new Vector2(Mathf.Clamp(pin.x+dx*43,-356,356),Mathf.Clamp(pin.y+dy*47,-422,422));
                float score=(p-pin-Vector2.up*34).sqrMagnitude;
                if(score>=best||!RoomForPlate(p,id,n))continue;
                chosen=p;best=score;
            }
            if(best==float.MaxValue)throw new InvalidOperationException("Нет места для транспорта на карте.");
            return chosen;
        }

        bool RoomForPlate(Vector2 p,int id,int n)
        {
            foreach(var station in stations)
                if(Mathf.Abs(p.x-station.x)<116 && Mathf.Abs(p.y-station.y+4)<90)return false;
            for(int j=0;j<fleet.Length;j++)
            {
                var other=fleet[j];
                if(!other.active || (j>=id && n<=other.length))continue;
                Vector2 d=p-other.track[Math.Min(n,other.length)].plate;
                if(Mathf.Abs(d.x)<85 && Mathf.Abs(d.y)<49)return false;
            }
            return true;
        }

        // Detour only the callout if it would cross a station or another vehicle. The arrow
        // stays on the road. Cache a quadratic arc so playback is O(vehicles).
        static readonly Vector2[] Bends={
            Vector2.zero,new Vector2(0,35),new Vector2(0,-35),new Vector2(45,0),new Vector2(-45,0),
            new Vector2(44,48),new Vector2(-44,48),new Vector2(44,-48),new Vector2(-44,-48),
            new Vector2(0,75),new Vector2(0,-75),new Vector2(85,0),new Vector2(-85,0),
            new Vector2(125,0),new Vector2(-125,0)
        };
        Vector2 Clearance(Vector2 a,Vector2 b,int id,int n)
        {
            Vector2 chosen=Vector2.zero;
            float best=float.MaxValue;
            foreach(var bend in Bends)
            {
                float score=.1f*bend.sqrMagnitude;
                if(score>=best)break;
                for(int sample=1;sample<8 && score<best;sample++)
                {
                    float f=sample/8f;
                    Vector2 p=Vector2.Lerp(a,b,f)+bend*(4*f*(1-f));
                    if(Mathf.Abs(p.x)>356||Mathf.Abs(p.y)>422){score=float.MaxValue;break;}
                    foreach(var s in stations)
                    {
                        float overlap=Mathf.Min(104-Mathf.Abs(p.x-s.x),80-Mathf.Abs(p.y-s.y+4));
                        if(overlap>0)score+=overlap*overlap;
                    }
                    // Earlier lanes already have their curve. Later lanes contribute
                    // only if the corresponding vehicle has finished its trip.
                    for(int j=0;j<fleet.Length;j++)
                    {
                        var other=fleet[j];
                        if(!other.active || (j>=id && n<=other.length))continue;
                        var from=other.track[Math.Min(n-1,other.length)];
                        var to=other.track[Math.Min(n,other.length)];
                        var delta=p-(Vector2.Lerp(from.plate,to.plate,f)+from.bend*(4*f*(1-f)));
                        float overlap=Mathf.Min(86-Mathf.Abs(delta.x),51-Mathf.Abs(delta.y));
                        if(overlap>0)score+=6*overlap*overlap;
                    }
                }
                if(score<best){best=score;chosen=bend;}
            }
            return chosen;
        }

        void ReplayConvoys()
        {
            convoyDuration=convoySpan==0?0:Mathf.Min(4.2f,1.12f+.35f*convoySpan);
            convoyElapsed=0;
            RenderConvoys();
        }

        void TickConvoys()
        {
            if(ConvoySecondsRemaining<=0)return;
            convoyElapsed=Mathf.Min(convoyDuration,convoyElapsed+Mathf.Min(Time.unscaledDeltaTime,.1f));
            RenderConvoys();
        }

        void RenderConvoys()
        {
            float t=ConvoySecondsRemaining>0?convoySpan*convoyElapsed/convoyDuration:convoySpan;
            for(int i=0;i<fleet.Length;i++)
            {
                var m=fleet[i];
                if(!m.active)continue;
                int a=Math.Min(m.length,Mathf.FloorToInt(t)),b=Math.Min(a+1,m.length);
                var from=m.track[a];var to=m.track[b];
                float f=Mathf.Clamp01(t-a);
                f=Mathf.Lerp(f,Mathf.SmoothStep(0,1,f),.56f);
                var pin=Vector2.Lerp(from.pin,to.pin,f);
                var card=Vector2.Lerp(from.plate,to.plate,f)+from.bend*(4*f*(1-f));
                var delta=card-pin;
                m.plate.anchoredPosition=card;
                m.tether.anchoredPosition=(pin+card)*.5f;
                m.tether.localScale=new Vector3(delta.magnitude,1,1);
                m.tether.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                var dir=to.pin-from.pin;
                if(a==b)
                {
                    var c=War.lines[i];
                    int next=c.returning||c.step==c.path.Length-1?c.step-1:c.step+1;
                    dir=stations[c.path[next]]-pin;
                }
                m.vehicle.localScale=new Vector3(dir.x<0?-1:1,1,1);
                m.arrow.anchoredPosition=pin;
                m.arrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            }
        }
    }
}
