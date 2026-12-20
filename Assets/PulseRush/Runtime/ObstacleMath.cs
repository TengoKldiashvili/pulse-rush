using UnityEngine;

namespace PulseRush
{
    public static class ObstacleMath
    {
        // Slab intersection in obstacle-relative space. Inflate by the player's box before testing.
        public static bool SweptBox(Vector2 start, Vector2 end, float xMin, float xMax, float yMin, float yMax)
            => SweptBoxTime(start, end, xMin, xMax, yMin, yMax, out _);

        public static bool SweptBoxTime(Vector2 start, Vector2 end, float xMin, float xMax, float yMin, float yMax,
            out float enter)
        {
            enter = 0;
            float leave = 1;
            Vector2 delta = end - start;
            return Axis(start.x, delta.x, xMin, xMax, ref enter, ref leave) &&
                   Axis(start.y, delta.y, yMin, yMax, ref enter, ref leave);
        }

        public static bool SweptRotatingBox(Vector2 start, Vector2 end, float startDegrees, float endDegrees,
            float bladeHalfLength, float bladeHalfWidth, float pilotHalfWidth, float pilotHalfHeight)
        {
            float startRadians = startDegrees * Mathf.Deg2Rad;
            float endRadians = endDegrees * Mathf.Deg2Rad;
            float startCos = Mathf.Cos(startRadians), startSin = Mathf.Sin(startRadians);
            float endCos = Mathf.Cos(endRadians), endSin = Mathf.Sin(endRadians);
            var localStart = new Vector2(start.x * startCos + start.y * startSin, -start.x * startSin + start.y * startCos);
            var localEnd = new Vector2(end.x * endCos + end.y * endSin, -end.x * endSin + end.y * endCos);
            float turn = Mathf.Abs(endRadians - startRadians);
            float radius = Mathf.Max(start.magnitude, end.magnitude);
            // Expand by a bound on the curved path between the two local-space samples.
            float curve = (radius * turn * turn + 2 * turn * (end - start).magnitude) * .125f;
            float cosine = Mathf.Max(Mathf.Abs(startCos), Mathf.Abs(endCos));
            float sine = Mathf.Max(Mathf.Abs(startSin), Mathf.Abs(endSin));
            float shapeSlack = turn * Mathf.Max(pilotHalfWidth, pilotHalfHeight);
            float x = bladeHalfLength + cosine * pilotHalfWidth + sine * pilotHalfHeight + curve + shapeSlack;
            float y = bladeHalfWidth + sine * pilotHalfWidth + cosine * pilotHalfHeight + curve + shapeSlack;
            return SweptBox(localStart, localEnd, -x, x, -y, y);
        }

        static bool Axis(float start, float delta, float min, float max, ref float enter, ref float leave)
        {
            if (Mathf.Abs(delta) < .000001f) return start >= min && start <= max;
            float a = (min - start) / delta, b = (max - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            leave = Mathf.Min(leave, Mathf.Max(a, b));
            return enter <= leave;
        }
    }
}
