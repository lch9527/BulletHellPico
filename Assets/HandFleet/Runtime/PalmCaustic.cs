using UnityEngine;

namespace HandFleet
{
    // "Sunlight through the shield film lands on your own palm as a small rainbow" (album T2, the Hand Fleet signature):
    // while the ship carries at least one film layer and the palm faces the sun, a crisp rainbow caustic sits on the palm
    // on the side away from the sun, where the sun's ray through the ship meets it (pulled in to stay on the palm). Stretched as the sun gets lower across the palm; brighter with more
    // layers; half as bright with FLASHES: REDUCED. Hidden when the hands are hidden in flight.
    public sealed class PalmCaustic : System.IDisposable
    {
        readonly Transform view; readonly Renderer renderer; readonly Material material; readonly Texture2D texture;
        readonly MaterialPropertyBlock block = new();
        public const float Size = .03f, Lift = .002f, MaxOffset = .035f;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity"), ColorId = Shader.PropertyToID("_Color"), RimId = Shader.PropertyToID("_Rim");
        public bool Shown => view && view.gameObject.activeSelf;

        public PalmCaustic(Transform arena)
        {
            texture = CausticTexture();
            material = new Material(KestrelVfx.GlowShader) { name = "Palm caustic (runtime)", mainTexture = texture };
            material.SetFloat(RimId, 0); material.SetColor(ColorId, Color.white);
            view = FleetGeometry.Shape(arena, "Palm caustic", PrimitiveType.Quad, Vector3.zero, Vector3.one * Size, material);
            renderer = view.GetComponent<Renderer>(); view.gameObject.SetActive(false);
        }

        // sun: direction toward the sun in run (arena) space.
        public void Present(HandFleetRun run, FleetHand hand, Vector3 sun, bool flying, bool handsHidden, bool reduced)
        {
            bool show = flying && !handsHidden && hand.Valid && run.Shields > 0 && hand.Normal.sqrMagnitude > .25f;
            var normal = show ? hand.Normal.normalized : Vector3.up; float facing = Vector3.Dot(sun.normalized, normal);
            show &= facing > .15f;
            Vector3 at = Vector3.zero;
            if (show)
            {
                // Follow the sun's ray back from the ship's core to the palm plane.
                var palm = hand.Palm.position; var ship = run.Motor.Position; var down = -sun.normalized;
                float t = Vector3.Dot(palm - ship, normal) / Vector3.Dot(down, normal);
                // With the sun low the true spot would fall off the palm, so it is pulled in to stay on it.
                var offset = Vector3.ProjectOnPlane(ship + down * t - palm, normal);
                at = palm + Vector3.ClampMagnitude(offset, MaxOffset);
                show &= t > 0;
            }
            if (view.gameObject.activeSelf != show) view.gameObject.SetActive(show);
            if (!show) return;
            var along = Vector3.ProjectOnPlane(-sun, normal); if (along.sqrMagnitude < 1e-6f) along = Vector3.ProjectOnPlane(Vector3.forward, normal);
            view.localPosition = at + normal * Lift;
            // The quad's visible side faces away from the palm; its local Y runs along the sun's direction across the palm.
            view.localRotation = Quaternion.LookRotation(-normal, along.normalized);
            view.localScale = new Vector3(Size, Size / Mathf.Max(.35f, facing), 1);
            float layers = Mathf.Lerp(.6f, 1, (run.Shields - 1) / 2f);
            block.Clear(); block.SetFloat(IntensityId, layers * Mathf.SmoothStep(0, 1, (facing - .15f) / .3f) * (reduced ? .5f : 1.1f)); renderer.SetPropertyBlock(block);
        }

        // A sharp white core with spectral fringes, like light focused through a soap film.
        static Texture2D CausticTexture()
        {
            const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Palm caustic", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n * 2 - 1, v = (y + .5f) / n * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Exp(-d * d / .02f), band = Mathf.Exp(-Mathf.Pow((d - .55f) / .22f, 2)) * (d < 1 ? 1 : 0);
                    var spectrum = Color.HSVToRGB(Mathf.Repeat(.85f - d * 1.1f, 1), .75f, 1);
                    var c = Color.white * core * 1.6f + spectrum * band * .9f; c.a = Mathf.Clamp01(core + band);
                    t.SetPixel(x, y, c);
                }
            t.Apply(false, true); return t;
        }

        public void Dispose() { if (material) Object.Destroy(material); if (texture) Object.Destroy(texture); }
    }
}
