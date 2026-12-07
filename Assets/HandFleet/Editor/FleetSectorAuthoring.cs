using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HandFleet.Editor
{
    // 2026-12 playtest pass: imports the Blender journey art from Art/Source~ (scripts/build_sector_skies.py and
    // scripts/build_sector_props.py) into Art/Sectors and fills Data/StationArt.asset: the sector skies and sun
    // (HF_Sky_Sectors.json), the drifting props, the boss warship hull, the boss part models (BossPod, BossNode, BossTurret, BossPetal) and the supply dock's upgrade card.
    // Materials are the station kit's (Art/Station/Materials), matched by the FBX slot names.
    public static class FleetSectorAuthoring
    {
        const string Source = "Assets/HandFleet/Art/Source~/";
        const string Root = "Assets/HandFleet/Art/Sectors/";
        const string Models = Root + "Models/", Textures = Root + "Textures/", Prefabs = Root + "Prefabs/";
        const string StationMaterials = "Assets/HandFleet/Art/Station/Materials/";
        const string ArtPath = "Assets/HandFleet/Data/StationArt.asset";
        static readonly string[] ModelNames =
        {
            "A01_Asteroid_a", "A01_Asteroid_b", "A01_Asteroid_c", "A01_Asteroid_d", "X10_Satellite", "X11_WreckPlate",
            "B01_WardenHull", "B02_WeaponPod", "B03_ShieldNode", "B04_Turret", "B05_CorePetal", "X20_UpgradeCard",
        };
        // Sector 0 keeps the station sky; 1-3 use the Blender panoramas in journey order.
        static readonly string[] SkyKeys = { null, "Orbit", "Lunar", "Rift" };
        static readonly string[] SectorNames = { "Station approach", "High orbit", "Lunar belt", "The rift" };

        [MenuItem("HandFleet/Author sector journey art")]
        public static void Author()
        {
            foreach (var dir in new[] { Root, Models, Textures, Prefabs, Root + "Materials/" })
                if (!AssetDatabase.IsValidFolder(dir.TrimEnd('/'))) Directory.CreateDirectory(dir);
            int copied = 0;
            foreach (var m in ModelNames) copied += Copy(Source + "fbx/" + m + ".fbx", Models + m + ".fbx");
            foreach (var key in SkyKeys.Where(k => k != null)) copied += Copy(Source + "textures/HF_Sky_" + key + ".png", Textures + "HF_Sky_" + key + ".png");
            AssetDatabase.Refresh();

            var mats = Directory.GetFiles(StationMaterials, "*.mat").Select(p => AssetDatabase.LoadAssetAtPath<Material>(p.Replace('\\', '/')))
                .Where(m => m).ToDictionary(m => m.name, m => m);
            // Slots new to the journey props (values as hf_lib.PALETTE).
            foreach (var (name, hex, metal, rough) in new[] { ("HF_Rock", "#5A4E45", 0f, .9f), ("HF_RockLight", "#8A7262", 0f, .88f), ("HF_Solar", "#24324A", .4f, .45f) })
                mats[name] = Lit(Root + "Materials/" + name + ".mat", hex, metal, rough);
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var m in ModelNames)
            {
                Configure(Models + m + ".fbx", mats);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + m + ".fbx");
                if (!model) throw new FileNotFoundException("Model not imported: " + m);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = m;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                prefabs[m] = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + m + ".prefab");
                Object.DestroyImmediate(go);
            }

            var json = File.ReadAllText(Source + "textures/HF_Sky_Sectors.json");
            var art = AssetDatabase.LoadAssetAtPath<FleetArtAssets>(ArtPath);
            if (!art) throw new FileNotFoundException(ArtPath);
            var sectors = new FleetArtAssets.SectorArt[SkyKeys.Length];
            for (int s = 0; s < sectors.Length; s++)
            {
                sectors[s].Name = SectorNames[s];
                if (SkyKeys[s] == null) { sectors[s].Intensity = 1; sectors[s].Light = Color.white; sectors[s].SunDirection = art.SunDirection; sectors[s].Props = new GameObject[0]; continue; }
                var block = Block(json, "\"" + SkyKeys[s] + "\"");
                sectors[s].Sky = ImportSky(Textures + "HF_Sky_" + SkyKeys[s] + ".png");
                float az = Number(block, "sun_azimuth_deg") * Mathf.Deg2Rad, el = Number(block, "sun_elevation_deg") * Mathf.Deg2Rad;
                sectors[s].SunDirection = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
                sectors[s].Light = Hex(Text(block, "light_color"));
                sectors[s].Intensity = Number(block, "light_intensity");
                sectors[s].Ambient = Hex(Text(block, "ambient_color"));
            }
            GameObject P(string n) => prefabs[n];
            sectors[1].Props = new[] { P("X10_Satellite"), P("X11_WreckPlate"), P("X10_Satellite"), P("A01_Asteroid_a") };
            sectors[2].Props = new[] { P("A01_Asteroid_a"), P("A01_Asteroid_b"), P("A01_Asteroid_c"), P("A01_Asteroid_d") };
            sectors[3].Props = new[] { P("X11_WreckPlate"), P("A01_Asteroid_c"), P("X11_WreckPlate"), P("A01_Asteroid_d") };
            art.Sectors = sectors;
            art.BossHull = P("B01_WardenHull");
            int families = Enum.GetValues(typeof(EnemyFamily)).Length;
            var enemies = art.Enemies ?? new GameObject[0];
            if (enemies.Length < families) Array.Resize(ref enemies, families);
            enemies[(int)EnemyFamily.BossPod] = P("B02_WeaponPod");
            enemies[(int)EnemyFamily.BossNode] = P("B03_ShieldNode");
            enemies[(int)EnemyFamily.BossTurret] = P("B04_Turret");
            enemies[(int)EnemyFamily.BossPetal] = P("B05_CorePetal");
            art.UpgradeCard = P("X20_UpgradeCard");
            art.Enemies = enemies;
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"HandFleet sector art authored: {copied} source files copied, {prefabs.Count} prefabs, {sectors.Length} sectors.");
        }

        static Material Lit(string path, string hex, float metal, float rough)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit; m.SetColor("_BaseColor", Hex(hex)); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", 1 - rough);
            EditorUtility.SetDirty(m); return m;
        }

        static int Copy(string from, string to)
        {
            if (!File.Exists(from)) throw new FileNotFoundException("Blender output missing (run Art/Source~/scripts): " + from);
            if (File.Exists(to) && File.ReadAllBytes(to).SequenceEqual(File.ReadAllBytes(from))) return 0;
            File.Copy(from, to, true); return 1;
        }

        static void Configure(string path, Dictionary<string, Material> mats)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!mi) throw new FileNotFoundException("Model not imported: " + path);
            mi.globalScale = 1; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false; mi.importBlendShapes = false;
            mi.animationType = ModelImporterAnimationType.None; mi.importAnimation = false;
            mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.None;
            mi.addCollider = false; mi.generateSecondaryUV = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), m.Value);
            mi.SaveAndReimport();
        }

        static Texture ImportSky(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!ti) throw new FileNotFoundException("Sky not imported: " + path);
            ti.textureShape = TextureImporterShape.TextureCube;
            ti.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        // Minimal readers for the flat JSON the Blender script writes.
        static string Block(string json, string key)
        {
            int at = json.IndexOf(key, StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("HF_Sky_Sectors.json has no " + key);
            int open = json.IndexOf('{', at), depth = 0;
            for (int i = open; i < json.Length; i++)
            {
                if (json[i] == '{') depth++;
                else if (json[i] == '}' && --depth == 0) return json.Substring(open, i - open + 1);
            }
            throw new InvalidDataException("Unclosed block " + key);
        }
        static string Value(string block, string key)
        {
            int at = block.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException("Missing " + key);
            int colon = block.IndexOf(':', at) + 1, end = colon;
            while (end < block.Length && block[end] != ',' && block[end] != '\n' && block[end] != '}') end++;
            return block.Substring(colon, end - colon).Trim();
        }
        static float Number(string block, string key) => float.Parse(Value(block, key), System.Globalization.CultureInfo.InvariantCulture);
        static string Text(string block, string key) => Value(block, key).Trim('"');
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
    }
}
