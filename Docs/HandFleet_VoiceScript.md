# HandFleet voice script

Radio lines for the arcade flight (playtest pass 2, 2026-12-06). The lines are in the game as subtitles, and since 2026-12-07 all 40 are also spoken by AI voices made on this PC with Kokoro-82M (Apache-2.0): HAVEN is `af_heart`, WARDEN is a blend of `bm_george` and `am_onyx`, slowed and lowered 3 semitones. To change a voice or a line, edit `CAST` in `Assets/HandFleet/Art/Source~/scripts/kokoro_voice.py` (or the line in `FleetVoiceLines.cs`) and run `E:/Unity/Tools/kokoro/.venv/Scripts/python.exe -I kokoro_voice.py generate` (about 20 s). A real actor's `<id>.wav` can replace any line the same way. The table in `Assets/HandFleet/Runtime/FleetVoiceLines.cs` is the source: if a line changes there, change it here too.

## Story

An enemy fleet has come through a rift and is pushing toward a small orbital station. The station has one fighter left, the **Kestrel**. The player flies it from the station out through high orbit and the lunar belt to the rift, where the fleet's command ship, the **Warden**, is waiting.

## Voices

| Voice | Who | How it sounds |
|---|---|---|
| **HAVEN** | The station's flight controller. The main voice. | Calm, warm, dry humour. Speaks to the pilot as a friend. Gets tense in the boss fight but never panics. Close microphone, light radio filter. |
| **WARDEN** | The machine mind of the enemy command ship. | Slow, cold, few words. No anger. Heard only in the rift and the boss fight. Its calm cracks as its core is exposed. Low pitch, heavier processing. |
| **KESTREL** | The player. | Never speaks. |

## Recording and adding the audio

- One file per line, named by its id: `<id>.wav` (for example `haven_launch.wav`).
- Put the files in `Assets/HandFleet/Resources/HandFleetVoice/`. Nothing else is needed: the game looks for a clip with the line's id and plays it when it exists. A line with no file stays a subtitle, timed from its length.
- Mono WAV, 44.1 or 48 kHz, levelled to about -18 LUFS, with at most 0.1 s of silence at each end. Unity imports the folder as mono Vorbis (`FleetAudioImport` in `Editor/FleetAudioAuthoring.cs`).
- While a line plays, the other sounds drop to 55% and the subtitle stays up for the length of the clip plus half a second. A short radio beep opens every line.

## How lines are scheduled

- **Story** lines wait their turn in a queue (at most four waiting). Most play once per flight.
- **Cut-in** lines go to the front of the queue. They are the big moments: a boss stage change, the endings.
- **Bark** lines are short reactions. A bark is dropped if the radio is busy, or if another bark played in the last 7 seconds, so they never pile up.

## Launch and the journey

| Id | Voice | Line | Direction | When | Type |
|---|---|---|---|---|---|
| `haven_launch` | HAVEN | "Kestrel, you're clear of the bay. Whatever comes through, it stops with you." | Steady, a little proud. The first thing the player hears. | Wave 1 of a flight begins (first launch). | Story |
| `haven_relaunch` | HAVEN | "Back in the fight. Let's try that again." | Encouraging, no blame. | Wave 1 begins after a flight that ended in defeat. | Story |
| `haven_sector2` | HAVEN | "They're running for high orbit. Stay on them. I'll keep the lights on back here." | Urgent, then a dry aside. | First wave of sector 2, High orbit (wave 3). | Story |
| `haven_sector3` | HAVEN | "Lunar belt. Lots of rock, lots of places to hide. Not all of it is rock." | Wary. Lower voice on the second sentence. | First wave of sector 3, Lunar belt (wave 5). | Story |
| `haven_sector4` | HAVEN | "That tear in the sky is the rift. Something big just woke up on the other side." | Awed and uneasy. | First wave of sector 4, The rift (wave 7). | Story |
| `warden_contact` | WARDEN | "Small ship. You are a long way from home." | First time we hear it. Slow, flat, almost curious. | The last wave before the boss begins (wave 8). | Story |

## Supply dock

| Id | Voice | Line | Direction | When | Type |
|---|---|---|---|---|---|
| `haven_dock1` | HAVEN | "Supply pad is up. Set her down and pick your poison." | Brisk, friendly. | The supply pad comes up for the 1st time (after the warp to sector 2). | Story |
| `haven_dock2` | HAVEN | "Pad's up again. Take a breath, take a gun." | Relaxed. | The supply pad comes up for the 2nd time (sector 3). | Story |
| `haven_dock3` | HAVEN | "Last pad before the rift. Choose well." | Serious. | The supply pad comes up for the 3rd time (sector 4). | Story |
| `haven_dock_boss` | HAVEN | "One more resupply. After this, it's the Warden." | Quiet, bracing. | The supply pad comes up before the boss. | Story |
| `haven_pick1` | HAVEN | "Good choice. Try not to scratch it." | Dry humour. | An upgrade card is taken (1st, 4th ... pick). | Story |
| `haven_pick2` | HAVEN | "Fitted. Go make it count." | Short, confident. | An upgrade card is taken (2nd, 5th ... pick). | Story |
| `haven_pick3` | HAVEN | "That'll leave a mark. On them, hopefully." | Smiling. | An upgrade card is taken (3rd, 6th ... pick). | Story |
| `haven_dock_missed` | HAVEN | "Pad's gone. You'll manage without." | Shrug in the voice. | The pad goes down and no card was taken. | Bark |

