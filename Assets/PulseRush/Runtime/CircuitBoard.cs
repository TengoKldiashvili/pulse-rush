using System;
using System.Collections.Generic;
using UnityEngine;

namespace PulseRush
{
    // A stationary instrument, rather than scenery passing the camera. All motion is local to the finger/trace.
    public sealed class CircuitBoard : MonoBehaviour
    {
        public const float ContactRadius = .46f;
        readonly Vector2[] contacts = new Vector2[7];
        readonly List<Vector3> vertices = new List<Vector3>(4096);
        readonly List<Color> colors = new List<Color>(4096);
        readonly List<int> indices = new List<int>(8192);
        readonly TextMesh[] labels = new TextMesh[7];
        readonly int[] sweptNodes = new int[7];
        readonly float[] sweptTimes = new float[7];
        Mesh mesh;
        Material material;
        Camera camera2D;
        Action<CircuitEvent> report;
        public CircuitSession Session { get; private set; } = new CircuitSession();
        int pointer = -1, hovered = -1;
        Vector2 pointerWorld;
        bool hasPointer;
        bool geometryDirty = true;
        float rejectTime, contactFlash, radius;
        int rejected = -1;
        bool reduced;
        public bool Reduced { get => reduced; set { reduced = value; geometryDirty = true; } }
        public Vector2 Contact(int index) => contacts[index];

        public void Setup(Camera camera, Action<CircuitEvent> onEvent)
        {
            camera2D = camera; report = onEvent;
            mesh = new Mesh { name = "Fixed circuit geometry" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("PulseRibbon"));
            renderer.sharedMaterial = material; renderer.sortingOrder = 4;
            var font = Resources.Load<Font>("BarlowCondensed-Bold");
            for (int i = 0; i < 7; i++)
            {
                var go = new GameObject("Contact " + Letter(i)); go.transform.SetParent(transform, false);
                var label = go.AddComponent<TextMesh>();
                label.font = font; label.fontSize = 64; label.characterSize = .085f;
                label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
                label.text = Letter(i); label.color = PulseArt.Hot;
                var textRenderer = go.GetComponent<MeshRenderer>();
                textRenderer.sharedMaterial = font.material; textRenderer.sortingOrder = 6;
                labels[i] = label;
            }
            Layout(3.375f);
        }

        public static string Letter(int node) => node == 6 ? "0" : ((char)('A' + node)).ToString();

