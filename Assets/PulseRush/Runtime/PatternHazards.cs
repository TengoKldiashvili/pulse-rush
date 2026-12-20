using UnityEngine;

namespace PulseRush
{
    sealed class PatternHazards
    {
        const int Pairs = 6;
        const float HalfWidth = .24f;
        const float HalfHeight = .54f;
        readonly Transform corridor;
        readonly SpriteRenderer[] pieces = new SpriteRenderer[Pairs * 2];
        readonly float[] centers = new float[Pairs];
        readonly Transform escort;
        PatternPlan plan;
        float escortY, previousEscortY;
        bool curved, escorted;

        public PatternHazards(Transform parent)
        {
            corridor = PulseArt.Child(parent, "Energy corridor");
            for (int i = 0; i < pieces.Length; i++)
                pieces[i] = PulseArt.Tile(corridor, new Color32(255, 129, 67, 255), 2, "Segment " + i);
            escort = PulseArt.Child(parent, "Escort block");
            var edge = PulseArt.Tile(escort, new Color32(255, 126, 71, 255), 2, "Edge");
            var inner = PulseArt.Tile(escort, new Color32(55, 32, 28, 255), 3, "Inset");
            PulseArt.Box(edge, 0, 0, .68f, .68f);
            PulseArt.Box(inner, 0, 0, .47f, .47f);
        }

        public void Reset(PatternPlan value, float seconds)
        {
            plan = value;
            curved = plan.Kind == BarrierKind.Corridor;
            escorted = plan.Definition.escortBlock;
            corridor.gameObject.SetActive(curved);
            escort.gameObject.SetActive(escorted);
            if (curved)
            {
                for (int i = 0; i < Pairs; i++)
                {
                    float x = i * PatternPlanner.CorridorLength / (Pairs - 1);
                    centers[i] = plan.SafeY(x);
                    float gap = plan.Definition.corridorHalfGap + HalfHeight;
                    PulseArt.Box(pieces[i * 2], x, centers[i] - gap, HalfWidth * 2, HalfHeight * 2);
                    PulseArt.Box(pieces[i * 2 + 1], x, centers[i] + gap, HalfWidth * 2, HalfHeight * 2);
                }
            }
            Update(seconds);
            previousEscortY = escortY;
        }

        public void Hide()
        {
            curved = escorted = false;
            corridor.gameObject.SetActive(false);
            escort.gameObject.SetActive(false);
        }

        public void Update(float seconds)
        {
            if (!escorted) return;
            previousEscortY = escortY;
            escortY = plan.Side * 3.3f + .20f * Mathf.Sin(seconds * 1.3f);
            escort.localPosition = new Vector3(2.15f, escortY);
        }

        public bool Hit(Vector2 from, Vector2 to, float oldX, float x, float halfWidth, float halfHeight)
        {
            if (curved)
            {
                Vector2 localFrom = from - Vector2.right * oldX;
                Vector2 localTo = to - Vector2.right * x;
                for (int i = 0; i < Pairs; i++)
                {
                    float at = i * PatternPlanner.CorridorLength / (Pairs - 1);
                    float gap = plan.Definition.corridorHalfGap + HalfHeight;
                    float low = centers[i] - gap, high = centers[i] + gap;
                    if (ObstacleMath.SweptBox(localFrom, localTo, at - HalfWidth - halfWidth, at + HalfWidth + halfWidth,
                        low - HalfHeight - halfHeight, low + HalfHeight + halfHeight) ||
                        ObstacleMath.SweptBox(localFrom, localTo, at - HalfWidth - halfWidth, at + HalfWidth + halfWidth,
                        high - HalfHeight - halfHeight, high + HalfHeight + halfHeight)) return true;
                }
            }
            if (escorted)
            {
                from -= new Vector2(oldX + 2.15f, previousEscortY);
                to -= new Vector2(x + 2.15f, escortY);
                return ObstacleMath.SweptBox(from, to, -.34f - halfWidth, .34f + halfWidth,
                    -.34f - halfHeight, .34f + halfHeight);
            }
            return false;
        }
    }
}
