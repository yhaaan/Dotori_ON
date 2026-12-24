using UnityEngine;
using UnityEngine.UI;

namespace DOTORION.UI
{
    /// <summary>
    /// A flat patch behind one line of text, as wide as the words on it. A skin whose window art runs a
    /// pattern under the text sets <see cref="DOTORIONTheme.TextPlate"/>; the others leave it transparent
    /// and nothing is drawn.
    /// </summary>
    public sealed class TextPlate : MonoBehaviour
    {
        private const float PaddingX = 4f, PaddingY = 1f;

        private Text _text;
        private Image _image;
        private bool _allowed = true;

        public static TextPlate Create(Text text)
        {
            if (text == null) return null;
            var plate = new GameObject(text.name + "Plate", typeof(RectTransform), typeof(Image)).AddComponent<TextPlate>();
            plate.transform.SetParent(text.transform.parent, false);
            plate.transform.SetSiblingIndex(text.transform.GetSiblingIndex());
            plate._text = text;
            plate._image = plate.GetComponent<Image>();
            plate._image.raycastTarget = false;
            var rect = (RectTransform)plate.transform;
            // The text's own anchors, so the patch stays with it when a panel opens and the window grows.
            rect.anchorMin = text.rectTransform.anchorMin;
            rect.anchorMax = text.rectTransform.anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            plate.Refresh();
            return plate;
        }

        /// <summary>Off while a background picture covers the window art, so there is no pattern left to hide.</summary>
        public void SetAllowed(bool allowed)
        {
            _allowed = allowed;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var color = DOTORIONPalette.Active.TextPlate;
            var show = _allowed && color.a > 0f && _text != null && _text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(_text.text);
            if (_image.enabled != show) _image.enabled = show;
            if (!show) return;

            _image.color = color;
            var area = _text.rectTransform.rect;
            var width = _text.horizontalOverflow == HorizontalWrapMode.Overflow ? _text.preferredWidth : Mathf.Min(_text.preferredWidth, area.width);
            var height = _text.preferredHeight;
            var pivot = Text.GetTextAnchorPivot(_text.alignment);
            var center = new Vector3(
                Mathf.Lerp(area.xMin, area.xMax, pivot.x) + (.5f - pivot.x) * width,
                Mathf.Lerp(area.yMin, area.yMax, pivot.y) + (.5f - pivot.y) * height);
            var rect = (RectTransform)transform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Ceil(width) + PaddingX * 2f);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(height) + PaddingY * 2f);
            rect.localPosition = _text.rectTransform.localPosition + center;
        }
    }
}
