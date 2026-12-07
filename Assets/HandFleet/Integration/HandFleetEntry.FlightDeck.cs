using UnityEngine;

namespace HandFleet.Integration
{
    public sealed partial class HandFleetEntry
    {
        public GameObject FlightDeckPrefab;
        Transform housing, launchCue, settingsDrawer, hangarDrawer;
        TextMesh bestValue, gunValue, resultSummary, hangarShards, hangarNote;
        FleetControl settingsKey, paletteKey, flashesKey, volumeKey, retryKey;
        readonly FleetControl[] upgradeKeys = new FleetControl[FleetHangar.Tracks];
        // The action text on each row's plate (BUY n / NEED n / USE / MAX).
        readonly TextMesh[] upgradeCosts = new TextMesh[FleetHangar.Tracks];
        static readonly Color ShardGreen = new Color(.718f,.941f,.416f), Unaffordable = new Color(.55f,.58f,.6f);
        bool settingsOpen;
        // The hangar is the between-flights screen: it shows whenever the ship is parked and the settings are closed.
        bool HangarOpen => !settingsOpen && Idle;
        const string NewLine = "\n";
        RunState previousDeckState;

        void BuildFlightDeck()
        {
            housing = Instantiate(FlightDeckPrefab, console, false).transform;
            housing.name = "Needle Flight Deck";
            housing.localPosition = new Vector3(-.44f, -.14f, 0);
            if (!Player.IsXR) console.localPosition = new Vector3(0, .08f, -.27f);
            launchCue = housing.Find("Launch cue");
            var ivory = new Color(1f,.94f,.82f);
            bestValue = Label(housing, "000000", new Vector3(-.031f,.300f,-.009f), .033f, ivory);
            gunValue = Label(housing, "1", new Vector3(.004f,.252f,-.009f), .034f, ivory);

            settingsKey = DeckKey(housing, "SETTINGS", new Vector3(-.012f,.169f,-.023f), .24f,
                () => { settingsOpen = !settingsOpen; UpdateFlightDeck(); }, SettingsVisible, true);
            quit = DeckKey(housing, "MAIN MENU", new Vector3(-.024f,.094f,-.023f), .24f,
                Application.Quit, SettingsVisible, true, ControlKind.Hold);
            quit.Label.text = "HOLD TO QUIT";
            quitFill = FleetGeometry.Shape(quit.transform,"Hold progress",PrimitiveType.Cube,Vector3.zero,Vector3.one,Amber);
            quitFill.gameObject.SetActive(false);

            settingsDrawer = FleetGeometry.Root(console,"Settings drawer");
            settingsDrawer.localPosition = new Vector3(.20f,.09f,-.018f);
            FleetGeometry.Shape(settingsDrawer,"Settings face",PrimitiveType.Cube,Vector3.zero,
                new Vector3(.60f,.39f,.016f),PanelMaterial);
            Label(settingsDrawer,"SETTINGS",new Vector3(-.27f,.157f,-.018f),.031f,ivory);
            paletteKey = DeckKey(settingsDrawer,"PALETTE",new Vector3(0,.092f,-.022f),.54f,
                () => { alternate = !alternate; ApplyPalette(); SavePreferences(); }, () => settingsOpen);
            flashesKey = DeckKey(settingsDrawer,"FLASHES",new Vector3(0,.029f,-.022f),.54f,
                () => { reduced = !reduced; SavePreferences(); }, () => settingsOpen);
            volumeKey = DeckKey(settingsDrawer,"VOLUME",new Vector3(0,-.034f,-.022f),.54f,
                null, () => settingsOpen, false, ControlKind.Slider);
            BindVolume(volumeKey);
            var brief = Label(settingsDrawer,ArcadeBrief,new Vector3(-.27f,-.074f,-.02f),.018f,Color.white);
            brief.anchor = TextAnchor.UpperLeft;
            brief.text = Wrap(brief,ArcadeBrief,.54f,out _);

            BuildHangar(ivory);
            primary = DeckKey(console,"START",new Vector3(.13f,-.17f,-.016f),.23f,Primary,
                () => !settingsOpen && (!Player.IsXR || Run.State==RunState.Paused));
            retryKey = DeckKey(console,"RETRY",new Vector3(.38f,-.17f,-.016f),.23f,
                () => { Run.Abort(); parked=true; }, () => !settingsOpen && Run.State==RunState.Paused);
            resultSummary = Label(console,"",new Vector3(-.012f,.13f,-.018f),.029f,ivory);
            previousDeckState = Run.State;
            UpdateFlightDeck();
        }

