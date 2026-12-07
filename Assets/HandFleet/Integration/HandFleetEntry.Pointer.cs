using UnityEngine;

namespace HandFleet.Integration
{
    // Pinch pointer (2026-12-07 playtest): on PICO the hangar could only be used by reaching out and touching it. Each
    // hand now casts its own ray, from an estimated shoulder through the pinch point, and a pinch presses whatever the
    // ray is on: console keys, hangar rows, the volume slider (pinch and sweep), and the supply dock's upgrade cards while
    // the ship is docked. It reads the same hand joints as the flight, so it behaves the same on Quest and PICO; the SDK's
    // own hand rays are hidden and no longer press HandFleet keys (touching a key still works).
    public sealed partial class HandFleetEntry
    {
        const float PointerLength=2.5f, PointerIdleLength=.3f, ShoulderSide=.17f, ShoulderDrop=.2f, PointerSettle=.08f, PointerSmoothing=18f;
        const int PointerHistory=12;
        Transform pointerRoot;
        readonly LineRenderer[] pointerLines=new LineRenderer[2]; readonly Transform[] pointerDots=new Transform[2];
        readonly Vector3[] pointerDir=new Vector3[2]; readonly Vector3?[] pointerLocked=new Vector3?[2];
        readonly bool[] pointerWasPinching=new bool[2], pointerDragging=new bool[2];
        readonly Vector3[,] pointerHistory=new Vector3[2,PointerHistory]; readonly float[,] pointerHistoryAt=new float[2,PointerHistory]; readonly int[] pointerHistoryNext=new int[2];
        readonly FleetControl[] pointerHover=new FleetControl[2], pointerShown=new FleetControl[2]; readonly int[] pointerCard={-1,-1};
        // The hand whose pointer is pressing right now (-1 = a touch or the mouse): only that hand is checked against the ship.
        int pointerHand=-1;
        readonly RaycastHit[] pointerHits=new RaycastHit[16];
        // Tests drive the pointer with scripted hands outside XR.
        public bool PointerInEditor;
        bool UsePointer=>Player.IsXR||PointerInEditor;
        public FleetControl PointerHover(int hand)=>pointerHover[hand];
        public int PointerCard(int hand)=>pointerCard[hand];
        public bool PointerShown(int hand)=>pointerLines[hand]&&pointerLines[hand].gameObject.activeSelf;

        void BuildPointer()
        {
            pointerRoot=FleetGeometry.Root(transform,"Pinch pointers");
            for(int h=0;h<2;h++)
            {
                var line=pointerLines[h]=FleetGeometry.Line(pointerRoot,h==0?"Left pointer":"Right pointer",Cyan,.0025f,2);
                line.useWorldSpace=true; line.endWidth=.001f; line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows=false;
                pointerDots[h]=FleetGeometry.Shape(line.transform,"Pointer dot",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.012f,Amber);
                line.gameObject.SetActive(false);
            }
        }

        // A hand this close to the parked ship is about to grab it: its pinch launches, never presses.
        bool HandAtShip(FleetHand hand)=>AwaitingGrab&&hand.Valid&&(Vector3.Distance(hand.Palm.position+hand.Forward*GrabReach,Run.Motor.Position)<=GrabRadius||Vector3.Distance(hand.Palm.position,Run.Motor.Position)<=GrabRadius);

        void UpdatePointer(float dt)
        {
            if(!UsePointer||Run==null)return;
            if(!pointerRoot)BuildPointer();
            bool menus=calibrationTimer<0&&carrier<0&&(Idle||Run.State==RunState.Paused||Run.State==RunState.TrackingHold);
            bool cards=Run.Docked;
            Run.DockPointed=-1;
            for(int h=0;h<2;h++)
            {
                var hand=LastInput.Hand(h);
                if(!(menus||cards)||!LastInput.Focused||!hand.Valid||HandAtShip(hand)) { ClearPointer(h); continue; }
                // Play-area space. The ray starts at the pinch and points away from the shoulder, as the system rays do.
                var origin=hand.HasTip?hand.PinchPoint:hand.Palm.position+hand.Forward*.08f;
                var flat=Vector3.ProjectOnPlane(origin-LastInput.HeadPosition,Vector3.up); if(flat.sqrMagnitude<1e-4f) flat=Vector3.forward;
                var shoulder=LastInput.HeadPosition+Vector3.Cross(Vector3.up,flat.normalized)*(h==0?-ShoulderSide:ShoulderSide)-Vector3.up*ShoulderDrop;
                var want=(origin-shoulder).normalized;
                pointerDir[h]=pointerDir[h]==Vector3.zero?want:Vector3.Slerp(pointerDir[h],want,1-Mathf.Exp(-PointerSmoothing*dt)).normalized;
                int slot=pointerHistoryNext[h]++%PointerHistory; pointerHistory[h,slot]=pointerDir[h]; pointerHistoryAt[h,slot]=Time.unscaledTime;
                // Closing the fingers drags the pinch point; the press uses where the ray was just before the pinch.
                bool pinching=hand.Pinching, down=pinching&&!pointerWasPinching[h];
                if(down) pointerLocked[h]=DirectionAgo(h,PointerSettle);
                if(!pinching) pointerLocked[h]=null;
                pointerWasPinching[h]=pinching;
                var aim=pointerLocked[h]??pointerDir[h];
                var ray=new Ray(Arena.TransformPoint(origin),Arena.TransformDirection(aim));
                FleetControl hover=null; int card=-1; float reach=PointerLength;
                if(menus) hover=RayControl(ray,ref reach);
                if(cards) card=RayCard(ray,ref reach);
                if(card>=0) hover=null;
                pointerHover[h]=hover; pointerCard[h]=card;
                if(card>=0)
                {
                    Run.DockPointed=card;
                    if(down) { Debug.Log($"HANDFLEET_POINTER card={card} {Run.DockCards[card]} hand={(h==0?"left":"right")}"); Run.ChooseDock(card); }
                }
                if(hover&&down)
                {
                    if(hover.Kind==ControlKind.Press) { pointerHand=h; Debug.Log("HANDFLEET_POINTER press "+hover.name+" hand="+(h==0?"left":"right")); hover.Press(); pointerHand=-1; }
                    else if(hover.Kind==ControlKind.Slider&&volumeSlider) { pointerDragging[h]=true; volumeSlider.Mouse(ray,true,true); }
                }
                // Sweeping the pinched hand moves the slider knob; letting go saves the level.
                else if(pointerDragging[h]&&volumeSlider)
                {
                    volumeSlider.Mouse(new Ray(ray.origin,Arena.TransformDirection(pointerDir[h])),false,pinching);
                    if(!pinching) pointerDragging[h]=false;
                }
                DrawPointer(h,ray,hover||card>=0,hover||card>=0?reach:PointerIdleLength);
            }
            ShowPointerFeedback();
        }

