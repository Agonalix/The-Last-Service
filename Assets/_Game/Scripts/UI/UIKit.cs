using System;
using UnityEngine;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>Helpers para armar UI provisional por código (sin prefabs).</summary>
    public static class UIKit
    {
        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(this RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image MakePanel(string name, Transform parent, Color color)
        {
            var img = Create(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text MakeLabel(string name, Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var t = Create(name, parent).gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string label, Color background, Color textColor,
            Action onClick, int fontSize = 28)
        {
            var img = MakePanel(name, parent, background);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var text = MakeLabel("Label", img.transform, label, fontSize, TextAnchor.MiddleCenter, textColor);
            text.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(10, 4), new Vector2(-10, -4));
            return button;
        }

        public static Text LabelOf(Button button) => button.GetComponentInChildren<Text>(true);

        public static Color Hex(string hex) => GameDatabase.ParseColor(hex, Color.magenta);
    }
}
