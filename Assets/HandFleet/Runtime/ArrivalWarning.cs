using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // The enemy arrival warning: hot red light that means "danger here" (Docs/HandFleetVFX/Round2/album, enemy arrival).
    // Over the warning window (WarpProgress 0 -> 1):
    //   notice   (0 - .35): a small red point with a white-hot centre and a four-point star at the warp point;
    //   outline  (.35 - 1): a glowing red contour of each incoming ship, drawn where its formation slot will be,
    //                        inside a thin red ring with four notches;
    //   arrive   (cue)    : a short flash, and every contour peels off outward and breaks into red sparks (.35 s).
    // Reduced flashes: no twinkle, no arrival flash, a third of the sparks.
    public sealed class ArrivalWarning : System.IDisposable
    {
        const float PeelSeconds = .35f, OutlineFrom = .35f;
        static readonly Color Danger = new Color(1f, .14f, .16f);
        readonly Transform root; readonly FleetArtAssets art;
        readonly Material contour, flareMaterial, ringMaterial, sparkMaterial; readonly Texture2D flareTexture, ringTexture, sparkTexture;
        readonly Transform flare, ring; readonly ParticleSystem sparks;
        readonly Dictionary<EnemyFamily, Stack<Transform>> spare = new Dictionary<EnemyFamily, Stack<Transform>>();
        readonly List<(Transform view, EnemyFamily family)> shown = new List<(Transform, EnemyFamily)>();
        readonly List<Vector3> peelFrom = new List<Vector3>();
        float peelAt = -10, flashAt = -10; bool peeling; Vector3 flashPoint;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity"), ColorId = Shader.PropertyToID("_Color"), RimId = Shader.PropertyToID("_Rim"), InflateId = Shader.PropertyToID("_Inflate");

        public bool Ready => contour;

        public ArrivalWarning(Transform arena, FleetArtAssets art)
        {
            this.art = art;
            var shader = KestrelVfx.GlowShader; if (!shader) return;
            root = FleetGeometry.Root(arena, "Arrival warning");
            contour = new Material(shader) { name = "Arrival contour (runtime)" };
            contour.SetFloat(RimId, 1); contour.SetFloat(InflateId, .0015f); contour.SetColor(ColorId, Danger);
            flareTexture = Flare(); ringTexture = Ring(); sparkTexture = Spark();
            flareMaterial = Quad(shader, flareTexture, "Arrival flare (runtime)"); ringMaterial = Quad(shader, ringTexture, "Arrival ring (runtime)"); sparkMaterial = Quad(shader, sparkTexture, "Arrival sparks (runtime)");
            flare = FleetGeometry.Shape(root, "Arrival flare", PrimitiveType.Quad, Vector3.zero, Vector3.one * .1f, flareMaterial); flare.gameObject.SetActive(false);
            ring = FleetGeometry.Shape(root, "Arrival ring", PrimitiveType.Quad, Vector3.zero, Vector3.one * .3f, ringMaterial); ring.gameObject.SetActive(false);
            sparks = KestrelVfx.Particles(root, "Arrival sparks", sparkMaterial, 160, ParticleSystemRenderMode.Stretch);
        }

        static Material Quad(Shader shader, Texture2D texture, string name)
        { var m = new Material(shader) { name = name, mainTexture = texture }; m.SetFloat(RimId, 0); m.SetColor(ColorId, Danger); return m; }

        static Texture2D Make(int w, int h, string name, System.Func<float, float, float> white, System.Func<float, float, float> red)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w * 2 - 1, v = (y + .5f) / h * 2 - 1, core = Mathf.Clamp01(white(u, v)), glow = Mathf.Clamp01(red(u, v));
                    // Shown through _Color (red): the white-hot part is pushed past red so it saturates toward white.
                    t.SetPixel(x, y, new Color(glow + core * 4, glow * .6f + core * 4, glow * .6f + core * 4, Mathf.Clamp01(glow + core)));
                }
            t.Apply(false, true); return t;
        }
        // A white-hot centre with four sharp rays.
        static Texture2D Flare() => Make(64, 64, "Arrival flare",
            (u, v) => Mathf.Exp(-(u * u + v * v) / .012f),
            (u, v) => Mathf.Exp(-(u * u + v * v) / .08f) * .9f + Mathf.Exp(-v * v / .0015f) * (1 - Mathf.Abs(u)) + Mathf.Exp(-u * u / .0015f) * (1 - Mathf.Abs(v)));
        // A thin ring with four short notches pointing in.
        static Texture2D Ring() => Make(128, 128, "Arrival ring", (u, v) => 0, (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v), line = Mathf.Exp(-Mathf.Pow((d - .9f) / .012f, 2));
            float notch = (Mathf.Exp(-u * u / .0004f) + Mathf.Exp(-v * v / .0004f)) * (d > .76f && d < .9f ? 1 : 0);
            return line + notch;
        });
        // A soft streak; the particle renderer stretches it along the spark's flight.
        static Texture2D Spark() => Make(32, 8, "Arrival spark", (u, v) => Mathf.Exp(-(u * u * 3 + v * v) / .05f) * .5f, (u, v) => Mathf.Exp(-(u * u * .4f + v * v * 4)));

        Transform Ghost(EnemyFamily family)
        {
            if (spare.TryGetValue(family, out var stack) && stack.Count > 0) { var g = stack.Pop(); g.gameObject.SetActive(true); return g; }
            var prefab = art && art.Enemies != null && (int)family < art.Enemies.Length ? art.Enemies[(int)family] : null;
            // A holder at the slot, so the prefab keeps its own authored scale under it.
            var view = FleetGeometry.Root(root, family + " contour");
            if (prefab)
            {
                Object.Instantiate(prefab, view, false);
                // Only the shape is wanted: every renderer draws the red contour, nothing else runs.
                foreach (var b in view.GetComponentsInChildren<Behaviour>(true)) if (!(b is Renderer)) b.enabled = false;
                foreach (var c in view.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var r in view.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is TrailRenderer || r is LineRenderer || r is ParticleSystemRenderer) { r.enabled = false; continue; }
                    var mats = new Material[r.sharedMaterials.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = contour;
                    r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                }
            }
            else FleetGeometry.Shape(view, "Contour", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 2 * HandFleetRun.EnemyRadius(new FleetEnemy { Family = family }), contour);
            return view;
        }

        void Release()
        {
            foreach (var (view, family) in shown)
            {
                view.gameObject.SetActive(false);
                if (!spare.TryGetValue(family, out var stack)) spare[family] = stack = new Stack<Transform>();
                stack.Push(view);
            }
            shown.Clear(); peelFrom.Clear(); peeling = false;
        }

        public void OnCue(FleetCombatEvent cue, HandFleetRun run, bool reduced)
        {
            if (!Ready) return;
            if (cue.Kind == FleetCue.Start) { Release(); peelAt = flashAt = -10; return; }
            if (cue.Kind != FleetCue.WarpArrival) return;
            flashAt = run.Clock; flashPoint = cue.Position;
            if (shown.Count == 0) return;
            peeling = true; peelAt = run.Clock; peelFrom.Clear();
            var p = new ParticleSystem.EmitParams { startColor = Color.white };
            foreach (var (view, family) in shown)
            {
                peelFrom.Add(view.localPosition);
                float radius = HandFleetRun.EnemyRadius(new FleetEnemy { Family = family });
                int count = reduced ? 4 : 12;
                for (int i = 0; i < count; i++)
                {
                    float a = i * 2.39996f;
                    var dir = view.TransformDirection(new Vector3(Mathf.Cos(a), Mathf.Sin(a) * .7f, -.6f)).normalized;
                    p.position = view.position + dir * radius; p.velocity = dir * (.35f + .15f * (i % 3));
                    p.startSize = .0035f; p.startLifetime = .3f + .05f * (i % 3);
                    sparks.Emit(p, 1);
                }
            }
        }

        public void Present(HandFleetRun run, Vector3 head, bool flying, bool reduced)
        {
            if (!Ready) return;
            bool pending = flying && run.WarpPending;
            float k = run.WarpProgress;
            // Flare: the notice beat, then a short flash on arrival.
            float flash = reduced ? 0 : Mathf.Clamp01(1 - (run.Clock - flashAt) / .12f);
            bool flareOn = pending || flash > 0 && flying;
            if (flare.gameObject.activeSelf != flareOn) flare.gameObject.SetActive(flareOn);
            if (flareOn)
            {
                var at = pending ? run.WarpPoint : flashPoint; float distance = Vector3.Distance(at, head);
                float twinkle = reduced ? 1 : .85f + .15f * Mathf.Sin(run.Clock * 40);
                float size = (pending ? Mathf.Lerp(.1f, .16f, k) : .24f * flash) * Mathf.Max(1, distance / 2f);
                Face(flare, at, head); flare.localScale = Vector3.one * size;
                flareMaterial.SetFloat(IntensityId, pending ? Mathf.Lerp(1.4f, 2.2f, Mathf.Clamp01(k / OutlineFrom)) * twinkle : 2.5f * flash);
            }
            // Outlines and ring: from .35 of the warning to the arrival.
            float reveal = pending ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(OutlineFrom, .6f, k)) : 0;
            if (pending && reveal > 0 && !peeling)
            {
                int count = Mathf.Min(run.PendingCount, 12);
                if (shown.Count != count || shown.Count > 0 && shown[0].family != run.PendingFamily)
                { Release(); for (int n = 0; n < count; n++) shown.Add((Ghost(run.PendingFamily), run.PendingFamily)); }
                float reach = 0;
                for (int n = 0; n < shown.Count; n++)
                {
                    var slot = run.PendingSlot(n); var view = shown[n].view;
                    view.localPosition = slot; view.localRotation = FleetOrdnance.Facing(run.Motor.Position - slot); view.localScale = Vector3.one;
                    reach = Mathf.Max(reach, Vector3.Distance(slot, run.WarpPoint) + HandFleetRun.EnemyRadius(new FleetEnemy { Family = shown[n].family }));
                }
                contour.SetFloat(IntensityId, reveal * (reduced ? 1 : .9f + .1f * Mathf.Sin(run.Clock * 30)));
                ring.gameObject.SetActive(true); Face(ring, run.WarpPoint, head); ring.localScale = Vector3.one * (reach + .06f) * 2 / .9f;
                ringMaterial.SetFloat(IntensityId, reveal * .9f);
            }
            else if (peeling)
            {
                float age = run.Clock - peelAt, t = Mathf.Clamp01(age / PeelSeconds);
                if (t >= 1 || !flying) { Release(); ring.gameObject.SetActive(false); }
                else
                {
                    for (int n = 0; n < shown.Count; n++) { var view = shown[n].view; view.localScale = Vector3.one * (1 + .25f * t); }
                    contour.SetFloat(IntensityId, (1 - t) * 1.3f);
                    ringMaterial.SetFloat(IntensityId, (1 - t) * .9f); ring.localScale *= 1 + .02f;
                }
            }
            else
            {
                if (shown.Count > 0) Release();
                if (ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            }
        }

        static void Face(Transform t, Vector3 at, Vector3 head)
        {
            t.localPosition = at; var view = at - head;
            t.localRotation = view.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(view, Vector3.up) : Quaternion.identity;
        }

        public void Dispose()
        {
            foreach (var m in new[] { contour, flareMaterial, ringMaterial, sparkMaterial }) if (m) Object.Destroy(m);
            foreach (var t in new[] { flareTexture, ringTexture, sparkTexture }) if (t) Object.Destroy(t);
        }
    }
}
