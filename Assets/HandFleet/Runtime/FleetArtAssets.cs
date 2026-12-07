using UnityEngine;
namespace HandFleet
{
    [CreateAssetMenu(menuName="HandFleet/Art library")]
    public sealed class FleetArtAssets : ScriptableObject
    {
        [System.Serializable]
        public struct EnemyWeaponSounds
        {
            public EnemyFamily Family;
            public AudioClip Charge, Fire;
            [Tooltip("Playback pitch for the fire clip. Zero uses the original pitch.")]
            public float FirePitch;
        }

        public GameObject Kestrel, Arena;
        [Tooltip("Where the Kestrel model sits relative to the damage core. The original model's core is 3.5 cm to its side; a model built around its core uses zero.")]
        public Vector3 KestrelOffset = new Vector3(.035f, 0, 0);
        [Header("Orbital station")]
        [Tooltip("Test station around the arena (root carries FleetStation). When set it replaces the plain chamber and Arena: the player waits inside it and rises out into space at launch.")]
        public GameObject Station;
        [Tooltip("Launch cradle and floor pedestal under the parked ship; origin = the parked ship.")]
        public GameObject Deck;
        [Tooltip("Skybox material for open space (Skybox/Cubemap).")]
        public Material Sky;
        [Tooltip("Sky yaw (degrees) that puts the panorama's front at the arena's forward.")]
        public float SkyYaw;
        [Tooltip("Direction toward the sun in arena space, matching the sun in the sky texture. The scene's directional light is turned to shine from it.")]
        public Vector3 SunDirection = new Vector3(-.695f, .53f, .486f);
        public GameObject[] Enemies;
        public AudioClip[] Sounds;
        public AudioClip Ambience;
        public AudioClip JetEngineLoop, FollowerEngineLoop, HeavyEngineLoop;
        public EnemyWeaponSounds[] EnemyWeapons;
        [Tooltip("Station parts that drift in space beyond the platform (DriftField): matte, never lit from inside.")]
        public GameObject[] Debris;
        [System.Serializable]
        public struct SectorArt
        {
            public string Name;
            [Tooltip("Panorama cubemap for this leg of the journey (front = image centre). Swapped into the station sky during the warp dip; none = keep the station sky.")]
            public Texture Sky;
            [Tooltip("Direction toward this sky's sun in arena space.")]
            public Vector3 SunDirection;
            public Color Light; public float Intensity; public Color Ambient;
            [Tooltip("Props that drift past 8-25 m away in this sector (asteroids, satellites, wreckage).")]
            public GameObject[] Props;
        }
        [Header("Journey (arcade sectors)")]
        [Tooltip("Sector 0 = launch over Earth (the station sky), 1 = low orbit, 2 = lunar belt, 3 = the rift.")]
        public SectorArt[] Sectors;
        [Tooltip("Warship hull the boss core sits in, and the models of its weapon pods and shield nodes.")]
        public GameObject BossHull;
        [Tooltip("Hologram card frame for the three supply-dock choices.")]
        public GameObject UpgradeCard;

        // Recorded sounds (Soundsnap) for one cue. When a cue has an entry here it replaces the Sounds table for it:
        // the clips play in turn with a little pitch and volume variation, and never closer together than MinGap seconds
        // (so a fast gun does not turn into a buzz).
        [System.Serializable]
        public struct CueSound
        {
            public FleetCue Cue;
            public AudioClip[] Clips;
            [Tooltip("Optional. Played instead of Clips when the cue is a heavy one (intensity 1 or more), such as a boss weapon pod blowing up.")]
            public AudioClip Heavy;
            [Tooltip("Loudness relative to the volume setting.")]
            public float Volume;
            [Tooltip("Playback pitch; 0 = original.")]
            public float Pitch;
            [Tooltip("Random spread of pitch and volume per play, as a fraction (0.04 = +-4%).")]
            public float PitchJitter, VolumeJitter;
            [Tooltip("Minimum seconds between two plays of this cue; closer ones are skipped.")]
            public float MinGap;
        }
        [Header("Recorded sounds")]
        public CueSound[] CueSounds;
        [Tooltip("Looped while the beam laser fires (replaces the one-shot Laser cue in arcade).")]
        public AudioClip BeamLoop;
        [Tooltip("Radio line opening and closing beeps, a card lighting under a hand, and the last-shield warning.")]
        public AudioClip RadioOpen, RadioClose, CardHover, LowShield;
        [Tooltip("Played as a sector warp ends and the new sector appears.")]
        public AudioClip WarpArrive;
        public bool CueSoundFor(FleetCue cue, out CueSound sound)
        {
            if (CueSounds != null)
                foreach (var entry in CueSounds)
                    if (entry.Cue == cue && entry.Clips != null && entry.Clips.Length > 0) { sound = entry; return true; }
            sound = default; return false;
        }

        public AudioClip SoundFor(FleetCombatEvent cue, out float pitch)
        {
            pitch = 1f;
            if (cue.Family.HasValue && EnemyWeapons != null && (cue.Kind == FleetCue.EnemyShot || cue.Kind == FleetCue.Charge))
            {
                foreach (var weapon in EnemyWeapons)
                {
                    if (weapon.Family != cue.Family.Value) continue;
                    var clip = cue.Kind == FleetCue.Charge ? weapon.Charge : weapon.Fire;
                    if (clip)
                    {
                        if (cue.Kind == FleetCue.EnemyShot && weapon.FirePitch > 0)
                            pitch = Mathf.Clamp(weapon.FirePitch, .25f, 3f);
                        return clip;
                    }
                    break;
                }
            }
            // Cues added after the sound table was authored borrow the closest existing sound.
            var kind = cue.Kind switch
            {
                FleetCue.Nova => FleetCue.Laser,
                FleetCue.Roll => FleetCue.NearMiss,
                FleetCue.SquadDown => FleetCue.LaserReady,
                FleetCue.PartDown => FleetCue.Kill,
                FleetCue.SectorWarp => FleetCue.WarpArrival,
                FleetCue.Deflect => FleetCue.EnemyHit,
                FleetCue.PartDamaged => FleetCue.EnemyHit,
                FleetCue.Missile => FleetCue.PlayerShot,
                FleetCue.DockOpen => FleetCue.Wave,
                FleetCue.DockLock => FleetCue.Resume,
                FleetCue.DockPick => FleetCue.LaserReady,
                FleetCue.Fizzle or FleetCue.Points or FleetCue.DockClose => (FleetCue)(-1),
                _ => cue.Kind
            };
            if (cue.Kind == FleetCue.Deflect) pitch = 1.6f;
            if (cue.Kind == FleetCue.Roll) pitch = 1.3f;
            if (cue.Kind == FleetCue.Nova) pitch = .7f;
            int index = (int)kind;
            return Sounds != null && index >= 0 && index < Sounds.Length ? Sounds[index] : null;
        }
    }
}