        public void Layout(float halfWidth, Rect safePixels = default)
        {
            CancelInput();
            radius = Mathf.Min(2.30f, (halfWidth - .65f) / .8660254f);
            float center = .18f;
            if (safePixels.height > 0)
            {
                float scale = UIManager.SafeScale(safePixels);
                float low = -6 + 12 * (safePixels.yMin + 211 * scale) / Screen.height;
                float high = -6 + 12 * (safePixels.yMax - 207 * scale) / Screen.height;
                center = (low + high) * .5f;
                radius = Mathf.Min(radius, (high - low) * .5f - .49f);
            }
            radius = Mathf.Max(1.35f, radius);
            for (int i = 0; i < 6; i++)
            {
                float angle = (90 - i * 60) * Mathf.Deg2Rad;
                contacts[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius + new Vector2(0, center);
            }
            contacts[6] = new Vector2(0, center);
            for (int i = 0; i < 7; i++) if (labels[i]) labels[i].transform.localPosition = contacts[i];
            geometryDirty = true;
        }

        public void Begin(int seed, bool tutorial) { CancelInput(); Session.Begin(seed, tutorial); Paint(true); }
        public void CancelInput() { pointer = hovered = -1; hasPointer = false; geometryDirty = true; }
        public void Tick(float dt)
        {
            if (rejectTime > 0 || contactFlash > 0) geometryDirty = true;
            rejectTime = Mathf.Max(0, rejectTime - dt); contactFlash = Mathf.Max(0, contactFlash - dt);
            var result = Session.Tick(dt);
            if (result != CircuitEvent.None)
            {
                geometryDirty = true;
                if (result == CircuitEvent.Overload || result == CircuitEvent.Failed) CancelInput();
                report(result);
            }
        }

        public CircuitEvent SelectContact(int node)
        {
            var result = Session.Select(node);
            geometryDirty = true;
            if (result == CircuitEvent.Rejected) { rejected = node; rejectTime = .22f; }
            else if (result == CircuitEvent.Moved || result == CircuitEvent.Delivered) contactFlash = .16f;
            if (result != CircuitEvent.None) report(result);
            Paint();
            return result;
        }

        public void ReadInput(RectTransform pauseControl)
        {
            if (Session.Dead) { CancelInput(); return; }
            if (Session.Settling > 0)
            {
                // Keep a held finger anchored while a delivered circuit settles; experts can continue their glide.
                if (Input.touchCount > 0)
                {
                    for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).fingerId == pointer)
                    {
                        var touch = Input.GetTouch(i);
                        pointerWorld = World(touch.position);
                        if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) CancelInput();
                    }
                }
                else if (pointer == -2 && Input.GetMouseButton(0)) pointerWorld = World(Input.mousePosition);
                else CancelInput();
                return;
            }
            if (Input.touchCount > 0)
            {
                bool found = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began && pointer == -1 && !Over(pauseControl, touch.position))
                        BeginPointer(touch.fingerId, touch.position);
                    if (touch.fingerId != pointer) continue;
                    found = true;
                    if (touch.phase != TouchPhase.Canceled) MovePointer(touch.position);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) CancelInput();
                }
                if (!found) CancelInput();
                return;
            }
#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetMouseButtonDown(0) && !Over(pauseControl, Input.mousePosition)) BeginPointer(-2, Input.mousePosition);
            if (pointer == -2 && Input.GetMouseButton(0)) MovePointer(Input.mousePosition);
            if (Input.GetMouseButtonUp(0)) { if (pointer == -2) MovePointer(Input.mousePosition); CancelInput(); }
            if (pointer == -2 && !Input.GetMouseButton(0)) CancelInput();
            if (pointer >= 0) CancelInput();
            Vector2 direction = Input.GetKeyDown(KeyCode.UpArrow) ? Vector2.up : Input.GetKeyDown(KeyCode.DownArrow) ? Vector2.down :
                Input.GetKeyDown(KeyCode.LeftArrow) ? Vector2.left : Input.GetKeyDown(KeyCode.RightArrow) ? Vector2.right : Vector2.zero;
            if (direction != Vector2.zero)
            {
                float best = .35f; int selected = -1;
                for (int i = 0; i < 7; i++)
                {
                    if (!Session.Contract.Allows(Session.Head, i)) continue;
                    float dot = Vector2.Dot((contacts[i] - contacts[Session.Head]).normalized, direction);
                    if (dot > best) { best = dot; selected = i; }
                }
                if (selected >= 0) SelectContact(selected);
            }
#else
            if (pointer != -1) CancelInput();
