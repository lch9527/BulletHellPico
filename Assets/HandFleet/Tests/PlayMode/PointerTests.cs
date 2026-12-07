using System.Collections;
using HandFleet.Integration;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HandFleet.Tests
{
    // The pinch pointer (2026-12-07 playtest: on PICO the hangar only worked by touch). A hand held well back from the
    // console points at a key and pinches; the key acts.
    public sealed class PointerTests
    {
        sealed class PointingHands : IHandFleetInputProvider
        {
            public Vector3 Head = new Vector3(0, .35f, -.45f), Pinch;
            public bool Pinching;
            public FleetInput Read()
            {
                var right = new FleetHand { Valid = true, Palm = new Pose(Pinch - new Vector3(0, 0, .08f), Quaternion.identity), Normal = Vector3.left, Forward = Vector3.forward,
                    HasTip = true, Tip = Pinch + new Vector3(0, .01f, 0), PinchPoint = Pinch, Pinching = Pinching };
                var left = new FleetHand { Valid = false };
                return new FleetInput { Timestamp = Time.unscaledTimeAsDouble, Focused = true, HeadPosition = Head, Left = left, Right = right };
            }
            // Puts the right hand's pinch on the line from its shoulder (as the pointer estimates it) to a target.
            public void AimAt(Vector3 target)
            {
                Pinch = Head + new Vector3(.17f, -.05f, .3f);
                for (int i = 0; i < 4; i++)
                {
                    var flat = Vector3.ProjectOnPlane(Pinch - Head, Vector3.up).normalized;
                    var shoulder = Head + Vector3.Cross(Vector3.up, flat) * .17f - Vector3.up * .2f;
                    Pinch = shoulder + (target - shoulder).normalized * .35f;
                }
            }
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator APinchFromAfarPressesTheKeyThePointerIsOn()
        {
            yield return SceneManager.LoadSceneAsync("HandFleet"); yield return null; yield return null;
            var entry = Object.FindFirstObjectByType<HandFleetEntry>(); Assert.IsTrue(entry.Ready); entry.TestRun = true;
            if (!entry.Run.ArcadeRules) Assert.Ignore("The hangar keys are arcade only.");
            entry.PointerInEditor = true;
            var hands = new PointingHands(); entry.InputProvider = hands;
            FleetControl settings = null;
            foreach (var c in Object.FindObjectsByType<FleetControl>(FindObjectsSortMode.None)) if (c.name == "SETTINGS") settings = c;
            Assert.IsNotNull(settings); yield return Frames(3); Assert.IsTrue(settings.gameObject.activeInHierarchy);
            // Stand as in XR: the console about 95 cm ahead of the eyes and 30 cm below them.
            var key = entry.Arena.InverseTransformPoint(settings.transform.position); hands.Head = key + new Vector3(-.2f, .3f, -.95f);
            hands.AimAt(key);
            // Keys ignore presses for a moment after the scene starts (and after every press).
            yield return Frames(20); yield return new WaitForSecondsRealtime(.5f);
            Assert.IsTrue(entry.PointerShown(1), "an open hand shows its pointer"); Assert.IsFalse(entry.PointerShown(0), "no pointer for a lost hand");
            Assert.AreEqual(settings, entry.PointerHover(1), "the pointer is on the key");
            Assert.Greater(Vector3.Distance(entry.Arena.TransformPoint(hands.Pinch), settings.transform.position), .4f, "pressed from a distance");
            Assert.AreEqual("SETTINGS", settings.Label.text);
            hands.Pinching = true; yield return Frames(2);
            Assert.AreEqual("BACK", settings.Label.text, "a pinch presses the key");
            // Holding the pinch does not repeat the press; a second pinch does.
            yield return Frames(10); Assert.AreEqual("BACK", settings.Label.text);
            hands.Pinching = false; yield return new WaitForSecondsRealtime(.5f);
            hands.AimAt(entry.Arena.InverseTransformPoint(settings.transform.position)); yield return Frames(20);
            hands.Pinching = true; yield return Frames(2);
            Assert.AreEqual("SETTINGS", settings.Label.text);
            // Pointing away from every key: a pinch does nothing.
            hands.Pinching = false; hands.AimAt(new Vector3(0, 3, 0)); yield return Frames(20);
            Assert.IsNull(entry.PointerHover(1));
            hands.Pinching = true; yield return Frames(2); Assert.AreEqual("SETTINGS", settings.Label.text);
            // In flight the pointers are gone.
            hands.Pinching = false; yield return Frames(2);
            entry.RestartRun(); yield return Frames(3);
            Assert.IsFalse(entry.PointerShown(1), "no pointer while flying");
            entry.Run.Abort(); yield return null;
        }
    }
}
