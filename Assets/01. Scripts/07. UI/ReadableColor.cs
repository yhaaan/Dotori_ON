using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DOTORION.UI
{
    /// <summary>Moves a text colour towards black or white until it can be read on what is behind it.</summary>
    public static class ReadableColor
    {
        /// <summary>WCAG's ratio for small text.</summary>
        private const float MinimumContrast = 4.5f;
        private const int Steps = 20;

        private static readonly Dictionary<Sprite, Color> Faces = new Dictionary<Sprite, Color>();

        public static Color On(Color text, Color background)
        {
            if (Contrast(text, background) >= MinimumContrast) return text;
            var end = Contrast(Color.white, background) >= Contrast(Color.black, background) ? Color.white : Color.black;
            for (var step = 1; step < Steps; step++)
            {
                var moved = Color.Lerp(text, end, step / (float)Steps);
                if (Contrast(moved, background) >= MinimumContrast) return moved;
            }

            return end;
        }

        /// <summary>The colour an image shows in its middle: its tint over the art's own colour.</summary>
        public static Color FaceOf(Image image) =>
            image.sprite == null ? image.color : image.color * Face(image.sprite);

        /// <summary>
        /// The middle texel of a sprite. The sheet is not CPU-readable and making it so would keep a second
        /// copy of it in memory, so the one texel is drawn out through the GPU, once per sprite.
        /// </summary>
        private static Color Face(Sprite sprite)
        {
            if (Faces.TryGetValue(sprite, out var known)) return known;

            var texture = sprite.texture;
            var center = sprite.textureRect.center;
            var target = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(texture, target, Vector2.zero, new Vector2(center.x / texture.width, center.y / texture.height));
            RenderTexture.active = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            var face = pixel.GetPixel(0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            if (Application.isPlaying) Object.Destroy(pixel);
            else Object.DestroyImmediate(pixel);
            return Faces[sprite] = face;
        }

        private static float Contrast(Color a, Color b)
        {
            var first = Luminance(a);
            var second = Luminance(b);
            return (Mathf.Max(first, second) + .05f) / (Mathf.Min(first, second) + .05f);
        }

        private static float Luminance(Color color)
        {
            var linear = color.linear;
            return .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
        }
    }
}
