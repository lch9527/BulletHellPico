using UnityEngine;

namespace HandFleet
{
    // The orbital test station around the arena and the launch that lifts the player out of it.
    // Between flights (ship parked, hangar open) the player stands in the closed round chamber. When a flight starts the
    // 16 ceiling petals swing up and out, then everything except the player's platform (inner floor disc, flight deck,
    // console) sinks away below, so the player rises out of the roof into open space. When the flight ends the station
    // comes back up and closes. The sky is the camera's skybox and never moves; only the station does.
    // Comfort: one slow eased vertical move, the platform under the player and the console in front never move.
    public sealed class FleetStation : MonoBehaviour
    {
        [Tooltip("Everything that drops away at launch: walls, outer floor, ceiling petals, props.")]
        public Transform Sinking;
        [Tooltip("Petal hinges, opened about their local X axis.")]
        public Transform[] Petals = System.Array.Empty<Transform>();
        [Tooltip("Telescoping lift stages under the platform, top first. They extend so the column always reaches the sunken floor.")]
        public Transform[] Stages = System.Array.Empty<Transform>();
        [Tooltip("Warm key light under the cap; fades out as the roof opens.")]
        public Light Interior;
        [Tooltip("How far the station sinks below the platform, in metres.")]
        public float Depth = 7f;
        [Tooltip("Seconds for the whole launch (petals open, then the station sinks). The return takes as long.")]
        public float Seconds = 5f;
        [Tooltip("How far the roof petals swing open (degrees). Past 150 they fold out nearly flat, so once the station has sunk they stay below the platform instead of standing up around it.")]
        public float PetalAngle = 165f;
        [Tooltip("Length of each lift stage below the collar (metres), as modelled.")]
        public float StageReach = 2.3f;
        [Tooltip("Share of the sun's intensity that reaches the walls while the roof is closed.")]
        public float SunInside = .35f;
        // The scene's sun: dimmed inside the closed chamber so it does not light the walls through the roof.
        Light sun; float sunOpen, interiorOn;
        // 0 = closed station, 1 = in open space.
        public float Progress { get; private set; }
        public bool Opening => Progress > 0;

        void Awake() { if (Interior) interiorOn = Interior.intensity; Apply(0); }

        public void Present(bool space, float dt)
        {
            float target = space ? 1 : 0;
            if (Progress == target) return;
            Progress = Mathf.MoveTowards(Progress, target, dt / Mathf.Max(.01f, Seconds));
            Apply(Progress);
        }

        public void Snap(bool space) { Progress = space ? 1 : 0; Apply(Progress); }

        public void SetSun(Light light)
        {
            if (sun) sun.intensity = sunOpen;
            sun = light; sunOpen = light ? light.intensity : 0; Apply(Progress);
        }

        void OnDestroy() { if (sun) sun.intensity = sunOpen; }

        // The flight's journey sectors (HandFleetEntry.Journey) brighten or dim the open-space sun.
        public float SunScale { get; private set; } = 1;
        public void ScaleSun(float scale) { if (Mathf.Approximately(scale, SunScale)) return; SunScale = scale; Apply(Progress); }

        void Apply(float k)
        {
            // The roof opens over the first 45% and the station sinks over the last 75%, so the sky shows first.
            float open = Ease(Mathf.InverseLerp(0, .45f, k)), sink = Ease(Mathf.InverseLerp(.25f, 1, k));
            foreach (var petal in Petals) if (petal) petal.localRotation = Quaternion.Euler(PetalAngle * open, 0, 0);
            float drop = Depth * sink;
            if (Sinking) Sinking.localPosition = Vector3.down * drop;
            // Stage i slides down by its share of the extension so the last one ends on the sunken floor.
            float extend = Mathf.Max(0, drop - StageReach);
            for (int i = 0; i < Stages.Length; i++)
                if (Stages[i]) Stages[i].localPosition = Vector3.down * (Stages.Length > 1 ? extend * i / (Stages.Length - 1) : extend);
            if (Interior) { Interior.intensity = interiorOn * (1 - open); Interior.enabled = open < .999f; }
            if (sun) sun.intensity = Mathf.Lerp(sunOpen * SunInside, sunOpen * SunScale, open);
        }

        static float Ease(float t) => t * t * (3 - 2 * t);

        // Merge the parts that never move relative to each other, by material, to keep the draw calls low on Quest.
        public static void Batch(Transform root)
        {
            if (root && root.GetComponentInChildren<MeshFilter>()) StaticBatchingUtility.Combine(root.gameObject);
        }
    }
}
