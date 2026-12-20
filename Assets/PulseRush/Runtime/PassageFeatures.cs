using UnityEngine;

namespace PulseRush
{
    // Inner obstacles use the same sampled contours for drawing, clearance and swept collision.
    // Outer walls remain in PassageWalls, so neither branch is an outside bypass.
    public sealed class PassageFeatures : MonoBehaviour
    {
        const int Samples = 65, Shapes = 4, Strips = Shapes * 3 + 1;
        readonly Vector3[] vertices = new Vector3[Strips * Samples * 2];
        readonly Color32[] colors = new Color32[Strips * Samples * 2];
        readonly float[,] lower = new float[Shapes, Samples], upper = new float[Shapes, Samples];
        readonly float[,] oldLower = new float[Shapes, Samples], oldUpper = new float[Shapes, Samples];
        readonly float[] centers = new float[Shapes], previousCenters = new float[Shapes], widths = new float[Shapes];
        PatternPlan plan;
        Mesh mesh;
        Material material;
        int count;
        RoadMesh roadMesh; bool artDirty;
        int selectedRoute; float routeAt;
        public int SelectedRoute => selectedRoute;
        public float GateCenter(float seconds) => selectedRoute * 1.45f * Mathf.SmoothStep(0,1,(seconds-routeAt)/RouteRules.ActuatorSeconds);
        public void SelectRoute(int side, float seconds) { if(plan.Kind == BarrierKind.RouteSwitch && selectedRoute==0) { selectedRoute=side;routeAt=seconds; } }
        bool frontLive;
        float frontOffset, worldX, elapsed, previousElapsed;
        public bool FrontLive => frontLive;
        public float FeatureWorldX => worldX + centers[0];
        public static bool Supports(BarrierKind kind) => kind == BarrierKind.EnergyIsland ||
            kind == BarrierKind.RouteSwitch || kind == BarrierKind.EnergyFront || kind == BarrierKind.CrimsonComet || kind == BarrierKind.SplitRoute || kind == BarrierKind.DoubleLock;

        public void Prepare()
        {
            if (mesh) return;
            var filter = gameObject.AddComponent<MeshFilter>();
            var renderer = gameObject.AddComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("PulseRibbon")) { renderQueue = 3000 };
            renderer.sharedMaterial = material;
            renderer.enabled=false; roadMesh=new RoadMesh(transform,"Machined gates, concrete islands and road dividers");
            renderer.sortingOrder = 1;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh = new Mesh { name = "Passage islands, front and comet" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var indices = new int[Strips * (Samples - 1) * 6];
            int at = 0;
            for (int strip = 0; strip < Strips; strip++)
                for (int i = 0; i < Samples - 1; i++)
                {
                    int v = strip * Samples * 2 + i * 2;
                    indices[at++] = v; indices[at++] = v + 1; indices[at++] = v + 2;
                    indices[at++] = v + 2; indices[at++] = v + 1; indices[at++] = v + 3;
                }
            mesh.triangles = indices;
            filter.sharedMesh = mesh;
        }

        public void Configure(PatternPlan value, float seconds, float playerX, float speed, float right = float.NaN)
        {
            plan = value; selectedRoute=0; routeAt=seconds;
            // Final visible contours and collision exist before entering the viewport. No late opening.
            frontLive = value.Kind == BarrierKind.EnergyFront;
            frontOffset = value.Length * .60f;
            count = value.Kind == BarrierKind.DoubleLock ? 4 : value.Kind == BarrierKind.EnergyFront || value.Kind == BarrierKind.RouteSwitch ||
                value.Kind == BarrierKind.EnergyIsland && value.MotionPhase >= Mathf.PI ? 2 : 1;
            gameObject.SetActive(Supports(value.Kind));
            if (!gameObject.activeSelf) return;
            Prepare();
            Evaluate(seconds, value.Origin);
            CopyPrevious();
        }

        public void UpdateProfile(float seconds, float x)
        {
            if (!gameObject.activeSelf) return;
            CopyPrevious();
            Evaluate(seconds, x);
        }

        void CopyPrevious()
        {
            previousElapsed = elapsed;
            System.Array.Copy(lower, oldLower, lower.Length);
            System.Array.Copy(upper, oldUpper, upper.Length);
            System.Array.Copy(centers, previousCenters, Shapes);
        }

