using System.Collections.Generic;
using UnityEngine;

namespace HandFleet
{
    // Arcade weapon effects in the soap-bubble language (Docs/HandFleetVFX/Round2/album, plates W1-W5):
    // - Vulcan: glass capsules with a white-hot head and two thin threads, and a small four-point glint at the muzzle.
    // - Laser: a hard white-cyan core inside a clear sleeve exactly as wide as the hit band; it unrolls forward on ignition,
    //   marks each enemy it burns with a contact star and a tight rainbow ring, and collapses into droplets on release.
    // - Missiles: graphite darts with a cyan nose glint, each drawing a long thin curving cyan thread.
    // - Friendly hits: a white contact star on the struck surface and a ring of cyan droplets (bigger for missiles).
    // - Enemy fire: solid, opaque glossy beads (rose; amber for homing shots) with a hot outline and a sharp specular point.
    // Everything is read from the run each frame; nothing here changes the simulation.
    public sealed class WeaponVfx : System.IDisposable
    {
        // True once any flight has built these effects; FleetEffects then leaves out its old muzzle and hit cubes.
        public static bool GlassShots { get; private set; }
        static Shader glassShader, beadShader, sleeveShader;
        public static bool ShadersReady
        {
            get
            {
                if (!glassShader) glassShader = Resources.Load<Shader>("HandFleetVFX/ShotGlass");
                if (!beadShader) beadShader = Resources.Load<Shader>("HandFleetVFX/EnemyBead");
                if (!sleeveShader) sleeveShader = Resources.Load<Shader>("HandFleetVFX/LaserSleeve");
                return KestrelVfx.GlowShader && glassShader && beadShader && sleeveShader && glassShader.isSupported && beadShader.isSupported && sleeveShader.isSupported;
            }
        }

        internal ShotLook Look { get; }
        readonly Transform arena, root;
        readonly FleetArtAssets art;
        readonly List<Object> owned = new();
        readonly Material[] beads;
        readonly Transform glint, sleeve; readonly Renderer glintRenderer, sleeveRenderer; readonly LineRenderer core;
        readonly Transform[] contactStars, contactRings; readonly Renderer[] contactStarRenderers, contactRingRenderers;
        readonly ParticleSystem drops;
        readonly Flashes impacts;
        readonly TrailRenderer[] threads; readonly int[] threadOwner; readonly float[] threadFreeAt;
        readonly bool[] tracked; readonly float[] lastAge; readonly int[] threadOf;
        readonly Vector3[] enemyAt; readonly float[] enemyRadius; readonly bool[] enemyLive;
        readonly MaterialPropertyBlock block = new();
        float lastClock = -1, glintAt = -10, beamStart, beamEnd = -10; bool beamWas, live;

        public const float GlintSeconds = .045f, IgniteSeconds = .12f, WithdrawSeconds = .15f;
        static readonly Color Friendly = new Color(.5f, .93f, 1f), FriendlyHot = new Color(.82f, .98f, 1f);
        static readonly int ColorId = Shader.PropertyToID("_Color"), IntensityId = Shader.PropertyToID("_Intensity"), HotId = Shader.PropertyToID("_Hot"),
            SunId = Shader.PropertyToID("_SunDir"), CoreId = Shader.PropertyToID("_Core"), ReachId = Shader.PropertyToID("_Reach"), TailId = Shader.PropertyToID("_Tail"),
            RimId = Shader.PropertyToID("_Rim");

