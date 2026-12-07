using UnityEngine;

namespace HandFleet
{
    // A pickup's symbol instead of words: a shield crest with a plus (a shield layer), a starburst (damage), two chevrons
    // pointing up (fire rate). Drawn with up to four view-aligned strokes in the pickup's own colour; the caller faces it at
    // the player. Kind 0 draws nothing.
    public sealed class PickupIcon
    {
        public const int None = 0, Shield = 1, Damage = 2, Rate = 3;
        public readonly Transform Root;
        readonly LineRenderer[] strokes = new LineRenderer[4];
        int kind = -1;

        public PickupIcon(Transform parent, string name, float width, Material initial)
        {
            Root = FleetGeometry.Root(parent, name);
            for (int i = 0; i < strokes.Length; i++)
            {
                var line = FleetGeometry.Line(Root, "Stroke " + i, initial, width, 2);
                line.alignment = LineAlignment.View; line.numCapVertices = 2; line.numCornerVertices = 2; line.receiveShadows = false;
                line.gameObject.SetActive(false); strokes[i] = line;
            }
        }

        public int Kind => kind;

        // Shapes are drawn in a 1 x 1 box (radius 0.5) and scaled by 'size' metres.
        public void Set(int newKind, Material material, float size)
        {
            Root.localScale = Vector3.one * size;
            if (newKind == kind) return;
            kind = newKind;
            foreach (var s in strokes) { s.gameObject.SetActive(false); if (material) s.sharedMaterial = material; }
            switch (kind)
            {
                case Shield:
                    Stroke(0, true, new Vector2(-.36f, .42f), new Vector2(.36f, .42f), new Vector2(.36f, .02f), new Vector2(.22f, -.26f), new Vector2(0, -.46f), new Vector2(-.22f, -.26f), new Vector2(-.36f, .02f));
                    Stroke(1, false, new Vector2(-.17f, .04f), new Vector2(.17f, .04f));
                    Stroke(2, false, new Vector2(0, -.13f), new Vector2(0, .21f));
                    break;
                case Damage:
                    var burst = new Vector2[16];
                    for (int i = 0; i < burst.Length; i++) { float a = Mathf.PI / 2 + i * Mathf.PI * 2 / burst.Length, r = i % 2 == 0 ? .48f : .2f; burst[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
                    Stroke(0, true, burst);
                    break;
                case Rate:
                    Stroke(0, false, new Vector2(-.34f, .02f), new Vector2(0, .36f), new Vector2(.34f, .02f));
                    Stroke(1, false, new Vector2(-.34f, -.32f), new Vector2(0, .02f), new Vector2(.34f, -.32f));
                    break;
            }
        }

        public void Tint(Color colour) { foreach (var s in strokes) if (s.gameObject.activeSelf) s.startColor = s.endColor = colour; }

        public void Face(Vector3 position, Vector3 head)
        {
            Root.localPosition = position; var from = position - head;
            if (from.sqrMagnitude > 1e-6f) Root.localRotation = Quaternion.LookRotation(from, Vector3.up);
        }

        void Stroke(int index, bool loop, params Vector2[] points)
        {
            var line = strokes[index]; line.loop = loop; line.positionCount = points.Length;
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i]);
            line.gameObject.SetActive(true);
        }
    }
}
