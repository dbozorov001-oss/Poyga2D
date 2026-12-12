using UnityEngine;
using UnityEngine.UI;

namespace Scenario
{
    /// <summary>uGUI elementlarini kod orqali yaratuvchi kichik yordamchi (prefab va qo'lda sozlash talab qilinmaydi).</summary>
    public static class UiKit
    {
        public static readonly Color Bg = new Color32(0x12, 0x15, 0x1C, 0xFF);
        public static readonly Color Panel = new Color32(0x1E, 0x24, 0x30, 0xF2);
        public static readonly Color PanelLight = new Color32(0x2B, 0x33, 0x44, 0xFF);
        public static readonly Color Accent = new Color32(0xF5, 0xA6, 0x23, 0xFF);
        public static readonly Color Text = new Color32(0xF2, 0xF4, 0xF8, 0xFF);
        public static readonly Color Dim = new Color32(0x9A, 0xA4, 0xB5, 0xFF);
        public static readonly Color Good = new Color32(0x4C, 0xAF, 0x50, 0xFF);
        public static readonly Color Bad = new Color32(0xE5, 0x73, 0x73, 0xFF);

        static Font font;

        public static Font DefaultFont()
        {
            if (font != null) return font;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            return font;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static Image Box(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rt = Rect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align,
                                 Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = Rect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont();
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Matn ustida bosiladigan tugma (butun maydonni egallaydi).</summary>
        public static Button Btn(Transform parent, string name, string text, int fontSize, Color bg, Color fg,
                                 Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            Image img = Box(parent, name, bg, anchorMin, anchorMax, offsetMin, offsetMax);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            b.colors = cb;
            Text t = Label(img.transform, "Text", text, fontSize, fg, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(10, 4), new Vector2(-10, -4), FontStyle.Bold);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = Mathf.Max(18, fontSize / 2); t.resizeTextMaxSize = fontSize;
            return b;
        }

        public static void SetText(Button b, string text)
        {
            Text t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) Object.Destroy(parent.GetChild(i).gameObject);
        }
    }
}
