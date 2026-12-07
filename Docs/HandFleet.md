# HandFleet gesture campaign

The HANDFLEET main-menu entry now opens the gesture campaign. The existing shared player rig and presentation restoration are retained. The previous Classic mission, settings, art, serialized enemy IDs, and score records remain available as legacy assets.

## Controls

Calibrate in a relaxed fingers-forward pose. Calibration centers the ship in the flight volume. Move the controlling hand to steer; aim along the fingers. Choose either hand in the paused console.

- Fingers outward: attack. Fire only when an enemy is acquired within the 8-degree aiming cone; retain the target to 12 degrees. Shots are immediate, 20 per second, with visible tracers. Intervening enemies intercept shots.
- Back of hand outward: shield. Absorb projectiles for energy. Three seconds of continuous use breaks the shield; four seconds of cooldown follows. Overload does not damage the hull. Ramming and the flight boundary bypass the shield.
- Palm outward: ultimate. Requires more than 80 energy, drains 25 per second, and stops when the gesture changes or energy reaches zero. The beam destroys ordinary enemies and intersecting projectiles; Gatekeeper receives 160 DPS. Laser kills do not create energy drops.
- Desktop: mouse movement steers, wheel changes depth, right-drag aims, 1/2/3 select attack/defense/ultimate, P or Escape pauses, and left-click selects console controls.

Normal kills drop ten energy, collected by touching the drifting pickup. Shield absorption awards at most ten energy per second. Three unblocked hits end a run. Crossing the visible spherical flight boundary during combat ends it immediately. Practice is nonlethal and starts with 90 energy to demonstrate the laser; combat starts at zero energy.

Fusion is absent from the gesture campaign. Pinching selects menus and does not fire the laser. Pausing, focus loss, missing hands, and input discontinuities suspend combat; recovery rebases the hand and requires a newly recognized gesture.

## Campaign and tuning

`Assets/HandFleet/Data/GestureCampaign.asset` contains a 25-second practice, the document's four ordered level group lists, five-second rests, and Gatekeeper. Combat groups use full starting-health costs against 2.5/5/7.5/10 seconds of baseline DPS. The next group is admitted below 25% remaining budget; individual spawns wait for capacity and are never skipped. There are 164 authored enemies across the four levels, plus three practice enemies and Gatekeeper. Carrier followers are additional bounded summons.

The new families are Sentry, Grenadier, Sniper, Frigate, Battleship, Carrier, and Follower. Their starting health corresponds to 0.5/1.5/1/2/4/6/0.25 seconds at 20 DPS. Carriers release three followers, with limits of six per carrier and twelve globally. Enemies' existing bullets persist after destruction.

`GestureFlightSettings.asset` owns aiming, firing, energy, shielding, spawn pacing, and flight tuning. `GestureArt.asset` references separate enemy prefab variants and retains the original player and boss art. Runtime presentation adds the enclosing chamber, damage glow, speed-colored projectiles, target marker, ship HUD, rear-threat cues, and lethal-boundary warning. Current defaults reserve 512 hostile projectile slots, 32 enemy slots, and 64 energy-drop slots.

Records use `HandFleet.Gesture.v1.Best`; previous Classic records are unchanged. The old **Author Classic assets** command intentionally restores Classic authoring and should not be used to rebuild this campaign.

## Validation and remaining acceptance

On November 8, 2026, the upgraded assembly passed 28 EditMode tests, six HandFleet PlayMode tests, and seven shared-menu PlayMode regressions. These cover gesture dwell, targeting, shield overload/absorption, energy threshold, laser interception, persistent bullets, fatal boundaries, spawn-budget deferral, full campaign/retry, scene art, shared rig ownership, and menu transitions. Desktop renders are saved under `Logs/HandFleetGesture`.

The November 8 Android ARM64 IL2CPP development build succeeded with zero errors (37 warnings) and was installed over the existing app on USB Quest 3 `2G0YC5ZG5V04ZW`, preserving app data. The APK is `Builds/HandFleetGesture-Quest.apk` (132,406,747 bytes). Launch logs confirm XR initialization and rendered frames; no Unity exceptions or fatal errors were found in the captured launch log.

The build required temporarily embedding the existing Pico SDK under `Packages/com.unity.xr.openxr.picoxr` to repair its script associations, and initializing its null platform app ID to an empty string. The original SDK files and manifest were preserved; the temporary copy is archived under `Library/HandFleetQuestSdk`. The original external package location is restored after building. Configuration backups and launch evidence are under `Logs/HandFleetGesture`. Repeat that package-staging workaround if the external SDK again loses its script associations.

