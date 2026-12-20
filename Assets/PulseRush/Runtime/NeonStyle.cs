using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    public static class NeonStyle
    {
        public const float InterfaceSeconds = .18f;
        public const int MaskSize = 96;
        public const int MaskRadius = 24;
        public static bool Reduced { get; set; }
        static Sprite rounded;

        public static float EaseOut(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }

        public static void Round(Image image, float radius)
        {
            if (!rounded) rounded = Resources.Load<Sprite>("Art/RoundedPanel");
            if (!rounded)
            {
                var texture = CreateMask();
                rounded = Sprite.Create(texture, new Rect(0, 0, MaskSize, MaskSize), Vector2.one * .5f,
                    100, 0, SpriteMeshType.FullRect, Vector4.one * MaskRadius);
                rounded.name = "Soft neon rounded panel";
            }
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = MaskRadius / Mathf.Max(1, radius);
        }

        public static Texture2D CreateMask()
        {
            var texture = new Texture2D(MaskSize, MaskSize, TextureFormat.RGBA32, false) {
                name = "Rounded panel mask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[MaskSize * MaskSize];
            float half = MaskSize * .5f;
            for (int y = 0; y < MaskSize; y++)
                for (int x = 0; x < MaskSize; x++)
                {
                    float qx = Mathf.Abs(x + .5f - half) - (half - MaskRadius);
                    float qy = Mathf.Abs(y + .5f - half) - (half - MaskRadius);
                    float distance = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude +
                        Mathf.Min(Mathf.Max(qx, qy), 0) - MaskRadius;
                    float alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.7f, .7f, distance));
                    pixels[y * MaskSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
