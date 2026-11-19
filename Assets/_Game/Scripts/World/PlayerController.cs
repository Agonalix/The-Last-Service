using UnityEngine;
using UnityEngine.InputSystem;

namespace LastService
{
    /// <summary>Movimiento lateral simple (A/D o flechas).</summary>
    public class PlayerController : MonoBehaviour
    {
        public float speed = 5f;
        public float minX = -8.2f;
        public float maxX = 8.2f;
        public bool CanMove { get; set; } = true;

        void Update()
        {
            if (!CanMove) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            float dir = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += 1f;
            if (dir == 0f) return;

            var p = transform.position;
            p.x = Mathf.Clamp(p.x + dir * speed * Time.deltaTime, minX, maxX);
            transform.position = p;
        }
    }
}
