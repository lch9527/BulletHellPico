# HandFleet

HandFleet is a standalone hand-tracked arcade shooter for PICO and Meta Quest. Pick up the ship, turn your palm up
and open your hand to launch it; it hovers over your palm and follows your hand while its guns fire along the nose.
Twist your hand for a barrel roll, pinch with the free hand for NOVA, dock between sectors to choose an upgrade card,
and take down the Warden, a four-stage boss warship.

This repository contains HandFleet only. It mirrors the HandFleet game from the MetaHackathon2026 collection
(Unity Version Control `/main`), adapted to run alone: the app opens directly into the HandFleet scene and its
exit control quits the app.

- Unity 6000.3.21f1, URP, Android target. Package `com.metahackathon2026.handfleet`, product name HandFleet.
- Packages resolve on first open; Git must be installed (the PICO OpenXR SDK is pinned by commit in
  `Packages/manifest.json`).
- Code: `Assets/HandFleet` (`Runtime` = rules and presentation, `Integration` = scene entry, input and XR rig helpers
  in `Integration/XR`, `Editor` = authoring and builds in `Editor/Packaging`, `Tests`).
- Art sources: `Assets/HandFleet/Art/Source~` (Blender files and the scripts that rebuild the station, ships,
  sectors and sky; Unity ignores this folder). Rendered previews and source textures are not included.
- PICO APK: **HandFleet > Build PICO APK** writes `Builds/HandFleet-Pico.apk`; **Build PICO APK and run**
  also installs and launches it on connected PICO headsets.
- Quest APK: **HandFleet > Build Quest APK** writes `Builds/HandFleet-Quest.apk`.
- Command line (editor closed): `Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod
  HandFleet.Editor.HandFleetPicoBuild.BuildFromCommandLine` for PICO, or
  `HandFleet.BuildTools.HandFleetQuestBuild.BuildFromCommandLine` for Quest.
- Tests: `-runTests -testPlatform EditMode -testFilter HandFleet` (and `PlayMode`).

Design notes: [Docs/HandFleet.md](Docs/HandFleet.md),
[playtest passes](Docs/HandFleet_PlaytestPass_2026-12-06.md), [voice script](Docs/HandFleet_VoiceScript.md),
[Docs/HandFleetValidation.md](Docs/HandFleetValidation.md),
[Docs/HandFleetClassicReference.md](Docs/HandFleetClassicReference.md).

Audio: sound effects are licensed Soundsnap and Kenney clips; the radio voice-over is generated with Kokoro-82M
(Apache-2.0).