Real-hand gesture reliability, palm-normal behavior on both hands, stereo comfort, arm fatigue, and sustained Quest CPU/GPU performance remain unverified. The intended refresh target is 90 Hz, not a measured result. The development smoke-test launch extra remains `metahackthone.handfleet_smoke_test=true`; its input/workload now targets the gesture campaign and never saves synthetic scores.

## PICO build

**HandFleet > Build PICO APK** builds HandFleet alone for PICO 4 / 4 Ultra as `Builds/HandFleet-Pico.apk` (package `com.metahackathon2026.handfleet`, name HandFleet, 90 Hz). **Build PICO APK and run** also installs it on every connected adb device that reports a PICO manufacturer (an attached Quest is left alone) and launches it; **Install last PICO APK and run** skips the build. A development variant is also in the menu. With the editor closed: `Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod HandFleet.Editor.HandFleetPicoBuild.BuildFromCommandLine` (add `-development` and/or `-install`).

The builder wraps the shared `PicoBuild.Prepare` / `Restore`: the PICO OpenXR features and the portable UnityXR player go in for the build and the Quest configuration, package id, product name and open scenes come back afterwards, even when the build fails. The shared build list is not changed. The active build target must be Android. In this APK the console's MAIN MENU button reads HOLD TO QUIT (a one-second pinch hold), because there is no main menu. In the full game's PICO build HandFleet runs from MainMenu as before.

PICO specifics in the integration: the hand reader skips the UnityXR rig's static prefab hand, and HandFleet pauses PICO see-through while its opaque chamber is shown. Meta's MRUK package starts a per-frame updater (`MRUKGlobalContext`) in every build; on PICO it found no OVRPlugin and threw every frame, so `MetaOnlyRuntimeGuard` switches it off at startup wherever OVRPlugin cannot load.

## Flight console (XR)

The console faces the eye from about 1 m away, its panel centre about 11 degrees under the eye line (`HandFleetEntry.ConsolePose`), placed from the head pose at launch. Visible controls flow in one row (arcade: PALETTE, FLASHES, VOLUME); the exit is on the title row, top right. Hint text wraps to the panel. VOLUME is a slider: pinch it and sweep sideways (5% steps with a preview sound), release to save. Console clicks are ignored while a hand is within 25 cm of the parked ship, so a grab pinch cannot press a button behind it. A pinch on one hand no longer waits for the other hand to open. Every press logs `HANDFLEET_BUTTON <label>`.

## Arcade: launch, weapons, shields and hangar (2026-12-03)

The shipped mission is the arcade one (`ArcadeCampaign.asset`, `ArcadeFlightSettings.asset`). Tuning lives in the settings asset; upgrade numbers live in `FleetHangar`.

- **Launch from the palm.** Grab the parked ship (pinch or fist). It stays in the closed hand and follows it (prompt: TURN YOUR PALM UP AND OPEN YOUR HAND). When that hand faces up (`PalmUpDot`) and opens (`OpenCurl`) for `LaunchDwell` seconds the flight starts: the ship rests on the palm (`LaunchRest`), rises to its hover height (`GripPalmDepth`, 5.5 cm) with a slight overshoot over `LaunchSeconds` (0.8 s), with a particle burst and the start sound, untouchable and holding fire. Then it hovers over the palm, nose along the fingers and top out of the palm, and turns 1:1 with the hand whichever way it is held. A carrying hand lost for 1 s puts the ship back on its cradle; console keys ignore presses while carrying. The pointer rays are hidden in flight; the hand meshes stay visible (`HideHandsInFlight` hides them too). Desktop preview still launches with START.
- **Aim.** While enemies are on the field the weapons fire along the nose. The only aim assist is a 1.5 degree cone (`AimConeAngle`): a shot bends onto an enemy whose body is that close to the line. Everything else is your aim.
- **Weapons (hangar).** Each weapon row says what it has now, what the next level gives and the cost. Pressing an owned weapon that is not equipped equips it (free); pressing the equipped one buys its next level.

  | Track | Levels | Costs |
  | --- | --- | --- |
  | VULCAN GUN (main gun) | 1 gun, twin, 3-way, 5-way + 30% rate | 4 / 10 / 20 |
  | LASER BEAM (main gun) | locked; beam 10, 16, 24 cm wide, 14 / 18 / 24 damage per second, pierces | 6 / 12 / 20 |
  | HOMING MISSILES | none; 1 missile per s, 2 per s, 2 per 0.6 s (3 damage, seek the enemy nearest the nose) | 5 / 12 / 20 |
  | SHARD MAGNET | none; shards fly in from 30, 60, 100 cm | 2 / 5 / 10 |

  Buying the first laser level equips it. Saves are `v2|shards|vulcan|laser|homing|magnet|primary` in `HandFleet.Arcade.v1.Hangar`; the first format is converted (guns and magnet kept, hull and fire-rate spending refunded as shards).
