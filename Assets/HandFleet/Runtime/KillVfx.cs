using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // Hit and kill light in the soap-bubble language (album plates K1-K3). FleetEnemyViews moves the wreck plates and
    // decides what happens when; this class owns the light: short-lived film bubbles that swell and pop into droplets,
    // bright pops, the boss's core bubble, its leaking seams and the rainbow ring left where the core was.
    // It runs on its own clock (the dt FleetEnemyViews passes in), so a boss kill keeps playing on the results screen.
    public sealed class KillVfx : System.IDisposable
    {
        public const float PeakSpacing = .15f, BubbleGrow = .12f;
        readonly Transform root, parent;
        readonly FleetArtAssets art;
        readonly List<Object> owned = new();
        readonly Material film, seamMaterial;
        readonly ParticleSystem drops;
        readonly WeaponVfx.Flashes stars, rings;
        readonly MaterialPropertyBlock block = new();
        readonly Transform[] bubbles; readonly Renderer[] bubbleRenderers; readonly float[] bubbleBorn, bubbleRadius; readonly bool[] bubbleReduced;
        readonly Transform core; readonly Renderer coreRenderer;
        readonly LineRenderer[] seams;
        float now, lastPeak = -10; Vector3 head;
        static readonly Color Droplet = new Color(.62f, .93f, 1f), Hot = new Color(1f, .93f, .82f), Shard = new Color(.72f, .95f, .42f);
        static readonly int RestId = Shader.PropertyToID("_Rest"), IntensityId = Shader.PropertyToID("_Intensity"), AlphaId = Shader.PropertyToID("_Alpha"),
            SunId = Shader.PropertyToID("_SunDir"), ColorId = Shader.PropertyToID("_Color");

        public static bool Ready => KestrelVfx.ShadersReady && WeaponVfx.ShadersReady;
        public Material SeamMaterial => seamMaterial;
        public float Now => now;

        public KillVfx(Transform parent, FleetArtAssets art)
        {
            this.parent = parent; this.art = art;
            root = FleetGeometry.Root(parent, "Kill effects");
            var glow = KestrelVfx.GlowShader;
            film = Own(new Material(Resources.Load<Shader>("HandFleetVFX/ShieldFilm")) { name = "Kill bubble film (runtime)" });
            var star = Own(WeaponVfx.Quad(glow, Own(WeaponVfx.StarTexture()), "Kill star (runtime)"));
            var ring = Own(WeaponVfx.Quad(glow, Own(WeaponVfx.RainbowRingTexture()), "Kill ring (runtime)"));
            seamMaterial = Own(WeaponVfx.Quad(glow, Own(WeaponVfx.CrossSection(4, 32, "Seam cross-section", 7f)), "Hot seam (runtime)"));
            var drop = Own(WeaponVfx.Quad(glow, Own(KestrelVfx.DropletTexture()), "Kill droplets (runtime)"));
            drops = KestrelVfx.Particles(root, "Kill droplets", drop, 600, ParticleSystemRenderMode.Billboard);
            var main = drops.main; main.useUnscaledTime = true;
            stars = new WeaponVfx.Flashes(root, "Kill star", star, 24, block);
            rings = new WeaponVfx.Flashes(root, "Kill ring", ring, 4, block);
            bubbles = new Transform[8]; bubbleRenderers = new Renderer[bubbles.Length]; bubbleBorn = new float[bubbles.Length]; bubbleRadius = new float[bubbles.Length]; bubbleReduced = new bool[bubbles.Length];
            for (int i = 0; i < bubbles.Length; i++)
            {
                bubbles[i] = FleetGeometry.Shape(root, "Kill bubble", PrimitiveType.Sphere, Vector3.zero, Vector3.one, film);
                bubbleRenderers[i] = bubbles[i].GetComponent<Renderer>(); bubbleBorn[i] = -10; bubbles[i].gameObject.SetActive(false);
            }
            core = FleetGeometry.Shape(root, "Boss core bubble", PrimitiveType.Sphere, Vector3.zero, Vector3.one, film); coreRenderer = core.GetComponent<Renderer>(); core.gameObject.SetActive(false);
            seams = new LineRenderer[4];
            for (int i = 0; i < seams.Length; i++)
            {
                var line = FleetGeometry.Line(root, "Boss seam " + i, seamMaterial, 1, 2);
                line.alignment = LineAlignment.View; line.textureMode = LineTextureMode.Stretch; line.numCapVertices = 0; line.receiveShadows = false;
                line.gameObject.SetActive(false); seams[i] = line;
            }
        }
        T Own<T>(T thing) where T : Object { owned.Add(thing); return thing; }

        // Chain kills: at most one bright peak (bubble, big star) every PeakSpacing seconds; the rest only throw debris.
        public bool TakePeak()
        {
            if (now - lastPeak < PeakSpacing) return false;
            lastPeak = now; return true;
        }

        // Light kill: a small film bubble swells for BubbleGrow seconds, then pops into droplets with a white star.
        public void Bubble(Vector3 at, float radius, bool reduced)
        {
            int slot = 0; float oldest = float.PositiveInfinity;
            for (int i = 0; i < bubbles.Length; i++) if (bubbleBorn[i] < oldest) { oldest = bubbleBorn[i]; slot = i; }
            bubbleBorn[slot] = now; bubbleRadius[slot] = radius; bubbleReduced[slot] = reduced;
            bubbles[slot].localPosition = at; bubbles[slot].gameObject.SetActive(true);
        }

        // A bright pop: a star facing the player and a few droplets.
        public void Pop(Vector3 at, float size, int droplets, float speed, bool reduced, float seconds = .12f)
        {
            // Pulled toward the player so the hull it comes from does not hide it.
            var toward = head - at; if (toward.sqrMagnitude > 1e-6f) at += toward.normalized * size * 1.3f;
            // The star's bright core is small next to its quad, so the quad is drawn 2.5x the pop's size.
            stars.Add(at, size * 2.5f, reduced ? seconds * .7f : seconds, Hot, reduced ? .7f : 2f, now);
            Burst(at, size * .25f, reduced ? (droplets + 2) / 3 : droplets, speed, Droplet);
        }

        // Droplets flying out radially from a sphere of the given radius.
        public void Burst(Vector3 at, float radius, int count, float speed, Color colour)
        {
            for (int n = 0; n < count; n++)
            {
                var dir = Random.onUnitSphere;
                Drop(at + dir * radius, dir * speed * Random.Range(.5f, 1.1f), Random.Range(.004f, .011f), Random.Range(.35f, .8f), colour);
            }
        }

        // The pickup shards a boss leaves, drawn as lime beads drifting toward the player.
        public void ShardStream(Vector3 from, int count)
        {
            for (int n = 0; n < count; n++)
            {
                var toward = (head - from); toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.back;
                Drop(from + Random.insideUnitSphere * .06f, toward * Random.Range(.35f, .6f) + Random.insideUnitSphere * .08f, Random.Range(.012f, .018f), Random.Range(1.2f, 1.8f), Shard);
            }
        }

        // The faint rainbow ring left where the boss core popped.
        public void Ring(Vector3 at, float radius, float seconds, bool reduced) => rings.Add(at, radius * 2, seconds, Color.white, reduced ? .45f : .8f, now);

        // The boss core: a thin-film bubble of the given radius (0 hides it).
        public void Core(Vector3 at, float radius, float brightness)
        {
            bool show = radius > 0;
            if (core.gameObject.activeSelf != show) core.gameObject.SetActive(show);
            if (!show) return;
            core.localPosition = at; core.localScale = Vector3.one * radius * 2;
            block.Clear(); block.SetFloat(RestId, 7 * brightness); block.SetFloat(IntensityId, 1.3f); block.SetFloat(AlphaId, 1); coreRenderer.SetPropertyBlock(block);
        }

        // A white-hot line leaking out of a seam (index 0..3); intensity 0 hides it.
        public void Seam(int index, Vector3 a, Vector3 b, float width, float intensity)
        {
            var line = seams[index]; bool show = intensity > 0;
            if (line.gameObject.activeSelf != show) line.gameObject.SetActive(show);
            if (!show) return;
            line.SetPosition(0, a); line.SetPosition(1, b); line.widthMultiplier = width;
            // Line colours stop at 1, so the brightness goes through the material's intensity.
            line.startColor = line.endColor = Hot; block.Clear(); block.SetFloat(IntensityId, intensity * 1.6f); line.SetPropertyBlock(block);
            // A short glint where the light escapes at the rim.
            if (intensity > .9f && Random.value < .25f) stars.Add(b, width * 5, .05f, Hot, intensity * .6f, now);
        }

        public void Present(float dt, Vector3 head)
        {
            now += Mathf.Max(0, dt); this.head = head;
            film.SetVector(SunId, parent.TransformDirection(art ? art.SunDirection.normalized : new Vector3(-.7f, .53f, .49f)));
            for (int i = 0; i < bubbles.Length; i++)
            {
                if (!bubbles[i].gameObject.activeSelf) continue;
                float k = (now - bubbleBorn[i]) / BubbleGrow;
                if (k >= 1)
                {
                    // Pop: the film is gone, its light becomes a star and a shell of droplets.
                    bubbles[i].gameObject.SetActive(false);
                    var at = bubbles[i].localPosition; float r = bubbleRadius[i] * 1.1f;
                    stars.Add(at, r * 5f, .12f, Hot, bubbleReduced[i] ? .6f : 1.5f, now);
                    Burst(at, r, bubbleReduced[i] ? 6 : 18, .6f, Droplet);
                    continue;
                }
                float ease = 1 - (1 - k) * (1 - k);
                bubbles[i].localScale = Vector3.one * bubbleRadius[i] * 2 * Mathf.Lerp(.3f, 1.1f, ease);
                block.Clear(); block.SetFloat(RestId, Mathf.Lerp(4, 9, k)); block.SetFloat(IntensityId, 1.4f); block.SetFloat(AlphaId, 1); bubbleRenderers[i].SetPropertyBlock(block);
            }
            stars.Present(now, head); rings.Present(now, head);
        }

        void Drop(Vector3 position, Vector3 velocity, float size, float life, Color colour)
        {
            var p = new ParticleSystem.EmitParams { position = parent.TransformPoint(position), velocity = parent.TransformDirection(velocity), startSize = size, startLifetime = life, startColor = colour };
            drops.Emit(p, 1);
        }

        public void Clear()
        {
            foreach (var b in bubbles) b.gameObject.SetActive(false);
            core.gameObject.SetActive(false);
            foreach (var s in seams) s.gameObject.SetActive(false);
            stars.Clear(); rings.Clear(); drops.Clear(); lastPeak = -10;
        }

        public void Dispose() { foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); }
    }
}
