using System;
using UnityEngine;
using UnityEngine.UI;

namespace DOTORION.Events.Fortune
{
    /// <summary>Gift box and tree pixel art drawn in code, so the event needs no texture assets of its own.</summary>
    public static class FortunePixels
    {
        public const int Size = 16;

        private static readonly string[] Closed =
        {
            "....YY....YY....",
            "...YyyY..YyyY...",
            "...YyyYYYYyyY...",
            "....YYYYYYYY....",
            ".OOOOOOYYOOOOOO.",
            ".OWRRRRYYRRRRRO.",
            ".ORRRRRYYRRRRRO.",
            ".OOOOOOYYOOOOOO.",
            "..ORRRRYYRRRRO..",
            "..OWRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..OrrrrYyrrrrO..",
            "..OOOOOOOOOOOO..",
            "................",
        };

        private static readonly string[] Opened =
        {
            "..S.........S...",
            ".OOOOOOYYOOOOOO.",
            ".ORRRRRYYRRRRRO.",
            ".OOOOOOYYOOOOOO.",
            "....S..S..S.....",
            "..S..SSSSS...S..",
            "....SSSSSSSS....",
            "..OOOOOOOOOOOO..",
            "..ODDDDDDDDDDO..",
            "..ORRRRYYRRRRO..",
            "..OWRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..ORRRRYYRRRRO..",
            "..OrrrrYyrrrrO..",
            "..OOOOOOOOOOOO..",
        };

        /// <summary>A small tree with a star and ornaments, for the heading and Christmas day.</summary>
        private static readonly string[] Tree =
        {
            ".....Y.....",
            "....YYY....",
            ".....G.....",
            "....GGG....",
            "...GGRGG...",
            "....GGG....",
            "...GgGGG...",
            "..GBGGGYG..",
            "...GGGgG...",
            "..GGgGGGG..",
            ".GGRGGGBGG.",
            "....bbb....",
        };

        /// <summary>A blue snowflake, for 1 December (the winter background reward).</summary>
        private static readonly string[] Flake =
        {
            "....f....",
            ".f..f..f.",
            "..f.F.f..",
            "...FFF...",
            "fFFFFFFFf",
            "...FFF...",
            "..f.F.f..",
            ".f..f..f.",
            "....f....",
        };

        private static Color Palette(char c)
        {
            switch (c)
            {
                case 'O': return Hex(0x5A2A2A);
                case 'R': return Hex(0xE2483D);
                case 'r': return Hex(0xB5322B);
                case 'W': return Hex(0xFF9A8A);
                case 'Y': return Hex(0xFFD24A);
                case 'y': return Hex(0xD9A520);
                case 'S': return Hex(0xFFF09A);
                case 'D': return Hex(0x6B2622);
                case 'G': return Hex(0x5CBF60);
                case 'g': return Hex(0x3F9A48);
                case 'B': return Hex(0x6FB7FF);
                case 'b': return Hex(0x8A5A3A);
                case 'F': return Hex(0x3D8FD6);
                case 'f': return Hex(0x8CC8F2);
                case 'E': return Hex(0x2E9E4F);
                case 'e': return Hex(0x1F7A3A);
                case 'L': return Hex(0x8BE0A4);
                default: return Color.clear;
            }
        }

        private static Color Hex(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, 1);

        public static Sprite ClosedBox(bool enabled) => Paint(Closed, enabled);
        public static Sprite OpenedBox() => Paint(Opened, true);

        /// <summary>The bonus box on reward days: the same drawing in pine green, so it reads as a different gift.</summary>
        public static Sprite BonusBox(bool opened) => Paint(Recolour(opened ? Opened : Closed), true);

        /// <summary>A hard-edged white disc.</summary>
        public static Sprite Disc(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            var radius = size / 2f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = x + .5f - radius; var dy = y + .5f - radius;
                pixels[y * size + x] = dx * dx + dy * dy <= radius * radius ? Color.white : Color.clear;
            }
            texture.SetPixels(pixels); texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
        }

        private static string[] Recolour(string[] rows)
        {
            var copy = new string[rows.Length];
            for (var i = 0; i < rows.Length; i++) copy[i] = rows[i].Replace('R', 'E').Replace('r', 'e').Replace('W', 'L');
            return copy;
        }
        public static Sprite ChristmasTree() => Paint(Tree, true);
        public static Sprite Snowflake() => Paint(Flake, true);
        public const int TreeWidth = 11, TreeHeight = 12;

        /// <summary>Disabled art is a frosted blue-grey of the same drawing.</summary>
        private static Sprite Paint(string[] rows, bool enabled)
        {
            var height = rows.Length;
            var width = rows[0].Length;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                var row = rows[y];
                if (row.Length != width) throw new ArgumentException("Pixel art row " + y + " is not " + width + " wide");
                for (var x = 0; x < width; x++)
                {
                    var color = Palette(row[x]);
                    if (!enabled && color.a > 0)
                    {
                        // Frosted blue-grey, so a shut box belongs to the night sky it sits on.
                        color = Color.Lerp(new Color(.36f, .44f, .58f), new Color(.8f, .86f, .93f), color.grayscale);
                    }
                    // Texture rows run bottom-up; the art reads top-down.
                    pixels[(height - 1 - y) * width + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100);
        }

        /// <summary>The skin's button frame with its baked-in icon painted out, plus the rim alone
        /// (every pixel that is not the inner fill) for drawing over the icon.</summary>
        public static Sprite CopyButtonFrame(Image image, out Sprite border)
        {
            border = null;
            if (image == null || image.sprite == null) return null;
            var source = image.sprite;
            var texture = source.texture;
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0);
            var old = RenderTexture.active;
            Texture2D readable = null;
            try
            {
                Graphics.Blit(texture, rt); RenderTexture.active = rt;
                readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); readable.Apply();
                var r = source.rect;
                var w = (int)r.width; var h = (int)r.height;
                var colors = readable.GetPixels((int)r.x, (int)r.y, w, h);
                var fill = colors[Math.Min(h - 1, 3) * w + Math.Min(w - 1, 3)];
                for (var y = 3; y < h - 3; y++) for (var x = 3; x < w - 3; x++) colors[y * w + x] = fill;
                var frame = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                frame.SetPixels(colors); frame.Apply();
                var rim = new Color[colors.Length];
                for (var i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    var isFill = Mathf.Abs(c.r - fill.r) + Mathf.Abs(c.g - fill.g) + Mathf.Abs(c.b - fill.b) < .02f && Mathf.Abs(c.a - fill.a) < .02f;
                    rim[i] = isFill ? Color.clear : c;
                }
                var rimTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                rimTexture.SetPixels(rim); rimTexture.Apply();
                // Same sprite settings as the frame, so the rim lands on exactly the same pixels.
                border = Sprite.Create(rimTexture, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
                return Sprite.Create(frame, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
            }
            finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); Release(readable); }
        }

        public static void ReleaseSprite(Sprite sprite)
        {
            if (sprite == null) return;
            Release(sprite.texture);
            Release(sprite);
        }

        public static void Release(UnityEngine.Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(item);
            else UnityEngine.Object.DestroyImmediate(item);
        }
    }
}