- **Shields.** The core dies to one hit. Flights launch with `StartShields` (0) layers; each wave cleared (and the boss) adds one, up to `MaxShields` (3), and the next wave's banner says +1 SHIELD. A hit with layers left costs one (break burst, `Invulnerability` seconds of cover). Layers show as rings around the ship on your palm and as pips above it; with none there is nothing drawn. The far scoreboard shows `SHIELD ||.`.
- **Pickups.** Every 4th ordinary kill drops a green shard (+1), heavy ships a large one (+3), the boss pays 10. Every 15th kill (`RepairKills`) also drops a cyan repair ring labelled +SHIELD that restores one layer (250 points when full). Shards are banked on pickup, so retrying or quitting never loses them.
- **No pause on a turned hand.** A palm facing the user is the Quest system-gesture pose; that hand keeps flying the ship and only its pinch is ignored. Tracking dropouts under `TrackingGrace` (0.3 s) no longer freeze the flight.

- **Hangar rows (2026-12-03, second pass).** Each row: name (the main gun in use says IN USE and has a cyan outline), three level pips, "now  >  next" in plain words, and one action plate: green BUY n, dark NEED n, cyan USE (switch main gun), or MAX. Pinching the row does what the plate says. A YOUR SHIP card under the flight deck shows the loadout the next flight launches with (main gun and level, missiles, magnet), and while paused also this flight's power-ups.
- **In-flight power-ups.** Every 8th kill (`BoostKills`) and every Frigate, Carrier or Battleship drops one: DAMAGE (pink triangle, +25% to all damage) or FIRE RATE (amber hexagon, +20% gun and missile rate; with the laser, +20% beam damage). Whichever stack is lower drops first; each stacks to `MaxBoosts` (4) and lasts the flight; a full stack pays 250 points. Pickups pop "DAMAGE +50%" etc. at the ship and the scoreboard lists the totals.
- **Damage you can see, no health bars.** Below 60% health an enemy trails smoke, thicker as it weakens; below 33% it also burns, throws sparks and shudders; destroyed, it bursts into fire and sparks. One additive particle system each for smoke, fire and sparks (soft runtime texture on a copy of the engine-trail material), emitted per enemy.
- **Enemy shot variants.** Any formation can carry a variant (`ArcadeGroup.Variant`), marked by a badge around each hull: FAST (white triangle; quick thin needles, x1.9 speed), SLOW (lime hexagon; big beads, x0.5 speed, x1.8 size), HOMING (amber diamond; amber darts that steer toward the ship at 70 deg/s for 1.8 s and stop turning once past it) and LEAD (pink star; aims where the ship will be from its current velocity, at most 0.9 s / 45 cm ahead). Rings, fans, tiles, beams and rams keep their safe geometry. They arrive one at a time in the authored waves (fast from wave 3, lead 4, slow 5, homing 6) and endless laps give unmarked formations a random variant.

Not yet checked on a headset: palm-up and open thresholds, smoke/fire density, badge legibility on real hands, hover height, beam and ring legibility, hangar key sizes.

## Orbital station and launch into space (2026-12-04)

The arcade scene now uses `Data/StationArt.asset` (the art set from the Blender kit in `Assets/HandFleet/Art/Source~`). The previous set, `Data/GestureArt.asset` with `Prefabs/`, is untouched: pointing the scene entry's **Art** back at it restores the old look (plain 16-panel chamber, old Kestrel and fleet).

