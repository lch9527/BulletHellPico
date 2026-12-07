using UnityEngine;

namespace HandFleet
{
    // What a supply dock can offer. The first four are one more level of a hangar track, for this flight only.
    public enum FleetDockCard { Vulcan, Laser, Homing, Magnet, Overcharge, ShieldCell, NovaCell }

    // Arcade supply dock (2026-12 playtest pass 2). The launch pad sinks out of the way during the fight. After every
    // sector warp, and before the boss, it comes back up for DockSeconds: set the ship down on it (hold it over the pad
    // for DockDwell) and it locks on, three upgrade cards light up, and touching one with either hand for CardDwell
    // takes it, free, until the flight ends (FlightLoadout; the hangar's Loadout is not touched). The ship then flies back to the flying hand and the next wave begins.
    // Nothing spawns while the pad is up; ignoring it only costs the upgrade.
    public sealed partial class HandFleetRun
    {
        public const float DockRadius=.07f, DockDwell=.4f, CardRadius=.08f, CardDwell=.4f, DockReturn=.35f, DockAutoPick=25f;
        public const int DockOverchargeCap=8;
        // 0 none, 1 waiting for the warp to finish, 2 pad up and waiting for the ship, 3 docked and choosing,
        // 4 the ship flying back to the hand.
        int dockPhase, dockCard=-1, dockDamage; float dockAt, dockUntil, dockDwell, cardDwell, energyGain=1, liftFrom; bool novaCell;
        // What the docks have added on this flight. The hangar's Loadout itself is never changed.
        FleetLoadout dockBonus; bool dockPrimarySet;
        public bool DockActive => ArcadeRules&&dockPhase!=0;
        public bool DockOffered => ArcadeRules&&dockPhase==2;
        public bool Docked => ArcadeRules&&dockPhase==3;
        public bool DockReturning => ArcadeRules&&dockPhase==4;
        // The pad stands (or is rising) for the player: from the offer until the ship has left again.
        public bool DockPadUp => ArcadeRules&&dockPhase>=2;
        public float DockLeft => dockPhase==2?Mathf.Max(0,dockUntil-Clock):0;
        public float DockProgress => dockPhase==2?Mathf.Clamp01(dockDwell/DockDwell):dockPhase>=3?1:0;
        public int DockHover => dockPhase!=3?-1:dockCard>=0?dockCard:DockPointed;
        public float CardProgress => dockPhase==3&&dockCard>=0?Mathf.Clamp01(cardDwell/CardDwell):0;
        public int DockCount { get; private set; }
        public readonly FleetDockCard[] DockCards=new FleetDockCard[3];
        // The pad is the launch cradle: the arena origin, where the parked ship sits.
        public static Vector3 DockPoint => Vector3.zero;
        // Cards stand in a shallow arc over the far side of the pad, within easy reach of either hand.
        public static Vector3 CardPosition(int i) => i==0?new Vector3(-.17f,.11f,.05f):i==1?new Vector3(0,.17f,.11f):new Vector3(.17f,.11f,.05f);
        // The part of a hand that touches a card: a little toward the fingers from the palm.
        public static Vector3 TouchPoint(FleetHand hand) => hand.Palm.position+hand.Forward*.06f;
        // Squared distance from a hand to a card: the nearer of the fingertip (when tracked) and the point just ahead of the palm.
        static float CardDistance(FleetHand hand,Vector3 card)
        {
            float d=(TouchPoint(hand)-card).sqrMagnitude;
            return hand.HasTip?Mathf.Min(d,(hand.Tip-card).sqrMagnitude):d;
        }
        // The card a hand pointer is on (set each frame by the integration layer; -1 = none). Shown like a touch.
        public int DockPointed { get; set; } = -1;
        public float DamageScale => 1+Settings.DamageBoost*(DamageBoosts+dockDamage);
        // The loadout the ship flies with right now: the hangar's, plus this flight's dock cards.
        public FleetLoadout FlightLoadout => new FleetLoadout
        {
            Primary=dockPrimarySet?dockBonus.Primary:Loadout.Primary,
            Vulcan=Mathf.Min(FleetHangar.MaxLevel,Loadout.Vulcan+dockBonus.Vulcan), Laser=Mathf.Min(FleetHangar.MaxLevel,Loadout.Laser+dockBonus.Laser),
            Homing=Mathf.Min(FleetHangar.MaxLevel,Loadout.Homing+dockBonus.Homing), Magnet=Mathf.Min(FleetHangar.MaxLevel,Loadout.Magnet+dockBonus.Magnet),
        };

