using System.Collections;
using System.IO;
using System.Linq;
using HandFleet.Integration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HandFleet.Tests
{
    // The orbital station: the player waits inside it, rises out of it into space when a flight starts and is brought
    // back in when the flight ends.
    public sealed class StationTests
    {
        sealed class SteadyHands : IHandFleetInputProvider
        {
            public FleetInput Read()
            {
                var right = new FleetHand { Valid = true, Palm = new Pose(new Vector3(.03f, 0, 0), Quaternion.identity), Normal = Vector3.left, Forward = Vector3.forward };
                var left = right; left.Palm.position = new Vector3(-.03f, 0, 0); left.Normal = Vector3.right;
                return new FleetInput { Timestamp = Time.unscaledTimeAsDouble, Focused = true, Left = left, Right = right };
            }
        }

        static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        [UnityTest]
        public IEnumerator StationReplacesTheChamberAndOpensIntoSpaceForAFlight()
        {
            yield return Load();
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready); entry.TestRun = true;
            var station = entry.Station; Assert.IsNotNull(station, "the scene's art set has a station");
            Assert.IsNull(entry.Arena.Find("Surrounding combat chamber"), "the station replaces the plain chamber");
            Assert.AreEqual(16, station.Petals.Length); Assert.AreEqual(4, station.Stages.Length);
            Assert.AreEqual(CameraClearFlags.Skybox, entry.Player.ViewCamera.clearFlags);
            Assert.IsNotNull(entry.Player.ViewCamera.GetComponent<Skybox>().material);
            Assert.AreEqual(0, station.Progress); Assert.AreEqual(0, station.Sinking.localPosition.y, 1e-4f);
            // The platform stays under the parked ship: the cradle and the inner floor do not sink.
            var cradle = entry.Arena.Find("Launch cradle"); Assert.IsNotNull(cradle);
            Assert.IsTrue(cradle.gameObject.activeSelf); Assert.AreEqual(0, entry.CradleDown, "the cradle stands between flights");
            var lift = station.transform.Find("Lift"); Assert.IsFalse(lift.IsChildOf(station.Sinking));

            entry.InputProvider = new SteadyHands(); yield return null;
            entry.RestartRun(); Assert.AreEqual(RunState.Running, entry.Run.State);
            yield return WaitFor(() => station.Progress >= 1, station.Seconds + 3);
            Assert.AreEqual(1, station.Progress, "the station opens fully during a flight");
            // In flight the cradle's pillar is out of the view; it returns as the supply dock and between flights.
            if (entry.Run.ArcadeRules)
            {
                Assert.AreEqual(1, entry.CradleDown, 1e-3f, "the pillar sinks once the ship has launched");
                Assert.IsFalse(cradle.gameObject.activeSelf);
            }
            Assert.AreEqual(-station.Depth, station.Sinking.localPosition.y, 1e-3f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, station.Petals[0].localRotation), 150, "the roof petals are folded open");
            foreach (var petal in station.Petals)
                Assert.Less(petal.GetComponent<Renderer>().bounds.max.y, entry.Arena.position.y - 1, "open petals stay below the platform");
            Assert.AreEqual(0, lift.localPosition.y, 1e-4f);
            Assert.Less(station.Stages[3].localPosition.y, -1, "the lift column reaches down to the sunken floor");

            entry.Run.Abort(); yield return null;
            yield return WaitFor(() => station.Progress <= 0, station.Seconds + 3);
            Assert.AreEqual(0, station.Progress, "back between flights the station closes again");
            Assert.AreEqual(0, station.Sinking.localPosition.y, 1e-4f);
        }

        // Not part of the regular suite: renders what the station and the flight look like into Docs/HandFleetStation.
        // Run with -testFilter HandFleet.Tests.StationTests.CaptureStationViews.
        [UnityTest, Explicit]
        public IEnumerator CaptureStationViews()
        {
            yield return Load();
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); entry.TestRun = true;
            var station = entry.Station; var camera = entry.Player.ViewCamera;
            string folder = CaptureOutput.Folder("HandFleetStation");
            var size = CaptureOutput.Size(1920, 1080);
            var arena = entry.Arena;
            // Eye: where a standing player's head is relative to the arena origin (the parked ship).
            var eye = arena.TransformPoint(new Vector3(0, .35f, -.45f));
            // The desktop preview parks the console behind the ship, in front of this eye; put it where the headset has it.
            var console = arena.Find("Flight service console");
            var pose = HandFleetEntry.ConsolePose(arena.InverseTransformPoint(eye));
            console.SetLocalPositionAndRotation(pose.position, pose.rotation);
            void Shoot(string name, Vector3 from, Vector3 look, float fov)
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
                camera.fieldOfView = fov;
                CaptureOutput.Render(camera, folder, name, size);
            }
            yield return null;
            Shoot("1_Station_PlayerView", eye, arena.TransformPoint(new Vector3(0, .25f, 3)), 90);
            Shoot("2_Station_LookBack", eye, arena.TransformPoint(new Vector3(.6f, 0, -3)), 90);
            Shoot("3_Station_LookUp", eye, arena.TransformPoint(new Vector3(0, 3, 1.2f)), 90);
            entry.InputProvider = new SteadyHands(); yield return null;
            entry.RestartRun();
            yield return WaitFor(() => station.Progress >= .3f, 4);
            Shoot("4_Launch_RoofOpening", eye, arena.TransformPoint(new Vector3(0, 1.6f, 2.5f)), 90);
            yield return WaitFor(() => station.Progress >= .7f, 4);
            Shoot("5_Launch_Rising", eye, arena.TransformPoint(new Vector3(.4f, -.8f, 2.5f)), 90);
            yield return WaitFor(() => station.Progress >= 1, 6);
            Shoot("6_Space_PlayerView", eye, arena.TransformPoint(new Vector3(0, .1f, 3)), 90);
            Shoot("7_Space_LookDown", eye, arena.TransformPoint(new Vector3(.3f, -3, 2)), 90);
            Shoot("8_Space_LookBack", eye, arena.TransformPoint(new Vector3(-1, .2f, -3)), 90);
            Shoot("9_Space_Outside", arena.TransformPoint(new Vector3(4.5f, 2.2f, -5.5f)), arena.TransformPoint(new Vector3(0, -2.5f, 0)), 60);
            entry.Run.Abort();
        }
    }
}
