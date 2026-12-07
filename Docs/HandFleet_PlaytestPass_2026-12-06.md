# HandFleet — playtest pass (2026-12-06)

Arcade mode changes made in response to the 2026-12 playtest feedback. Screenshots are in
`Docs/HandFleetVFX/Journey/` (rendered by the explicit test `VfxCaptureTests.CaptureJourney`).

## What to check on the headset

| Feedback | Change | Where to look |
|---|---|---|
| Too few enemies | Waves are about twice as crowded (7–16 alive), and sentries fly in V formations of 5–7 | Waves 1–8 |
| Kamikaze planes explode before hitting | Drones now use a proximity fuse (9 cm) and only fizzle well outside the play window or behind your head | Waves 2+ (drones) |
| Weak hit feedback | Gold "+points ×mult" pops at each kill, a short hit-stop on heavy kills, SQUAD DOWN bonus when a whole formation dies, and combo counter next to the ship | Any kill |
| Monotonous attacks | **NOVA**: pinch with your *free* hand when the energy bar under the shield pips turns gold. It clears all enemy shots and damages everything. **BARREL ROLL**: twist the ship hand quickly (~70°). The ship spins, you're briefly invulnerable, and drones lose lock | Energy bar above the ship |
| Dull boss | The Gatekeeper core now sits in a warship hull (Blender). Destroy the 2 weapon pods first (one sweeps a laser after a red warning, one fires 5-shot fans). Then 3 shield nodes circle the ring. Then the core can be damaged; shots bounce off before that | Wave 9 (boss) |
| Monotonous environment | 4 sectors, with a warp (sky dip and cyan streaks) between them. Waves 1–2: station approach over Earth. 3–4: high orbit (sunrise limb). 5–6: lunar belt (Moon and asteroids). 7–8 and the boss: the rift (pink nebula tear) | Wave banners show the sector name |
| Inconsistent UI | One palette: cyan = yours, gold = reward, red-orange = threat, ivory = neutral | HUD, banners |
| Weak player SFX | Gun volume raised; NOVA, roll, squad and boss-part sounds added (reusing existing clips at new pitches) | — |
| No story | HAVEN (the station) radio lines at each sector, the boss briefing, each boss stage, and the ending. One-time hints for NOVA and roll | Text under the play window |