        // The hangar: one row per upgrade track. Each row reads like a shop shelf: the name (and IN USE on the main gun
        // in use), three level pips, what the next level changes ("now  >  next"), and one action plate on the right:
        // green BUY n when affordable, dark NEED n when not, cyan USE to switch the main gun, MAX when finished.
        // Pinching anywhere on the row does what the plate says.
        const float RowWidth = .58f, RowHeight = .064f;
        readonly TextMesh[] upgradeEffects = new TextMesh[FleetHangar.Tracks];
        readonly Renderer[,] upgradePips = new Renderer[FleetHangar.Tracks,FleetHangar.MaxLevel];
        readonly Renderer[] upgradePlates = new Renderer[FleetHangar.Tracks];
        readonly LineRenderer[] upgradeOutlines = new LineRenderer[FleetHangar.Tracks];
        static readonly Color PlateText = new Color(.03f,.05f,.09f), EffectText = new Color(.78f,.84f,.88f);
        Transform shipCard; TextMesh shipStatus;
        void BuildHangar(Color ivory)
        {
            hangarDrawer = FleetGeometry.Root(console,"Hangar");
            // XR: the console stands behind the parked ship and the ship is seen below this panel. The desktop preview
            // puts the console in front of the ship, so there the panel moves right to leave the ship and its launch cue in view.
            hangarDrawer.localPosition = new Vector3(Player.IsXR ? .21f : .44f,.10f,-.018f);
            FleetGeometry.Shape(hangarDrawer,"Hangar face",PrimitiveType.Cube,Vector3.zero,
                new Vector3(.62f,.44f,.016f),PanelMaterial);
            Label(hangarDrawer,"HANGAR",new Vector3(-.28f,.185f,-.018f),.031f,ivory);
            hangarShards = Label(hangarDrawer,"",new Vector3(.28f,.185f,-.018f),.028f,ShardGreen);
            hangarShards.anchor = TextAnchor.MiddleRight;
            hangarShards.name = "Shard total";
            hangarNote = Label(hangarDrawer,"",new Vector3(-.28f,.155f,-.018f),.018f,Color.white);
            hangarNote.anchor = TextAnchor.UpperLeft;
            hangarNote.name = "Hangar note";
            for (int n = 0; n < FleetHangar.Tracks; n++)
            {
                var upgrade = (FleetUpgrade)n;
                var key = DeckKey(hangarDrawer,FleetHangar.Name(upgrade),new Vector3(0,.062f-n*.072f,-.022f),RowWidth,
                    () => BuyUpgrade(upgrade), () => HangarOpen);
                // Taller than a standard key; its children are laid out in metres under the label root.
                key.transform.localScale = new Vector3(RowWidth,RowHeight,.016f);
                var row = key.Label.transform.parent;
                row.localScale = new Vector3(1/RowWidth,1/RowHeight,1/.016f);
                key.Label.anchor = TextAnchor.MiddleLeft;
                key.Label.characterSize = .021f*10/64;
                key.Label.transform.localPosition = new Vector3(-RowWidth/2+.015f,.013f,-.013f);
                upgradeEffects[n] = Label(row,"",new Vector3(-RowWidth/2+.015f,-.013f,-.013f),.017f,EffectText);
                upgradeEffects[n].name = "Effect";
                for (int l = 0; l < FleetHangar.MaxLevel; l++)
                    upgradePips[n,l] = FleetGeometry.Shape(row,"Level pip "+l,PrimitiveType.Cube,new Vector3(RowWidth/2-.2f+l*.02f,.013f,-.011f),new Vector3(.012f,.012f,.003f),PanelMaterial).GetComponent<Renderer>();
                upgradePlates[n] = FleetGeometry.Shape(row,"Action plate",PrimitiveType.Cube,new Vector3(RowWidth/2-.075f,0,-.010f),new Vector3(.12f,.044f,.003f),Lime).GetComponent<Renderer>();
                upgradeCosts[n] = Label(row,"",new Vector3(RowWidth/2-.075f,0,-.013f),.02f,PlateText);
                upgradeCosts[n].anchor = TextAnchor.MiddleCenter;
                upgradeCosts[n].name = "Action";
                var outline = FleetGeometry.Line(row,"In use outline",Cyan,.0025f,4,true);
                float x = RowWidth/2+.004f, y = RowHeight/2+.004f;
                outline.SetPosition(0,new Vector3(-x,-y,-.012f));outline.SetPosition(1,new Vector3(x,-y,-.012f));outline.SetPosition(2,new Vector3(x,y,-.012f));outline.SetPosition(3,new Vector3(-x,y,-.012f));
                upgradeOutlines[n] = outline;
                upgradeKeys[n] = key;
            }
            BuildShipCard(ivory);
        }
        // "YOUR SHIP" under the flight deck: the loadout the next flight launches with and, paused, this flight's power-ups.
        void BuildShipCard(Color ivory)
        {
            shipCard = FleetGeometry.Root(console,"Ship status");
            shipCard.localPosition = new Vector3(-.46f,-.215f,-.018f);
            FleetGeometry.Shape(shipCard,"Ship status face",PrimitiveType.Cube,Vector3.zero,new Vector3(.32f,.115f,.016f),PanelMaterial);
            Label(shipCard,"YOUR SHIP",new Vector3(-.145f,.037f,-.018f),.022f,ivory);
            shipStatus = Label(shipCard,"",new Vector3(-.145f,.018f,-.018f),.0165f,EffectText);
            shipStatus.anchor = TextAnchor.UpperLeft;
            shipStatus.name = "Ship loadout";
        }

