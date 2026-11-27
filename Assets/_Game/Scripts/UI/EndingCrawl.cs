using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>
    /// Texto del final que sube despacio por la pantalla (estilo "crawl"), antes del cartel de fin.
    /// El texto sale de Data/endings.json (uno por final: A, B, C). Velocidad en tuning.json (endingCrawlSpeed).
    /// Mantener clic o Espacio acelera; el botón "Saltar" lo termina.
    /// </summary>
    public class EndingCrawl : MonoBehaviour
    {
        RectTransform root, viewport, content;
        Image art;
        Text title, body;
        Action onDone;
        float contentHeight = -1f;
        int openedFrame = -1;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("TextoFinal", canvas).Stretch(Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.015f, 0.03f, 1f); // bloquea clics detrás

            art = UIKit.MakePanel("Fondo", root, Color.white);
            art.raycastTarget = false;
            art.preserveAspect = false;
            art.rectTransform.Stretch(Vector2.zero, Vector2.one);

            viewport = UIKit.Create("Ventana", root).Stretch(new Vector2(0.2f, 0.1f), new Vector2(0.8f, 0.9f));
            var mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, 140); // el texto aparece y se desvanece en los bordes

            content = UIKit.Create("Contenido", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 100);

            var gold = UIKit.Hex("#F2C14E");
            title = UIKit.MakeLabel("Titulo", content, "", 52, TextAnchor.UpperCenter, gold);
            title.rectTransform.anchorMin = new Vector2(0, 1);
            title.rectTransform.anchorMax = new Vector2(1, 1);
            title.rectTransform.pivot = new Vector2(0.5f, 1);
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.raycastTarget = false;

            body = UIKit.MakeLabel("Texto", content, "", 34, TextAnchor.UpperCenter, gold);
            body.rectTransform.anchorMin = new Vector2(0, 1);
            body.rectTransform.anchorMax = new Vector2(1, 1);
            body.rectTransform.pivot = new Vector2(0.5f, 1);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.25f;
            body.raycastTarget = false;
            foreach (var t in new[] { title, body })
                t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.9f);

            var hint = UIKit.MakeLabel("Ayuda", root, Loc.T("Mantené clic o Espacio para acelerar", "Hold click or Space to speed up"),
                20, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.45f));
            hint.rectTransform.Stretch(new Vector2(0.03f, 0.02f), new Vector2(0.6f, 0.07f));
            hint.raycastTarget = false;

            var skip = UIKit.MakeButton("Saltar", root, Loc.T("Saltar", "Skip"), new Color(0.2f, 0.15f, 0.2f, 0.9f), Color.white, Finish, 22);
            ((RectTransform)skip.transform).Stretch(new Vector2(0.86f, 0.02f), new Vector2(0.98f, 0.08f));

            root.gameObject.SetActive(false);
        }

        /// <summary>Muestra el texto subiendo; al terminar (o con Saltar) llama a <paramref name="done"/>.</summary>
        public void Play(string heading, string text, Sprite background, Action done)
        {
            onDone = done;
            title.text = heading ?? "";
            body.text = (text ?? "").Replace("\\n", "\n");
            art.sprite = background;
            art.color = background != null ? new Color(0.35f, 0.3f, 0.35f, 1f) : new Color(0, 0, 0, 0);
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            contentHeight = -1f; // se mide en el primer Update, cuando el ancho ya está calculado
            content.anchoredPosition = new Vector2(0, -10000f);
        }

        void Measure()
        {
            Canvas.ForceUpdateCanvases();
            float titleH = string.IsNullOrEmpty(title.text) ? 0f : title.preferredHeight;
            title.rectTransform.sizeDelta = new Vector2(0, titleH);
            title.rectTransform.anchoredPosition = Vector2.zero;
            float gap = titleH > 0f ? 50f : 0f;
            float bodyH = body.preferredHeight;
            body.rectTransform.sizeDelta = new Vector2(0, bodyH);
            body.rectTransform.anchoredPosition = new Vector2(0, -(titleH + gap));
            contentHeight = titleH + gap + bodyH;
            content.sizeDelta = new Vector2(0, contentHeight);
            // Empieza justo debajo de la ventana.
            content.anchoredPosition = new Vector2(0, -viewport.rect.height);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (contentHeight < 0f) { Measure(); return; }
            if (Time.timeScale <= 0f) return; // ajustes abiertos

            bool fast = false;
            if (Time.frameCount != openedFrame)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                fast = (kb != null && (kb.spaceKey.isPressed || kb.enterKey.isPressed))
                    || (mouse != null && mouse.leftButton.isPressed);
            }
            var t = Tuning.Get;
            float speed = t.endingCrawlSpeed * (fast ? Mathf.Max(1f, t.endingCrawlFastMultiplier) : 1f);
            var p = content.anchoredPosition;
            p.y += speed * Time.unscaledDeltaTime;
            content.anchoredPosition = p;
            // Termina cuando la última línea salió por arriba.
            if (p.y > contentHeight) Finish();
        }

        void Finish()
        {
            if (!IsOpen) return;
            root.gameObject.SetActive(false);
            var done = onDone;
            onDone = null;
            done?.Invoke();
        }
    }
}
