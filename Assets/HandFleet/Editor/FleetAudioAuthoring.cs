using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HandFleet.Editor
{
    // 2026-12 playtest pass 2: wires the Soundsnap recordings in Audio/Soundsnap into Data/StationArt.asset.
    // The clips are made from the raw downloads (E:/Assets/SFX) by Art/Source~/scripts/conform_handfleet_sfx.py, which
    // also writes Audio/Soundsnap/SourceManifest.json. A cue whose clip is missing gets no entry here and keeps its
    // older sound (FleetArtAssets.SoundFor), so the menu can be run again whenever more recordings arrive.
    public static class FleetAudioAuthoring
    {
        public const string Folder = "Assets/HandFleet/Audio/Soundsnap/";
        const string ArtPath = "Assets/HandFleet/Data/StationArt.asset";

        // cue, clip name (Name.wav, or Name_1.wav, Name_2.wav ... played in turn), fallback clip name, volume,
        // pitch and volume spread, minimum seconds between two plays.
        // A clip named <clip>Heavy.wav, when there is one, is played for the heavy form of the cue (CueSound.Heavy).
        static readonly (FleetCue cue, string clip, string fallback, float volume, float pitchJitter, float volumeJitter, float minGap)[] Cues =
        {
            // The gun can fire 23 times a second; it sounds at most 11 times a second, and never twice the same.
            (FleetCue.PlayerShot, "Gun", null, .5f, .04f, .1f, .09f),
            (FleetCue.Missile, "Missile", null, .55f, .05f, .08f, .12f),
            (FleetCue.Nova, "Nova", null, 1f, 0, 0, .5f),
            (FleetCue.Roll, "Roll", null, .7f, .05f, 0, .2f),
            (FleetCue.SquadDown, "SquadDown", null, .85f, .02f, 0, .3f),
            (FleetCue.Points, "Points", null, .4f, .06f, .1f, .06f),
            (FleetCue.Deflect, "Deflect", null, .6f, .08f, .1f, .05f),
            (FleetCue.PartDamaged, "PartDamaged", null, .9f, .06f, .05f, .1f),
            (FleetCue.PartDown, "PartDown", null, 1f, .05f, 0, .1f),
            (FleetCue.BossPhase, "BossPhase", null, 1f, 0, 0, .3f),
            (FleetCue.SectorWarp, "SectorWarp", "Warp", .85f, 0, 0, 1f),
            (FleetCue.DockOpen, "DockOpen", null, .8f, 0, 0, 1f),
            (FleetCue.DockLock, "DockLock", null, .8f, 0, 0, .3f),
            (FleetCue.DockPick, "DockPick", "DockConfirm", .85f, 0, 0, .3f),
            (FleetCue.DockClose, "DockClose", null, .7f, 0, 0, 1f),
        };

        [MenuItem("HandFleet/Author Soundsnap audio")]
        public static void Author()
        {
            AssetDatabase.Refresh();
            var art = AssetDatabase.LoadAssetAtPath<FleetArtAssets>(ArtPath);
            if (!art) throw new FileNotFoundException(ArtPath);
            var entries = new List<FleetArtAssets.CueSound>();
            var missing = new List<string>();
            foreach (var c in Cues)
            {
                var clips = Clips(c.clip);
                if (clips.Length == 0 && c.fallback != null) clips = Clips(c.fallback);
                if (clips.Length == 0) { missing.Add(c.cue.ToString()); continue; }
                entries.Add(new FleetArtAssets.CueSound { Cue = c.cue, Clips = clips, Heavy = Clip(c.clip + "Heavy"), Volume = c.volume, Pitch = 1, PitchJitter = c.pitchJitter, VolumeJitter = c.volumeJitter, MinGap = c.minGap });
            }
            art.CueSounds = entries.ToArray();
            art.BeamLoop = Clip("BeamLoop");
            art.RadioOpen = Clip("RadioOpen"); art.RadioClose = Clip("RadioClose");
            art.CardHover = Clip("CardHover"); art.LowShield = Clip("LowShield");
            art.WarpArrive = Clip("WarpArrive");
            // The Warden's weapons: the pods' warning and sweeping laser, the turrets' shots (their warning keeps the sentry's).
            var weapons = (art.EnemyWeapons ?? new FleetArtAssets.EnemyWeaponSounds[0]).Where(w => w.Family != EnemyFamily.BossPod && w.Family != EnemyFamily.BossTurret).ToList();
            var sentry = weapons.FirstOrDefault(w => w.Family == EnemyFamily.Sentry);
            if (Clip("BossCharge") || Clip("BossBeam")) weapons.Add(new FleetArtAssets.EnemyWeaponSounds { Family = EnemyFamily.BossPod, Charge = Clip("BossCharge"), Fire = Clip("BossBeam") });
            if (Clip("BossTurret")) weapons.Add(new FleetArtAssets.EnemyWeaponSounds { Family = EnemyFamily.BossTurret, Charge = sentry.Charge, Fire = Clip("BossTurret") });
            art.EnemyWeapons = weapons.ToArray();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"HandFleet Soundsnap audio authored: {entries.Count} cues ({entries.Sum(e => e.Clips.Length)} clips), beam loop {(art.BeamLoop ? "yes" : "no")}. " +
                      (missing.Count > 0 ? "Cues that keep their older sound: " + string.Join(", ", missing) + "." : "Every cue has a recording."));
        }

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + name + ".wav");
        static AudioClip[] Clips(string name)
        {
            var single = Clip(name);
            if (single) return new[] { single };
            var list = new List<AudioClip>();
            for (int i = 1; i < 16; i++) { var clip = Clip(name + "_" + i); if (!clip) break; list.Add(clip); }
            return list.ToArray();
        }
    }

    // Import rules for HandFleet's recorded audio.
    // Audio/Soundsnap: short mono effects, kept as authored (32 kHz, levels set by the conform script, no normalising).
    // Resources/HandFleetVoice: radio lines (FleetVoiceLines), mono Vorbis kept compressed in memory so a full set of
    // lines costs little memory; one line decodes at a time.
    public sealed class FleetAudioImport : AssetPostprocessor
    {
        public const string VoiceFolder = "/Resources/HandFleetVoice/";
        void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            var importer = (AudioImporter)assetImporter;
            if (path.StartsWith(FleetAudioAuthoring.Folder))
            {
                importer.forceToMono = true; importer.loadInBackground = false;
                var so = new SerializedObject(importer); var normalize = so.FindProperty("m_Normalize");
                if (normalize != null) { normalize.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad; settings.compressionFormat = AudioCompressionFormat.ADPCM;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; settings.preloadAudioData = true;
                // A loop must meet itself exactly: ADPCM pads the end, PCM does not.
                if (Path.GetFileNameWithoutExtension(path).EndsWith("Loop")) settings.compressionFormat = AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
            }
            else if (path.Contains(VoiceFolder))
            {
                importer.forceToMono = true; importer.loadInBackground = false;
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory; settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = .6f; settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
            }
        }
    }
}