- **Between flights** the player stands in the closed round test station (16 wall bays at 3 m, the porthole ahead looks out into space, a service corner behind). The parked ship rests on its launch cradle on a floor pedestal; the console floats behind it as before.
- **Launch.** When a flight starts (`Run.State` Running, Recovering, Paused or TrackingHold) the 16 roof petals swing up and out, then the station sinks 7 m below the player's platform (`FleetStation`, 5 s, eased). The platform (inner floor disc, cradle, console) never moves; a telescoping lift column extends under it down to the sunken floor. The sky is a skybox (`HF_SpaceSky`: stars, a faint Milky Way, a teal planet below ahead, the sun up-left) and does not move. The scene's directional light is turned to come from the sky's sun and is dimmed to 35% while the roof is closed; a warm point light under the cap fades out as the roof opens.
- **Return.** When the flight ends (results after the wreck is cleared, or retry/abort) the station rises back and closes.
- **New art:** Kestrel (finger vanes F0–F4 now move), all 16 enemy families (`Chassis`, `Armor 1..N` pieces, flat colours on the FleetPBR slot names), launch cradle and pedestal, station kit and props, sky. Projectiles, pickups and effect lines are still the runtime-drawn shapes.
- **Rebuild:** run the Blender scripts (`Art/Source~/scripts/rebuild_all.py`, sky: `build_skybox.py`), then **HandFleet > Author orbital station art** (or `-executeMethod HandFleet.Editor.FleetStationAuthoring.BuildFromCommandLine`). It copies the FBX files to `Art/Station/Models`, builds materials, prefabs and `StationArt.asset`, and points the scene at it.
- Tests: `StationTests.StationReplacesTheChamberAndOpensIntoSpaceForAFlight`; `StationTests.CaptureStationViews` (explicit) renders reference views into `Docs/HandFleetStation`.

Not yet checked on a headset: comfort of the 7 m rise in 5 s, the platform size (inner disc radius 1.46 m) against where players actually stand, sky sharpness, and Quest frame time with the station (about 87k triangles, of which the lift column's 12k are hidden until launch; static parts are batched by material at load, the 16 roof petals are not).

## Arcade effects, first batch (2026-12-04)

Built from the VFX album (`Docs/HandFleetVFX/Round2/album`, "soap bubble in sunlight"). Runtime code: `Runtime/KestrelVfx.cs`, `Runtime/ArrivalWarning.cs`; shaders in `Resources/HandFleetVFX` (URP unlit, single-pass stereo, loaded with `Resources.Load` so they ship in builds). If the shaders fail to load, the old rings and violet warp rings come back.

- **Shield layers.** One soap film per layer, nested around the Kestrel (egg fitted to the hull bounds plus 1.5 cm, layers 10% apart). Only the rims show, brightest on the sun side (`Art.SunDirection`); inner films are dimmer. They replace the flat rings around the ship; the pips above it stay.
- **Shield hit.** `Hit(at, travel)` now passes the shot's position and direction on `ShieldBreak` / `Hit` (the cue's Position and Direction). The outer film dents on the struck side (0–40 ms), interference rings run from the dent (to 180 ms), it tears open with a bright edge (180–350 ms) and fades by 700 ms; up to 24 droplets fly away from the shot (8 with FLASHES: REDUCED). `FleetEffects` no longer adds its cube burst for these two cues.
- **Flash veil.** During any invulnerability window (1 s after a hit, 0.8 s launch, resume grace) a silver thin film on the hull drains from nose to tail, so its edge is the timer. A near miss during the veil leaves a ripple. Replaces the cyan protection ring in arcade.
- **Lethal hit.** The hull hides; a grey copy of its parts flies apart from the core and shrinks away over 1.6 s (own unscaled clock, so the results screen does not freeze it).
- **Arrival warning.** Replaces the violet rings: a red star point at the warp point (first 35% of the warning), then a glowing red contour of each incoming ship at its formation slot inside a notched ring, then on `WarpArrival` a short flash and the contours peel off as red sparks. `HandFleetRun.PendingFamily/PendingCount/PendingSlot(n)` expose the pending formation (slots come from the same `FormationSlot` that `SpawnGroup` uses).

Tests: `VfxCaptureTests.ShieldFilmsFollowLayersAndBreakOnTheStruckSide` (regular suite). Renders for review: run the explicit `HandFleet.Tests.VfxCaptureTests.CaptureEffects`; images go to `Docs/HandFleetVFX/Implementation`.

Not yet done from the album: kill effects, boss breakup, launch sunlight on the palm, palm caustic, drift debris (weapons: see the second batch). Not yet checked on a headset: film brightness, droplet size, warning legibility at 2–2.6 m, frame time.

## Arcade effects, second batch: weapons (2026-12-04)

