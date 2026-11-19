# The Last Service: cómo cargar contenido

Todo el contenido está en `Assets/_Game/Resources/Data/`. Se edita con cualquier editor de texto; no hace falta tocar código.

| Archivo | Qué tiene |
|---|---|
| `cooking.json` | Ingredientes, especias, platos (ingredientes en orden + especias que combinan) y reglas de confianza |
| `characters.json` | Personajes: nombre, color provisional, especia favorita y especia que odia |
| `dialogue.json` | Todas las conversaciones |
| `night_01.json` | Quién se sienta en la barra y en la mesa esa noche, y qué conversaciones usan |

## Conversaciones
Una conversación es una lista de nodos. Empieza en el primero.
- `speaker`: id de personaje, `"player"` (el protagonista) o `""` (narración).
- `next`: id del siguiente nodo. Vacío = termina.
- `choices`: respuestas. Cada una tiene `text`, `next`, y opcionalmente:
  - `trust`: suma/resta confianza (al dueño de la conversación, o a `target`).
  - `minTrust`: solo aparece si la confianza es al menos ese número.
  - `requireFlag` / `setFlag`: pistas o eventos.
- `order`: id de plato. Al terminar la conversación se abre la cocina.
- `setFlag`: marca que se vio ese nodo (sirve para pistas).

## Reacciones a la comida
Si existe `<personaje>_reaction_great`, `_good` o `_bad`, se usa después de servir. Si no existe, aparece una línea genérica.

## Confianza por comida
Plato correcto +1 · especia que combina con el plato +1 · especia favorita del cliente +2 · especia que odia −2 (y la reacción es mala). Con 3 o más, la reacción es "great". Los números se cambian en `cooking.json` → `trust`.
