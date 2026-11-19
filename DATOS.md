# The Last Service: cómo cargar contenido

Todo el contenido está en `Assets/_Game/Resources/Data/`.

| Archivo | Qué tiene | Cómo se edita |
|---|---|---|
| `story.json` | Las 7 noches: escenas, líneas, elecciones, pistas, pedidos | **Se genera desde el Excel del guion** (ver abajo). No editar a mano. |
| `cooking.json` | Ingredientes, especias, platos (orden de ingredientes + especia que combina) y reglas de confianza | A mano |
| `characters.json` | Personajes: nombre, color provisional, especia favorita y la que odia | A mano |

## Regenerar story.json desde el Excel
```
pip install openpyxl
python Tools/convertir_guion.py "ruta/al/The_Last_Service_Guion_7_Noches.xlsx"
```
El Excel tiene que mantener las mismas columnas (Escena, Voz, Diálogo, Orden, Bloque, Momento, Tipo, Activación, Condición, Pista...).
Lo que el Excel describe en prosa está definido al principio de `Tools/convertir_guion.py`:
- `ORDERS`: en qué línea de cada escena se cocina y qué plato.
- `DEDUCTIONS`: qué pistas hacen falta para cada deducción.
- `SCENES`: condiciones de escenas condicionales y de los finales.

## Cómo se juega cada tipo de escena
- **Principal**: se reproduce sola al empezar su momento.
- **Opcional**: el personaje aparece en la barra; si no lo atendés antes de terminar el momento (Tab), te la perdés.
- **Ambiental**: el grupo aparece en la mesa; E para escuchar.
- **Condicional / Final variable**: se reproduce sola solo si se cumplen sus pistas o deducciones.
- **Sistema** con Pista (P01, D02...): se anota en la libreta (L). Las líneas de deducción solo aparecen si ya tenés las pistas necesarias.
- `{nombre}` en cualquier línea se reemplaza por el nombre que eligió el jugador.

## Confianza por comida
Plato correcto +1 · especia que combina con el plato +1 · especia favorita del cliente +2 · especia que odia −2.
Con 3 o más, "le encantó". Si la favorita es `ninguna`, le gusta sin especias (Reina). Los números se cambian en `cooking.json`.