        // Equips a weapon that is owned but not in use, otherwise buys the track's next level.
        void BuyUpgrade(FleetUpgrade upgrade)
        {
            bool equip = hangar.PressEquips(upgrade);
            if (!hangar.Press(upgrade)) return;
            SaveHangar(true);
            effects.PreviewVolume(volume);
            Debug.Log(equip ? $"HANDFLEET_EQUIP {hangar.Primary}" : $"HANDFLEET_UPGRADE {upgrade} level={hangar.Level(upgrade)} shards={hangar.Shards} primary={hangar.Primary}");
            UpdateFlightDeck();
        }

        void UpdateHangar(bool results)
        {
            bool open = HangarOpen;
            if (hangarDrawer.gameObject.activeSelf != open) hangarDrawer.gameObject.SetActive(open);
            UpdateShipCard();
            if (!open) return;
            hangarShards.text = "SHARDS " + hangar.Shards;
            string help = hangar.Owned(FleetUpgrade.Laser) ? "Pinch a row to buy its next level, or USE to switch main gun." : "Pinch a row to buy its next level.";
            if (results)
            {
                string outcome = Run.Won ? (Run.Endless ? "BOSS DEFEATED, SHIP DOWN" : "FLEET DESTROYED") : "SHIP DOWN";
                string place = lastRank > 0 ? "HIGH SCORE #" + lastRank : "WAVE " + Run.Wave;
                hangarNote.text = outcome + "   SCORE " + Run.Score.ToString("000000") + "   " + place + "   +" + Run.ShardsCollected + " SHARDS" + NewLine + help;
            }
            else hangarNote.text = "Wrecks drop green shards: spend them here." + NewLine + help;
            for (int n = 0; n < FleetHangar.Tracks; n++)
            {
                var upgrade = (FleetUpgrade)n;
                bool inUse = hangar.Equipped(upgrade), maxed = hangar.Maxed(upgrade), equip = hangar.PressEquips(upgrade), afford = hangar.CanBuy(upgrade);
                upgradeKeys[n].Label.text = FleetHangar.Name(upgrade) + (inUse ? "   <color=#57E6F2>IN USE</color>" : "");
                upgradeEffects[n].text = hangar.Describe(upgrade);
                for (int l = 0; l < FleetHangar.MaxLevel; l++) upgradePips[n,l].sharedMaterial = l < hangar.Level(upgrade) ? Cyan : PanelMaterial;
                if (upgradeOutlines[n].gameObject.activeSelf != inUse) upgradeOutlines[n].gameObject.SetActive(inUse);
                var plate = upgradePlates[n]; var action = upgradeCosts[n];
                plate.gameObject.SetActive(!maxed || equip);
                if (equip) { plate.sharedMaterial = Cyan; action.text = "USE"; action.color = PlateText; }
                else if (maxed) { action.text = "MAX"; action.color = Color.white; }
                else if (afford) { plate.sharedMaterial = Lime; action.text = "BUY " + hangar.NextCost(upgrade); action.color = PlateText; }
                else { plate.sharedMaterial = PanelMaterial; action.text = "NEED " + hangar.NextCost(upgrade); action.color = Unaffordable; }
            }
        }