        Vector3 DirectionAgo(int h,float seconds)
        {
            var best=pointerDir[h]; float now=Time.unscaledTime;
            for(int i=1;i<=PointerHistory;i++)
            {
                int slot=((pointerHistoryNext[h]-i)%PointerHistory+PointerHistory)%PointerHistory;
                if(pointerHistory[h,slot]==Vector3.zero) break;
                best=pointerHistory[h,slot];
                if(now-pointerHistoryAt[h,slot]>=seconds) break;
            }
            return best;
        }

        FleetControl RayControl(Ray ray,ref float reach)
        {
            int n=Physics.RaycastNonAlloc(ray,pointerHits,reach,~0,QueryTriggerInteraction.Collide);
            FleetControl best=null;
            for(int i=0;i<n;i++)
            {
                var control=pointerHits[i].collider.GetComponent<FleetControl>();
                if(!control||!control.isActiveAndEnabled||control.Visible!=null&&!control.Visible()||pointerHits[i].distance>=reach) continue;
                best=control; reach=pointerHits[i].distance;
            }
            return best;
        }

        // The cards are small and float near the pad: a ray counts as on a card when it passes within CardRadius of its centre.
        int RayCard(Ray ray,ref float reach)
        {
            int best=-1;
            for(int i=0;i<3;i++)
            {
                var centre=Arena.TransformPoint(HandFleetRun.CardPosition(i));
                float t=Vector3.Dot(centre-ray.origin,ray.direction);
                if(t<=0||t>=reach) continue;
                if((ray.GetPoint(t)-centre).sqrMagnitude>HandFleetRun.CardRadius*HandFleetRun.CardRadius) continue;
                best=i; reach=t;
            }
            return best;
        }

        void DrawPointer(int h,Ray ray,bool onTarget,float length)
        {
            var line=pointerLines[h]; if(!line.gameObject.activeSelf) line.gameObject.SetActive(true);
            var end=ray.GetPoint(length);
            line.SetPosition(0,ray.origin); line.SetPosition(1,end);
            line.sharedMaterial=onTarget?Amber:Cyan; line.startWidth=onTarget?.003f:.002f;
            var dot=pointerDots[h]; if(dot.gameObject.activeSelf!=onTarget) dot.gameObject.SetActive(onTarget);
            if(onTarget) dot.position=end;
        }

        void ClearPointer(int h)
        {
            if(pointerDragging[h]&&volumeSlider) volumeSlider.Mouse(new Ray(),false,false);
            pointerDragging[h]=false; pointerHover[h]=null; pointerCard[h]=-1; pointerLocked[h]=null;
            pointerWasPinching[h]=LastInput.Hand(h).Pinching; pointerDir[h]=Vector3.zero;
            for(int i=0;i<PointerHistory;i++) pointerHistory[h,i]=Vector3.zero;
            if(pointerLines[h]&&pointerLines[h].gameObject.activeSelf) pointerLines[h].gameObject.SetActive(false);
        }

        // Same highlight as a touch: cyan under a pointer, yellow while pinched. Only keys whose state changed are touched,
        // so a fingertip on another key keeps its own highlight.
        void ShowPointerFeedback()
        {
            for(int h=0;h<2;h++)
            {
                var old=pointerShown[h];
                if(old&&old!=pointerHover[0]&&old!=pointerHover[1]) { old.Hovered=false; old.Held=false; old.Label.color=Color.white; }
            }
            for(int h=0;h<2;h++)
            {
                var c=pointerHover[h]; pointerShown[h]=c; if(!c) continue;
                bool held=LastInput.Hand(0).Pinching&&pointerHover[0]==c||LastInput.Hand(1).Pinching&&pointerHover[1]==c;
                bool live=CanPress();
                c.Hovered=live; c.Held=live&&held; c.Label.color=c.Held?Color.yellow:c.Hovered?Color.cyan:Color.white;
            }
        }
    }
}