        void ResetDock() { DockPointed=-1; dockBonus=default; dockPrimarySet=false; dockPhase=0; dockCard=-1; dockDamage=0; dockAt=dockUntil=dockDwell=cardDwell=0; energyGain=1; liftFrom=0; novaCell=false; DockCount=0; }

        // Called from StartWave. delay covers the sector warp, so the pad rises into the new sky.
        void OfferDock(float delay)
        {
            dockPhase=1; dockAt=Clock+delay; dockUntil=dockAt+Settings.DockSeconds; dockDwell=cardDwell=0; dockCard=-1;
            DrawCards();
        }
        bool Eligible(FleetDockCard card) => card switch
        {
            FleetDockCard.Vulcan => FlightLoadout.Vulcan<FleetHangar.MaxLevel,
            FleetDockCard.Laser => FlightLoadout.Laser<FleetHangar.MaxLevel,
            FleetDockCard.Homing => FlightLoadout.Homing<FleetHangar.MaxLevel,
            FleetDockCard.Magnet => FlightLoadout.Magnet<FleetHangar.MaxLevel,
            FleetDockCard.ShieldCell => Shields<ShieldCap,
            FleetDockCard.NovaCell => !novaCell,
            _ => dockDamage<DockOverchargeCap,
        };
        // Three different cards: the first is a weapon (gun, laser or missiles) whenever one can still be improved.
        void DrawCards()
        {
            System.Span<FleetDockCard> pool=stackalloc FleetDockCard[7]; int count=0, weapons=0;
            for(int c=0;c<7;c++) if(Eligible((FleetDockCard)c)) { pool[count++]=(FleetDockCard)c; if(c<=(int)FleetDockCard.Homing) weapons++; }
            for(int n=0;n<3;n++)
            {
                if(count==0) { DockCards[n]=FleetDockCard.Overcharge; continue; }
                // Weapon cards sit first in the pool, so the first pick draws among them alone.
                int pick=Mathf.Min((int)(Random01()*(n==0&&weapons>0?weapons:count)),count-1);
                DockCards[n]=pool[pick];
                for(int k=pick;k<count-1;k++) pool[k]=pool[k+1];
                count--; if(n==0&&weapons>0) weapons--;
            }
        }
        // What a card would give, in the words shown on it.
        public string CardName(FleetDockCard card) => card switch
        {
            FleetDockCard.Vulcan => "VULCAN GUN", FleetDockCard.Laser => "BEAM LASER", FleetDockCard.Homing => "HOMING MISSILES",
            FleetDockCard.Magnet => "SHARD MAGNET", FleetDockCard.Overcharge => "OVERCHARGE", FleetDockCard.ShieldCell => "SHIELD CELL", _ => "NOVA CELL",
        };
        public string CardEffect(FleetDockCard card) => card switch
        {
            FleetDockCard.Vulcan => FleetHangar.Effect(FleetUpgrade.Vulcan,FlightLoadout.Vulcan+1),
            FleetDockCard.Laser => "PIERCING "+FleetHangar.Effect(FleetUpgrade.Laser,FlightLoadout.Laser+1),
            FleetDockCard.Homing => FleetHangar.Effect(FleetUpgrade.Homing,FlightLoadout.Homing+1),
            FleetDockCard.Magnet => FleetHangar.Effect(FleetUpgrade.Magnet,FlightLoadout.Magnet+1),
            FleetDockCard.Overcharge => "EVERY HIT LANDS HARDER",
            FleetDockCard.ShieldCell => "ALL PIPS REFILLED NOW",
            _ => "NOVA METER FILLS FASTER",
        };
        // The short line under a card's name: the level step for a weapon, the size of the change for the others.
        public string CardLevel(FleetDockCard card)
        {
            var flight=FlightLoadout;
            int level=card switch { FleetDockCard.Vulcan=>flight.Vulcan, FleetDockCard.Laser=>flight.Laser, FleetDockCard.Homing=>flight.Homing, FleetDockCard.Magnet=>flight.Magnet, _=>-1 };
            if(level>=0) return $"LV {level} > {level+1}";
            return card switch
            {
                FleetDockCard.Overcharge => $"DAMAGE +{Mathf.RoundToInt(Settings.DamageBoost*100)}%",
                FleetDockCard.ShieldCell => "SHIELDS FULL",
                _ => "NOVA CHARGE x1.5",
            };
        }
        // How many bullet streams the Vulcan fires at a level (the card's picture draws now and next).
        public static int VulcanStreams(int level)=>level<=0?1:level==1?2:level==2?3:5;

