using UnityEngine;

namespace PulseRush
{
    // Keep the existing course, player and collision geometry in their original coordinates.
    // A fixed 90-degree view turn maps forward (+X) to screen up and +Y to screen left.
    public static class FlightView
    {
        public const float LateralSpan = 9.8f;
        public const float ReferenceAspect = 9f / 16;
        public static Quaternion CameraRotation => Quaternion.Euler(0, 0, -90);
        public static float ForwardHalfSpan(float width, float height) =>
            LateralSpan * .5f / ReferenceAspect;
        public static Rect Viewport(Rect safe, float width, float height)
        {
            float w = Mathf.Min(safe.width, safe.height * ReferenceAspect), h = w / ReferenceAspect;
            return new Rect((safe.center.x - w * .5f) / Mathf.Max(1, width), (safe.center.y - h * .5f) / Mathf.Max(1, height),
                w / Mathf.Max(1, width), h / Mathf.Max(1, height));
        }
        public static float LateralDisplacement(float screenDeltaX, float screenWidth) =>
            -screenDeltaX * LateralSpan / Mathf.Max(1, screenWidth);
    }
}