        void UpdateShipCard()
        {
            bool shown = !settingsOpen && (Idle || Run.State==RunState.Paused);
            if (shipCard.gameObject.activeSelf != shown) shipCard.gameObject.SetActive(shown);
            if (!shown) return;
            // Parked: what the next flight launches with. Paused: what this flight has now (dock cards included), plus its power-ups.
            var loadout = Idle ? hangar.Loadout : Run.FlightLoadout;
            bool laser = loadout.Primary==FleetPrimary.Laser && loadout.Laser>0;
            string gun = laser ? "LASER LV " + loadout.Laser : "VULCAN LV " + loadout.Vulcan;
            string text = "MAIN GUN   " + gun + NewLine + "MISSILES LV " + loadout.Homing + "   MAGNET LV " + loadout.Magnet;
            if (!Idle && Run.DamageBoosts+Run.RateBoosts>0)
                text += NewLine + $"DAMAGE +{Mathf.RoundToInt((Run.DamageScale-1)*100)}%   RATE +{Mathf.RoundToInt((Run.RateScale-1)*100)}%";
            shipStatus.text = text;
        }

        FleetControl DeckKey(Transform parent,string caption,Vector3 position,float width,System.Action action,
            System.Func<bool> visible,bool modeled=false,ControlKind kind=ControlKind.Press)
        {
            var control = Control(parent,controls.Count,caption,action,visible,width,kind);
            control.transform.localPosition = position;
            control.Label.anchor = TextAnchor.MiddleCenter;
            control.Label.transform.localPosition = new Vector3(0,0,-.013f);
            if (kind==ControlKind.Slider)
            {
                control.Label.anchor = TextAnchor.MiddleLeft;
                control.Label.transform.localPosition = new Vector3(-width/2+.015f,0,-.013f);
            }
            if (modeled) control.GetComponent<Renderer>().enabled=false;
            return control;
        }

        void UpdateFlightDeck()
        {
            if (Run.State!=previousDeckState) settingsOpen=false;
            previousDeckState=Run.State;
            bool paused=Run.State==RunState.Paused, results=Run.State==RunState.Results;
            settingsDrawer.gameObject.SetActive(settingsOpen);
            settingsKey.Label.text=settingsOpen?"BACK":"SETTINGS";
            paletteKey.Label.text=alternate?"PALETTE: ALTERNATE":"PALETTE: STANDARD";
            flashesKey.Label.text=reduced?"FLASHES: REDUCED":"FLASHES: NORMAL";
            if (!volumeSlider.Dragging) volumeSlider.SetValue(volume);
            volumeKey.Label.text=VolumeText;
            bestValue.text=Mathf.Max(best,Run.Score).ToString("000000");
            // Parked: the weapon the next flight will launch with (a gun count, or L and the laser level).
            bool laser=Idle?hangar.Primary==FleetPrimary.Laser:Run.Primary==FleetPrimary.Laser;
            gunValue.text=laser?"L"+(Idle?hangar.Level(FleetUpgrade.Laser):Run.LaserLevel):((Idle?hangar.Level(FleetUpgrade.Vulcan):Run.WeaponLevel)+1).ToString();
            UpdateHangar(results);
            primary.Label.text=paused?"RESUME":results?"NEW FLIGHT":"START";
            primary.gameObject.SetActive(primary.Visible());
            retryKey.gameObject.SetActive(retryKey.Visible());
            launchCue.gameObject.SetActive(!settingsOpen && Run.State==RunState.Calibration);
            if(launchCue.gameObject.activeSelf)
            {
                // Project the parked ship onto the panel plane, so the authored arrow lands by it in either rig.
                var eye=housing.InverseTransformPoint(Player.ViewCamera.transform.position);
                var ship=housing.InverseTransformPoint(Arena.TransformPoint(Run.Motor.Position));
                var ray=ship-eye;
                if(ray.z>.001f)
                {
                    var target=eye+ray*(-eye.z/ray.z);
                    launchCue.localPosition=target+new Vector3(-.479f,-.31f+.045f,0);
                }
            }
            // A finished flight's result is written in the hangar, which is open whenever the ship is parked.
            resultSummary.gameObject.SetActive(!settingsOpen && paused);
            if (paused) resultSummary.text="PAUSED";
        }
    }
}