        public WeaponVfx(Transform arena, FleetArtAssets art, Material rose, Material amber, Material graphite, HandFleetRun run)
        {
            this.arena = arena; this.art = art;
            root = FleetGeometry.Root(arena, "Weapon effects");
            var roseColour = rose ? rose.color : new Color(1, .3f, .5f); var amberColour = amber ? amber.color : new Color(1, .7f, .3f);
            var glass = Own(new Material(glassShader) { name = "Friendly shot glass (runtime)" });
            beads = new[]
            {
                Bead("Enemy bead (runtime)", roseColour, 0), Bead("Enemy bead nose (runtime)", roseColour, 1),
                Bead("Enemy homing bead (runtime)", amberColour, 0), Bead("Enemy homing bead nose (runtime)", amberColour, 1)
            };
            Look = new ShotLook { Rose = beads[0], RoseHot = beads[1], Amber = beads[2], AmberHot = beads[3], Glass = glass, Graphite = graphite ? graphite : beads[0], Bolt = Own(BoltMesh()), Missile = Own(MissileMesh()) };

            var glow = KestrelVfx.GlowShader;
            var star = Own(Quad(glow, Own(StarTexture()), "Weapon star (runtime)"));
            var ring = Own(Quad(glow, Own(RainbowRingTexture()), "Laser contact ring (runtime)"));
            var thread = Own(Quad(glow, Own(CrossSection(4, 32, "Thread cross-section", 5f)), "Missile thread (runtime)"));
            var beam = Own(Quad(glow, Own(CrossSection(4, 32, "Laser core cross-section", 9f)), "Laser core (runtime)"));
            var drop = Own(Quad(glow, Own(KestrelVfx.DropletTexture()), "Weapon droplets (runtime)"));

            glint = FleetGeometry.Shape(root, "Muzzle glint", PrimitiveType.Quad, Vector3.zero, Vector3.one * .02f, star); glintRenderer = glint.GetComponent<Renderer>(); glint.gameObject.SetActive(false);

            sleeve = FleetGeometry.Root(root, "Laser sleeve");
            sleeve.gameObject.AddComponent<MeshFilter>().sharedMesh = Own(SleeveMesh());
            sleeveRenderer = sleeve.gameObject.AddComponent<MeshRenderer>(); sleeveRenderer.sharedMaterial = Own(new Material(sleeveShader) { name = "Laser sleeve (runtime)" });
            sleeveRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sleeveRenderer.receiveShadows = false;
            sleeve.gameObject.SetActive(false);
            core = FleetGeometry.Line(root, "Laser core", beam, 1, 2);
            core.alignment = LineAlignment.View; core.textureMode = LineTextureMode.Stretch; core.numCapVertices = 0; core.receiveShadows = false;
            core.startColor = core.endColor = FriendlyHot; core.gameObject.SetActive(false);

            int contacts = run.Enemies.Length;
            contactStars = new Transform[contacts]; contactRings = new Transform[contacts]; contactStarRenderers = new Renderer[contacts]; contactRingRenderers = new Renderer[contacts];
            for (int i = 0; i < contacts; i++)
            {
                contactStars[i] = FleetGeometry.Shape(root, "Laser contact star", PrimitiveType.Quad, Vector3.zero, Vector3.one * .04f, star); contactStarRenderers[i] = contactStars[i].GetComponent<Renderer>();
                contactRings[i] = FleetGeometry.Shape(root, "Laser contact ring", PrimitiveType.Quad, Vector3.zero, Vector3.one * .08f, ring); contactRingRenderers[i] = contactRings[i].GetComponent<Renderer>();
                contactStars[i].gameObject.SetActive(false); contactRings[i].gameObject.SetActive(false);
            }

            drops = KestrelVfx.Particles(root, "Weapon droplets", drop, 256, ParticleSystemRenderMode.Billboard);
            impacts = new Flashes(root, "Hit star", star, 24, block);

            threads = new TrailRenderer[16]; threadOwner = new int[threads.Length]; threadFreeAt = new float[threads.Length];
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(FriendlyHot, 0), new GradientColorKey(Friendly, .3f), new GradientColorKey(Friendly, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.55f, .35f), new GradientAlphaKey(0, 1) });
            for (int i = 0; i < threads.Length; i++)
            {
                var t = FleetGeometry.Root(root, "Missile thread " + i).gameObject.AddComponent<TrailRenderer>();
                t.sharedMaterial = thread; t.time = .6f; t.minVertexDistance = .006f; t.widthMultiplier = .0025f;
                t.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, .15f)); t.colorGradient = fade;
                t.alignment = LineAlignment.View; t.textureMode = LineTextureMode.Stretch; t.numCapVertices = 0;
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.receiveShadows = false; t.emitting = false;
                threads[i] = t; threadOwner[i] = -1;
            }

            tracked = new bool[run.Bullets.Length]; lastAge = new float[tracked.Length]; threadOf = new int[tracked.Length];
            for (int i = 0; i < threadOf.Length; i++) threadOf[i] = -1;
            enemyAt = new Vector3[run.Enemies.Length]; enemyRadius = new float[enemyAt.Length]; enemyLive = new bool[enemyAt.Length];
            GlassShots = true;
        }

        T Own<T>(T thing) where T : Object { owned.Add(thing); return thing; }
        Material Bead(string name, Color colour, float nose)
        {
            var m = Own(new Material(beadShader) { name = name });
            m.SetColor(ColorId, colour); m.SetColor(HotId, Color.Lerp(colour, Color.white, nose > 0 ? .55f : .7f)); m.SetFloat(CoreId, nose);
            return m;
        }
        internal static Material Quad(Shader shader, Texture2D texture, string name)
        { var m = new Material(shader) { name = name, mainTexture = texture }; m.SetFloat(RimId, 0); m.SetColor(ColorId, Color.white); return m; }

        public void Present(HandFleetRun run, Vector3 head, bool flying, bool reduced)
        {
            float now = run.Clock;
            if (live && (now < lastClock || run.State == RunState.Calibration)) Reset();
            lastClock = now;
            var sun = arena.TransformDirection(art ? art.SunDirection.normalized : new Vector3(-.7f, .53f, .49f));
            foreach (var m in beads) m.SetVector(SunId, sun);
            TrackShots(run, now, reduced);
            PresentGlint(run, now, head, flying, reduced);
            PresentLaser(run, now, head, flying, reduced);
            impacts.Present(now, head);
            for (int i = 0; i < enemyAt.Length; i++) { var e = run.Enemies[i]; enemyLive[i] = e.Active; enemyAt[i] = e.Position; enemyRadius[i] = HandFleetRun.EnemyRadius(e); }
        }

        // New friendly shots start a glint (bolts) or a thread (missiles); shots that stop before their life runs out hit something.
        void TrackShots(HandFleetRun run, float now, bool reduced)
        {
            float arena2 = run.Settings.ArenaRadius * run.Settings.ArenaRadius;
            for (int i = 0; i < run.Bullets.Length; i++)
            {
                var b = run.Bullets[i];
                bool mine = b.Active && !b.Hostile, fresh = mine && (!tracked[i] || b.Age < lastAge[i]);
                if (tracked[i] && (!mine || fresh))
                {
                    ReleaseThread(i);
                    if (!fresh && b.Life > 0 && b.Position.sqrMagnitude < arena2) Impact(b, now, reduced);
                }
                if (fresh)
                {
                    live = true;
                    if (b.Homing) Launch(i, b, reduced);
                    else glintAt = now;
                }
                if (mine && threadOf[i] >= 0) threads[threadOf[i]].transform.localPosition = b.Position;
                tracked[i] = mine; lastAge[i] = b.Age;
            }
        }

        void Launch(int slot, FleetBullet b, bool reduced)
        {
            for (int k = 0; k < threads.Length; k++)
            {
                if (threadOwner[k] >= 0 || Time.time < threadFreeAt[k]) continue;
                var t = threads[k]; t.transform.localPosition = b.Position; t.Clear(); t.emitting = true;
                threadOwner[k] = slot; threadOf[slot] = k; break;
            }
            // A little puff of glassy droplets where the dart pops out.
            var back = -b.Velocity.normalized;
            for (int n = reduced ? 1 : 4; n > 0; n--) Drop(b.Position, back * .12f + Random.insideUnitSphere * .08f, Random.Range(.003f, .005f), Random.Range(.25f, .35f), FriendlyHot);
        }

        void ReleaseThread(int slot)
        {
            int k = threadOf[slot]; if (k < 0) return;
            threads[k].emitting = false; threadOwner[k] = -1; threadFreeAt[k] = Time.time + threads[k].time; threadOf[slot] = -1;
        }

        // The star sits on the surface the shot struck, facing back along its flight; droplets spray back out of the hit.
        void Impact(FleetBullet b, float now, bool reduced)
        {
            int target = -1; float best = float.PositiveInfinity;
            for (int e = 0; e < enemyAt.Length; e++)
            {
                if (!enemyLive[e]) continue;
                float d = (b.Position - enemyAt[e]).sqrMagnitude - enemyRadius[e] * enemyRadius[e];
                if (d < best) { best = d; target = e; }
            }
            if (target < 0) return;
            var from = b.Previous - enemyAt[target];
            var normal = from.sqrMagnitude > 1e-8f ? from.normalized : -b.Velocity.normalized;
            // Just outside the hit radius, so the hull does not hide the star and the droplets.
            var contact = enemyAt[target] + normal * enemyRadius[target] * 1.05f;
            bool missile = b.Homing;
            impacts.Add(contact, missile ? .075f : .04f, missile ? .12f : .07f, Color.white, reduced ? .5f : 1.2f, now);
            int count = missile ? 14 : 6; if (reduced) count = (count + 2) / 3;
            for (int n = 0; n < count; n++)
            {
                var spray = (normal + Random.insideUnitSphere * .9f).normalized * Random.Range(.25f, missile ? .7f : .45f);
                Drop(contact, spray, Random.Range(.004f, missile ? .009f : .006f), Random.Range(.25f, .45f), Friendly);
            }
        }

        void PresentGlint(HandFleetRun run, float now, Vector3 head, bool flying, bool reduced)
        {
            float age = now - glintAt; bool show = flying && age >= 0 && age < GlintSeconds;
            if (glint.gameObject.activeSelf != show) glint.gameObject.SetActive(show);
            if (!show) return;
            var forward = run.Motor.Rotation * Vector3.forward;
            Face(glint, run.Motor.Position + forward * HandFleetRun.GunMuzzle, head);
            float k = age / GlintSeconds; glint.localScale = Vector3.one * Mathf.Lerp(.022f, .014f, k);
            Tint(glintRenderer, FriendlyHot, (reduced ? .5f : 1.3f) * (1 - k * .6f));
        }

        void PresentLaser(HandFleetRun run, float now, Vector3 head, bool flying, bool reduced)
        {
            bool on = flying && run.BeamOn;
            var forward = run.Motor.Rotation * Vector3.forward; var muzzle = run.Motor.Position + forward * HandFleetRun.GunMuzzle;
            float range = run.Settings.ArenaRadius, radius = Mathf.Max(.01f, run.BeamRadius);
            if (on && !beamWas) { beamStart = now; live = true; }
            if (!on && beamWas) { beamEnd = flying ? now : -10; if (flying) Collapse(muzzle, forward, radius, range, reduced); }
            beamWas = on;
            float tail = on ? 0 : Mathf.Clamp01((now - beamEnd) / WithdrawSeconds);
            bool show = flying && (on || tail < 1);
            if (sleeve.gameObject.activeSelf != show) { sleeve.gameObject.SetActive(show); core.gameObject.SetActive(show); }
            int contacts = 0;
            if (show)
            {
                float reach = on ? Mathf.Clamp01((now - beamStart) / IgniteSeconds) : 1, coreReach = on ? Mathf.Clamp01((now - beamStart) / .04f) : 1;
                sleeve.localPosition = muzzle; sleeve.localRotation = FleetOrdnance.Facing(forward); sleeve.localScale = new Vector3(radius, radius, range);
                block.Clear(); block.SetFloat(ReachId, reach); block.SetFloat(TailId, tail); block.SetFloat(IntensityId, reduced ? .7f : 1); sleeveRenderer.SetPropertyBlock(block);
                float flicker = reduced ? 1 : .9f + .1f * Mathf.Sin(now * 61);
                core.SetPosition(0, muzzle + forward * range * tail); core.SetPosition(1, muzzle + forward * range * coreReach);
                core.widthMultiplier = Mathf.Max(.005f, radius * .09f) * flicker;
                var end = muzzle + forward * range;
                if (on)
                    for (int i = 0; i < run.Enemies.Length && contacts < contactStars.Length; i++)
                    {
                        var e = run.Enemies[i]; if (!e.Active) continue;
                        float r = HandFleetRun.EnemyRadius(e), band = radius + r, along = Vector3.Dot(e.Position - muzzle, forward);
                        if (along > range * reach || FleetSegments.DistanceSquared(muzzle, end, e.Previous, e.Position) > band * band) continue;
                        // On the enemy, toward the beam's axis and facing back along it.
                        var toAxis = muzzle + forward * along - e.Position;
                        var at = e.Position + Vector3.ClampMagnitude(toAxis, r * .6f) - forward * r * .85f;
                        float pulse = reduced ? 1 : .8f + .2f * Mathf.Sin(now * 53 + i * 1.7f);
                        var s = contactStars[contacts]; s.gameObject.SetActive(true); Face(s, at, head); s.localScale = Vector3.one * .05f * pulse;
                        Tint(contactStarRenderers[contacts], FriendlyHot, reduced ? .55f : 1.1f);
                        var g = contactRings[contacts]; g.gameObject.SetActive(true); Face(g, at, head);
                        g.localRotation *= Quaternion.Euler(0, 0, now * 90 + i * 40); g.localScale = Vector3.one * r * 1.25f;
                        Tint(contactRingRenderers[contacts], Color.white, reduced ? .5f : .9f);
                        contacts++;
                    }
            }
            for (int i = contacts; i < contactStars.Length; i++)
            {
                if (contactStars[i].gameObject.activeSelf) contactStars[i].gameObject.SetActive(false);
                if (contactRings[i].gameObject.activeSelf) contactRings[i].gameObject.SetActive(false);
            }
        }

        // Release: the beam collapses from the muzzle forward into a line of droplet beads; the far ones linger longest.
        void Collapse(Vector3 muzzle, Vector3 forward, float radius, float range, bool reduced)
        {
            int count = reduced ? 8 : 24; float length = Mathf.Min(range, 3f);
            var side = Vector3.Cross(forward, Vector3.up); if (side.sqrMagnitude < 1e-6f) side = Vector3.right; side.Normalize();
            var up = Vector3.Cross(side, forward);
            for (int n = 0; n < count; n++)
            {
                float t = (n + .5f) / count; var jitter = Random.insideUnitCircle * radius * .4f;
                Drop(muzzle + forward * length * t + side * jitter.x + up * jitter.y, Random.insideUnitSphere * .02f, .006f + .01f * t, .2f + .6f * t, Friendly);
            }
        }

        void Drop(Vector3 position, Vector3 velocity, float size, float life, Color colour)
        {
            var p = new ParticleSystem.EmitParams { position = arena.TransformPoint(position), velocity = arena.TransformDirection(velocity), startSize = size, startLifetime = life, startColor = colour };
            drops.Emit(p, 1);
        }

        void Tint(Renderer r, Color colour, float intensity)
        { block.Clear(); block.SetColor(ColorId, colour); block.SetFloat(IntensityId, intensity); r.SetPropertyBlock(block); }

        internal static void Face(Transform t, Vector3 at, Vector3 head)
        {
            t.localPosition = at; var view = at - head;
            t.localRotation = view.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(view, Vector3.up) : Quaternion.identity;
        }

        void Reset()
        {
            for (int i = 0; i < tracked.Length; i++) { tracked[i] = false; threadOf[i] = -1; }
            for (int k = 0; k < threads.Length; k++) { threads[k].emitting = false; threads[k].Clear(); threadOwner[k] = -1; threadFreeAt[k] = 0; }
            glintAt = beamEnd = -10; beamWas = live = false; impacts.Clear(); drops.Clear();
        }

        public void Dispose() { foreach (var o in owned) if (o) Object.Destroy(o); owned.Clear(); }

        // Short-lived stars that face the player: grow fast, fade out.
        internal sealed class Flashes
        {
            readonly Transform[] views; readonly Renderer[] renderers; readonly Vector3[] at; readonly float[] born, life, size, glow; readonly Color[] colour;
            readonly MaterialPropertyBlock block; int cursor;
            public Flashes(Transform parent, string name, Material material, int count, MaterialPropertyBlock block)
            {
                this.block = block; views = new Transform[count]; renderers = new Renderer[count]; at = new Vector3[count];
                born = new float[count]; life = new float[count]; size = new float[count]; glow = new float[count]; colour = new Color[count];
                for (int i = 0; i < count; i++) { views[i] = FleetGeometry.Shape(parent, name, PrimitiveType.Quad, Vector3.zero, Vector3.one * .03f, material); renderers[i] = views[i].GetComponent<Renderer>(); views[i].gameObject.SetActive(false); }
            }
            public void Add(Vector3 position, float size, float seconds, Color tint, float intensity, float now)
            {
                int i = cursor++ % views.Length; at[i] = position; born[i] = now; life[i] = seconds; this.size[i] = size; colour[i] = tint; glow[i] = intensity;
            }
            public void Present(float now, Vector3 head)
            {
                for (int i = 0; i < views.Length; i++)
                {
                    float k = life[i] > 0 ? (now - born[i]) / life[i] : 1; bool show = k >= 0 && k < 1;
                    if (views[i].gameObject.activeSelf != show) views[i].gameObject.SetActive(show);
                    if (!show) continue;
                    Face(views[i], at[i], head); views[i].localScale = Vector3.one * size[i] * Mathf.Lerp(.6f, 1.1f, Mathf.Sqrt(k));
                    block.Clear(); block.SetColor(ColorId, colour[i]); block.SetFloat(IntensityId, glow[i] * (1 - k) * (1 - k)); renderers[i].SetPropertyBlock(block);
                }
            }
            public void Clear() { for (int i = 0; i < views.Length; i++) { life[i] = 0; views[i].gameObject.SetActive(false); } }
        }

        // ---- Meshes (shot meshes are in units of the shot's radius; FleetProjectileViews scales them) ----

        sealed class ShotMesh
        {
            readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> u = new(); readonly List<int>[] t = { new(), new() };
            // A tube from a to b: ring k sits at at[k] of the way along with radius[k] and brightness bright[k]. uv = (rim, brightness).
            public void Tube(Vector3 a, Vector3 b, float[] at, float[] radius, float[] bright, int sides, Color colour, float rim, int sub)
            {
                var orient = FleetOrdnance.Facing(b - a); int start = v.Count;
                for (int k = 0; k < at.Length; k++)
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * Mathf.PI * 2 / sides;
                        v.Add(Vector3.Lerp(a, b, at[k]) + orient * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius[k]);
                        c.Add(colour); u.Add(new Vector2(rim, bright[k]));
                    }
                var list = t[sub];
                for (int k = 0; k + 1 < at.Length; k++)
                    for (int i = 0; i < sides; i++)
                    {
                        int p = start + k * sides + i, q = start + k * sides + (i + 1) % sides;
                        list.Add(p); list.Add(q); list.Add(q + sides); list.Add(p); list.Add(q + sides); list.Add(p + sides);
                    }
            }
            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, u); mesh.subMeshCount = 2;
                mesh.SetTriangles(t[0], 0); mesh.SetTriangles(t[1], 1); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }
        static float[] Same(int n, float value) { var a = new float[n]; for (int i = 0; i < n; i++) a[i] = value; return a; }

        // Vulcan bolt: a glass capsule about 3 cm long, a white-hot head inside its front, two threads trailing about 9 cm.
        static Mesh BoltMesh()
        {
            var m = new ShotMesh();
            m.Tube(new Vector3(0, 0, -2.4f), new Vector3(0, 0, 1.3f), new[] { 0, .08f, .2f, .75f, .88f, .96f, 1 }, new[] { 0, .42f, .6f, .64f, .52f, .3f, 0 }, Same(7, 1.2f), 10, Friendly, 1, 0);
            for (int s = -1; s <= 1; s += 2)
                m.Tube(new Vector3(s * .36f, 0, -2f), new Vector3(s * .62f, 0, -13f), new[] { 0, .3f, 1 }, new[] { .16f, .1f, .03f }, new[] { 1.3f, .6f, 0 }, 4, Friendly, 0, 0);
            m.Tube(new Vector3(0, 0, .1f), new Vector3(0, 0, 1.25f), new[] { 0, .3f, .8f, 1 }, new[] { 0, .4f, .3f, 0 }, Same(4, 2.4f), 8, Color.white, 0, 1);
            return m.Build("Glass bolt");
        }

        // Missile: a graphite dart (submesh 0, lit) with a bright cyan nose glint (submesh 1, glass).
        static Mesh MissileMesh()
        {
            var m = new ShotMesh();
            m.Tube(new Vector3(0, 0, -2.4f), new Vector3(0, 0, .7f), new[] { 0, .06f, .7f, .9f, 1 }, new[] { 0, .3f, .32f, .2f, 0 }, Same(5, 1), 6, Color.white, 0, 0);
            m.Tube(new Vector3(0, 0, .35f), new Vector3(0, 0, 1.15f), new[] { 0, .4f, 1 }, new[] { 0, .24f, 0 }, Same(3, 2.5f), 6, FriendlyHot, 0, 1);
            return m.Build("Missile dart");
        }

        // Open tube along +Z, radius 1, length 1, with enough rings for the unroll and the travelling film bands.
        static Mesh SleeveMesh()
        {
            const int sides = 16, rings = 25;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    // Rings bunch up near the muzzle, where the sleeve flares from a narrow throat to the full hit width in about 25 cm.
                    float a = i * Mathf.PI * 2 / sides, z = k / (rings - 1f); z *= z; float flare = Mathf.Lerp(.15f, 1, Mathf.SmoothStep(0, 1, z / .045f));
                    v.Add(new Vector3(Mathf.Cos(a) * flare, Mathf.Sin(a) * flare, z));
                }
            for (int k = 0; k + 1 < rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    int p = k * sides + i, q = k * sides + (i + 1) % sides;
                    t.Add(p); t.Add(q); t.Add(q + sides); t.Add(p); t.Add(q + sides); t.Add(p + sides);
                }
            var mesh = new Mesh { name = "Laser sleeve" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals();
            // Radial normals (RecalculateNormals is already radial for a tube; this keeps the seam and the ends clean).
            var n = new Vector3[v.Count]; for (int i = 0; i < v.Count; i++) n[i] = new Vector3(v[i].x, v[i].y, 0).normalized; mesh.normals = n;
            mesh.bounds = new Bounds(new Vector3(0, 0, .5f), new Vector3(2, 2, 1)); return mesh;
        }

        // ---- Textures (white; tinted by _Color) ----

        // A white-hot centre with four sharp rays.
        internal static Texture2D StarTexture()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Weapon star", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1, r2 = u * u + v * v;
                    float hot = Mathf.Exp(-r2 / .01f), glow = Mathf.Exp(-r2 / .06f) * .7f + Mathf.Exp(-v * v / .0012f) * Mathf.Pow(1 - Mathf.Min(1, Mathf.Abs(u)), 2) + Mathf.Exp(-u * u / .0012f) * Mathf.Pow(1 - Mathf.Min(1, Mathf.Abs(v)), 2);
                    float a = Mathf.Clamp01(glow + hot), w = glow + hot * 3;
                    t.SetPixel(x, y, new Color(w, w, w, a));
                }
            t.Apply(false, true); return t;
        }
        // A thin ring whose colour runs through the thin-film rainbow around it.
        internal static Texture2D RainbowRingTexture()
        {
            const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Laser contact ring", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float line = Mathf.Exp(-Mathf.Pow((d - .82f) / .035f, 2)), hue = Mathf.Atan2(v, u) / (2 * Mathf.PI) + .5f;
                    var c = Color.HSVToRGB(Mathf.Repeat(hue * 2, 1), .55f, 1) * line; c.a = line; t.SetPixel(x, y, c);
                }
            t.Apply(false, true); return t;
        }
        // Bright along the middle row, falling to clear at the edges (for lines and trails, v runs across).
        internal static Texture2D CrossSection(int w, int h, string name, float sharp)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++) { float d = Mathf.Abs((y + .5f) / h * 2 - 1), a = Mathf.Exp(-d * d * sharp) * (1 - d); for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1, 1, 1, a)); }
            t.Apply(false, true); return t;
        }
    }
}
