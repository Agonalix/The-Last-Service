using UnityEngine;

namespace LastService
{
    /// <summary>Animación simple por cuadros en loop (por ejemplo, el vapor de los caldos).</summary>
    public class SpriteLoop : MonoBehaviour
    {
        public Sprite[] frames;
        public float fps = 8f;
        SpriteRenderer sr;
        float t;

        void Awake() => sr = GetComponent<SpriteRenderer>();

        void Update()
        {
            if (sr == null || frames == null || frames.Length == 0) return;
            t += Time.deltaTime * Mathf.Max(0.1f, fps);
            sr.sprite = frames[(int)t % frames.Length];
        }
    }
}