Album plates W1–W5. Runtime code: `Runtime/WeaponVfx.cs` (built by `FleetVisuals` in arcade when its shaders load); shaders `ShotGlass`, `EnemyBead`, `LaserSleeve` in `Resources/HandFleetVFX`. It only reads the run; no rule changed. Without the shaders the old shots and flat beam come back.

- **Vulcan.** Friendly bolts are glass capsules (about 3 cm, cool rim, white-hot head) trailing two thin threads about 9 cm long; additive, so a 5-way fan stays separate dashes. A small four-point glint at the muzzle for 45 ms on each volley (half brightness with FLASHES: REDUCED). Replaces the cyan muzzle cube.
- **Laser.** A thin white-cyan core inside a clear sleeve whose radius is exactly `BeamRadius` (the hit band), with thin iridescent edges and a faint fill; the sleeve flares from a narrow throat over the first 25 cm. Ignition: the core snaps out in 40 ms and the sleeve unrolls in 120 ms with a bright front ring. Each enemy inside the band gets a contact star and a small rainbow ring (same band test as `StepBeam`). Release: the sleeve withdraws from the muzzle over 150 ms and leaves a line of droplets (24, or 8 reduced). The old flat cyan beam is hidden while this runs.
- **Missiles.** Graphite darts (lit `Graphite` material) with a cyan nose glint; each draws a thin cyan thread (TrailRenderer, 0.6 s, 16 pooled) that shows the curve. A puff of 4 droplets at launch.
- **Friendly hits.** When a friendly shot stops before its life runs out it hit an enemy: a white star just outside the hit radius, facing back along the shot, plus a spray of cyan droplets (6 for a bolt, 14 for a missile; a third with FLASHES: REDUCED). Replaces the amber `EnemyHit` cubes (kills keep their old cubes until the kill batch).
- **Enemy fire.** Every hostile shot keeps its shape but uses `EnemyBead`: opaque and unlit, rose body (amber for homing shots and armed tiles), sun key plus a little teal planet bounce, darker limb with a thin hot outline, and a tight specular point (one from the sun, one held toward the eye). No halo, so the bead's edge is the danger edge. Shot meshes now use 12 sides instead of 8.

Tests: `VfxCaptureTests.WeaponEffectsDrawTheGunsLaserAndEnemyFire` (glass bolt and missile meshes, a thread while a missile flies, bead shader on enemy shots, sleeve on and flat beam off with the laser). Renders: the explicit `HandFleet.Tests.VfxCaptureTests.CaptureWeapons` writes `11_`–`18_` into `Docs/HandFleetVFX/Implementation` (it aims the palm at the formation so the laser crosses it). Note: a run with `-testFilter HandFleet` also runs both capture tests and rewrites those images.

Not done from these plates: stars bending inside the laser sleeve (needs the opaque texture, too costly on Quest for now), armour seams glowing under the beam, enamel chips and scorch flecks on hit, the enemy shots' short dark tail, and dimming the sky during dense barrages. The laser release frame was not captured (the field never cleared in the capture run). The hit capture is taken 40 ms after the star appears, because droplets start just outside the hit radius and need a moment to clear the hull. Not yet checked on a headset: bolt and thread visibility at 2 m, sleeve brightness when seen almost end-on, bead colour against the planet, frame time with a full barrage.

## Arcade effects, third batch: hits and kills (2026-12-04)

Album plates K1–K3. Runtime code: `Runtime/KillVfx.cs` (the light: film bubbles, pops, droplets, the boss core bubble, seams, the rainbow ring) driven by `FleetEnemyViews` (which still moves the wreck plates and decides the beats). Built by `FleetVisuals` with the weapon effects; without them kills fall back to the old fire burst.

- **Ordinary hit** (from the weapons batch): white contact star and cyan droplets; the struck plate still flashes for 90 ms.
- **Light kill** (all small ships), 0.45 s: plates fling out as before, and a small thin-film bubble swells at the middle of the hull for 120 ms, then pops into a white star and a shell of droplets.
- **Heavy kill** (Frigate, Carrier, Battleship), 1.5 s: the Battleship's seven muzzles pop one after another every 90 ms (other heavies pop their three biggest plates); plates drift apart slowly at full size and shrink over the last 40%.
- **Gatekeeper**, 3 s: 0–0.45 s white-hot light leaks from the four slots between the armour shells (on the face toward the player) with glints at the rim; from 0.3 s the shells hinge open, the iris petals spin away and the orange clamps blow off, while the core becomes a rose/cyan film bubble that swells; at 0.95 s it pops into about 220 droplets with a large star, takes the chassis with it and leaves a rainbow ring for 2 s; at 1.3 s ten lime beads (the boss shards) drift toward the player. The wreck keeps playing on the results screen (own clock).
- **Chain kills**: at most one bright peak (bubble) every 150 ms; other light kills in that window only throw a few droplets.
- **Damage** (soap-bubble mode): no smoke or flames. The scar line on a ship below half health is a flickering white-hot seam, and below a third it throws sparks.
- The old cube bursts for kills are gone in this mode (`FleetEffects`).

