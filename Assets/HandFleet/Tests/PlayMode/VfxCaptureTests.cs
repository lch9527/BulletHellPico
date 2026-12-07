using System.Collections;
using System.IO;
using HandFleet.Integration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HandFleet.Tests
{
    // The soap-bubble effects (KestrelVfx, ArrivalWarning): they build, react to the right cues, and can be rendered for review.
    public sealed class VfxCaptureTests
    {
        sealed class SteadyHands : IHandFleetInputProvider
        {
            public Vector3 Normal = Vector3.left;
            // A held ship follows the palm's rotation; turning it aims the nose.
            public Quaternion Turn = Quaternion.identity;
            // Moves the flying hand (and the ship with it), and puts the free hand somewhere (a dock card).
            public Vector3 Shift; public Vector3? LeftAt;
            public FleetInput Read()
            {
                var right = new FleetHand { Valid = true, Palm = new Pose(new Vector3(.03f, 0, 0) + Shift, Turn), Normal = Normal, Forward = Vector3.forward };
                var left = right; left.Palm.position = LeftAt ?? new Vector3(-.03f, 0, 0); left.Normal = Vector3.right;
                return new FleetInput { Timestamp = Time.unscaledTimeAsDouble, Focused = true, Left = left, Right = right };
            }
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        // A hostile pulse aimed at the ship from its front-right, close and fast so it cannot miss a hovering ship.
        static void Shoot(HandFleetRun run)
        {
            var forward = run.Motor.Rotation * Vector3.forward; var right = run.Motor.Rotation * Vector3.right;
            var from = run.Motor.Position + (forward + right).normalized * .07f;
            for (int i = 0; i < run.Bullets.Length; i++)
                if (!run.Bullets[i].Active)
                {
                    run.Bullets[i] = new FleetBullet { Active = true, Hostile = true, Style = FleetShot.Pulse, Position = from, Previous = from, Velocity = (run.Motor.Position - from).normalized * 3f, Radius = .006f, Damage = 1, Life = .2f };
                    return;
                }
        }

        // Shoots until the ship loses a layer (or dies), retrying shots that miss.
        static IEnumerator HitShip(HandFleetRun run)
        {
            int shields = run.Shields;
            for (int tries = 0; tries < 8 && run.State == RunState.Running && run.Shields == shields; tries++)
            {
                float until = Time.realtimeSinceStartup + .3f;
                while (run.Clock < run.InvulnerableUntil && Time.realtimeSinceStartup < until + 2) yield return null;
                Shoot(run);
                while (run.Shields == shields && run.State == RunState.Running && Time.realtimeSinceStartup < until) yield return null;
            }
        }

        IEnumerator Fly(HandFleetEntry entry, int shields, bool palmUp = false, FleetLoadout? loadout = null)
        {
            entry.TestRun = true; entry.InputProvider = new SteadyHands { Normal = palmUp ? Vector3.up : Vector3.left }; yield return null;
            entry.Run.Settings.StartShields = shields;
            entry.RestartRun();
            if (loadout.HasValue) { entry.Run.Loadout = loadout.Value; entry.Run.Start(entry.LastInput); }
            yield return WaitFor(() => entry.Run.Clock > entry.Run.InvulnerableUntil + .05f, 4);
        }

        [UnityTest]
        public IEnumerator ShieldFilmsFollowLayersAndBreakOnTheStruckSide()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready);
            int before = entry.Run.Settings.StartShields;
            try
            {
                Assert.IsTrue(KestrelVfx.ShadersReady, "the effect shaders load from Resources");
                yield return Fly(entry, 2);
                Assert.IsTrue(KestrelVfx.FilmShields, "arcade flights draw soap-film shields");
                var films = new Renderer[KestrelVfx.Layers];
                for (int i = 0; i < films.Length; i++) { films[i] = FindDeep(entry.Arena, "Shield film " + i).GetComponent<Renderer>(); }
                yield return null;
                Assert.IsTrue(films[0].enabled && films[1].enabled && !films[2].enabled, "one film per shield layer");
                var events = new System.Collections.Generic.List<FleetCombatEvent>(); entry.Run.Feedback += events.Add;
                yield return HitShip(entry.Run);
                entry.Run.Feedback -= events.Add;
                Assert.AreEqual(1, entry.Run.Shields);
                var hit = events.Find(e => e.Kind == FleetCue.ShieldBreak);
                Assert.AreEqual(FleetCue.ShieldBreak, hit.Kind);
                var forward = entry.Run.Motor.Rotation * Vector3.forward;
                Assert.Less(Vector3.Dot(hit.Direction, forward), 0, "the break carries the shot's travel, not the nose");
                Assert.IsTrue(films[1].enabled, "the broken layer stays up while it tears");
                yield return WaitFor(() => !films[1].enabled, 2);
                Assert.IsFalse(films[1].enabled, "the torn layer is gone after the pop");
                Assert.IsTrue(films[0].enabled, "the inner layer is untouched");
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        static int Find(HandFleetRun run, System.Func<FleetBullet, bool> match)
        {
            for (int i = 0; i < run.Bullets.Length; i++) if (match(run.Bullets[i])) return i;
            return -1;
        }
        static bool Bolt(FleetBullet b) => b.Active && !b.Hostile && !b.Homing;
        static bool Missile(FleetBullet b) => b.Active && !b.Hostile && b.Homing;
        static bool EnemyShot(FleetBullet b) => b.Active && b.Hostile;

        [UnityTest]
        public IEnumerator WeaponEffectsDrawTheGunsLaserAndEnemyFire()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready);
            int before = entry.Run.Settings.StartShields;
            try
            {
                Assert.IsTrue(WeaponVfx.ShadersReady, "the weapon shaders load from Resources");
                yield return Fly(entry, 3, false, new FleetLoadout { Vulcan = 2, Homing = 1 });
                Assert.IsTrue(WeaponVfx.GlassShots, "arcade flights draw glass shots");
                var run = entry.Run;
                yield return WaitFor(() => Find(run, Bolt) >= 0, 15);
                int bolt = Find(run, Bolt); Assert.GreaterOrEqual(bolt, 0, "the Vulcan fired");
                Assert.AreEqual("Glass bolt", FindDeep(entry.Arena, "Projectile " + bolt).GetComponent<MeshFilter>().sharedMesh.name);
                yield return WaitFor(() => Find(run, Missile) >= 0, 10);
                int missile = Find(run, Missile); Assert.GreaterOrEqual(missile, 0, "a missile salvo launched");
                yield return null;
                Assert.AreEqual("Missile dart", FindDeep(entry.Arena, "Projectile " + missile).GetComponent<MeshFilter>().sharedMesh.name);
                bool threading = false;
                foreach (var t in entry.Arena.GetComponentsInChildren<TrailRenderer>()) if (t.name.StartsWith("Missile thread") && t.emitting) threading = true;
                Assert.IsTrue(threading, "a missile draws its thread");
                yield return WaitFor(() => Find(run, EnemyShot) >= 0 || run.State != RunState.Running, 20);
                int shot = Find(run, EnemyShot); Assert.GreaterOrEqual(shot, 0, "an enemy fired");
                yield return null;
                Assert.AreEqual("HandFleet/EnemyBead", FindDeep(entry.Arena, "Projectile " + shot).GetComponent<Renderer>().sharedMaterial.shader.name, "enemy fire is a solid bead");

                yield return Fly(entry, 3, false, new FleetLoadout { Primary = FleetPrimary.Laser, Laser = 2 });
                run = entry.Run;
                yield return WaitFor(() => run.BeamOn, 15);
                Assert.IsTrue(run.BeamOn, "the laser burns once enemies are up");
                yield return WaitFor(() => run.Clock > 0, 1); yield return null; yield return null;
                Assert.IsTrue(FindDeep(entry.Arena, "Laser sleeve").gameObject.activeSelf, "the laser is drawn as a glass sleeve");
                Assert.IsFalse(FindDeep(entry.Arena, "Laser cannon glow").gameObject.activeSelf, "the old flat beam stays hidden");
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        // Puts a parked enemy of the family at a point (run space) and returns its slot.
        static int Place(HandFleetRun run, EnemyFamily family, Vector3 at, int id)
        {
            int slot = 0;
            for (int i = 0; i < run.Enemies.Length; i++) if (!run.Enemies[i].Active) { slot = i; break; }
            run.Enemies[slot] = new FleetEnemy { Active = true, Id = id, Family = family, State = EnemyState.Recovering, Timer = 30, Health = 50, MaxHealth = 50, Position = at, Previous = at, Home = at, Entry = at, Aim = run.Motor.Position };
            return slot;
        }
        static IEnumerator Seconds(float s) { float until = Time.unscaledTime + s; while (Time.unscaledTime < until) yield return null; }
        static bool Shown(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>()) if (t.name == name && t.gameObject.activeInHierarchy) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator KillsComeInThreeWeights()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready);
            int before = entry.Run.Settings.StartShields;
            try
            {
                Assert.IsTrue(KillVfx.Ready, "the kill effects can load their shaders");
                yield return Fly(entry, 3);
                var run = entry.Run; var at = run.Motor.Position + new Vector3(0, .2f, 1.4f);
                // Light kill: a film bubble swells and pops.
                int slot = Place(run, EnemyFamily.Sentry, at, 90001); yield return null; yield return null;
                run.DamageEnemy(slot, 999, false); yield return null;
                Assert.IsTrue(Shown(entry.Arena, "Kill bubble"), "a light kill swells a bubble");
                yield return Seconds(.3f);
                Assert.IsFalse(Shown(entry.Arena, "Kill bubble"), "the bubble has popped");
                // Boss: core bubble, then the pop leaves a ring, and the shells are still drifting at 2 s.
                slot = Place(run, EnemyFamily.Gatekeeper, at, 90002); yield return null; yield return null;
                run.DamageEnemy(slot, 999, false);
                yield return Seconds(.15f);
                Assert.IsTrue(Shown(entry.Arena, "Boss seam 0"), "light leaks from the boss's seams first");
                yield return Seconds(.45f);
                Assert.IsTrue(Shown(entry.Arena, "Boss core bubble"), "the boss core swells as a bubble");
                yield return Seconds(.6f);
                Assert.IsFalse(Shown(entry.Arena, "Boss core bubble"), "the core bubble popped");
                Assert.IsTrue(Shown(entry.Arena, "Kill ring"), "a rainbow ring marks where the core was");
                yield return Seconds(.8f);
                Assert.IsTrue(Shown(entry.Arena, "Gatekeeper"), "the boss shells still drift two seconds on");
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        // Not part of the regular suite: renders the kills into Docs/HandFleetVFX/Implementation (21..30).
        [UnityTest, Explicit]
        public IEnumerator CaptureKills()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            string folder = Path.Combine(Application.dataPath, "../Docs/HandFleetVFX/Implementation");
            Directory.CreateDirectory(folder);
            int before = entry.Run.Settings.StartShields;
            var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f));
            void ShotFrom(string name, Vector3 from, Vector3 look, float fov)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt; camera.Render(); camera.targetTexture = null;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
                Debug.Log("VFXCAP wrote " + name);
            }
            try
            {
                yield return Fly(entry, 3, true);
                var run = entry.Run; var at = run.Motor.Position + new Vector3(0, .25f, 1.6f); var world = arena.TransformPoint(at);
                // Frame what is drawn: the middle of the enemy's hull, from a camera on the line from the eye.
                void Frame(EnemyFamily family)
                {
                    foreach (var t in arena.GetComponentsInChildren<Transform>())
                        if (t.name == family.ToString() && t.GetComponentInChildren<MeshRenderer>())
                        { var b = new Bounds(t.position, Vector3.zero); foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) b.Encapsulate(r.bounds); world = b.center; return; }
                }
                Vector3 Near(float d) => world + (eye - world).normalized * d;
                EnemyFamily current = EnemyFamily.Sentry;
                // Re-frame on the wreck right before each shot (it drifts), then render.
                // Light and heavy wrecks: framed where the enemy died (new arrivals can share the family name).
                bool fixedFrame = false;
                void Shoot(string name, float distance, float fov) { if (!fixedFrame) Frame(current); ShotFrom(name, Near(distance), world, fov); }
                IEnumerator Target(EnemyFamily family, int id)
                {
                    for (int i = 0; i < run.Enemies.Length; i++) run.Enemies[i].Active = false;
                    current = family; int s = Place(run, family, at, id); yield return Seconds(.1f);
                    world = arena.TransformPoint(run.Enemies[s].Position); fixedFrame = true;
                    run.DamageEnemy(s, 999, false);
                }
                yield return Target(EnemyFamily.Sentry, 91001);
                yield return Seconds(.07f); Shoot("21_LightKill_Bubble", .6f, 40);
                yield return Seconds(.08f); Shoot("22_LightKill_Pop", .6f, 40);
                yield return Seconds(.15f); Shoot("23_LightKill_Plates", .6f, 40);
                yield return Seconds(.4f);
                yield return Target(EnemyFamily.Battleship, 91002);
                yield return Seconds(.2f); Shoot("24_Heavy_ChainPops", 1.2f, 60);
                yield return Seconds(.65f); Shoot("25_Heavy_Drift", 1.2f, 60);
                yield return Seconds(1f);
                for (int i = 0; i < run.Enemies.Length; i++) run.Enemies[i].Active = false;
                fixedFrame = false; current = EnemyFamily.Gatekeeper; int boss = Place(run, EnemyFamily.Gatekeeper, at, 91003); yield return Seconds(.1f);
                Shoot("26_Boss_Before", 1.1f, 45);
                run.DamageEnemy(boss, 999, false);
                yield return Seconds(.25f); Shoot("27_Boss_Seams", 1.1f, 45);
                yield return Seconds(.4f); Shoot("28_Boss_CoreBubble", 1.2f, 45);
                yield return Seconds(.4f); Shoot("29_Boss_Pop", 1.3f, 50);
                yield return Seconds(.9f); Shoot("30_Boss_Aftermath", 1.4f, 50);
                Frame(current); ShotFrom("30_Boss_PlayView", eye, world, 70);
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        static void Barrage(HandFleetRun run, int count)
        {
            // Parked hostile shots well above the ship: they count as a barrage but cannot hit it.
            for (int i = 0, n = 0; i < run.Bullets.Length && n < count; i++)
                if (!run.Bullets[i].Active)
                {
                    var at = run.Motor.Position + new Vector3((n % 10 - 4.5f) * .12f, 1.2f + n / 10 * .12f, 2f);
                    run.Bullets[i] = new FleetBullet { Active = true, Hostile = true, Style = FleetShot.Bead, Position = at, Previous = at, Velocity = Vector3.zero, Radius = .01f, Damage = 1, Life = 6 };
                    n++;
                }
        }

        [UnityTest]
        public IEnumerator DebrisCausticAndBarrageDimming()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready);
            int before = entry.Run.Settings.StartShields;
            try
            {
                yield return Fly(entry, 2, true);
                var field = FindDeep(entry.Arena, "Drift field");
                Assert.GreaterOrEqual(field.childCount, 10, "the station debris drifts in space");
                Assert.IsNotNull(field.Find("Solar panel (drifting)"), "a broken solar panel is among the debris");
                foreach (Transform piece in field)
                {
                    var p = piece.localPosition; float elevation = Mathf.Asin(p.normalized.y) * Mathf.Rad2Deg, azimuth = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
                    Assert.That(p.magnitude, Is.InRange(DriftField.Near - .01f, DriftField.Far + .01f), piece.name + " sits 8-20 m out");
                    Assert.IsFalse(Mathf.Abs(azimuth) < DriftField.ClearCone && elevation < DriftField.ClearCone - .5f, piece.name + " stays out of the cone ahead");
                }
                var start = field.GetChild(0).localPosition; yield return Seconds(.5f);
                Assert.AreNotEqual(start, field.GetChild(0).localPosition, "the debris drifts");
                Assert.IsTrue(FindDeep(entry.Arena, "Palm caustic").gameObject.activeSelf, "with a film layer and the palm to the sun, a caustic lands on the palm");
                Assert.Less(entry.SkyDim, .01f);
                Barrage(entry.Run, 60); yield return Seconds(.8f);
                Assert.Greater(entry.SkyDim, .1f, "a dense barrage dims the sky");
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        // Not part of the regular suite: renders the drift band, a solar panel, the palm caustic and the barrage dimming (31..35).
        [UnityTest, Explicit]
        public IEnumerator CaptureSky()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            string folder = Path.Combine(Application.dataPath, "../Docs/HandFleetVFX/Implementation");
            int before = entry.Run.Settings.StartShields;
            var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f));
            void ShotFrom(string name, Vector3 from, Vector3 look, float fov)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt; camera.Render(); camera.targetTexture = null;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
                Debug.Log("VFXCAP wrote " + name);
            }
            try
            {
                yield return Fly(entry, 3, true);
                // Wait for the roof to open and the station to sink.
                yield return WaitFor(() => entry.Station == null || entry.Station.Progress >= 1, 8);
                for (int i = 0; i < entry.Run.Enemies.Length; i++) entry.Run.Enemies[i].Active = false;
                var up = Quaternion.Euler(-32, 0, 0) * arena.forward;
                ShotFrom("31_Drift_Band", eye, eye + up, 95);
                var field = FindDeep(arena, "Drift field"); var panel = field.Find("Solar panel (drifting)");
                if (panel) { var p = panel.position; ShotFrom("32_Solar_Panel", p + (eye - p).normalized * 3.5f, p, 30); }
                var palm = arena.TransformPoint(new Vector3(.03f, 0, 0)); var ship = arena.TransformPoint(entry.Run.Motor.Position);
                ShotFrom("33_Palm_Caustic", palm + new Vector3(.08f, .25f, -.12f), Vector3.Lerp(palm, ship, .3f), 45);
                ShotFrom("34_Barrage_Before", eye, eye + arena.forward * 2 + Vector3.up * .8f, 75);
                Barrage(entry.Run, 60); yield return Seconds(.9f);
                ShotFrom("35_Barrage_Dimmed", eye, eye + arena.forward * 2 + Vector3.up * .8f, 75);
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        static void Drops(HandFleetRun run)
        {
            // A shard, a big shard, a shield cell and the two power-ups in a row ahead, out of the magnet's reach.
            var kinds = new[] { (false, FleetBoost.None, 1), (false, FleetBoost.None, 3), (true, FleetBoost.None, 0), (false, FleetBoost.Damage, 0), (false, FleetBoost.Rate, 0) };
            for (int i = 0; i < run.Pickups.Length; i++) run.Pickups[i].Active = false;
            for (int k = 0; k < kinds.Length; k++)
                run.Pickups[k] = new FleetPickup { Active = true, Repair = kinds[k].Item1, Boost = kinds[k].Item2, Shards = kinds[k].Item3, Position = run.Motor.Position + new Vector3((k - 2) * .12f, .15f, .7f), Life = 30 };
        }

        [UnityTest]
        public IEnumerator PickupsShowSymbolsNotWords()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready);
            int before = entry.Run.Settings.StartShields;
            try
            {
                yield return Fly(entry, 1);
                Drops(entry.Run); yield return null; yield return null;
                int symbols = 0;
                foreach (var t in entry.Arena.GetComponentsInChildren<Transform>()) if (t.name == "Pickup symbol") symbols++;
                Assert.AreEqual(3, symbols, "shield, damage and fire rate each show a symbol; shards show none");
                foreach (var text in entry.Arena.GetComponentsInChildren<TextMesh>())
                    Assert.IsFalse(text.name == "Shard value", "no words float on the pickups");
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        // Not part of the regular suite: renders the pickup symbols (36).
        [UnityTest, Explicit]
        public IEnumerator CapturePickups()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            int before = entry.Run.Settings.StartShields;
            try
            {
                yield return Fly(entry, 1, true);
                for (int i = 0; i < entry.Run.Enemies.Length; i++) entry.Run.Enemies[i].Active = false;
                Drops(entry.Run); yield return null; yield return null;
                var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f)); var look = arena.TransformPoint(entry.Run.Motor.Position + new Vector3(0, .15f, .7f));
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up)); camera.fieldOfView = 40;
                var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt; camera.Render(); camera.targetTexture = null; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(Application.dataPath, "../Docs/HandFleetVFX/Implementation/36_Pickup_Symbols.png"), tex.EncodeToPNG());
                Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            Assert.Fail("no " + name); return null;
        }

        // Not part of the regular suite: renders the effects into Docs/HandFleetVFX/Implementation.
        // Run with -testFilter HandFleet.Tests.VfxCaptureTests.CaptureEffects.
        [UnityTest, Explicit]
        public IEnumerator CaptureEffects()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            string folder = Path.Combine(Application.dataPath, "../Docs/HandFleetVFX/Implementation");
            Directory.CreateDirectory(folder);
            int before = entry.Run.Settings.StartShields;
            var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f));
            void Shot(string name, Vector3 look, float fov) => ShotFrom(name, eye, look, fov);
            void ShotFrom(string name, Vector3 from, Vector3 look, float fov)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt; camera.Render(); camera.targetTexture = null;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            }
            Vector3 Ship() => arena.TransformPoint(entry.Run.Motor.Position);
            void Log(FleetCombatEvent e) { if (e.Kind != FleetCue.PlayerShot && e.Kind != FleetCue.EnemyShot) Debug.Log($"VFXCAP {entry.Run.Clock:F2} {e.Kind} shields={entry.Run.Shields} state={entry.Run.State}"); }
            try
            {
                yield return Fly(entry, 3, true);
                entry.Run.Feedback += Log;
                Shot("01_Shields_3Layers", Ship(), 40);
                // Arrival warning: the first formation of the wave.
                yield return WaitFor(() => entry.Run.WarpPending && entry.Run.WarpProgress < .2f || entry.Run.State != RunState.Running, 12);
                Assert.IsTrue(entry.Run.WarpPending, "a formation was announced");
                yield return WaitFor(() => entry.Run.WarpProgress >= .2f, 2);
                var warp = arena.TransformPoint(entry.Run.WarpPoint); var look = Vector3.Lerp(Ship(), warp, .8f);
                Shot("06_Arrival_Notice", look, 70);
                yield return WaitFor(() => entry.Run.WarpProgress >= .75f, 2);
                Shot("07_Arrival_Outline", look, 70);
                float arrived = -1; void Arrive(FleetCombatEvent e) { if (e.Kind == FleetCue.WarpArrival) arrived = entry.Run.Clock; }
                entry.Run.Feedback += Arrive;
                yield return WaitFor(() => arrived >= 0, 2);
                yield return WaitFor(() => entry.Run.Clock >= arrived + .1f, 1);
                Shot("08_Arrival_Peel", look, 70);
                entry.Run.Feedback -= Arrive;
                // Shield hit: dent, rings, tear, flash veil.
                float broke = -1; void Mark(FleetCombatEvent e) { if (e.Kind == FleetCue.ShieldBreak) broke = entry.Run.Clock; }
                entry.Run.Feedback += Mark;
                yield return HitShip(entry.Run);
                Assert.GreaterOrEqual(broke, 0, "the capture shot broke a layer");
                foreach (var (at, name) in new[] { (.03f, "02_Hit_Dent"), (.12f, "03_Hit_Rings"), (.26f, "04_Hit_Tear"), (.5f, "05_Veil_Draining") })
                {
                    yield return WaitFor(() => entry.Run.Clock >= broke + at, 2); Shot(name, Ship(), 40);
                    // The same moment from the struck side (front-right of the ship), where the dent and droplets face the eye.
                    var r = entry.Run.Motor.Rotation; var side = Ship() + arena.TransformDirection(r * new Vector3(.22f, .12f, .18f));
                    ShotFrom(name + "_Side", side, Ship(), 45);
                }
                entry.Run.Feedback -= Mark;
                // Lethal hit: strip the remaining layers, then the core.
                while (entry.Run.Shields > 0 && entry.Run.State == RunState.Running) yield return HitShip(entry.Run);
                var wreckAt = Ship();
                yield return HitShip(entry.Run);
                Assert.AreEqual(RunState.Results, entry.Run.State, "the last hit ended the flight");
                float t0 = Time.unscaledTime;
                yield return WaitFor(() => Time.unscaledTime > t0 + .15f, 1); Shot("09_Lethal_Breakup", wreckAt, 40);
                yield return WaitFor(() => Time.unscaledTime > t0 + .8f, 2); Shot("10_Lethal_Drift", wreckAt, 40);
                entry.Run.Feedback -= Log;
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }

        // Not part of the regular suite: renders the weapon effects into Docs/HandFleetVFX/Implementation (11..19).
        // Run with -testFilter HandFleet.Tests.VfxCaptureTests.CaptureWeapons.
        [UnityTest, Explicit]
        public IEnumerator CaptureWeapons()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            string folder = Path.Combine(Application.dataPath, "../Docs/HandFleetVFX/Implementation");
            Directory.CreateDirectory(folder);
            int before = entry.Run.Settings.StartShields;
            var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f));
            void ShotFrom(string name, Vector3 from, Vector3 look, float fov)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt; camera.Render(); camera.targetTexture = null;
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
                Debug.Log("VFXCAP wrote " + name);
            }
            var run = entry.Run;
            Vector3 Ship() => arena.TransformPoint(run.Motor.Position);
            Vector3 Nose() => arena.TransformDirection(run.Motor.Rotation * Vector3.forward);
            // Behind and a little above the ship, looking down its line of fire.
            Vector3 Behind() => Ship() - Nose() * .2f + Vector3.up * .07f;
            Vector3 Nearest()
            {
                Vector3 best = Ship() + Nose(); float d = float.PositiveInfinity;
                foreach (var e in run.Enemies) if (e.Active) { var p = arena.TransformPoint(e.Position); float k = (p - Ship()).sqrMagnitude; if (k < d) { d = k; best = p; } }
                return best;
            }
            try
            {
                // Vulcan (5-way) with missiles.
                yield return Fly(entry, 3, true, new FleetLoadout { Vulcan = 3, Homing = 2 });
                bool fired = false; void Fired(FleetCombatEvent e) { if (e.Kind == FleetCue.PlayerShot) fired = true; }
                yield return WaitFor(() => Find(run, Bolt) >= 0, 15);
                yield return WaitFor(() => Time.realtimeSinceStartup < 0, .4f);
                fired = false; run.Feedback += Fired;
                yield return WaitFor(() => fired, 3); run.Feedback -= Fired; yield return null;
                ShotFrom("11_Vulcan_Fire", Behind(), Ship() + Nose() * .6f, 50);
                ShotFrom("12_Vulcan_PlayView", eye, Vector3.Lerp(Ship(), Nearest(), .45f), 70);
                yield return WaitFor(() => Find(run, Missile) >= 0, 10);
                yield return WaitFor(() => Time.realtimeSinceStartup < 0, .3f);
                ShotFrom("13_Missile_Threads", eye, Vector3.Lerp(Ship(), Nearest(), .45f), 70);
                // A hit star on an enemy, seen from close.
                Transform star = null;
                yield return WaitFor(() => { foreach (var t in arena.GetComponentsInChildren<Transform>()) if (t.name == "Hit star") { star = t; return true; } return false; }, 6);
                // 40 ms on, so the droplets have sprayed clear of the hull (the star is still up).
                float struck = run.Clock; yield return WaitFor(() => run.Clock >= struck + .04f, 1);
                if (star) { var at = star.position; var from = at + (eye - at).normalized * .45f; ShotFrom("14_Hit_Star", from, at, 40); }
                // Enemy fire: wait until a few shots are in the air.
                int Hostiles() { int n = 0; foreach (var b in run.Bullets) if (b.Active && b.Hostile) n++; return n; }
                yield return WaitFor(() => Hostiles() >= 4 || run.State != RunState.Running, 25);
                int shot = Find(run, EnemyShot);
                if (shot >= 0)
                {
                    var p = arena.TransformPoint(run.Bullets[shot].Position);
                    ShotFrom("15_Enemy_Beads", eye, Vector3.Lerp(Ship(), p, .5f), 70);
                    ShotFrom("15_Enemy_Beads_Close", p + (eye - p).normalized * .25f, p, 40);
                }
                run.Abort();

                // Laser.
                yield return Fly(entry, 3, true, new FleetLoadout { Primary = FleetPrimary.Laser, Laser = 2 });
                float lit = -1; void Lit(FleetCombatEvent e) { if (e.Kind == FleetCue.Laser) lit = run.Clock; }
                run.Feedback += Lit;
                yield return WaitFor(() => lit >= 0, 15); run.Feedback -= Lit;
                yield return WaitFor(() => run.Clock >= lit + .06f, 1);
                ShotFrom("16_Laser_Ignite", Behind(), Ship() + Nose() * .8f, 50);
                // Point the hand at the formation so the beam crosses it.
                var hands = (SteadyHands)entry.InputProvider; var aimAt = arena.InverseTransformPoint(Nearest());
                hands.Turn = Quaternion.FromToRotation(run.Motor.Rotation * Vector3.forward, aimAt - run.Motor.Position) * hands.Turn;
                Transform contact = null;
                yield return WaitFor(() => { contact = FindDeep(arena, "Laser contact star"); return contact.gameObject.activeSelf; }, 4);
                yield return WaitFor(() => Time.realtimeSinceStartup < 0, .15f);
                ShotFrom("17_Laser_Sweep", Behind(), Ship() + Nose() * 1.2f, 55);
                ShotFrom("17_Laser_PlayView", eye, Vector3.Lerp(Ship(), Nearest(), .45f), 70);
                if (contact.gameObject.activeSelf) { var c = contact.position; ShotFrom("18_Laser_Contact", c + (eye - c).normalized * .45f + Vector3.up * .08f, c, 40); }
                else Debug.Log("VFXCAP no laser contact");
                yield return WaitFor(() => !run.BeamOn || run.State != RunState.Running, 30);
                if (!run.BeamOn && run.State == RunState.Running)
                {
                    float off = run.Clock; yield return WaitFor(() => run.Clock >= off + .08f, 1);
                    ShotFrom("19_Laser_Release", eye, Ship() + Nose() * 1.2f, 60);
                }
            }
            finally { entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }
        // Not part of the regular suite: flies the arcade journey (2026-12 playtest pass) and renders each sector, a warp,
        // the HUD and the boss warship to Docs/HandFleetVFX/Journey.
        [UnityTest, Explicit]
        public IEnumerator CaptureJourney()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>();
            var camera = entry.Player.ViewCamera; var arena = entry.Arena;
            string folder = CaptureOutput.Folder("HandFleetVFX/Journey");
            var size = CaptureOutput.Size(1600, 1000);
            int before = entry.Run.Settings.StartShields;
            void ShotFrom(string name, Vector3 from, Vector3 look, float fov, Vector2Int? at = null)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                CaptureOutput.Render(camera, folder, name, at ?? size);
                Debug.Log("JOURNEYCAP wrote " + name);
            }
            // Store art (HANDFLEET_STORE_ART=1): clean views without the HUD (text, energy bar, shield pips) of the ship
            // against the sector, for the poster, and of the ship alone, square, for the icon.
            void StoreShots(HandFleetRun run, int sector)
            {
                if (!CaptureOutput.StoreArt) return;
                var hidden = new System.Collections.Generic.List<Renderer>();
                void Hide(Renderer r) { if (r && r.enabled) { r.enabled = false; hidden.Add(r); } }
                foreach (var text in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) Hide(text.GetComponent<Renderer>());
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == "Energy bar" || t.name == "Shield pips")
                        foreach (var r in t.GetComponentsInChildren<Renderer>()) Hide(r);
                try
                {
                    var ship = arena.TransformPoint(run.Motor.Position);
                    var nose = arena.TransformDirection(run.Motor.Rotation * Vector3.forward);
                    var side = Vector3.Cross(Vector3.up, nose).normalized;
                    // Poster: camera behind and left of the ship, so the ship sits right of centre with the sector beyond.
                    ShotFrom($"Hero{sector}a_Chase", ship - nose * .38f - side * .16f + Vector3.up * .07f, ship + nose * 1.3f + side * .25f, 50);
                    ShotFrom($"Hero{sector}b_ChaseLow", ship - nose * .32f - side * .2f - Vector3.up * .03f, ship + nose * 1.5f + side * .3f + Vector3.up * .2f, 55);
                    ShotFrom($"Hero{sector}c_FrontQuarter", ship + nose * .45f - side * .3f + Vector3.up * .08f, ship + side * .08f, 45);
                    var square = new Vector2Int(1024, 1024);
                    ShotFrom($"Icon{sector}a_FrontQuarter", ship + nose * .3f + side * .22f + Vector3.up * .12f, ship, 30, square);
                    ShotFrom($"Icon{sector}b_Top", ship + nose * .12f + side * .1f + Vector3.up * .4f, ship, 30, square);
                    ShotFrom($"Icon{sector}c_RearQuarter", ship - nose * .32f - side * .2f + Vector3.up * .15f, ship, 30, square);
                }
                finally { foreach (var r in hidden) if (r) r.enabled = true; }
            }
            // The boss is photographed stage by stage: while this is on, the ship's own fire cannot wear its parts down
            // (their health is put back every frame); only the test's own blows count.
            bool holdBoss = false; float[] held = null;
            void Shelter(HandFleetRun run)
            {
                if (holdBoss)
                {
                    held ??= new float[run.Enemies.Length];
                    for (int i = 0; i < run.Enemies.Length; i++)
                    {
                        ref var e = ref run.Enemies[i];
                        if (!e.Active || !(e.Family == EnemyFamily.Gatekeeper || HandFleetRun.IsBossPart(e.Family))) { held[i] = 0; continue; }
                        if (held[i] <= 0 || e.Health > held[i]) held[i] = e.Health; else e.Health = held[i];
                    }
                }
                for (int i = 0; i < run.Bullets.Length; i++) if (run.Bullets[i].Hostile) run.Bullets[i].Active = false;
                for (int i = 0; i < run.Enemies.Length; i++)
                    if (run.Enemies[i].Active && run.Enemies[i].Family == EnemyFamily.Follower && Vector3.Distance(run.Enemies[i].Position, run.Motor.Position) < .4f) run.Enemies[i].Active = false;
            }
            // Clears waves (all but the boss) until the run reaches the wanted wave.
            IEnumerator SkipTo(HandFleetRun run, System.Func<bool> done)
            {
                Time.timeScale = 4;
                float deadline = Time.realtimeSinceStartup + 120;
                while (!done() && run.State == RunState.Running && Time.realtimeSinceStartup < deadline)
                {
                    Shelter(run);
                    for (int i = 0; i < run.Enemies.Length; i++)
                        if (run.Enemies[i].Active && run.Enemies[i].State != EnemyState.Arriving && run.Enemies[i].Family != EnemyFamily.Gatekeeper && !HandFleetRun.IsBossPart(run.Enemies[i].Family))
                            run.DamageEnemy(i, 10000, false);
                    // A dock on the way is used at once, so the journey does not wait on it.
                    if (run.Docked) run.ChooseDock(0);
                    yield return null;
                }
                Time.timeScale = 1;
            }
            void Wound(HandFleetRun run, int index, float fraction) { run.DamageEnemy(index, run.Enemies[index].MaxHealth * fraction, false); if (held != null) held[index] = run.Enemies[index].Active ? run.Enemies[index].Health : 0; }
            int Find(HandFleetRun run, EnemyFamily family) { for (int i = 0; i < run.Enemies.Length; i++) if (run.Enemies[i].Active && run.Enemies[i].Family == family) return i; return -1; }
            void Kill(HandFleetRun run, EnemyFamily family) { for (int i = 0; i < run.Enemies.Length; i++) if (run.Enemies[i].Active && run.Enemies[i].Family == family) run.DamageEnemy(i, 10000, false); }
            IEnumerator Settle(HandFleetRun run, float seconds) { float until = Time.unscaledTime + seconds; while (Time.unscaledTime < until) { Shelter(run); yield return null; } }
            try
            {
                yield return Fly(entry, 3, true);
                yield return WaitFor(() => entry.Station == null || entry.Station.Progress >= 1, 8);
                var run = entry.Run; var hands = (SteadyHands)entry.InputProvider;
                var eye = arena.TransformPoint(new Vector3(0, .3f, -.5f));
                var ahead = eye + arena.forward * 3;
                var wide = arena.TransformPoint(new Vector3(.25f, .45f, -.9f));
                // Sector 0, wave 1: the formation and the HUD.
                yield return SkipTo(run, () => run.ActiveEnemies >= 4 && !run.InWaveBreak);
                yield return Settle(run, 1.2f);
                ShotFrom("01_Sector0_Approach", eye, ahead, 80);
                StoreShots(run, 0);
                for (int s = 1; s < 4; s++)
                {
                    int sector = s;
                    yield return SkipTo(run, () => run.Sector == sector);
                    yield return Seconds(.55f);
                    ShotFrom($"0{s + 1}a_Warp_To_Sector{s}", eye, ahead, 80);
                    if (s == 1)
                    {
                        // The supply dock: the pad is back, the ship sets down, a hand lights a card.
                        hands.Shift = new Vector3(0, .2f, -.12f);
                        yield return WaitFor(() => run.DockOffered, 8);
                        Assert.IsTrue(run.DockOffered, "The pad comes up after the first warp.");
                        yield return Seconds(1.3f);
                        Assert.Less(entry.CradleDown, .05f, "The pillar is back up for the dock.");
                        var pad = arena.TransformPoint(new Vector3(0, .1f, .05f));
                        var near = arena.TransformPoint(new Vector3(0, .32f, -.42f));
                        ShotFrom("02d_Dock_Offered", near, pad, 62);
                        hands.Shift += HandFleetRun.DockPoint - run.Motor.Position;
                        yield return WaitFor(() => run.Docked, 3);
                        Assert.IsTrue(run.Docked, "The ship locks onto the pad.");
                        yield return Seconds(.5f);
                        ShotFrom("02e_Dock_Cards", near, pad, 62);
                        hands.LeftAt = HandFleetRun.CardPosition(1) - Vector3.forward * .06f;
                        yield return Seconds(.28f);
                        ShotFrom("02f_Dock_CardHeld", near, pad, 62);
                        yield return WaitFor(() => !run.Docked, 3);
                        Assert.AreEqual(1, run.DockCount, "The held card is taken.");
                        hands.LeftAt = null; hands.Shift = Vector3.zero;
                        yield return Seconds(1.6f);
                        Assert.Greater(entry.CradleDown, .95f, "The pillar sinks again once the ship has left.");
                    }
                    yield return SkipTo(run, () => run.ActiveEnemies >= 4 && !run.InWaveBreak);
                    yield return Settle(run, 1.2f);
                    ShotFrom($"0{s + 1}b_Sector{s}", eye, ahead, 80);
                    ShotFrom($"0{s + 1}c_Sector{s}_Wide", wide, arena.TransformPoint(new Vector3(-.4f, .4f, 4)), 100);
                    StoreShots(run, s);
                }
                yield return SkipTo(run, () => run.BossWave && Find(run, EnemyFamily.Gatekeeper) >= 0);
                holdBoss = true;
                yield return Settle(run, 3.5f);
                ShotFrom("06_Boss_Warship", eye, ahead, 70);
                // Stage 1, guns: a pod shot down to its second damage stage, seen close. In a slow (batch) run the pods
                // may still be arriving after the settle above, so wait for one.
                float podWait = Time.realtimeSinceStartup + 10;
                while (Find(run, EnemyFamily.BossPod) < 0 && Time.realtimeSinceStartup < podWait) { Shelter(run); yield return null; }
                int pod = Find(run, EnemyFamily.BossPod);
                Assert.GreaterOrEqual(pod, 0, "The boss's weapon pods arrive.");
                Wound(run, pod, .4f); yield return Settle(run, .25f);
                Wound(run, pod, .35f); yield return Settle(run, .5f);
                var core = arena.TransformPoint(run.Enemies[Find(run, EnemyFamily.Gatekeeper)].Position);
                var close = Vector3.Lerp(eye, core, .55f);
                ShotFrom("06b_Boss_PodDamaged", Vector3.Lerp(eye, arena.TransformPoint(run.Enemies[pod].Position), .7f), arena.TransformPoint(run.Enemies[pod].Position), 50);
                Kill(run, EnemyFamily.BossPod); yield return Settle(run, .8f);
                ShotFrom("06c_Boss_PodsGone", eye, ahead, 70);
                Kill(run, EnemyFamily.BossTurret); yield return Settle(run, 1.6f);
                Assert.AreEqual(1, run.BossStage);
                ShotFrom("07_Boss_ShieldNodes", eye, ahead, 70);
                ShotFrom("07b_Boss_ShieldNodes_Close", close, core, 60);
                Kill(run, EnemyFamily.BossNode); yield return Settle(run, 1.6f);
                Assert.AreEqual(2, run.BossStage);
                ShotFrom("08_Boss_ArmourPlates", close, core, 60);
                int petal = Find(run, EnemyFamily.BossPetal);
                run.DamageEnemy(petal, 10000, false); petal = Find(run, EnemyFamily.BossPetal);
                Wound(run, petal, .75f); yield return Settle(run, .6f);
                ShotFrom("08b_Boss_PlatesBreaking", close, core, 60);
                Kill(run, EnemyFamily.BossPetal); yield return Settle(run, 1.2f);
                Assert.AreEqual(3, run.BossStage);
                ShotFrom("09_Boss_CoreExposed", close, core, 60);
                ShotFrom("09b_Boss_Stripped", eye, ahead, 70);
            }
            finally { Time.timeScale = 1; entry.Run.Settings.StartShields = before; entry.Run.Abort(); }
        }
    }
}