#endif
        }

        static bool Over(RectTransform control, Vector2 point) => control && control.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(control, point, null);
        Vector2 World(Vector2 screen) => camera2D.ScreenToWorldPoint(screen);
        public void BeginPointer(int id, Vector2 screen)
        {
            pointer = id; hovered = -1; pointerWorld = World(screen); hasPointer = true;
            geometryDirty = true;
            TouchAt(pointerWorld);
        }

        public void MovePointer(Vector2 screen)
        {
            if (pointer == -1) return;
            Vector2 next = World(screen);
            int count = 0;
            // Exact segment/disc intersections in travel order, including a fast one-frame swipe.
            for (int node = 0; node < 7; node++)
            {
                if (!Entry(pointerWorld, next, contacts[node], out float time)) continue;
                int at = count++;
                while (at > 0 && sweptTimes[at - 1] > time)
                { sweptTimes[at] = sweptTimes[at - 1]; sweptNodes[at] = sweptNodes[at - 1]; at--; }
                sweptTimes[at] = time; sweptNodes[at] = node;
            }
            for (int i = 0; i < count; i++)
            {
                int hit = sweptNodes[i];
                if (hit != hovered) { hovered = hit; SelectContact(hit); }
                if (Session.Settling > 0) break;
            }
            hovered = HitContact(next);
            pointerWorld = next;
            geometryDirty = true;
        }

        static bool Entry(Vector2 start, Vector2 end, Vector2 center, out float time)
        {
            Vector2 delta = end - start, offset = start - center;
            float c = offset.sqrMagnitude - ContactRadius * ContactRadius;
            time = 0;
            if (c <= 0) return true;
            float a = delta.sqrMagnitude;
            if (a < .000001f) return false;
            float b = Vector2.Dot(offset, delta), discriminant = b * b - a * c;
            if (discriminant < 0) return false;
            time = (-b - Mathf.Sqrt(discriminant)) / a;
            return time >= 0 && time <= 1;
        }

        int HitContact(Vector2 position)
        {
            for (int i = 0; i < 7; i++) if ((contacts[i] - position).sqrMagnitude <= ContactRadius * ContactRadius) return i;
            return -1;
        }

        void TouchAt(Vector2 position)
        {
            int hit = HitContact(position);
            if (hit != hovered)
            {
                hovered = hit;
                if (hit >= 0) SelectContact(hit);
            }
        }

        public void Paint(bool force = false)
        {
            if ((!geometryDirty && !force) || Session.Contract == null || !mesh) return;
            geometryDirty = false;
            vertices.Clear(); colors.Clear(); indices.Clear();
            var c = Session.Contract;
            Color wire = Color.Lerp(PulseArt.Wall, PulseArt.Hot, .22f);
            Color dim = Color.Lerp(PulseArt.Ink, PulseArt.Wall, .8f);
            // Fixed outer registration marks provide a stable visual reference, even between circuits.
            for (int i = 0; i < 6; i++)
            {
                Vector2 a = contacts[i], b = contacts[(i + 1) % 6];
                Vector2 outside = ((a + b) * .5f - contacts[6]).normalized * .58f;
                Line(a + outside, b + outside, .012f, dim);
            }
            for (int a = 0; a < 7; a++) for (int b = a + 1; b < 7; b++)
            {
                if (!CircuitRules.Neighbors(a, b)) continue;
                bool ab = c.Allows(a, b), ba = c.Allows(b, a);
                Vector2 d = (contacts[b] - contacts[a]).normalized;
                Vector2 begin = contacts[a] + d * .38f, end = contacts[b] - d * .38f;
                if (!ab && !ba)
                {
                    Vector2 mid = (begin + end) * .5f;
                    Line(begin, mid - d * .14f, .012f, dim); Line(mid + d * .14f, end, .012f, dim);
                    Line(mid + new Vector2(-.07f, -.07f), mid + new Vector2(.07f, .07f), .024f, PulseArt.Danger);
                    Line(mid + new Vector2(-.07f, .07f), mid + new Vector2(.07f, -.07f), .024f, PulseArt.Danger);
                }
                else
                {
                    Line(begin, end, .018f, wire);
                    if (ab != ba)
                    {
                        bool used = false;
                        for (int step = 1; step < Session.PathCount; step++)
                            if ((Session.PathNode(step - 1) == a && Session.PathNode(step) == b) ||
                                (Session.PathNode(step - 1) == b && Session.PathNode(step) == a)) { used = true; break; }
                        Arrow((begin + end) * .5f, ab ? d : -d, used ? PulseArt.Cyan : PulseArt.Hot);
                    }
                }
            }
            for (int i = 1; i < Session.PathCount; i++) Lightning(contacts[Session.PathNode(i - 1)], contacts[Session.PathNode(i)]);
            if (hasPointer && Session.Settling <= 0)
            {
                Vector2 origin = contacts[Session.Head];
                Vector2 delta = Vector2.ClampMagnitude(pointerWorld - origin, .82f);
                if (delta.magnitude > .38f) Lightning(origin, origin + delta);
            }
            for (int i = 0; i < 7; i++)
            {
                Vector2 at = contacts[i];
                bool head = i == Session.Head;
                bool goal = i == c.Goal;
                bool nextRelay = Session.RelayProgress < c.RelayCount && i == c.Relay(Session.RelayProgress);
                Color color = head || goal ? PulseArt.Cyan : nextRelay ? PulseArt.Hot : wire;
                if (i == rejected && rejectTime > 0) color = PulseArt.Danger;
                Disc(at, .33f, PulseArt.Ink);
                Ring(at, .32f, .025f, color);
                if (head)
                {
                    Ring(at, .39f, .018f, PulseArt.Cyan);
                    if (contactFlash > 0 && !Reduced) Ring(at, .44f, .015f, new Color(0, .75f, 1, contactFlash));
                }
                if (goal) Diamond(at, .49f, .026f, color);
                for (int phase = 0; phase < c.RelayCount; phase++) if (i == c.Relay(phase))
                {
                    Color stepColor = phase < Session.RelayProgress ? PulseArt.Cyan : PulseArt.Hot;
                    for (int tick = 0; tick <= phase; tick++)
                        Line(at + new Vector2(-.06f + tick * .12f, .43f), at + new Vector2(-.06f + tick * .12f, .53f), .035f, stepColor);
                }
                labels[i].color = head ? PulseArt.Cyan : PulseArt.Hot;
            }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
        }

        void Lightning(Vector2 a, Vector2 b)
        {
            Vector2 direction = b - a, normal = new Vector2(-direction.y, direction.x).normalized;
            Vector2 previous = a;
            const int segments = 12;
            for (int i = 1; i <= segments; i++)
            {
                float jag = i == segments ? 0 : (i % 2 == 0 ? -.035f : .035f);
                Vector2 next = Vector2.Lerp(a, b, i / (float)segments) + normal * jag;
                Line(previous, next, .085f, new Color(0, .75f, 1, .08f));
                Line(previous, next, .024f, PulseArt.Cyan); previous = next;
            }
            Arrow(b - direction.normalized * .48f, direction.normalized, PulseArt.Cyan);
        }

        void Arrow(Vector2 at, Vector2 direction, Color color)
        {
            Vector2 side = new Vector2(-direction.y, direction.x);
            Line(at - direction * .10f + side * .08f, at + direction * .04f, .022f, color);
            Line(at - direction * .10f - side * .08f, at + direction * .04f, .022f, color);
        }
        void Diamond(Vector2 center, float r, float width, Color color)
        {
            Line(center + Vector2.up * r, center + Vector2.right * r, width, color);
            Line(center + Vector2.right * r, center + Vector2.down * r, width, color);
            Line(center + Vector2.down * r, center + Vector2.left * r, width, color);
            Line(center + Vector2.left * r, center + Vector2.up * r, width, color);
        }
        void Ring(Vector2 center, float r, float width, Color color)
        {
            const int count = 40;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count, b = (i + 1) * Mathf.PI * 2 / count;
                Line(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, width, color);
            }
        }
        void Disc(Vector2 center, float r, Color color)
        {
            const int count = 32;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count, b = (i + 1) * Mathf.PI * 2 / count;
                Triangle(center, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r, color);
            }
        }
        void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 n = new Vector2(-(b - a).y, (b - a).x).normalized * width * .5f;
            Triangle(a - n, a + n, b + n, color); Triangle(a - n, b + n, b - n, color);
        }
        void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            int index = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            colors.Add(color); colors.Add(color); colors.Add(color);
            indices.Add(index); indices.Add(index + 1); indices.Add(index + 2);
        }
        void OnDestroy() { if (mesh) Destroy(mesh); if (material) Destroy(material); }
    }
}
