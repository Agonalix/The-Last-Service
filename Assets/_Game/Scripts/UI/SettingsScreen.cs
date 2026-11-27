using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>
    /// Ajustes (Esc o botón "Ajustes"): volumen general, música, efectos y voces; idioma (español / inglés);
    /// información de pantalla para desarrollo; lista de controles. El juego queda en pausa mientras está abierto.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        RectTransform root;
        Text devLabel, langNote;
        Button esButton, enButton;
        int openedFrame = -1;
        float previousTimeScale = 1f;

        /// <summary>El juego ya empezó: el cambio de idioma se aplica al volver a empezar.</summary>
        public Func<bool> GameStarted;
        /// <summary>Se llama al cambiar el idioma antes de empezar (recarga la pantalla de inicio).</summary>
        public Action LanguageChangedBeforeStart;
        /// <summary>Vuelve al menú (la partida queda guardada desde el comienzo de la noche).</summary>
        public Action BackToMenu;
        Button menuButton;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public int ClosedFrame { get; private set; } = -1;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Ajustes", canvas).Stretch(Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f); // bloquea clics detrás

            var window = UIKit.MakeSkinnedPanel("Ventana", root, "dialogue_box", new Color(0.1f, 0.08f, 0.11f, 0.98f)).rectTransform;
            window.Stretch(new Vector2(0.2f, 0.08f), new Vector2(0.8f, 0.92f));

            UIKit.MakeLabel("Titulo", window, Loc.T("AJUSTES", "SETTINGS"), 44, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"))
                .rectTransform.Stretch(new Vector2(0, 0.88f), new Vector2(1, 0.97f));

            // Columna izquierda: sonido, idioma, info. Columna derecha: controles.
            var left = UIKit.Create("Izquierda", window).Stretch(new Vector2(0.05f, 0.14f), new Vector2(0.52f, 0.86f));
            float y = 1f;
            Section(left, Loc.T("Sonido", "Sound"), ref y);
            SliderRow(left, Loc.T("General", "Master"), Settings.Master, v => Settings.Master = v, ref y);
            SliderRow(left, Loc.T("Música", "Music"), Settings.Music, v => Settings.Music = v, ref y);
            SliderRow(left, Loc.T("Efectos", "Effects"), Settings.Effects, v => Settings.Effects = v, ref y);
            SliderRow(left, Loc.T("Voces", "Voices"), Settings.Voices, v => Settings.Voices = v, ref y);

            y -= 0.03f;
            Section(left, Loc.T("Idioma", "Language"), ref y);
            var langRow = UIKit.Create("Idiomas", left).Stretch(new Vector2(0, y - 0.1f), new Vector2(1, y));
            esButton = UIKit.MakeButton("Espanol", langRow, "Español", new Color(0.3f, 0.22f, 0.25f), Color.white, () => SetLanguage("es"), 26);
            ((RectTransform)esButton.transform).Stretch(new Vector2(0, 0), new Vector2(0.48f, 1));
            enButton = UIKit.MakeButton("Ingles", langRow, "English", new Color(0.3f, 0.22f, 0.25f), Color.white, () => SetLanguage("en"), 26);
            ((RectTransform)enButton.transform).Stretch(new Vector2(0.52f, 0), new Vector2(1, 1));
            y -= 0.11f;
            langNote = UIKit.MakeLabel("NotaIdioma", left, "", 18, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.6f));
            langNote.rectTransform.Stretch(new Vector2(0, y - 0.07f), new Vector2(1, y));
            y -= 0.09f;

            Section(left, Loc.T("Pantalla", "Display"), ref y);
            var dev = UIKit.MakeButton("InfoDesarrollo", left, "", new Color(0.3f, 0.22f, 0.25f), Color.white, ToggleDev, 24);
            ((RectTransform)dev.transform).Stretch(new Vector2(0, y - 0.1f), new Vector2(1, y));
            devLabel = UIKit.LabelOf(dev);

            var right = UIKit.Create("Derecha", window).Stretch(new Vector2(0.56f, 0.14f), new Vector2(0.95f, 0.86f));
            UIKit.MakeLabel("TituloControles", right, Loc.T("Controles", "Controls"), 30, TextAnchor.UpperLeft, UIKit.Cream)
                .rectTransform.Stretch(new Vector2(0, 0.9f), Vector2.one);
            var controls = UIKit.MakeLabel("Controles", right, Loc.T(
                "<b>Espacio / Enter / clic</b>\nseguir el diálogo\n\n" +
                "<b>1 - 4</b>\nelegir respuesta o condimento\n\n" +
                "<b>Enter</b>\ncocinar\n\n" +
                "<b>L</b> o el cuaderno\nabrir / cerrar Anotaciones\n\n" +
                "<b>Clic en un personaje</b>\nver sus gustos en Anotaciones\n\n" +
                "<b>Ruedita / arrastrar</b>\nzoom y mover en Anotaciones\n\n" +
                "<b>Esc</b>\najustes",
                "<b>Space / Enter / click</b>\ncontinue dialogue\n\n" +
                "<b>1 - 4</b>\npick an answer or spice\n\n" +
                "<b>Enter</b>\ncook\n\n" +
                "<b>L</b> or the notebook\nopen / close Notes\n\n" +
                "<b>Click a character</b>\nsee their likes in Notes\n\n" +
                "<b>Wheel / drag</b>\nzoom and pan in Notes\n\n" +
                "<b>Esc</b>\nsettings"), 20, TextAnchor.UpperLeft, Color.white);
            controls.rectTransform.Stretch(Vector2.zero, new Vector2(1, 0.88f));

            var close = UIKit.MakeButton("Cerrar", window, Loc.T("Volver", "Back"), UIKit.Hex("#C0392B"), Color.white, Close, 28);
            ((RectTransform)close.transform).Stretch(new Vector2(0.35f, 0.03f), new Vector2(0.65f, 0.11f));

            menuButton = UIKit.MakeButton("Menu", window, Loc.T("Volver al menú", "Back to menu"), new Color(0.3f, 0.22f, 0.25f), Color.white, () =>
            {
                RestoreTime();
                BackToMenu?.Invoke();
            }, 22);
            ((RectTransform)menuButton.transform).Stretch(new Vector2(0.69f, 0.03f), new Vector2(0.95f, 0.11f));

            root.gameObject.SetActive(false);
        }

        void Section(RectTransform parent, string title, ref float y)
        {
            UIKit.MakeLabel("Seccion", parent, title, 30, TextAnchor.LowerLeft, UIKit.Cream)
                .rectTransform.Stretch(new Vector2(0, y - 0.08f), new Vector2(1, y));
            y -= 0.09f;
        }

        void SliderRow(RectTransform parent, string label, float value, Action<float> changed, ref float y)
        {
            var row = UIKit.Create("Fila_" + label, parent).Stretch(new Vector2(0, y - 0.08f), new Vector2(1, y));
            UIKit.MakeLabel("Texto", row, label, 24, TextAnchor.MiddleLeft, Color.white)
                .rectTransform.Stretch(Vector2.zero, new Vector2(0.32f, 1));
            var percent = UIKit.MakeLabel("Valor", row, "", 22, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.7f));
            percent.rectTransform.Stretch(new Vector2(0.86f, 0), Vector2.one);

            var holder = UIKit.Create("Slider", row).Stretch(new Vector2(0.34f, 0.1f), new Vector2(0.84f, 0.9f));
            var slider = holder.gameObject.AddComponent<Slider>();
            UIKit.MakePanel("Fondo", holder, new Color(0.25f, 0.2f, 0.22f)).rectTransform
                .Stretch(new Vector2(0, 0.38f), new Vector2(1, 0.62f));
            var fillArea = UIKit.Create("Area", holder).Stretch(new Vector2(0, 0.38f), new Vector2(1, 0.62f));
            var fill = UIKit.MakePanel("Relleno", fillArea, UIKit.Hex("#F2C14E"));
            fill.raycastTarget = false;
            fill.rectTransform.Stretch(Vector2.zero, Vector2.one);
            var handleArea = UIKit.Create("AreaManija", holder).Stretch(Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            var handle = UIKit.MakePanel("Manija", handleArea, UIKit.Cream);
            handle.rectTransform.sizeDelta = new Vector2(20, 0);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            percent.text = Mathf.RoundToInt(value * 100f) + "%";
            slider.onValueChanged.AddListener(v =>
            {
                percent.text = Mathf.RoundToInt(v * 100f) + "%";
                changed(v);
            });
            y -= 0.09f;
        }

        void SetLanguage(string lang)
        {
            if (Settings.Language == lang) return;
            Settings.Language = lang;
            bool started = GameStarted != null && GameStarted();
            if (!started && LanguageChangedBeforeStart != null) { RestoreTime(); LanguageChangedBeforeStart(); return; }
            Refresh();
        }

        void ToggleDev()
        {
            Settings.DevInfo = !Settings.DevInfo;
            Refresh();
        }

        void Refresh()
        {
            bool en = Settings.English;
            esButton.interactable = en;
            enButton.interactable = !en;
            UIKit.LabelOf(esButton).text = en ? "Español" : "» Español «";
            UIKit.LabelOf(enButton).text = en ? "» English «" : "English";
            bool started = GameStarted != null && GameStarted();
            menuButton.gameObject.SetActive(started && BackToMenu != null);
            langNote.text = started ? Loc.T("El idioma se aplica al empezar una partida nueva.", "The language applies when you start a new game.") : "";
            devLabel.text = Settings.DevInfo
                ? Loc.T("Info de desarrollo: activada", "Developer info: on")
                : Loc.T("Info de desarrollo: desactivada", "Developer info: off");
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f; // pausa entradas, salidas y esperas de cocina
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            root.gameObject.SetActive(false);
            ClosedFrame = Time.frameCount;
            RestoreTime();
        }

        void RestoreTime() => Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }
    }
}
