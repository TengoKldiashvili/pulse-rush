using UnityEngine;

namespace PulseRush
{
    public sealed class PassageWalls : MonoBehaviour
    {
        const int Count = CorridorGeometry.Samples;
        readonly Vector3[] vertices = new Vector3[Count * 8];
        readonly Color32[] colors = new Color32[Count * 8];
        readonly float[] lower = new float[Count], upper = new float[Count];
        readonly float[] oldLower = new float[Count], oldUpper = new float[Count];
        Mesh mesh;
        Material material;
        PatternPlan plan;
        float worldX;
        RoadSectionVisual road;

        public void Prepare()
        {
            if (mesh) return;
            var filter = GetComponent<MeshFilter>();
            if (!filter) filter = gameObject.AddComponent<MeshFilter>();
            var renderer = GetComponent<MeshRenderer>();
            if (!renderer) renderer = gameObject.AddComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("PulseRibbon"));
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            road = gameObject.AddComponent<RoadSectionVisual>();
            renderer.sortingOrder = 0;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh = new Mesh { name = "Closed passage and collision boundary" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var indices = new int[4 * (Count - 1) * 6];
            int at = 0;
            for (int strip = 0; strip < 4; strip++)
                for (int i = 0; i < Count - 1; i++)
                {
                    int v = strip * Count * 2 + i * 2;
                    indices[at++] = v; indices[at++] = v + 1; indices[at++] = v + 2;
                    indices[at++] = v + 2; indices[at++] = v + 1; indices[at++] = v + 3;
                }
            mesh.triangles = indices;
            for (int i = 0; i < colors.Length; i++) colors[i] = i < Count * 4 ? PulseArt.Wall : PulseArt.Danger;
            mesh.colors32 = colors;
            filter.sharedMesh = mesh;
        }

        public void Configure(PatternPlan value, float seconds)
        {
            Prepare();
            plan = value;
            road.Setup(value);
            Evaluate(seconds, value.Origin);
            CopyPrevious();
            gameObject.SetActive(true);
        }

        public void UpdateProfile(float seconds, float x)
        {
            CopyPrevious();
            Evaluate(seconds, x);
        }

        void CopyPrevious()
        {
            System.Array.Copy(lower, oldLower, Count);
            System.Array.Copy(upper, oldUpper, Count);
        }

        void Evaluate(float seconds, float x)
        {
            worldX = x;
            for (int i = 0; i < Count; i++)
            {
                float offset = plan.Length * i / (Count - 1);
                CorridorGeometry.Sample(plan, offset, seconds, out float low, out float high);
                lower[i] = low;
                upper[i] = high;
                Pair(i * 2, offset, upper[i], CorridorGeometry.OuterY);
                Pair(Count * 2 + i * 2, offset, -CorridorGeometry.OuterY, lower[i]);
                Pair(Count * 4 + i * 2, offset, upper[i], upper[i] + .06f);
                Pair(Count * 6 + i * 2, offset, lower[i] - .06f, lower[i]);
            }
            road.Draw(lower, upper);
            mesh.vertices = vertices;
            mesh.bounds = new Bounds(new Vector3(plan.Length * .5f, 0), new Vector3(plan.Length + 1, 15, 1));
        }

        void Pair(int at, float x, float low, float high)
        {
            vertices[at] = new Vector3(x, low);
            vertices[at + 1] = new Vector3(x, high);
        }

        float Boundary(float offset, float t, float[] previous, float[] current)
        {
            float index = Mathf.Clamp01(offset / plan.Length) * (Count - 1);
            int i = Mathf.Min(Count - 2, Mathf.FloorToInt(index));
            return Mathf.Lerp(Mathf.Lerp(previous[i], current[i], t),
                Mathf.Lerp(previous[i + 1], current[i + 1], t), index - i);
        }

        float Margin(float offset, float y, float halfWidth, float halfHeight, float t)
        {
            float first = Mathf.Max(0, offset - halfWidth), last = Mathf.Min(plan.Length, offset + halfWidth);
            if (first > last) return float.PositiveInfinity;
            float margin = PointMargin(first, offset, y, t);
            margin = Mathf.Min(margin, PointMargin(last, offset, y, t));
            float step = plan.Length / (Count - 1);
            int start = Mathf.CeilToInt(first / step), end = Mathf.FloorToInt(last / step);
            for (int i = start; i <= end; i++)
            {
                margin = Mathf.Min(margin, PointMargin(i * step, offset, y, t));
            }
            return margin;
        }

        float PointMargin(float at, float playerOffset, float y, float t)
        {
            float radius = PlayerBody.Radius(at - playerOffset);
            return Mathf.Min(y - radius - Boundary(at, t, oldLower, lower),
                Boundary(at, t, oldUpper, upper) - y - radius);
        }

        public float Clearance(float x, float y) => Margin(x - worldX, y, PlayerController.HalfWidth, PlayerController.HalfHeight, 1);

        public bool Hit(Vector2 from, Vector2 to, float oldX, float x) => Sweep(from, to, oldX, x, out _);

        public bool Sweep(Vector2 from, Vector2 to, float oldX, float x, out float contact)
        {
            from.x -= oldX;
            to.x -= x;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y)) / .035f), 1, 512);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                if (!Blocked(from, to, t)) continue;
                float low = Mathf.Max(0, (i - 1f) / steps), high = t;
                for (int refine = 0; refine < 8; refine++)
                {
                    float middle = (low + high) * .5f;
                    if (Blocked(from, to, middle)) high = middle; else low = middle;
                }
                contact = high;
                return true;
            }
            contact = 1;
            return false;
        }

        bool Blocked(Vector2 from, Vector2 to, float t)
        {
            Vector2 at = Vector2.Lerp(from, to, t);
            return Margin(at.x, at.y, PlayerController.HalfWidth, PlayerController.HalfHeight, t) <= 0;
        }

        public void FreezeAt(float t, float x)
        {
            worldX = x;
            for (int i = 0; i < Count; i++)
            {
                lower[i] = Mathf.Lerp(oldLower[i], lower[i], t);
                upper[i] = Mathf.Lerp(oldUpper[i], upper[i], t);
                float offset = plan.Length * i / (Count - 1);
                Pair(i * 2, offset, upper[i], CorridorGeometry.OuterY);
                Pair(Count * 2 + i * 2, offset, -CorridorGeometry.OuterY, lower[i]);
                Pair(Count * 4 + i * 2, offset, upper[i], upper[i] + .06f);
                Pair(Count * 6 + i * 2, offset, lower[i] - .06f, lower[i]);
            }
            road.Draw(lower, upper);
            mesh.vertices = vertices;
        }

        void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(mesh); Destroy(material); }
            else { DestroyImmediate(mesh); DestroyImmediate(material); }
        }
    }
}