        void StepDock(FleetInput input,float dt)
        {
            if(dockPhase==0||State!=RunState.Running) return;
            // Nothing spawns while the dock is in play; the usual wave break follows it.
            breakUntil=nextGroupAt=Clock+Settings.WaveBreak;
            if(dockPhase==1)
            {
                if(Clock<dockAt) return;
                dockPhase=2; Cue(FleetCue.DockOpen,DockPoint,DockCount);
            }
            if(dockPhase==2)
            {
                dockDwell=(Motor.Position-DockPoint).sqrMagnitude<=DockRadius*DockRadius?dockDwell+dt:0;
                if(dockDwell>=DockDwell) { LockDock(); return; }
                if(Clock>=dockUntil) EndDock();
                return;
            }
            if(dockPhase==3)
            {
                HoldDock();
                int touched=-1; float nearest=CardRadius*CardRadius;
                for(int h=0;h<2;h++)
                {
                    var hand=input.Hand(h); if(!hand.Valid) continue;
                    for(int i=0;i<3;i++) { float d=CardDistance(hand,CardPosition(i)); if(d<=nearest) { nearest=d; touched=i; } }
                }
                if(touched!=dockCard) { dockCard=touched; cardDwell=0; }
                else if(touched>=0) cardDwell+=dt;
                if(touched>=0&&cardDwell>=CardDwell) { ChooseDock(touched); return; }
                // Left alone on the pad: take the first card rather than wait for ever.
                if(Clock-dockAt>=DockAutoPick) ChooseDock(Mathf.Max(0,dockCard));
                return;
            }
            // 4: back to the flying hand, easing out of the pad.
            var flying=input.Hand(Calibration.Dominant); if(!flying.Valid) return;
            Motor.Grip(input,Calibration.Dominant,Settings.LaunchRest,Settings.GripForward);
            float k=Mathf.SmoothStep(0,1,Mathf.Clamp01((Clock-dockAt)/DockReturn));
            if(k>=1) { dockPhase=0; liftFrom=Clock; InvulnerableUntil=Mathf.Max(InvulnerableUntil,Clock+Settings.LaunchSeconds+Settings.ResumeGrace); Motor.Previous=Motor.Position; return; }
            var seat=Motor.Position; var facing=Motor.Rotation;
            Motor.Previous=Motor.Position=Motor.Target=Vector3.Lerp(DockPoint,seat,k); Motor.Rotation=Quaternion.Slerp(Quaternion.identity,facing,k); Motor.Velocity=Vector3.zero;
        }
        // The ship rests on the pad, out of the fight.
        void HoldDock()
        {
            Motor.Position=Motor.Previous=Motor.Target=DockPoint; Motor.Velocity=Vector3.zero; Motor.Rotation=Quaternion.identity;
            InvulnerableUntil=Mathf.Max(InvulnerableUntil,Clock+.5f);
        }
        void LockDock()
        {
            dockPhase=3; dockAt=Clock; dockCard=-1; cardDwell=0; Motor.Release(); HoldDock();
            for(int i=0;i<Bullets.Length;i++) if(Bullets[i].Active&&Bullets[i].Hostile) Bullets[i].Active=false;
            Cue(FleetCue.DockLock,DockPoint);
        }
        // Takes card i (0-2) while docked. Returns false when the ship is not docked.
        public bool ChooseDock(int i)
        {
            if(dockPhase!=3||State!=RunState.Running||i<0||i>2) return false;
            var card=DockCards[i]; ApplyCard(card);
            DockCount++; dockPhase=4; dockAt=Clock;
            Cue(FleetCue.DockPick,CardPosition(i),(int)card,i);
            CloseDock(); return true;
        }
        void EndDock() { dockPhase=0; CloseDock(); }
        void CloseDock()
        {
            Cue(FleetCue.DockClose,DockPoint);
            breakUntil=nextGroupAt=Clock+Settings.WaveBreak;
            if(BossWave&&bossId==0) SpawnBossWave();
        }
        void ApplyCard(FleetDockCard card)
        {
            switch(card)
            {
                case FleetDockCard.Vulcan: dockBonus.Vulcan++; dockBonus.Primary=FleetPrimary.Vulcan; dockPrimarySet=true; break;
                case FleetDockCard.Laser: dockBonus.Laser++; dockBonus.Primary=FleetPrimary.Laser; dockPrimarySet=true; break;
                case FleetDockCard.Homing: dockBonus.Homing++; break;
                case FleetDockCard.Magnet: dockBonus.Magnet++; break;
                case FleetDockCard.Overcharge: dockDamage++; break;
                case FleetDockCard.ShieldCell: Shields=ShieldCap; break;
                default: novaCell=true; energyGain=1.5f; Energy=100; break;
            }
            ApplyLoadout();
        }
    }
}
