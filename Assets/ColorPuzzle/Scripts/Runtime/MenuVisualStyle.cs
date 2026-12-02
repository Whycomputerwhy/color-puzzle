using UnityEngine;
using UnityEngine.UI;

namespace ColorPuzzle
{
    /// <summary>Shared, asset-free menu surfaces. Nine-slicing keeps corners round at any panel size.</summary>
    internal static class MenuVisualStyle
    {
        private static Sprite roundedSprite;

        public static void Round(Image image, Color stroke, float width = 1.5f)
        {
            if (roundedSprite == null)
            {
                const int size = 64;
                const float radius = 16f;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.name = "Menu rounded surface";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Vector2 p = new Vector2(Mathf.Abs(x + 0.5f - size / 2f), Mathf.Abs(y + 0.5f - size / 2f));
                        Vector2 q = Vector2.Max(p - Vector2.one * (size / 2f - radius), Vector2.zero);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - q.magnitude + 0.5f)));
                    }
                texture.Apply(false, true);
                roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                    100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
                roundedSprite.name = "Menu rounded nine-slice";
            }
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            if (width <= 0f) return;
            Outline outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = stroke;
            outline.effectDistance = new Vector2(width, -width);
            outline.useGraphicAlpha = true;
        }

        public static void StyleButton(Button button, Color stroke, float width)
        {
            Round(button.GetComponent<Image>(), stroke, width);
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.78f, 0.87f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.58f, 0.73f, 0.94f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
        }
    }
}