Tests: `VfxCaptureTests.KillsComeInThreeWeights` (a Sentry kill swells and pops a bubble; a Gatekeeper kill shows seams, then the core bubble, then the ring, and its shells are still up at 2 s). Renders: explicit `CaptureKills` writes `21_`–`30_`; it clears the field and places parked enemies to kill.

Not done: enamel chips and scorch flecks on ordinary hits, the iris jamming half open, armour seams glowing under the laser. The heavy muzzle pops are small at play distance and should be judged on a headset. Not yet checked on a headset: bubble and droplet brightness, boss sequence length, frame time with 220 droplets.

## Arcade effects, fourth batch: space, launch light and pickup symbols (2026-12-04)

Album plates E2–E4, T2 and the W5 note.

- **Drift debris** (`Runtime/DriftField.cs`, list `FleetArtAssets.Debris` in `Data/StationArt.asset`: E07 roof petal, E01 wall panel, X07 cable tray, X04 coolant canister, F01 Sentry). Two of each plus two procedural broken solar panels (blue cells with a grid, brushed back with struts, one corner torn off) sit in a diagonal band high across the sky, 8–20 m out, never inside the 32° cone ahead where enemies fight. Emission is off (the Sentry husk is darkened and missing a plate), so they are lit only by the sun. They turn 2–6°/s and drift 2–8 cm/s along the band, wrapping round. No colliders. The closed chamber hides them between flights.
- **Palm caustic** (`Runtime/PalmCaustic.cs`): with at least one shield layer and the palm turned to the sun, a small rainbow caustic sits on the palm on the side away from the sun (kept within 3.5 cm of the palm centre), stretched as the sun gets lower, brighter with more layers, half as bright with FLASHES: REDUCED, hidden with `HideHandsInFlight`. Launch itself has no shield, so it first appears after wave 1. The sun on the ship at launch is still the station's existing sun ramp (`FleetStation.SunInside`).
- **Barrage dimming** (`HandFleetEntry.DimSky`): the station sky copy's exposure drops by up to 20% as hostile shots in the air go from 20 to 60, easing over about half a second.
- **Pickup symbols instead of words** (user request): power-ups are a ring facing the player around a symbol (`Runtime/PickupIcon.cs`): shield crest with a plus (cyan, shield layer), starburst (pink, damage), two chevrons pointing up (amber, fire rate). Shards are the spinning lime diamond, drawn 1.5x when worth more than one; no number. The rising popup at the ship shows the same symbol for shield/damage/fire rate (shards still show "+N"); the damage and fire-rate totals stay on the scoreboard.

Tests: `VfxCaptureTests.DebrisCausticAndBarrageDimming`, `VfxCaptureTests.PickupsShowSymbolsNotWords`. Renders: explicit `CaptureSky` (31–35) and `CapturePickups` (36).

Not done: the hard specular cap on the solar panel's back (and halving it with reduced flashes), the moon and the station's navigation lights seen from above, a second sunlit beat on the palm at 40% roof opening (needs the station's progress in the presentation layer). The hand mesh is not drawn in the desktop renders, so the caustic floats there; on a headset it depends on the hand being shown. Not yet checked on a headset: debris readability at 8–20 m, caustic size and brightness, whether 20% dimming is noticeable.

Troubleshooting (2026-12-04): Unity (editor and batch mode) crashed on start inside `OVRPlugin.dll` (Meta XR SDK 1.207, exception 0xc0000409, logged in the Windows Application event log; the editor log ends at `OVRTelemetry ... Telemetry_Init`). The cause was a stuck adb server left over after a Quest 3 had been plugged in; `adb kill-server` (the Unity SDK's `platform-tools/adb.exe`) fixed it. A Unity run can leave a new adb server behind, so stop adb before each batch run if the crash comes back.
