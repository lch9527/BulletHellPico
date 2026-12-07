using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // Station debris drifting in open space (album plates E2-E4): torn roof petals, wall shards, a cable tray, a dented
    // coolant canister, a gutted training drone and a broken solar panel. They sit in a diagonal band high across the sky,
    // 8-20 m from the player, outside the cone ahead where enemies fight. Matte, lit only by the sun (emission removed),
    // turning slowly (2-6 deg/s) and drifting 2-8 cm/s along the band, wrapping round when they leave it. No colliders.
    // While the roof is closed the chamber walls hide them, so they can always be there.
    public sealed class DriftField : System.IDisposable
    {
        sealed class Piece { public Transform View; public float Azimuth, Elevation, Distance, Speed; public Vector3 Spin; }
        readonly List<Piece> pieces = new();
        readonly List<Object> owned = new();
        readonly Transform root;
        public const float Near = 8, Far = 20, ClearCone = 32;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");

        // What each station part becomes and how big it is drawn (longest side, metres).
        static readonly float[] Sizes = { 1.6f, 1.2f, 1.0f, .7f, .6f };

        public DriftField(Transform arena, FleetArtAssets art, Material litTemplate)
        {
            root = FleetGeometry.Root(arena, "Drift field");
            var sources = new List<GameObject>();
            if (art && art.Debris != null) foreach (var d in art.Debris) if (d) sources.Add(d);
            var random = new System.Random(20261204);
            var block = new MaterialPropertyBlock();
            int count = 0;
            // Two of each station part, plus two solar panels.
            for (int copy = 0; copy < 2; copy++)
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    var view = Object.Instantiate(sources[i], root, false).transform; view.name = sources[i].name + " (drifting)";
                    Fit(view, Sizes[Mathf.Min(i, Sizes.Length - 1)] * (copy == 0 ? 1 : .7f));
                    bool husk = sources[i].name.Contains("Sentry");
                    Matte(view, block, husk, random);
                    Add(view, count++, random);
                }
                if (litTemplate) { var panel = SolarPanel(litTemplate, copy == 0 ? 1.4f : 1f); Add(panel, count++, random); }
            }
        }

        // Scale a model so its longest side is 'size' metres.
        static void Fit(Transform view, float size)
        {
            var renderers = view.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (longest > 1e-4f) view.localScale *= size / longest;
        }

        // Debris is never lit from inside: emission off. The drone husk is scorched darker and has lost one armour plate.
        static void Matte(Transform view, MaterialPropertyBlock block, bool husk, System.Random random)
        {
            bool dropped = false;
            foreach (var r in view.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var c in r.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                if (husk && !dropped && r.name.StartsWith("Armor")) { r.enabled = false; dropped = true; continue; }
                r.GetPropertyBlock(block); block.SetColor(EmissionId, Color.black);
                if (husk && r.sharedMaterial && r.sharedMaterial.HasProperty(BaseColorId)) block.SetColor(BaseColorId, r.sharedMaterial.GetColor(BaseColorId) * .45f);
                r.SetPropertyBlock(block); block.Clear();
            }
        }

        void Add(Transform view, int index, System.Random random)
        {
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // Spread along the band: azimuth -80..80 deg, elevation rising from left to right, kept out of the cone ahead.
            float azimuth = -80 + (index + .5f) * 160f / 12 + Range(-5, 5);
            float elevation = Mathf.Lerp(22, 48, (azimuth + 80) / 160f) + Range(-6, 6);
            if (Mathf.Abs(azimuth) < ClearCone && elevation < ClearCone) elevation = ClearCone + Range(0, 8);
            var p = new Piece { View = view, Azimuth = azimuth, Elevation = elevation, Distance = Range(Near, Far), Speed = Range(.02f, .08f) * (random.NextDouble() < .5 ? -1 : 1) };
            var axis = new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1)).normalized;
            p.Spin = axis * Range(2, 6);
            view.localRotation = Quaternion.Euler(Range(0, 360), Range(0, 360), Range(0, 360));
            pieces.Add(p); Place(p);
        }

        static void Place(Piece p)
        {
            var dir = Quaternion.Euler(-p.Elevation, p.Azimuth, 0) * Vector3.forward;
            p.View.localPosition = dir * p.Distance;
        }

        public void Present(float dt)
        {
            if (dt <= 0) return;
            foreach (var p in pieces)
            {
                // Speed is metres per second along the band; convert to degrees of azimuth at this distance.
                p.Azimuth += p.Speed / p.Distance * Mathf.Rad2Deg * dt;
                if (p.Azimuth > 85) p.Azimuth -= 170; else if (p.Azimuth < -85) p.Azimuth += 170;
                Place(p); p.View.localRotation = Quaternion.Euler(p.Spin * dt) * p.View.localRotation;
            }
        }

        public int Count => pieces.Count;

        // A broken solar panel: deep blue cells with a crisp grid on one side, brushed aluminium with struts on the back,
        // one corner torn off. Built from a lit template material so it takes the sun like the station parts.
        Transform SolarPanel(Material template, float size)
        {
            var view = FleetGeometry.Root(root, "Solar panel (drifting)");
            var mesh = Own(PanelMesh());
            view.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = view.gameObject.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cells = Own(new Material(template) { name = "Solar cells (runtime)" });
            var cellMap = Own(CellTexture());
            if (cells.HasProperty("_BaseMap")) cells.SetTexture("_BaseMap", cellMap);
            cells.SetColor(BaseColorId, Color.white); Smooth(cells, .82f, .25f);
            var back = Own(new Material(template) { name = "Panel back (runtime)" });
            back.SetColor(BaseColorId, new Color(.62f, .64f, .67f)); Smooth(back, .5f, .9f);
            foreach (var m in new[] { cells, back }) { m.SetColor(EmissionId, Color.black); m.DisableKeyword("_EMISSION"); }
            r.sharedMaterials = new[] { cells, back };
            view.localScale = Vector3.one * size;
            return view;
        }
        static void Smooth(Material m, float smoothness, float metallic)
        {
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        }
        T Own<T>(T thing) where T : Object { owned.Add(thing); return thing; }

        // 1 x 0.5 x 0.02, cells on +Y (submesh 0), back and edges (submesh 1); the +X+Z corner is cut off.
        static Mesh PanelMesh()
        {
            const float w = .5f, d = .25f, t = .01f, cut = .14f;
            var outline = new[] { new Vector2(-w, -d), new Vector2(w, -d), new Vector2(w, d - cut), new Vector2(w - cut * 1.6f, d), new Vector2(-w, d) };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var top = new List<int>(); var rest = new List<int>();
            // Top and bottom faces as fans.
            int topStart = v.Count; foreach (var o in outline) { v.Add(new Vector3(o.x, t, o.y)); uv.Add(new Vector2(o.x / (2 * w) + .5f, o.y / (2 * d) + .5f)); }
            for (int i = 1; i + 1 < outline.Length; i++) { top.Add(topStart); top.Add(topStart + i + 1); top.Add(topStart + i); }
            int bottomStart = v.Count; foreach (var o in outline) { v.Add(new Vector3(o.x, -t, o.y)); uv.Add(Vector2.zero); }
            for (int i = 1; i + 1 < outline.Length; i++) { rest.Add(bottomStart); rest.Add(bottomStart + i); rest.Add(bottomStart + i + 1); }
            // Edges, with their own vertices so they shade flat.
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % outline.Length]; int s = v.Count;
                v.Add(new Vector3(a.x, t, a.y)); v.Add(new Vector3(b.x, t, b.y)); v.Add(new Vector3(b.x, -t, b.y)); v.Add(new Vector3(a.x, -t, a.y));
                for (int k = 0; k < 4; k++) uv.Add(Vector2.zero);
                rest.Add(s); rest.Add(s + 1); rest.Add(s + 2); rest.Add(s); rest.Add(s + 2); rest.Add(s + 3);
            }
            // Two struts across the back.
            foreach (float x in new[] { -.22f, .18f })
            {
                int s = v.Count; float h = .012f, half = .015f;
                v.Add(new Vector3(x - half, -t, -d)); v.Add(new Vector3(x + half, -t, -d)); v.Add(new Vector3(x + half, -t - h, -d)); v.Add(new Vector3(x - half, -t - h, -d));
                v.Add(new Vector3(x - half, -t, d * .7f)); v.Add(new Vector3(x + half, -t, d * .7f)); v.Add(new Vector3(x + half, -t - h, d * .7f)); v.Add(new Vector3(x - half, -t - h, d * .7f));
                for (int k = 0; k < 8; k++) uv.Add(Vector2.zero);
                int[] q = { 3, 2, 6, 3, 6, 7, 0, 3, 7, 0, 7, 4, 1, 5, 6, 1, 6, 2 };
                foreach (int k in q) rest.Add(s + k);
            }
            var mesh = new Mesh { name = "Broken solar panel" }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0); mesh.SetTriangles(rest, 1); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }

        // Deep blue cells with silver grid lines.
        static Texture2D CellTexture()
        {
            const int w = 128, h = 64; var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Solar cells", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    bool line = x % 16 == 0 || y % 16 == 0 || x == w - 1 || y == h - 1;
                    float shade = .9f + .1f * Mathf.PerlinNoise(x * .08f, y * .08f);
                    t.SetPixel(x, y, line ? new Color(.55f, .58f, .62f) : new Color(.04f, .09f, .28f) * shade);
                }
            t.Apply(true, true); return t;
        }

        public void Dispose() { foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); }
    }
}
