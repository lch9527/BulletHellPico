using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HandFleet.Integration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HandFleet.Editor
{
    // Imports the Blender art kit from Art/Source~ (built by Art/Source~/scripts) and authors the orbital-station art
    // set: materials, the station with its launch rig, the launch cradle, the Kestrel, the 16 enemy prefabs, the space
    // sky and Data/StationArt.asset, which the HandFleet scene's entry then uses.
    // The previous art (Data/GestureArt.asset and Prefabs/) is left untouched: pointing the entry's Art back at
    // GestureArt restores the old look.
    // Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod HandFleet.Editor.FleetStationAuthoring.BuildFromCommandLine
    public static class FleetStationAuthoring
    {
        const string Source = "Assets/HandFleet/Art/Source~/";
        const string Root = "Assets/HandFleet/Art/Station/";
        const string Models = Root + "Models/", Materials = Root + "Materials/", Prefabs = Root + "Prefabs/", Textures = Root + "Textures/";
        const string ArtPath = "Assets/HandFleet/Data/StationArt.asset", PreviousArt = "Assets/HandFleet/Data/GestureArt.asset";
        const float R = 3f;

        // Station kit, props and cradle. These are read/write so the runtime can static-batch them.
        static readonly string[] Kit =
        {
            "E01_WallPanel", "E02_ArchBeam", "E02_ArchFoot_L", "E02_ArchFoot_R", "E03_FloorSector", "E03_FloorHub",
            "E04_ServiceDoor", "E05_ScoreWindow", "E06_RulerStrip", "E06_SignalLampHead", "E06_ServiceLamp",
            "E07_CeilingPetal", "E08_WallPanel_Service", "E09_HullRim", "E11_LiftColumn", "X02_ToolCart", "X03_PartsCrate",
            "X04_CoolantCanister", "X05_Workbench", "X06_DroneRack", "X07_CableTray", "X08_WallLocker", "D00_FlightDeck",
            "D05_Pedestal",
        };
        // EnemyFamily -> model, in the art bible's F numbering.
        static readonly (EnemyFamily family, string model)[] Fleet =
        {
            (EnemyFamily.Needle, "F06_Needle"), (EnemyFamily.Tumbler, "F02_Tumbler"), (EnemyFamily.Spindle, "F10_Spindle"),
            (EnemyFamily.Lancer, "F14_Lancer"), (EnemyFamily.Comet, "F11_Comet"), (EnemyFamily.Gatekeeper, "F16_Gatekeeper"),
            (EnemyFamily.Sentry, "F01_Sentry"), (EnemyFamily.Grenadier, "F07_Grenadier"), (EnemyFamily.Sniper, "F05_Sniper"),
            (EnemyFamily.Frigate, "F09_Frigate"), (EnemyFamily.Battleship, "F12_Battleship"), (EnemyFamily.Carrier, "F13_Carrier"),
            (EnemyFamily.Follower, "F03_Follower"), (EnemyFamily.Skipper, "F04_Skipper"), (EnemyFamily.Shutter, "F08_Shutter"),
            (EnemyFamily.Bell, "F15_Bell"),
        };

        // Material slots of the kit (names as in the FBX files): colour, metallic, roughness, emission strength, alpha.
        // Same values as hf_lib.PALETTE in Blender.
        static readonly (string name, string hex, float metal, float rough, float glow, float alpha)[] Palette =
        {
            ("HF_Hull", "#283D49", .30f, .72f, 0, 1), ("HF_HullDark", "#1A2932", .25f, .82f, 0, 1),
            ("HF_HullLight", "#3A5360", .30f, .66f, 0, 1), ("HF_Graphite", "#243038", .65f, .50f, 0, 1),
            ("HF_Carbon", "#0E1418", .20f, .90f, 0, 1), ("HF_Alloy", "#9B958A", .55f, .58f, 0, 1),
            ("HF_Bone", "#E6DAC5", 0, .40f, 0, 1), ("HF_BoneShade", "#C9BCA4", 0, .48f, 0, 1),
            ("HF_Orange", "#C86232", .10f, .34f, 0, 1), ("HF_OrangeDark", "#8A3F1E", .10f, .42f, 0, 1),
            ("HF_Glass", "#0B1519", 0, .06f, 0, .4f),
            ("HF_Emit_Warm", "#FFC27A", 0, .5f, 1.4f, 1), ("HF_Emit_Engine", "#FF9A3C", 0, .5f, 1.5f, 1),
            ("HF_Emit_Cyan", "#61DDE5", 0, .5f, 1.1f, 1), ("HF_Emit_Rose", "#F277A9", 0, .5f, 1.1f, 1),
            ("HF_Emit_Lime", "#B9E074", 0, .5f, 1.1f, 1), ("HF_Emit_Amber", "#F2A33A", 0, .5f, 1.2f, 1),
            ("HF_Emit_Violet", "#A070F0", 0, .5f, 1.2f, 1),
            // Fleet: the names of the existing FleetPBR slots, flat colours (the kit's UVs are box projections).
            ("Enamel", "#74465F", .15f, .55f, 0, 1), ("EnamelLight", "#8F5B78", .15f, .50f, 0, 1),
            ("EnamelShadow", "#54324A", .15f, .62f, 0, 1), ("Gunmetal", "#2B2D33", .80f, .50f, 0, 1),
            ("Titanium", "#7F838A", .90f, .38f, 0, 1), ("Ceramic", "#E6DAC5", 0, .40f, 0, 1),
            ("Rose", "#F277A9", 0, .5f, 1.1f, 1), ("Core", "#61DDE5", 0, .5f, 1.1f, 1),
        };
        // Arena-space direction toward the sun painted in the sky texture (Blender azimuth -55, elevation 32).
        static readonly Vector3 Sun = new Vector3(-.695f, .53f, .486f);

        [MenuItem("HandFleet/Author orbital station art")]
        public static void Author()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            foreach (var d in new[] { Models, Materials, Prefabs, Prefabs + "Fleet/", Textures }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
            var copied = CopySources();
            AssetDatabase.Refresh();
            var mats = BuildMaterials();
            foreach (var m in Kit) ConfigureModel(m, mats, true);
            ConfigureModel("P01_Kestrel", mats, false);
            foreach (var f in Fleet) ConfigureModel(f.model, mats, true);
            var sky = BuildSky();
            var kestrel = BuildKestrel();
            var enemies = Fleet.OrderBy(f => (int)f.family).Select(f => BuildEnemy(f.family, f.model)).ToArray();
            var deck = BuildDeck();
            var station = BuildStation();
            var art = BuildArt(kestrel, enemies, deck, station, sky);
            UseInScene(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"HANDFLEET_STATION_ART copied={copied} enemies={enemies.Length} sky={(sky ? sky.name : "none")}");
        }

        public static void BuildFromCommandLine()
        {
            try { Author(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ------------------------------------------------------------------ sources
        static int CopySources()
        {
            int n = 0;
            foreach (var name in Kit.Concat(new[] { "P01_Kestrel" }).Concat(Fleet.Select(f => f.model)))
                n += CopyIfChanged(Source + "fbx/" + name + ".fbx", Models + name + ".fbx", true);
            n += CopyIfChanged(Source + "textures/HF_SpaceSky.png", Textures + "HF_SpaceSky.png", false);
            return n;
        }

        static int CopyIfChanged(string from, string to, bool required)
        {
            if (!File.Exists(from))
            {
                if (required) throw new FileNotFoundException("Missing Blender export (run Art/Source~/scripts/rebuild_all.py): " + from);
                return 0;
            }
            if (File.Exists(to) && File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(from))) return 0;
            File.Copy(from, to, true);
            return 1;
        }

        // ------------------------------------------------------------------ materials
        static Dictionary<string, Material> BuildMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new InvalidOperationException("URP Lit shader not found.");
            var result = new Dictionary<string, Material>();
            foreach (var p in Palette)
            {
                string path = Materials + p.name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                m.shader = lit;
                ColorUtility.TryParseHtmlString(p.hex, out var c);
                m.SetColor("_BaseColor", p.glow > 0 ? c * .35f : new Color(c.r, c.g, c.b, p.alpha));
                m.SetFloat("_Metallic", p.metal);
                m.SetFloat("_Smoothness", 1 - p.rough);
                if (p.glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * p.glow);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
                if (p.alpha < 1) Transparent(m); else Opaque(m);
                EditorUtility.SetDirty(m);
                result[p.name] = m;
            }
            return result;
        }

        static void Opaque(Material m)
        {
            m.SetFloat("_Surface", 0); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 1);
            m.SetFloat("_SrcBlend", 1); m.SetFloat("_DstBlend", 0); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 0);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Opaque"); m.renderQueue = -1;
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", 10);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        // ------------------------------------------------------------------ models
        static void ConfigureModel(string name, Dictionary<string, Material> mats, bool readable)
        {
            string path = Models + name + ".fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!mi) throw new FileNotFoundException("Model not imported: " + path);
            mi.globalScale = 1; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false; mi.importBlendShapes = false;
            mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false;
            mi.isReadable = readable; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.None;
            mi.addCollider = false; mi.generateSecondaryUV = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), m.Value);
            mi.SaveAndReimport();
        }

        static GameObject Model(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");
            if (!go) throw new FileNotFoundException("Model missing: " + name);
            return go;
        }

        // An unpacked copy of a model, so the prefabs that use it can be edited and batched freely.
        static GameObject Place(string model, Transform parent, Vector3 position, float yaw, string label = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Model(model));
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            go.name = label ?? model;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return go;
        }

        // Compass placement on the ring: angle from +Z toward +X, like the Blender kit.
        static Vector3 Polar(float r, float degrees, float y = 0)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a));
        }

        static void Remove(GameObject root, params string[] names)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => names.Contains(t.name)).ToArray())
                if (t) Object.DestroyImmediate(t.gameObject);
        }

        static GameObject Save(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ------------------------------------------------------------------ prefabs
        static GameObject BuildKestrel()
        {
            var go = Place("P01_Kestrel", null, Vector3.zero, 0, "Kestrel");
            // FleetVisuals draws the damage core itself (it flashes ivory while invulnerable).
            Remove(go, "Core");
            foreach (var name in new[] { "F0", "F1", "F2", "F3", "F4", "Engine", "Muzzle" })
                if (!go.transform.Find(name)) throw new InvalidOperationException("Kestrel is missing " + name);
            return Save(go, Prefabs + "Kestrel.prefab");
        }

        static GameObject BuildEnemy(EnemyFamily family, string model)
        {
            var go = Place(model, null, Vector3.zero, 0, family.ToString());
            return Save(go, Prefabs + "Fleet/" + family + ".prefab");
        }

        // The launch cradle on its floor pedestal; origin = the parked ship. The console parts of the Blender deck stay out:
        // the game's working console floats behind the ship, and keys that do nothing would invite presses.
        static GameObject BuildDeck()
        {
            var root = new GameObject("Launch cradle");
            var deck = Place("D00_FlightDeck", root.transform, Vector3.zero, 0, "Cradle");
            Remove(deck, "Shell", "Readout_Best", "Readout_Power", "StatusLed", "Key_Menu", "Key_Settings", "Drawer",
                "SliderKnob", "WindowCover", "Panel_Center", "Dock");
            Place("D05_Pedestal", root.transform, Vector3.zero, 0, "Pedestal");
            return Save(root, Prefabs + "LaunchCradle.prefab");
        }

        static GameObject BuildStation()
        {
            var root = new GameObject("Orbital test station");
            var lift = Child(root.transform, "Lift");
            var liftStatic = Child(lift, "Static");
            var stagesRoot = Child(lift, "Stages");
            var sink = Child(root.transform, "Sinking");
            var sinkStatic = Child(sink, "Static");
            var petalsRoot = Child(sink, "Petals");
            var petals = new List<Transform>();
            for (int k = 0; k < 16; k++)
            {
                float a = k * 22.5f;
                var floor = Place("E03_FloorSector", sinkStatic, Vector3.zero, a, "Floor " + k);
                // The inner plate stays under the player as part of the lift platform.
                floor.transform.Find("Inner").SetParent(liftStatic, true);
                var petal = Place("E07_CeilingPetal", petalsRoot, Vector3.zero, a, "Roof petal " + k);
                petals.Add(petal.transform.Find("Petal"));
                string wall = k == 0 ? "E05_ScoreWindow" : k == 3 ? "E04_ServiceDoor" : k == 6 || k == 9 || k == 11 ? "E08_WallPanel_Service" : "E01_WallPanel";
                var w = Place(wall, sinkStatic, Polar(R, a), a, "Wall " + k);
                // The porthole looks straight out into space: no recess box or score plate behind the glass.
                if (k == 0) Remove(w, "RecessBox", "ScorePlane");
                float seam = a + 11.25f;
                Place("E06_RulerStrip", sinkStatic, Polar(R - .014f, seam, .75f), seam, "Ruler " + k);
                if (k != 0 && k != 3) Place("E06_SignalLampHead", sinkStatic, Polar(R - .024f, a, 2.905f), a, "Signal lamp " + k);
                if (k >= 4 && k <= 12) Place("X07_CableTray", sinkStatic, Vector3.zero, a, "Cable tray " + k);
            }
            foreach (var c in new[] { 0f, 90f, 180f, 270f })
            {
                Place("E02_ArchFoot_L", sinkStatic, Vector3.zero, c - 33.75f, "Arch foot L " + c);
                Place("E02_ArchFoot_R", sinkStatic, Vector3.zero, c + 33.75f, "Arch foot R " + c);
                foreach (var d in new[] { -22.5f, 0, 22.5f }) Place("E02_ArchBeam", sinkStatic, Vector3.zero, c + d, "Arch beam " + (c + d));
            }
            foreach (var a in new[] { 112.5f, 157.5f, 202.5f, 247.5f })
                Place("E06_ServiceLamp", sinkStatic, Polar(R - .024f, a, 2.30f), a, "Service lamp " + a);
            // A lived-in service corner, only beside and behind the player.
            Place("X05_Workbench", sinkStatic, Polar(2.62f, 180), 180);
            Place("X08_WallLocker", sinkStatic, Polar(2.78f, 202.5f), 202.5f);
            Place("X08_WallLocker", sinkStatic, Polar(2.78f, 213), 213);
            Place("X02_ToolCart", sinkStatic, Polar(2.25f, 150), 135);
            Place("X03_PartsCrate", sinkStatic, Polar(2.45f, 118), 118);
            Place("X03_PartsCrate", sinkStatic, Polar(2.45f, 118, .305f), 124);
            Place("X03_PartsCrate", sinkStatic, Polar(2.40f, 104), 96);
            Place("X04_CoolantCanister", sinkStatic, Polar(2.45f, 255), 250);
            Place("X04_CoolantCanister", sinkStatic, Polar(2.55f, 262), 300);
            Place("X06_DroneRack", sinkStatic, Polar(2.72f, 236), 236);
            Place("F03_Follower", sinkStatic, Polar(2.46f, 236, .845f), 56, "Captured Follower");
            Place("F01_Sentry", sinkStatic, Polar(2.46f, 236, 1.295f), 56, "Captured Sentry");
            Place("E09_HullRim", sinkStatic, Vector3.zero, 0, "Hull rim");
            Place("E03_FloorHub", liftStatic, Vector3.zero, 0, "Floor hub");
            var column = Place("E11_LiftColumn", lift, Vector3.zero, 0, "Lift column");
            column.transform.Find("Collar").SetParent(liftStatic, true);
            var stages = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                var s = column.transform.Find("Stage " + i);
                s.SetParent(stagesRoot, true);
                stages.Add(s);
            }
            Object.DestroyImmediate(column);

            var key = new GameObject("Station key light").AddComponent<Light>();
            key.transform.SetParent(sink, false);
            key.transform.localPosition = new Vector3(0, 3.15f, 0);
            key.type = LightType.Point; key.range = 6.5f; key.intensity = 2.2f; key.shadows = LightShadows.None;
            ColorUtility.TryParseHtmlString("#FFD9AE", out var warm); key.color = warm;

            var station = root.AddComponent<FleetStation>();
            station.Sinking = sink; station.Petals = petals.ToArray(); station.Stages = stages.ToArray(); station.Interior = key;
            return Save(root, Prefabs + "OrbitalStation.prefab");
        }

        // ------------------------------------------------------------------ sky
        static Material BuildSky()
        {
            string tex = Textures + "HF_SpaceSky.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(tex);
            if (!ti) { Debug.LogWarning("No sky texture at " + tex + " (render it with Art/Source~/scripts/build_skybox.py)."); return null; }
            ti.textureShape = TextureImporterShape.TextureCube;
            ti.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(tex);
            string path = Materials + "HF_SpaceSky.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Skybox/Cubemap");
            if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_Tex", cube); m.SetFloat("_Exposure", 1); m.SetColor("_Tint", new Color(.5f, .5f, .5f, .5f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ art set and scene
        static FleetArtAssets BuildArt(GameObject kestrel, GameObject[] enemies, GameObject deck, GameObject station, Material sky)
        {
            var art = AssetDatabase.LoadAssetAtPath<FleetArtAssets>(ArtPath);
            if (!art)
            {
                // Start from the current art set so the sounds and weapon cues carry over.
                if (!AssetDatabase.CopyAsset(PreviousArt, ArtPath)) throw new InvalidOperationException("Could not copy " + PreviousArt);
                art = AssetDatabase.LoadAssetAtPath<FleetArtAssets>(ArtPath);
            }
            art.Kestrel = kestrel; art.KestrelOffset = Vector3.zero; art.Enemies = enemies;
            art.Station = station; art.Deck = deck; art.Sky = sky; art.SunDirection = Sun;
            EditorUtility.SetDirty(art);
            return art;
        }

        static void UseInScene(FleetArtAssets art)
        {
            var scene = EditorSceneManager.OpenScene(HandFleetBuilder.ScenePath, OpenSceneMode.Single);
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            if (!entry) throw new InvalidOperationException("HandFleetEntry not found in " + HandFleetBuilder.ScenePath);
            if (entry.Art == art) return;
            entry.Art = art;
            EditorUtility.SetDirty(entry);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
