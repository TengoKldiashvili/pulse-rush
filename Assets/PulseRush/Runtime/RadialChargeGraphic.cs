using UnityEngine;
using UnityEngine.UI;

namespace PulseRush
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadialChargeGraphic : MaskableGraphic, ICanvasRaycastFilter
    {
        const int Segments = 64;
        float fill;
        public void SetFill(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(fill, value)) return;
            fill = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            Ring(helper, radius * .80f, 0, 1, PulseArt.Wall);
            Ring(helper, radius, radius * .91f, 1, Color.Lerp(PulseArt.Wall, PulseArt.Hot, .18f));
            Ring(helper, radius, radius * .91f, fill, PulseArt.Cyan);
            Ring(helper, radius * .84f, radius * .825f, 1, new Color32(0, 191, 255, 110));
        }

        void Ring(VertexHelper helper, float outer, float inner, float fraction, Color tint)
        {
            int count = Mathf.CeilToInt(Segments * fraction);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * .5f - i * 2 * Mathf.PI / Segments;
                float b = Mathf.PI * .5f - Mathf.Min(i + 1, Segments * fraction) * 2 * Mathf.PI / Segments;
                Vector2 first = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                int at = helper.currentVertCount;
                Color shade = tint * color;
                helper.AddVert(first * outer, shade, Vector2.zero);
                helper.AddVert(first * inner, shade, Vector2.zero);
                helper.AddVert(second * inner, shade, Vector2.zero);
                helper.AddVert(second * outer, shade, Vector2.zero);
                helper.AddTriangle(at, at + 1, at + 2);
                helper.AddTriangle(at, at + 2, at + 3);
            }
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local);
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
            return local.sqrMagnitude <= radius * radius;
        }
    }
}
