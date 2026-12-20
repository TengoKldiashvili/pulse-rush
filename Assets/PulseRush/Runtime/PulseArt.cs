using UnityEngine;

namespace PulseRush
{
    public static class PulseArt
    {
        static Sprite tile;
        public static readonly Color Ink = new Color32(11, 19, 43, 255);
        public static readonly Color Wall = new Color32(28, 37, 65, 255);
        public static readonly Color Cyan = new Color32(0, 191, 255, 255);
        public static readonly Color Hot = new Color32(224, 255, 255, 255);
        public static readonly Color Danger = new Color32(255, 23, 68, 255);

        public static SpriteRenderer Tile(Transform parent, Color color, int order, string name = "Tile")
        {
            if (tile == null) tile = Resources.Load<Sprite>("Art/Tile");
            if (tile == null)
            {
                var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "Pulse Tile" };
                texture.SetPixel(0, 0, Color.white);
                texture.Apply(false, true);
                tile = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1);
            }

            Transform child;
            if (name == "Tile")
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
            }
            else child = Child(parent, name);
            var sprite = child.GetComponent<SpriteRenderer>();
            if (!sprite) sprite = child.gameObject.AddComponent<SpriteRenderer>();
            sprite.sprite = tile;
            sprite.color = color;
            sprite.sortingOrder = order;
            return sprite;
        }

        public static SpriteRenderer Glow(Transform parent, string name, Color color, int order, float width, float height)
        {
            var sprite = Tile(parent, color, order, name);
            sprite.sprite = Resources.Load<Sprite>("Art/Glow");
            Box(sprite, 0, 0, width, height);
            return sprite;
        }

        public static Transform Child(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found) return found;
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        public static void Box(SpriteRenderer sprite, float x, float y, float width, float height)
        {
            sprite.transform.localPosition = new Vector3(x, y);
            sprite.transform.localScale = new Vector3(width, height, 1);
        }
    }
}
