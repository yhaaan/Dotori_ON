using UnityEngine;
using UnityEngine.UI;

namespace DOTORION.UI
{
    /// <summary>
    /// The winter background (<see cref="MainBackground.Winter2026"/>): no picture of its own, just snow
    /// falling over the theme's window and a low drift along the bottom edge. It sits in the picture
    /// layer's place, under the cards, and only runs while it is the background in use.
    /// </summary>
    public sealed class WinterSnowLayer : MonoBehaviour
    {
        private const int FlakeCount = 34;
        private const int DriftHeight = 24;

        private RectTransform _rect;
        private RectTransform[] _flakes;
        private Vector2[] _speeds;
        private Texture2D _driftTexture;

        /// <summary>Builds the layer over <paramref name="rect"/>'s area: flakes, then the drift in front of them.</summary>
        public static WinterSnowLayer Create(Transform parent, int siblingIndex, Vector2 size, Vector2 anchoredPosition)
        {
            var layer = UiFactory.CreateRect("WinterSnow", parent);
            layer.transform.SetSiblingIndex(siblingIndex);
            var rect = (RectTransform)layer.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPosition;
            var snow = layer.AddComponent<WinterSnowLayer>();
            snow.Build(rect);
            layer.SetActive(false);
            return snow;
        }

        private void Build(RectTransform rect)
        {
            _rect = rect;
            var width = rect.sizeDelta.x;
            var height = rect.sizeDelta.y;
            var random = new System.Random(1201);
            _flakes = new RectTransform[FlakeCount];
            _speeds = new Vector2[FlakeCount];
            for (var i = 0; i < FlakeCount; i++)
            {
                var size = random.Next(2, 4);
                var flake = UiFactory.CreateImage("Flake" + i, rect, new Color(1f, 1f, 1f, .55f + (float)random.NextDouble() * .4f));
                flake.raycastTarget = false;
                var flakeRect = flake.rectTransform;
                flakeRect.anchorMin = flakeRect.anchorMax = flakeRect.pivot = new Vector2(0f, 1f);
                flakeRect.sizeDelta = new Vector2(size, size);
                flakeRect.anchoredPosition = new Vector2(random.Next(0, (int)width), -random.Next(0, (int)height));
                _flakes[i] = flakeRect;
                // Small flakes are further away: slower, so the snow has some depth.
                _speeds[i] = new Vector2((float)random.NextDouble() * 4f - 2f, 6f + size * 5f + (float)random.NextDouble() * 5f);
            }

            var drift = new GameObject("Drift", typeof(RectTransform), typeof(RawImage));
            drift.transform.SetParent(rect, false);
            var driftRect = (RectTransform)drift.transform;
            driftRect.anchorMin = driftRect.anchorMax = driftRect.pivot = new Vector2(.5f, 0f);
            driftRect.sizeDelta = new Vector2(width, DriftHeight);
            driftRect.anchoredPosition = Vector2.zero;
            var image = drift.GetComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = _driftTexture = DriftTexture((int)width, DriftHeight);
        }

        /// <summary>A white bank with a gently rolling top and a pale blue shade under the crest.</summary>
        private static Texture2D DriftTexture(int width, int height)
        {
            var pixels = new Color[width * height];
            var shade = new Color(.8f, .88f, 1f, 1f);
            for (var x = 0; x < width; x++)
            {
                // Same rolling crest, raised so the bank stands about 24px at its highest.
                var top = 17.5f + Mathf.Sin(x * .045f) * 3f + Mathf.Sin(x * .13f + 1f) * 1.8f + Mathf.Sin(x * .31f + 2f) * .9f;
                var crest = Mathf.Clamp(Mathf.RoundToInt(top), 2, height - 1);
                for (var y = 0; y < height; y++)
                {
                    // Texture rows run bottom-up: y 0 is the window's bottom edge.
                    pixels[y * width + x] = y > crest ? Color.clear : y >= crest - 1 ? Color.white : shade;
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private void Update()
        {
            var delta = Mathf.Min(Time.unscaledDeltaTime, .1f);
            var width = _rect.sizeDelta.x;
            var height = _rect.sizeDelta.y;
            for (var i = 0; i < _flakes.Length; i++)
            {
                var position = _flakes[i].anchoredPosition;
                position.x += (_speeds[i].x + Mathf.Sin(Time.unscaledTime * .7f + i * 1.3f) * 5f) * delta;
                position.y -= _speeds[i].y * delta;
                // Flakes melt into the drift and start again above the top edge.
                if (position.y < -(height - DriftHeight / 2f)) position.y = 2f;
                if (position.x < -3f) position.x += width + 3f;
                else if (position.x > width) position.x -= width + 3f;
                _flakes[i].anchoredPosition = position;
            }
        }

        private void OnDestroy()
        {
            if (_driftTexture == null) return;
            if (Application.isPlaying) Destroy(_driftTexture);
            else DestroyImmediate(_driftTexture);
        }
    }
}
