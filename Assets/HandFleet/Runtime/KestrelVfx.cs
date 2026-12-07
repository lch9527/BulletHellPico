using UnityEngine;

namespace HandFleet
{
    // Arcade ship effects in the "soap bubble in sunlight" language (Docs/HandFleetVFX/Round2/album):
    // - one soap film per shield layer, nested around the Kestrel; only the rims show, brightest on the sun side;
    // - a shield hit dents the outer film on the struck side, runs interference rings across it, tears it open and
    //   throws droplets away from the shot (dent 0-40 ms, rings 40-180 ms, tear 180-350 ms, fade to 700 ms);
    // - the flash veil, a silver film on the hull itself, drains from nose to tail over the protection window;
    // - a lethal hit: the core goes dark, the ship breaks into grey parts that drift off and shrink away (1.6 s).
    // Film and veil timing follow the simulation clock (pausing freezes them); the wreck has its own bounded clock.
    public sealed class KestrelVfx : System.IDisposable
    {
        public const int Layers = 3;
        const float PopSeconds = .7f, GrowSeconds = .3f, WreckSeconds = 1.6f, LayerStep = .1f, Margin = .015f;
        // True while a set of films replaces the flat shield rings drawn by ArcadePresentation and FleetEffects.
        public static bool FilmShields { get; private set; }

        static Shader filmShader, veilShader, glowShader;
        public static bool ShadersReady
        {
            get
            {
                if (!filmShader) filmShader = Resources.Load<Shader>("HandFleetVFX/ShieldFilm");
                if (!veilShader) veilShader = Resources.Load<Shader>("HandFleetVFX/FlashVeil");
                if (!glowShader) glowShader = Resources.Load<Shader>("HandFleetVFX/DangerGlow");
                return filmShader && veilShader && glowShader && filmShader.isSupported && veilShader.isSupported && glowShader.isSupported;
            }
        }
        public static Shader GlowShader => ShadersReady ? glowShader : null;

        readonly Transform arena, bank, model; readonly Renderer core; readonly FleetArtAssets art;
        readonly Renderer[] films = new Renderer[Layers]; readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Material filmMaterial, veilMaterial, dropMaterial; readonly Texture2D dropTexture;
        readonly System.Collections.Generic.List<Renderer> veils = new System.Collections.Generic.List<Renderer>(); bool veilShown;
        readonly ParticleSystem drops;
        const string VeilName = "Flash veil";
        readonly Vector3 centre, extent;
        int popLayer = -1, growLayer = -1; float popAt, growAt = -10, veilStart, veilTotal = 1, lastInvulnerable = -1, rippleAt = -10;
        Vector3 hitUnit = Vector3.right, ripplePoint;
        GameObject wreck; Transform[] wreckParts; Vector3[] wreckVelocity, wreckSpin, wreckScale; float wreckAt;

        static readonly int AlphaId = Shader.PropertyToID("_Alpha"), SunId = Shader.PropertyToID("_SunDir"), HitPosId = Shader.PropertyToID("_HitPos"),
            HitAgeId = Shader.PropertyToID("_HitAge"), PopId = Shader.PropertyToID("_Pop"), ReducedId = Shader.PropertyToID("_Reduced"),
            DrainId = Shader.PropertyToID("_Drain"), NoseId = Shader.PropertyToID("_Nose"), TailId = Shader.PropertyToID("_Tail"),
            RipplePosId = Shader.PropertyToID("_RipplePos"), RestId = Shader.PropertyToID("_Rest"), RippleAgeId = Shader.PropertyToID("_RippleAge"),
            BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor"), ColorId = Shader.PropertyToID("_Color");

