using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    /// <summary>
    /// Escena interactiva del momento actual: un cliente en la barra (opcional)
    /// o un grupo conversando (ambiental) que se puede escuchar.
    /// </summary>
    public class SceneSpot
    {
        public SceneDef Scene { get; }
        public List<SpriteRenderer> Bodies { get; }
        public List<Color> BaseColors { get; } = new List<Color>();
        public string Label { get; }

        public SceneSpot(SceneDef scene, List<SpriteRenderer> bodies, string label)
        {
            Scene = scene;
            Bodies = bodies;
            Label = label;
            foreach (var b in bodies) BaseColors.Add(b.color);
        }

        public float X
        {
            get
            {
                float sum = 0;
                foreach (var b in Bodies) sum += b.transform.position.x;
                return Bodies.Count > 0 ? sum / Bodies.Count : 0;
            }
        }

        public string Prompt => Scene.IsAmbient ? $"[E] Escuchar a {Label}" : $"[E] Atender a {Label}";

        public bool Contains(Vector2 worldPoint)
        {
            foreach (var b in Bodies)
                if (b != null && b.bounds.Contains(new Vector3(worldPoint.x, worldPoint.y, b.bounds.center.z))) return true;
            return false;
        }

        public void SetHighlighted(bool on)
        {
            for (int i = 0; i < Bodies.Count; i++)
                if (Bodies[i] != null)
                    Bodies[i].color = on ? BaseColors[i] : BaseColors[i] * new Color(0.72f, 0.72f, 0.72f, 1f);
        }
    }
}