        void Evaluate(float seconds, float x)
        {
            worldX = x;
            elapsed = Mathf.Max(0, seconds - plan.StartSeconds);
            for (int shape = 0; shape < Shapes; shape++)
            {
                bool visible = shape < count;
                centers[shape] = plan.Kind == BarrierKind.RouteSwitch ? plan.Length*RouteRules.Gate : plan.Kind == BarrierKind.EnergyFront ? frontOffset :
                    plan.Kind == BarrierKind.DoubleLock ? plan.Length * (shape < 2 ? .34f : .62f) :
                    plan.Kind == BarrierKind.SplitRoute ? plan.Length * .5f :
                    plan.Kind == BarrierKind.CrimsonComet ? CometX(elapsed) :
                    plan.Length * (count == 1 ? .52f : shape == 0 ? .40f : .66f);
                widths[shape] = plan.Kind == BarrierKind.RouteSwitch ? .70f : plan.Kind == BarrierKind.EnergyFront ? .68f :
                    plan.Kind == BarrierKind.DoubleLock ? .55f :
                    plan.Kind == BarrierKind.SplitRoute ? plan.Length * .33f :
                    plan.Kind == BarrierKind.CrimsonComet ? .38f : plan.Length * (count == 1 ? .16f : .085f);
                for (int i = 0; i < Samples; i++)
                {
                    float q = i * 2f / (Samples - 1) - 1;
                    float offset = centers[shape] + q * widths[shape];
                    float low = 0, high = 0;
                    bool drawn = visible;
                    if (visible && (plan.Kind == BarrierKind.EnergyFront || plan.Kind == BarrierKind.DoubleLock || plan.Kind == BarrierKind.RouteSwitch))
                    {
                        float gapCenter = plan.Kind == BarrierKind.RouteSwitch ? GateCenter(seconds) : plan.Kind == BarrierKind.DoubleLock ? plan.Side * plan.CorridorBend * (shape < 2 ? 1 : -1) : plan.Side * .9f;
                        bool bottom = shape % 2 == 0;
                        float bow = Mathf.Pow(Mathf.Abs(q), 6);
                        float gateGap = plan.Kind == BarrierKind.RouteSwitch ? (selectedRoute == 0 ? 1.9f : selectedRoute == (int)plan.Side ? 1.55f : 1.85f) : plan.TightHalfGap;
                        low = bottom ? -CorridorGeometry.OuterY :
                            Mathf.Lerp(gapCenter + gateGap, CorridorGeometry.OuterY, bow);
                        high = bottom ? Mathf.Lerp(gapCenter - gateGap, -CorridorGeometry.OuterY, bow) :
                            CorridorGeometry.OuterY;
                        CorridorGeometry.Sample(plan, offset, seconds, out float wallLow, out float wallHigh);
                        low = Mathf.Clamp(low, wallLow, wallHigh);
                        high = Mathf.Clamp(high, wallLow, wallHigh);
                        drawn = high - low > .001f;
                    }
                    else if (visible && plan.Kind == BarrierKind.SplitRoute)
                    {
                        float taper = Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - Mathf.Abs(q)) / .24f));
                        low = (plan.Side * .35f - .42f) * taper;
                        high = (plan.Side * .35f + .42f) * taper;
                    }
                    else if (visible)
                    {
                        float y = plan.Kind == BarrierKind.CrimsonComet ? CometY(elapsed) : 0;
                        float height = plan.Kind == BarrierKind.CrimsonComet ? .43f : count == 1 ? .77f : .65f;
                        float bulge = Mathf.Pow(Mathf.Max(0,1-Mathf.Pow(Mathf.Abs(q),6)),1f/6)*height;
                        low = y - bulge;
                        high = y + bulge;
                    }
                    lower[shape, i] = low;
                    upper[shape, i] = high;
                    int strip = shape * 3;
                    Pair(strip, i, offset, low, high);
                    Pair(strip + 1, i, offset, low - .045f, low);
                    Pair(strip + 2, i, offset, high, high + .045f);
                    Color32 fill = PulseArt.Wall;
                    Color32 edge = PulseArt.Danger;
                    if (!drawn) fill.a = edge.a = 0;
                    Paint(strip, i, fill); Paint(strip + 1, i, edge); Paint(strip + 2, i, edge);
                }
            }
            artDirty=true;
            RebuildEdges();
            DrawCometTail();
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(new Vector3(plan.Length * .5f, 0), new Vector3(plan.Length + 3, 15, 1));
        }

        float CometX(float age) => plan.Length * .55f - Mathf.Min(plan.Length * .12f, age * .45f);
        float CometY(float age) => plan.Side * (.95f + .45f * Mathf.Sin(age * .38f + plan.MotionPhase));

        void RebuildEdges()
        {
            // Vertical strips otherwise become subpixel dots along the steep sides of a gate.
            for (int shape = 0; shape < count; shape++)
                for (int i = 0; i < Samples; i++)
                {
                    int a = Mathf.Max(0, i - 1), b = Mathf.Min(Samples - 1, i + 1);
                    float dx = (b - a) * widths[shape] * 2 / (Samples - 1);
                    float lowSlope = (lower[shape, b] - lower[shape, a]) / dx;
                    float highSlope = (upper[shape, b] - upper[shape, a]) / dx;
                    float lowRim = Mathf.Min(.32f, .045f * Mathf.Sqrt(1 + lowSlope * lowSlope));
                    float highRim = Mathf.Min(.32f, .045f * Mathf.Sqrt(1 + highSlope * highSlope));
                    float x = centers[shape] + (i * 2f / (Samples - 1) - 1) * widths[shape];
                    Pair(shape * 3 + 1, i, x, lower[shape, i] - lowRim, lower[shape, i]);
                    Pair(shape * 3 + 2, i, x, upper[shape, i], upper[shape, i] + highRim);
                }
        }

        void DrawCometTail()
        {
            for (int i = 0; i < Samples; i++)
            {
                float t = i / (float)(Samples - 1), age = Mathf.Max(0, elapsed - t * .8f);
                float x = centers[0] + t * 1.25f;
                float y = CometY(age);
                float radius = .075f * (1 - t);
                Pair(Strips - 1, i, x, y - radius, y + radius);
                Color32 color = PulseArt.Danger;
                color.a = plan.Kind == BarrierKind.CrimsonComet ? (byte)(38 * (1 - t)) : (byte)0;
                Paint(Strips - 1, i, color);
            }
        }

        void Pair(int strip, int sample, float x, float low, float high)
        {
            int at = (strip * Samples + sample) * 2;
            vertices[at] = new Vector3(x, low);
            vertices[at + 1] = new Vector3(x, high);
        }

        void Paint(int strip, int sample, Color32 color)
        {
            int at = (strip * Samples + sample) * 2;
            colors[at] = colors[at + 1] = color;
        }

        float Boundary(int shape, float offset, float t, float[,] old, float[,] current)
        {
            float index = Mathf.Clamp01((offset / widths[shape] + 1) * .5f) * (Samples - 1);
            int i = Mathf.Min(Samples - 2, Mathf.FloorToInt(index));
            return Mathf.Lerp(Mathf.Lerp(old[shape, i], current[shape, i], t),
                Mathf.Lerp(old[shape, i + 1], current[shape, i + 1], t), index - i);
        }

        float Margin(int shape, float x, float y, float t)
        {
            float center = Mathf.Lerp(previousCenters[shape], centers[shape], t);
            float from = Mathf.Max(-widths[shape], x - center - PlayerController.HalfWidth);
            float to = Mathf.Min(widths[shape], x - center + PlayerController.HalfWidth);
            if (from > to) return float.PositiveInfinity;
            int first = Mathf.Clamp(Mathf.FloorToInt((from / widths[shape] + 1) * .5f * (Samples - 1)), 0, Samples - 2);
            int last = Mathf.Clamp(Mathf.FloorToInt((to / widths[shape] + 1) * .5f * (Samples - 1)), 0, Samples - 2);
            float margin = float.PositiveInfinity;
            for (int i = first; i <= last; i++)
            {
                float x0 = center + (i * 2f / (Samples - 1) - 1) * widths[shape];
                float x1 = center + ((i + 1) * 2f / (Samples - 1) - 1) * widths[shape];
                margin = Mathf.Min(margin, PlayerBody.StripSeparation(x0,
                    Mathf.Lerp(oldLower[shape, i], lower[shape, i], t), Mathf.Lerp(oldUpper[shape, i], upper[shape, i], t), x1,
                    Mathf.Lerp(oldLower[shape, i + 1], lower[shape, i + 1], t), Mathf.Lerp(oldUpper[shape, i + 1], upper[shape, i + 1], t), x, y));
            }
            return margin;
        }

        public float Clearance(float x, float y)
        {
            if (!gameObject.activeSelf || plan.Kind == BarrierKind.EnergyFront && !frontLive) return float.PositiveInfinity;
            float margin = float.PositiveInfinity;
            for (int shape = 0; shape < count; shape++) margin = Mathf.Min(margin, Margin(shape, x - worldX, y, 1));
            return margin;
        }

        public bool Hit(Vector2 from, Vector2 to, float oldX, float x) => Sweep(from, to, oldX, x, out _);

        public bool Sweep(Vector2 from, Vector2 to, float oldX, float x, out float contact)
        {
            contact = 1;
            if (!gameObject.activeSelf) return false;
            from.x -= oldX;
            to.x -= x;
            float travel = Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y));
            travel = Mathf.Max(travel, Mathf.Abs(centers[0] - previousCenters[0]));
            int steps = Mathf.Clamp(Mathf.CeilToInt(travel / .035f), 1, 512);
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
            return false;
        }

        bool Blocked(Vector2 from, Vector2 to, float t)
        {
            Vector2 at = Vector2.Lerp(from, to, t);
            for (int shape = 0; shape < count; shape++) if (Margin(shape, at.x, at.y, t) <= 0) return true;
            return false;
        }

        public void FreezeAt(float t, float x)
        {
            if (!gameObject.activeSelf) return;
            worldX = x;
            elapsed = Mathf.Lerp(previousElapsed, elapsed, t);
            for (int shape = 0; shape < Shapes; shape++)
            {
                centers[shape] = Mathf.Lerp(previousCenters[shape], centers[shape], t);
                for (int i = 0; i < Samples; i++)
                {
                    lower[shape, i] = Mathf.Lerp(oldLower[shape, i], lower[shape, i], t);
                    upper[shape, i] = Mathf.Lerp(oldUpper[shape, i], upper[shape, i], t);
                    float q = i * 2f / (Samples - 1) - 1;
                    float offset = centers[shape] + q * widths[shape];
                    Pair(shape * 3, i, offset, lower[shape, i], upper[shape, i]);
                    Pair(shape * 3 + 1, i, offset, lower[shape, i] - .045f, lower[shape, i]);
                    Pair(shape * 3 + 2, i, offset, upper[shape, i], upper[shape, i] + .045f);
                }
            }
            artDirty=true;
            RebuildEdges();
            DrawCometTail();
            mesh.vertices = vertices;
        }

        void LateUpdate()
        {
            if(!artDirty || roadMesh==null) return;
            artDirty=false;roadMesh.Clear();
            for(int shape=0;shape<count;shape++)
            {
                Color c=plan.Kind==BarrierKind.EnergyIsland||plan.Kind==BarrierKind.SplitRoute||plan.Kind==BarrierKind.DoubleLock?RoadArt.Concrete:RoadArt.Steel;
                float height=plan.Kind==BarrierKind.CrimsonComet?.35f:.28f;
                for(int i=0;i<Samples-1;i++)
                {
                    float a=centers[shape]+(i*2f/(Samples-1)-1)*widths[shape];
                    float b=centers[shape]+((i+1)*2f/(Samples-1)-1)*widths[shape];
                    roadMesh.Profile(a,b,lower[shape,i],upper[shape,i],lower[shape,i+1],upper[shape,i+1],height,c);
                }
                for(int i=8;i<Samples-8;i+=12)
                {
                    float at=centers[shape]+(i*2f/(Samples-1)-1)*widths[shape];
                    if(upper[shape,i]-lower[shape,i]<.15f) continue;
                    float low=lower[shape,i]+.08f, high=upper[shape,i]-.08f;
                    roadMesh.Box(at,low,.13f,.10f,height+.025f,PulseArt.Danger*.8f);
                    roadMesh.Box(at,high,.13f,.10f,height+.025f,PulseArt.Danger*.8f);
                }
                if(plan.Kind==BarrierKind.CrimsonComet)
                {
                    roadMesh.Box(centers[shape],CometY(elapsed),.45f,.48f,height+.08f,RoadArt.Steel*.65f);
                    roadMesh.Box(centers[shape]-.22f,CometY(elapsed),.08f,.30f,height+.10f,PulseArt.Hot*.8f);
                }
            }
            roadMesh.Apply();
        }

        void OnDestroy()
        {
            roadMesh?.Dispose();
            if (Application.isPlaying) { Destroy(mesh); Destroy(material); }
            else { DestroyImmediate(mesh); DestroyImmediate(material); }
        }
    }
}