## In the fight

| Id | Voice | Line | Direction | When | Type |
|---|---|---|---|---|---|
| `haven_squad1` | HAVEN | "Whole wing, gone. Beautiful." | Delighted, quick. | A whole enemy squad is destroyed (alternates with the next line). | Bark |
| `haven_squad2` | HAVEN | "Clean sweep, Kestrel." | Approving. | A whole enemy squad is destroyed (alternates with the previous line). | Bark |
| `haven_combo` | HAVEN | "You're on a streak. Don't stop now." | Excited. | The combo reaches 20 for the first time in a flight. | Bark |
| `haven_shield_low` | HAVEN | "Shields are gone, Kestrel. Fly like it matters." | Tense, close to the mic. | The last shield breaks. A warning tone plays with it. | Bark |
| `haven_nova_hint` | HAVEN | "Nova's charged. Pinch your free hand and clear the sky." | Instruction, clear and unhurried. | NOVA is charged for the first time in a flight. | Story |
| `haven_roll_hint` | HAVEN | "Twist your ship hand to roll. Nothing can touch you mid-spin." | Instruction, clear and unhurried. | From wave 2, the first time there is enough energy to roll. | Story |

## The Warden

| Id | Voice | Line | Direction | When | Type |
|---|---|---|---|---|---|
| `haven_boss` | HAVEN | "That's the Warden. Guns first, then its shields. One piece at a time." | Controlled fear. A plan, not a pep talk. | The Warden appears. | Cut-in |
| `warden_boss` | WARDEN | "I have unmade a hundred stations. Yours is next." | A statement of fact. | Straight after HAVEN's boss briefing. | Story |
| `haven_pod_down` | HAVEN | "Weapon pod down!" | Shouted, short. | A weapon pod is destroyed. | Bark |
| `haven_turret_down` | HAVEN | "Turret's scrap. Keep going." | Fast. | A turret is destroyed. | Bark |
| `warden_guns` | WARDEN | "Weapons lost. Irrelevant." | No emotion at all. | Both pods and both turrets are gone (boss stage 2 begins). | Cut-in |
| `haven_shields_up` | HAVEN | "Guns are gone, but it's raising shields. Hit the three nodes on the ring." | Quick redirect. | Straight after WARDEN's line: the three shield nodes appear. | Story |
| `haven_node_down` | HAVEN | "Node's out. It's flickering." | Hopeful. | A shield node is destroyed. | Bark |
| `haven_armour` | HAVEN | "Shields are down! Peel that armour off the core." | Rising energy. | All three nodes are gone (boss stage 3 begins: four armour plates). | Cut-in |
| `warden_armour` | WARDEN | "You scratch at the door. It will not open." | Contempt, very slow. | Straight after HAVEN's line. | Story |
| `haven_petal_down` | HAVEN | "Plate's off. I can see the core." | Leaning in. | An armour plate is destroyed. | Bark |
| `haven_core` | HAVEN | "Core's exposed. Everything you've got, Kestrel!" | The big push. | All four plates are gone (boss stage 4: the core). | Cut-in |
| `warden_core` | WARDEN | "You cannot unmake me." | The first crack in its calm. | Straight after HAVEN's line. | Story |
| `warden_core65` | WARDEN | "Recalculating." | Clipped. Something is wrong and it knows. | The core falls to 65% health. | Story |
| `warden_core30` | WARDEN | "This... was not predicted." | Breaking up, slower. | The core falls to 30% health. | Cut-in |
| `haven_core30` | HAVEN | "It's coming apart. Finish it!" | Shouting over noise. | Straight after WARDEN's line. | Story |

## Endings

| Id | Voice | Line | Direction | When | Type |
|---|---|---|---|---|---|
| `warden_death` | WARDEN | "I... will be... remembered." | Fading out mid-word. | The Warden is destroyed. | Cut-in |
| `haven_victory` | HAVEN | "Warden is gone. The station's safe. Come home, Kestrel. First round's on me." | Relief, then warmth. | Straight after WARDEN's last line. | Story |
| `haven_endless` | HAVEN | "More of them coming through the rift. No rest for you, Kestrel." | Rueful. | Second wave after the boss in endless play. | Story |
| `haven_defeat` | HAVEN | "Kestrel is down. Get back on the pad. We're not done." | Firm. Not sad. | The Kestrel is destroyed before the Warden. | Cut-in |
| `haven_endless_end` | HAVEN | "Kestrel's down, but the Warden went first. That's a win in my book." | Proud. | The Kestrel is destroyed in endless play, after the Warden. | Cut-in |

## Totals

40 lines: 32 for HAVEN, 8 for WARDEN. About 328 words, roughly 2.2 minutes of speech.