        public KestrelVfx(Transform arena, Transform bank, Transform model, Renderer core, FleetArtAssets art)
        {
            this.arena = arena; this.bank = bank; this.model = model; this.core = core; this.art = art;
            if (!ShadersReady) return;
            // The films hug the hull: an egg around the bounds of everything drawn under the bank, plus a 1.5 cm gap.
            var min = Vector3.one * float.MaxValue; var max = -min;
            foreach (var r in bank.GetComponentsInChildren<Renderer>())
            {
                if (r is TrailRenderer || r is LineRenderer) continue;
                var b = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = bank.InverseTransformPoint(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                }
            }
            if (min.x > max.x) { min = new Vector3(-.075f, -.04f, -.12f); max = -min; }
            centre = (min + max) * .5f;
            extent = (max - min) * .5f + Vector3.one * Margin;
            extent.y = Mathf.Max(extent.y, .045f);

            filmMaterial = new Material(filmShader) { name = "Shield film (runtime)" };
            for (int i = 0; i < Layers; i++)
            {
                var t = FleetGeometry.Shape(bank, "Shield film " + i, PrimitiveType.Sphere, centre, extent * 2 * (1 + i * LayerStep), filmMaterial);
                films[i] = t.GetComponent<Renderer>(); films[i].enabled = false;
            }

            veilMaterial = new Material(veilShader) { name = "Flash veil (runtime)" };
            // A copy of every hull part rides on that part, so moving fins carry their veil with them.
            if (model)
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.sharedMesh) continue;
                    var copy = new GameObject(VeilName);
                    copy.transform.SetParent(filter.transform, false);
                    copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var r = copy.AddComponent<MeshRenderer>(); r.sharedMaterial = veilMaterial; r.enabled = false;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    veils.Add(r);
                }

