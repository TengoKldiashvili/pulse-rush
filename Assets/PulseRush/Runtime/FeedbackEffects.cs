using UnityEngine;
using Unity.Profiling;

namespace PulseRush
{
    public sealed class FeedbackEffects : MonoBehaviour
    {
        static readonly ProfilerMarker EffectsMarker = new ProfilerMarker("PulseRush.Feedback");
        const int ParticleCount = 112;
        const int RingCount = 8;
        const int RingSegments = 28;
        const int Quads = ParticleCount + RingCount * RingSegments;
        struct Particle { public Vector2 position, velocity; public Color color; public float life, total, size, angle; }
        struct Ring { public Vector2 position; public Color color; public float life, total, radius; }
        readonly Particle[] particles = new Particle[ParticleCount];
        readonly Ring[] rings = new Ring[RingCount];
        readonly Vector3[] vertices = new Vector3[Quads * 4];
        readonly Color32[] colors = new Color32[Quads * 4];
        readonly System.Random random = new System.Random(711);
        Mesh mesh;
        Material material;
        int particleCursor, ringCursor;
        public bool Reduced { get; set; }

        public void Setup()
        {
            mesh = new Mesh { name = "Pooled feedback" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var indices = new int[Quads * 6];
            for (int i = 0; i < Quads; i++)
            {
                int v = i * 4, t = i * 6;
                indices[t] = v; indices[t + 1] = v + 1; indices[t + 2] = v + 2;
                indices[t + 3] = v + 2; indices[t + 4] = v + 1; indices[t + 5] = v + 3;
            }
            mesh.triangles = indices;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(60, 60, 1));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("PulseRibbon"));
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 9;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Collect(Vector2 at)
        {
            Burst(at, PulseArt.Cyan, 7, 1.5f, .34f);
            RingAt(at, PulseArt.Cyan, .38f, .35f);
        }
        public void Pulse(Vector2 at) { RingAt(at, PulseArt.Cyan, 2.0f, .42f); Burst(at, PulseArt.Cyan, 10, 2.4f, .22f); }
        public void DestroyBarrier(Vector2 at)
        {
            Burst(at, PulseArt.Danger, 18, 3.5f, .42f);
            RingAt(at, PulseArt.Danger, 1.1f, .32f);
        }
        public void Crash(Vector2 at) { Burst(at, PulseArt.Cyan, 26, 3.2f, .5f); RingAt(at, PulseArt.Cyan, .8f, .32f); }

        void Burst(Vector2 at, Color color, int count, float speed, float life)
        {
            if (Reduced) count = Mathf.Max(2, count / 3);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                float velocity = speed * Mathf.Lerp(.35f, 1, (float)random.NextDouble());
                particles[particleCursor] = new Particle {
                    position = at, velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * velocity,
                    color = color, life = life, total = life, size = Mathf.Lerp(.022f, .075f, (float)random.NextDouble()), angle = angle
                };
                particleCursor = (particleCursor + 1) % ParticleCount;
            }
        }

        void RingAt(Vector2 at, Color color, float radius, float life)
        {
            if (Reduced) radius *= .55f;
            rings[ringCursor] = new Ring { position = at, color = color, radius = radius, life = life, total = life };
            ringCursor = (ringCursor + 1) % RingCount;
        }

        public void Tick(float dt)
        {
            using var sample = EffectsMarker.Auto();
            for (int i = 0; i < ParticleCount; i++)
            {
                ref var particle = ref particles[i];
                particle.life = Mathf.Max(0, particle.life - dt);
                particle.position += particle.velocity * dt;
                particle.velocity *= Mathf.Max(0, 1 - 3 * dt);
                float alpha = particle.life / Mathf.Max(.001f, particle.total);
                Vector2 axis = new Vector2(Mathf.Cos(particle.angle), Mathf.Sin(particle.angle)) * particle.size;
                Quad(i * 4, particle.position - axis, particle.position + axis,
                    new Vector2(-axis.y, axis.x) * .55f, WithAlpha(particle.color, alpha));
            }
            for (int i = 0; i < RingCount; i++)
            {
                ref var ring = ref rings[i];
                ring.life = Mathf.Max(0, ring.life - dt);
                float t = ring.life / Mathf.Max(.001f, ring.total);
                float radius = ring.radius * (1 - t * t);
                Color color = WithAlpha(ring.color, t * .65f);
                for (int j = 0; j < RingSegments; j++)
                {
                    float a = j * 2 * Mathf.PI / RingSegments, b = (j + 1) * 2 * Mathf.PI / RingSegments;
                    Vector2 first = ring.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    Vector2 second = ring.position + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
                    Vector2 normal = new Vector2(Mathf.Cos((a + b) * .5f), Mathf.Sin((a + b) * .5f)) * .018f;
                    Quad((ParticleCount + i * RingSegments + j) * 4, first, second, normal, color);
                }
            }
            mesh.vertices = vertices;
            mesh.colors32 = colors;
        }

        static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
        void Quad(int at, Vector2 first, Vector2 second, Vector2 normal, Color color)
        {
            vertices[at] = first + normal; vertices[at + 1] = first - normal;
            vertices[at + 2] = second + normal; vertices[at + 3] = second - normal;
            colors[at] = colors[at + 1] = colors[at + 2] = colors[at + 3] = color;
        }

        void OnDestroy() { Destroy(mesh); Destroy(material); }
    }
}
