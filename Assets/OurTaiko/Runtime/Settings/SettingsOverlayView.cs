using TMPro;
using UnityEngine;

namespace OurTaiko
{
    // OurTaikoView_Web has no settings overlay. Of the game's SettingsOverlayView it keeps the palette
    // and the building blocks the pause drawer (PauseMenuView) draws with, unchanged.
    public static class SettingsOverlayView
    {
        public static readonly Color Ink = Hex(0xF4F7FB), Muted = Hex(0x9FB0CC), Section = Hex(0x8496B6), Dark = Hex(0x0E1626),
            Cyan = Hex(0x4FD8EB), Amber = Hex(0xFFC46B), Don = Hex(0xF2482E), Seat2 = Hex(0x2F86E0), Button = Hex(0x26324D),
            RowColor = new Color(1, 1, 1, 0.035f), RowFocus = new Color(0.31f, 0.85f, 0.92f, 0.10f), Selected = Hex(0x22304D),
            TrackOff = Hex(0x3A4763), TrackOn = Hex(0x2FA9BE), Groove = Hex(0x1D2840), SliderTrack = Hex(0x2A3754);

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        internal static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        internal static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom); rect.offsetMax = new Vector2(-right, -top);
        }

        // A full-width strip `height` tall at `top` below the parent's top edge; right < 0 insets the right edge.
        internal static void Top(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(left, -top - height); rect.offsetMax = new Vector2(right, -top);
        }

        internal static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions alignment)
        {
            var label = SkinUi.Text(name, parent, size);
            label.color = color;
            label.UseUiFont();
            label.alignment = alignment;
            label.text = text;
            return label;
        }

        // Light text has the shared black outline and dark text none (SkinUi.UseUiFont).
        internal static void Recolor(TMP_Text text, Color color)
        {
            bool dark = SkinUi.IsDark(color);
            text.color = color;
            if (dark == UiFonts.IsOutlined(text)) text.UseUiFont();
        }
    }
}