            dropTexture = DropletTexture();
            dropMaterial = new Material(glowShader) { name = "Shield droplets (runtime)", mainTexture = dropTexture };
            dropMaterial.SetColor(ColorId, Color.white);
            drops = Particles(arena, "Shield droplets", dropMaterial, 96, ParticleSystemRenderMode.Billboard);
            FilmShields = true;
        }

        // A world-space particle system that only ever emits by hand.
        public static ParticleSystem Particles(Transform parent, string name, Material material, int max, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Kept playing (looping, no emission) so particles emitted by hand always simulate.
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max;
            main.startLifetime = .35f; main.startSpeed = 0; main.startSize = .004f; main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, .25f)));
            var colour = ps.colorOverLifetime; colour.enabled = true;
            var fade = new Gradient(); fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .5f), new GradientAlphaKey(0, 1) });
            colour.color = fade;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = material; r.renderMode = mode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = .06f; r.lengthScale = 1; }
            ps.Play();
            return ps;
        }

        // A bead of light: bright thin rim with a rainbow sheen, soft clear centre.
        internal static Texture2D DropletTexture()
        {
            const int n = 32; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Shield droplet", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float rim = Mathf.Exp(-Mathf.Pow((d - .78f) / .12f, 2)), glint = Mathf.Exp(-((u + .35f) * (u + .35f) + (v - .35f) * (v - .35f)) / .02f);
                    float hue = Mathf.Atan2(v, u) / (2 * Mathf.PI) + .5f; var film = Color.HSVToRGB(hue, .45f, 1);
                    var c = film * rim * .9f + Color.white * glint + film * .08f * Mathf.Clamp01(1 - d);
                    c.a = d < 1 ? 1 : 0; t.SetPixel(x, y, c);
                }
            t.Apply(false, true); return t;
        }

        public void OnCue(FleetCombatEvent cue, HandFleetRun run, bool reduced)
        {
            if (!filmMaterial) return;
            switch (cue.Kind)
            {
                case FleetCue.Start: popLayer = growLayer = -1; lastInvulnerable = -1; rippleAt = -10; EndWreck(); break;
                case FleetCue.ShieldBreak:
                {
                    popLayer = Mathf.Clamp(run.Shields, 0, Layers - 1); popAt = run.Clock;
                    // The struck side: from the egg's centre toward the shot, or against its travel if it was dead centre.
                    var toward = bank.InverseTransformPoint(cue.Position) - centre;
                    if (toward.sqrMagnitude < 1e-6f) toward = -bank.InverseTransformDirection(cue.Direction);
                    var unit = new Vector3(toward.x / extent.x, toward.y / extent.y, toward.z / extent.z);
                    hitUnit = unit.sqrMagnitude > 1e-8f ? unit.normalized : Vector3.right;
                    var world = bank.TransformPoint(centre + Vector3.Scale(hitUnit, extent * (1 + popLayer * LayerStep)));
                    var outward = (world - bank.TransformPoint(centre)).normalized;
                    Splash(world, outward, cue.Direction, reduced ? 8 : 24, .3f, false);
                    break;
                }
                case FleetCue.Absorb: growLayer = Mathf.Clamp(run.Shields - 1, 0, Layers - 1); growAt = run.Clock; break;
                case FleetCue.NearMiss:
                    if (run.Clock < run.InvulnerableUntil) { rippleAt = run.Clock; ripplePoint = cue.Position; }
                    break;
                case FleetCue.Hit:
                    if (run.ArcadeRules && run.Shields <= 0) BeginWreck(reduced);
                    break;
            }
        }

        void Splash(Vector3 at, Vector3 outward, Vector3 travel, int count, float speed, bool dust)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.39996f, s = (i % 5) / 4f;
                var jitter = new Vector3(Mathf.Cos(a), Mathf.Sin(a * 1.3f), Mathf.Sin(a)) * .45f;
                var v = (outward + travel * .6f + jitter).normalized * speed * (.6f + .6f * s);
                p.position = at; p.velocity = v; p.startSize = dust ? .004f : .004f + .003f * s; p.startLifetime = dust ? .9f : .3f + .1f * s;
                p.startColor = dust ? new Color(.32f, .31f, .3f, .7f) : Color.white;
                drops.Emit(p, 1);
            }
        }

        public void Present(HandFleetRun run, bool reduced, bool flying)
        {
            if (!filmMaterial) return;
            PresentWreck();
            bool wrecked = wreck;
            var sun = arena.TransformDirection(art ? art.SunDirection.normalized : new Vector3(-.7f, .53f, .49f));
            int shields = flying && !wrecked ? Mathf.Clamp(run.Shields, 0, Layers) : 0;
            if (run.Clock < popAt) popLayer = -1;
            float popAge = run.Clock - popAt, grow = Mathf.Clamp01((run.Clock - growAt) / GrowSeconds);
            for (int i = 0; i < Layers; i++)
            {
                bool popping = i == popLayer && popAge < PopSeconds && flying && !wrecked;
                bool show = i < shields || popping;
                var r = films[i];
                if (r.enabled != show) r.enabled = show;
                if (!show) continue;
                float alpha = 1, scale = 1 + i * LayerStep;
                if (i == growLayer && grow < 1) { alpha = grow; scale *= Mathf.Lerp(.85f, 1, grow); }
                r.transform.localScale = extent * 2 * scale;
                block.Clear();
                block.SetVector(SunId, sun); block.SetFloat(ReducedId, reduced ? 1 : 0);
                // Inner films sit behind the outer ones; dim them so three layers read as three thin rims, not one thick shell.
                block.SetFloat(RestId, i == shields - 1 || popping ? 1 : .55f);
                if (popping)
                {
                    block.SetVector(HitPosId, bank.TransformPoint(centre + Vector3.Scale(hitUnit, extent * scale)));
                    block.SetFloat(HitAgeId, popAge);
                    block.SetFloat(PopId, Mathf.Clamp01((popAge - .18f) / .17f));
                    alpha *= 1 - Mathf.Clamp01((popAge - .35f) / .35f);
                }
                else { block.SetFloat(HitAgeId, -1); block.SetFloat(PopId, 0); }
                block.SetFloat(AlphaId, alpha);
                r.SetPropertyBlock(block);
            }
            PresentVeil(run, flying && !wrecked && run.State == RunState.Running);
        }

        void PresentVeil(HandFleetRun run, bool flying)
        {
            if (run.InvulnerableUntil > lastInvulnerable + 1e-4f)
            { veilStart = run.Clock; veilTotal = Mathf.Max(.05f, run.InvulnerableUntil - run.Clock); }
            lastInvulnerable = run.InvulnerableUntil;
            bool on = flying && run.Clock < run.InvulnerableUntil;
            if (veilShown != on) { veilShown = on; foreach (var r in veils) if (r) r.enabled = on; }
            if (!on) return;
            veilMaterial.SetFloat(DrainId, Mathf.Clamp01((run.Clock - veilStart) / veilTotal));
            veilMaterial.SetVector(NoseId, bank.TransformPoint(centre + Vector3.forward * extent.z));
            veilMaterial.SetVector(TailId, bank.TransformPoint(centre - Vector3.forward * extent.z));
            float ripple = run.Clock - rippleAt;
            veilMaterial.SetFloat(RippleAgeId, ripple >= 0 && ripple < .3f ? ripple : -1);
            veilMaterial.SetVector(RipplePosId, ripplePoint);
        }

        // The lethal hit: the real hull hides while a grey copy of its parts flies apart from the core.
        void BeginWreck(bool reduced)
        {
            if (!model || wreck) return;
            wreck = Object.Instantiate(model.gameObject, model.position, model.rotation, arena);
            wreck.name = "Kestrel wreck";
            wreck.transform.localScale = Divide(model.lossyScale, arena.lossyScale);
            foreach (var t in wreck.GetComponentsInChildren<Transform>(true)) if (t && t.name == VeilName) Object.DestroyImmediate(t.gameObject);
            var renderers = wreck.GetComponentsInChildren<MeshRenderer>();
            wreckParts = new Transform[renderers.Length]; wreckVelocity = new Vector3[renderers.Length]; wreckSpin = new Vector3[renderers.Length]; wreckScale = new Vector3[renderers.Length];
            var coreWorld = core ? core.transform.position : model.position;
            var props = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i]; var t = r.transform; t.SetParent(wreck.transform, true);
                var away = r.bounds.center - coreWorld; if (away.sqrMagnitude < 1e-6f) away = Vector3.up;
                float s = ((i * 7) % 5) / 4f, a = i * 2.39996f;
                wreckVelocity[i] = away.normalized * (.18f + .2f * s) + new Vector3(Mathf.Cos(a), .2f, Mathf.Sin(a)) * .05f;
                wreckSpin[i] = new Vector3(Mathf.Sin(a), Mathf.Cos(a * 1.7f), Mathf.Sin(a * .6f)) * (140 + 160 * s);
                wreckScale[i] = t.localScale; wreckParts[i] = t;
                // Colour drains: every part goes to a dull grey of itself; nothing keeps glowing.
                r.GetPropertyBlock(props);
                var baseColor = r.sharedMaterial && r.sharedMaterial.HasProperty(BaseColorId) ? r.sharedMaterial.GetColor(BaseColorId) : Color.grey;
                float grey = baseColor.grayscale * .45f + .06f;
                props.SetColor(BaseColorId, new Color(grey, grey, grey, 1)); props.SetColor(EmissionId, Color.black);
                r.SetPropertyBlock(props);
            }
            model.gameObject.SetActive(false); if (core) core.enabled = false;
            Splash(coreWorld, Vector3.up, Vector3.zero, reduced ? 6 : 16, .12f, true);
            wreckAt = Time.unscaledTime;
        }

        void PresentWreck()
        {
            if (!wreck) return;
            float age = Time.unscaledTime - wreckAt;
            if (age >= WreckSeconds) { EndWreck(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f), shrink = 1 - Mathf.Clamp01((age - 1f) / (WreckSeconds - 1f));
            for (int i = 0; i < wreckParts.Length; i++)
            {
                var t = wreckParts[i]; if (!t) continue;
                wreckVelocity[i] *= 1 - dt * .6f;
                t.position += wreckVelocity[i] * dt; t.rotation = Quaternion.Euler(wreckSpin[i] * dt) * t.rotation;
                t.localScale = wreckScale[i] * shrink;
            }
        }

        void EndWreck()
        {
            if (wreck) Object.Destroy(wreck);
            wreck = null;
            if (model) model.gameObject.SetActive(true);
            if (core) core.enabled = true;
        }

        static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / (Mathf.Abs(b.x) > 1e-6f ? b.x : 1), a.y / (Mathf.Abs(b.y) > 1e-6f ? b.y : 1), a.z / (Mathf.Abs(b.z) > 1e-6f ? b.z : 1));

        public void Dispose()
        {
            EndWreck();
            if (filmMaterial) Object.Destroy(filmMaterial);
            if (veilMaterial) Object.Destroy(veilMaterial);
            if (dropMaterial) Object.Destroy(dropMaterial);
            if (dropTexture) Object.Destroy(dropTexture);
            FilmShields = false;
        }
    }
}
