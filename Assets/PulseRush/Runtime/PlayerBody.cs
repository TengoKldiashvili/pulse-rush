using UnityEngine;

namespace PulseRush
{
    // The solid arrow is the readable body. Its inset triangle is the collision body;
    // the glow and the decorative trail never kill the player.
    public static class PlayerBody
    {
        public const float VisualHalfLength = .46f, VisualHalfBreadth = .27f;
        public const float HalfLength = VisualHalfLength * .88f, HalfBreadth = VisualHalfBreadth * .88f;

        public static float Radius(float forward) => HalfBreadth * Mathf.Clamp01((HalfLength - forward) / (2 * HalfLength));

        public static float StripSeparation(float x0, float low0, float high0, float x1, float low1, float high1,
            float playerX, float playerY)
        {
            if (Mathf.Max(high0 - low0, high1 - low1) < .00001f) return float.PositiveInfinity;
            var a = new Vector2(playerX - HalfLength, playerY - HalfBreadth);
            var b = new Vector2(playerX + HalfLength, playerY);
            var c = new Vector2(playerX - HalfLength, playerY + HalfBreadth);
            var p = new Vector2(x0, low0); var q = new Vector2(x1, low1);
            var r = new Vector2(x1, high1); var s = new Vector2(x0, high0);
            float margin = float.NegativeInfinity;
            Axis(b - a, a, b, c, p, q, r, s, ref margin);
            Axis(c - b, a, b, c, p, q, r, s, ref margin);
            Axis(a - c, a, b, c, p, q, r, s, ref margin);
            Axis(q - p, a, b, c, p, q, r, s, ref margin);
            Axis(r - q, a, b, c, p, q, r, s, ref margin);
            Axis(s - r, a, b, c, p, q, r, s, ref margin);
            Axis(p - s, a, b, c, p, q, r, s, ref margin);
            return margin;
        }

        static void Axis(Vector2 edge, Vector2 a, Vector2 b, Vector2 c, Vector2 p, Vector2 q, Vector2 r, Vector2 s, ref float margin)
        {
            if (edge.sqrMagnitude < .00000001f) return;
            Vector2 n = new Vector2(-edge.y, edge.x).normalized;
            float aa = Vector2.Dot(n, a), bb = Vector2.Dot(n, b), cc = Vector2.Dot(n, c);
            float pp = Vector2.Dot(n, p), qq = Vector2.Dot(n, q), rr = Vector2.Dot(n, r), ss = Vector2.Dot(n, s);
            float minA = Mathf.Min(aa, Mathf.Min(bb, cc)), maxA = Mathf.Max(aa, Mathf.Max(bb, cc));
            float minB = Mathf.Min(Mathf.Min(pp, qq), Mathf.Min(rr, ss)), maxB = Mathf.Max(Mathf.Max(pp, qq), Mathf.Max(rr, ss));
            margin = Mathf.Max(margin, Mathf.Max(minA - maxB, minB - maxA));
        }
    }
}