## Not done in this pass
- No new audio clips (no music or new SFX were authored); new cues reuse existing clips.
- Aliasing: MSAA 4x was already on; no render-scale change, to protect the 90 Hz frame rate. Thin line effects may still shimmer.
- Ambient light does not change per sector (only the sun's direction, colour and intensity do).

## Files
- Simulation: `Runtime/ArcadeExtras.cs` (new), `HandFleetRun.cs`, `ArcadeCombat.cs`, `GestureCombat.cs`, `HandFleetSettings.cs`, `HandFleetPattern.cs`, `FleetCombatEvent.cs`
- Presentation: `Runtime/ArcadeHud.cs` (new), `ArcadePresentation.cs`, `FleetVisuals.cs` (roll), `FleetEffects.cs`, `FleetEnemyViews.cs` (boss hull), `FleetStation.cs`, `Integration/HandFleetEntry.Journey.cs` (new)
- Art: `Art/Source~/scripts/build_sector_skies.py`, `build_sector_props.py` (Blender) → `Art/Sectors/`; menu **HandFleet > Author sector journey art** (`Editor/FleetSectorAuthoring.cs`) fills `Data/StationArt.asset`
- Tests: `ArcadeTests` updated for the boss armour, bigger first wave and drone margin; new tests for drone fuse, combo, nova and roll
- Pre-change backup: `Art/Source~/backup_2026-12-06/code`

---

# Pass 2 (2026-12-06, after the first headset playtest)

Feedback: the gun sound hurts at high fire rate; the boss is one spot for 30+ seconds; the centre pillar blocks the view; the story needs voice-over.

## What to check on the headset

| Feedback | Change | Where to look |
|---|---|---|
| Gun sound is painful | The single 55 ms click is replaced by 4 softer recordings (Soundsnap) played in turn, each shot slightly different in pitch and volume, and at most 11 gun sounds a second however fast the gun fires. The beam laser has its own loop. New recordings also for missiles, NOVA, barrel roll, squad down, points, deflected shots, boss part damaged and destroyed, boss stage change, sector warp and arrival, the dock, the radio beeps and the low-shield warning | Hold fire from wave 1; pick VULCAN at a dock to hear it at a higher fire rate |
| Boss is monotonous | The Warden is now 12 parts in 4 stages, none needing more than about 6 s of fire. **1 Guns:** 2 weapon pods (60 HP) and 2 turrets (40). **2 Shields:** 3 shield nodes on the ring (30 each). **3 Armour:** 4 plates closed over the core like an iris (35 each). **4 Core:** 150 HP (was 450). The HUD line shows the stage and how many parts are left | Wave 9 |
| No visible change while shooting | Every part has two damage stages (at 66% and 33% health; the core every 50 HP): panels fall off, glowing insides show, smoke then fire, and the part changes how it attacks. A destroyed part blows its hull armour off and leaves a burning stub | Any boss part |
| Pillar blocks the view | The launch pad sinks into the floor 0.6 s after launch and stays down during the fight. It is up between flights as before | Start of any flight |
| Dock to choose an upgrade | After each warp into a new sector (before waves 3, 5, 7) and before the boss, the pad rises for 15 s and the wave waits. Hold the ship over the pad (within 7 cm, 0.4 s) to lock on. Three cards appear; touch one with either hand for 0.5 s. The ship lifts off and the wave starts. Ignoring the pad for 15 s skips the dock. Docked for 25 s with no pick takes a card for you | "DOCK TO UPGRADE" over the pad after the first warp |
| Upgrade cards | Free, pick 1 of 3, this flight only (the hangar and saved upgrades are not changed): VULCAN GUN +1, BEAM LASER +1 (switches the main gun), HOMING MISSILES +1, SHARD MAGNET +1, OVERCHARGE (all damage up), SHIELD CELL (all shields restored), NOVA CELL (NOVA charges 50% faster). At least one of the three is a weapon | Dock cards; the pause card shows the current levels |
| Voice-over | The game is ready for recorded lines: 40 lines for HAVEN (station controller) and WARDEN (the enemy warship), each with an id. A line whose recording exists plays as voice with the other sounds turned down; without one it shows as a subtitle with a radio beep. Script and recording notes: `Docs/HandFleet_VoiceScript.md` | Subtitles in flight |

## Not done in this pass
- **No voice audio.** Script only, as agreed. Put `<id>.wav` in `Assets/HandFleet/Resources/HandFleetVoice/` and the line plays.
- **Sounds:** all 31 Soundsnap clips are in (the last 13 were added later the same day): boss stage change, a heavier blast for weapon pods, sector warp and arrival, dock rise, lock, pick and sink, card hover, radio open and close, low-shield warning. `DockConfirm.wav` is a spare and is not used. To change a sound: put the new download in `E:\Assets\SFX`, edit the table in `Art/Source~/scripts/conform_handfleet_sfx.py`, run it, then run the menu **HandFleet > Author Soundsnap audio**.
- No music.
- Balance (boss part health, dock timing, card strength) has not been tried on a headset.
- Aliasing and per-sector ambient light: unchanged from pass 1.

## Files
- Simulation: `Runtime/ArcadeDock.cs` (new: dock, cards, `FlightLoadout`), `ArcadeExtras.cs` (boss stages, turrets, petals, damage stages), `ArcadeCombat.cs` (`ApplyLoadout`, dock offer), `HandFleetRun.cs`, `HandFleetPattern.cs`, `GestureCombat.cs`, `FleetCombatEvent.cs`, `HandFleetSettings.cs` (`DockSeconds`)
- Presentation: `Runtime/ArcadeDockHud.cs` (new), `FleetVoiceLines.cs` (new), `ArcadeHud.cs`, `FleetEnemyViews.cs` (damage stages, armour), `FleetEffects.cs` (sound variants, minimum gap), `FleetArtAssets.cs` (`CueSounds`), `Integration/HandFleetEntry.Dock.cs` (new: pad sinks and rises)
- Audio: raw downloads in `E:\Assets\SFX`; game clips in `Audio/Soundsnap/` with `SourceManifest.json`; `Editor/FleetAudioAuthoring.cs` (menu and import rules)
- Art (Blender, `Art/Source~/scripts/build_sector_props.py`): `B01_WardenHull` (break-away armour, turret and plate sockets), `B02`–`B05` boss parts with `Break1/2` and `Scar1/2` children, `X20_UpgradeCard`
- Tests: `ArcadeTests` (78, six new: four boss stages, damage stages, dock offer, docking and picking, every card, last dock before the boss); `StationTests` (pad down in flight); `MissionTests` (full run takes its dock cards); `VfxCaptureTests.CaptureJourney` (dock and boss-stage captures in `Docs/HandFleetVFX/Journey/`)
- Pre-change backups: `Art/Source~/backup_2026-12-06b/code`, `Art/Source~/backup_2026-12-06c_sector_props`

---

# Pass 3 (2026-12-06 evening, after the second headset playtest)

| Feedback | Change | Where to look |
|---|---|---|
| Hangar only works by reaching out and touching | Each hand now shows its own pointer between flights (cyan line, gold with a dot when it is on something). Pinch to press, from any distance. Works the same on PICO and Quest; the system rays are hidden in HandFleet. Cause of the old behaviour: presses were blocked while any hand was within 25 cm of the parked ship, which sits between you and the hangar; now only a hand within grab range (14 cm) of the ship is ignored, and only for its own pinch | Hangar, settings, pause |
| Dock cards cannot be chosen | While docked, the hands are shown again and both hands get pointers: point at a card and pinch, or touch it (fingertip or palm, within 8 cm of its centre, for 0.4 s) | After the first warp: set the ship on the pad |
| Cards are only text | Each card now loops a small demo: 3 s "NOW", then 3 s "WITH CARD" (tags at the top light up in turn). VULCAN: bullet streams for the current and next level; BEAM LASER: thin beam stops at the first enemy, wide beam pierces both; HOMING: straight shots vs missiles curving onto side targets; MAGNET: pull ring doubles; OVERCHARGE: enemy health bar empties sooner; SHIELD CELL: pips refill; NOVA CELL: meter fills 1.5x faster. Under it: name, level step (`LV 1 > 2`, `DAMAGE +25%`...), one-line effect. Cards are 30% larger | Dock cards (`Runtime/ArcadeCardDemo.cs`, `ArcadeDockHud.cs`) |

The device log now has `HANDFLEET_DOCK offered/locked/picked/expired`, `HANDFLEET_POINTER` and `HANDFLEET_PRESS_BLOCKED` lines for diagnosis. Files: `Integration/HandFleetEntry.Pointer.cs` (new), `HandFleetEntry.cs`, `MetaFleetInput.cs` (fingertip), `Runtime/HandFleetInput.cs`, `ArcadeDock.cs`; tests `PlayMode/PointerTests.cs` (new), `ArcadeTests.AFingertipOrAPointerPicksADockCard`. Backup: `Art/Source~/backup_2026-12-07/code`.

## Pass 3b (2026-12-07): boss laser sounds, voice samples

| Sound | Soundsnap | Plays when |
|---|---|---|
| `BossCharge.wav` | 385644, the 1 s build-up before its peak | A weapon pod warns before its laser sweep |
| `BossBeam.wav` | 1145774, 1.7 s with a 0.3 s fade | The pod's sweeping laser fires |
| `BossTurret.wav` | 512833, 0.4 s, cut below 80 Hz | Each turret dart shot (the turrets keep the sentry's warning sound) |

The boss cues now name their own families (`EnemyFamily.BossPod`, `BossTurret`) in `ArcadeExtras.cs`, and `FleetAudioAuthoring` adds both families to `StationArt.EnemyWeapons`.

Voice samples: `Docs/HandFleetVoiceSamples/` has 8 lines made with Windows text-to-speech plus effects (HAVEN: radio band, light drive and hiss, radio beeps; WARDEN: deeper and slower, metallic comb, long echo). They are only meant to show style and timing. They are not the final voices.

Known issue: `StationTests.CaptureStationViews` sometimes fails in the filtered play-mode set with MissingReferenceException (a destroyed Transform). It passes when rerun and when run alone.

## Pass 3c (2026-12-07): AI voice-over

ElevenLabs was not available, so all 40 radio lines are now spoken by Kokoro-82M, a free AI voice model (Apache-2.0) that runs on this PC. The model and its Python are in `E:\Unity\Tools\kokoro`. HAVEN uses `af_heart` with a light radio filter. WARDEN blends `bm_george` and `am_onyx`, slowed and lowered 3 semitones, with a metallic comb and an echo. Clips are in `Assets/HandFleet/Resources/HandFleetVoice/` (mono Vorbis). Generator: `Art/Source~/scripts/kokoro_voice.py`, which reuses the line parser and treatment in `elevenlabs_voice.py`. That script also works with ElevenLabs if a key becomes available. Test recordings of the other candidate voices are in `Docs/HandFleetVoiceSamples/kokoro_audition/`.
