using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MenuUi.Scripts.CharacterGallery
{
    /// <summary>
    /// Utility for rounding the corners of a dynamically generated sprite
    /// </summary>
    public static class SpriteCornerRounder
    {
        public static Sprite RoundSpriteCorners(Sprite sprite, float radiusRatio = 0.19f)
        {
            if (sprite == null || sprite.texture == null) return sprite;

            Texture2D srcTex = sprite.texture;
            if (!srcTex.isReadable) return sprite;

            const int size = 256;
            float radius = size * radiusRatio;

            Texture2D roundedTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            roundedTex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                Color rowColor = srcTex.GetPixelBilinear(0.5f, v);

                float dy = 0f;
                if (y < radius) dy = radius - (y + 0.5f);
                else if (y >= size - radius) dy = (y + 0.5f) - (size - radius);

                for (int x = 0; x < size; x++)
                {
                    float dx = 0f;
                    if (x < radius) dx = radius - (x + 0.5f);
                    else if (x >= size - radius) dx = (x + 0.5f) - (size - radius);

                    Color c = rowColor;
                    if (dx > 0f && dy > 0f)
                    {
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01(radius + 0.5f - dist);
                        c.a *= alpha;
                    }

                    pixels[y * size + x] = c;
                }
            }

            roundedTex.SetPixels(pixels);
            roundedTex.Apply();

            Object.Destroy(srcTex);

            return Sprite.Create(roundedTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
