using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCoreCannon
{
    public static class UiKit
    {
        public static readonly Color Cream = new Color32(255, 244, 216, 255);
        public static readonly Color Gold = new Color32(255, 210, 96, 255);
        public static readonly Color Cyan = new Color32(87, 232, 255, 255);
        public static readonly Color Ink = new Color32(18, 35, 44, 255);
        public static readonly Color Danger = new Color32(255, 92, 72, 255);
        public static readonly Color Success = new Color32(135, 242, 91, 255);

        private static Font regularFont;
        private static Font boldFont;

        public static Font RegularFont
        {
            get
            {
                if (regularFont == null)
                {
                    regularFont = Resources.Load<Font>("Fonts/NotoSansSC-VF");
                    if (regularFont == null)
                    {
                        regularFont = Font.CreateDynamicFontFromOSFont(
                            new[]
                            {
                                "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "Microsoft YaHei UI",
                                "Microsoft YaHei", "Droid Sans Fallback", "SimHei", "Arial Unicode MS"
                            }, 32);
                    }
                }
                return regularFont;
            }
        }

        public static Font BoldFont
        {
            get
            {
                if (boldFont == null)
                {
                    boldFont = Resources.Load<Font>("Fonts/NotoSansSC-VF");
                    if (boldFont == null)
                    {
                        boldFont = Font.CreateDynamicFontFromOSFont(
                            new[]
                            {
                                "PingFang SC Semibold", "Noto Sans CJK SC Bold", "Noto Sans SC",
                                "Microsoft YaHei UI Bold", "Microsoft YaHei", "Droid Sans Fallback",
                                "SimHei", "Arial Unicode MS"
                            }, 32);
                    }
                }
                return boldFont;
            }
        }

        public static Sprite Sprite(string name)
        {
            Sprite sprite = Resources.Load<Sprite>("Art/" + name);
            if (sprite == null)
            {
                Debug.LogWarning("Missing UI sprite: " + name);
            }
            return sprite;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform TopLeft(RectTransform rt, float x, float y, float width, float height)
        {
            return Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        public static RectTransform TopCenter(RectTransform rt, float x, float y, float width, float height)
        {
            return Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -y), new Vector2(width, height));
        }

        public static RectTransform Center(RectTransform rt, float x, float y, float width, float height)
        {
            return Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(width, height));
        }

        public static RectTransform BottomLeft(RectTransform rt, float x, float y, float width, float height)
        {
            return Place(rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x, y), new Vector2(width, height));
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Image(string name, Transform parent, string spriteName, Color? color = null,
            bool raycast = false)
        {
            RectTransform rt = Rect(name, parent);
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = string.IsNullOrEmpty(spriteName) ? null : Sprite(spriteName);
            image.color = color ?? Color.white;
            image.raycastTarget = raycast;
            image.preserveAspect = false;
            return image;
        }

        public static Text Text(string name, Transform parent, string value, int fontSize, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = false, bool outline = false)
        {
            RectTransform rt = Rect(name, parent);
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = bold ? BoldFont : RegularFont;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.supportRichText = true;
            if (outline)
            {
                Outline o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0.04f, 0.08f, 0.11f, 0.95f);
                o.effectDistance = new Vector2(2.5f, -2.5f);
                o.useGraphicAlpha = true;
            }
            return text;
        }

        public static UiButton Button(string name, Transform parent, string spriteName, string label, int fontSize,
            Action onClick, Color? imageColor = null, Color? textColor = null)
        {
            Image image = Image(name, parent, spriteName, imageColor ?? Color.white, true);
            UiButton button = image.gameObject.AddComponent<UiButton>();
            button.targetGraphic = image;
            button.onClick = onClick;
            if (!string.IsNullOrEmpty(label))
            {
                Text text = Text("Label", image.transform, label, fontSize, textColor ?? Cream,
                    TextAnchor.MiddleCenter, true, true);
                Stretch(text.rectTransform, 10f, 4f, 10f, 8f);
            }
            return button;
        }
    }

    public sealed class UiButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IPointerExitHandler
    {
        public Graphic targetGraphic;
        public Action onClick;
        public CanvasGroup canvasGroup;
        private Vector3 originalScale = Vector3.one;

        private void Awake()
        {
            originalScale = transform.localScale;
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable) return;
            transform.localScale = originalScale * 0.94f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            transform.localScale = originalScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            transform.localScale = originalScale;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsInteractable && onClick != null)
            {
                onClick.Invoke();
            }
        }

        public bool IsInteractable
        {
            get { return canvasGroup == null || canvasGroup.alpha > 0.45f; }
        }
    }
}
