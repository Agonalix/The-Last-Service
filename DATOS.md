# The Last Service: cómo cargar contenido (guion V8)

Todo el contenido está en `Assets/_Game/Resources/Data/`.

| Archivo | Qué tiene | Cómo se edita |
|---|---|---|
| `story.json` | Las 7 noches, línea por línea en orden global, con su evento; pistas, deducciones y preguntas | **Se genera desde el Excel del guion** (ver abajo). No editar a mano. |
| `cooking.json` | Condimentos y platos (imagen en `Art/Dishes/<id>.png`) | A mano |
| `characters.json` | Personajes: nombre, color provisional y condimento favorito | A mano |
| `board.json` | Corcho: orden de las fotos y qué pista se une con hilo a qué personaje | A mano |

## Regenerar story.json desde el Excel
```
pip install openpyxl
python Tools/convertir_guion.py "Guion/The_Last_Service_Guion_Final_V8_Corregido.xlsm"
```
El Excel tiene que mantener las columnas de V6 (Escena, Voz, Diálogo, ..., Evento, Actor, Personajes presentes, Audio/UI, Orden global, Rama, ID línea).
El convertidor avisa si la columna "Personajes presentes" no coincide con las entradas y salidas.

## Cómo se juega una noche (V6)
Las líneas se reproducen en **Orden global**. La columna **Evento** manda:
- `ENTRADA`: pausa corta (campanita), aparece el retrato del Actor y se lee la línea. `SALIDA`: se lee la línea y el retrato se va.
- `PEDIDO` / `SALUDO` / `DESPEDIDA` / `DIALOGO`: diálogo normal.
- `COCINA_ELEGIR`: ventana con el plato y los 4 condimentos (1-4, Enter cocina).
- `COCINA_ESPERA`: `COOK_WAIT_SHORT` = cartel COCINANDO… unos segundos; `COOK_WAIT_START` = cartel fijo y las líneas `COCINA_FONDO` avanzan solas.
- `COCINA_FIN` apaga el cartel. `COCINA_SERVIR` pone el plato en la barra frente al cliente (queda hasta que se va).
- `REACCION`: `IF_SPICE_X` solo si elegiste X (y se anota el gusto); `ELSE_SPICE_X` si no.
- `PISTA_UNLOCK` / `PISTA_UPDATE` / `TABLERO_UNLOCK`: se clava en el corcho. `DEDUCCION`: pregunta corta; si acertás, se clava la deducción.
- `ELECCION`: apoyo [A]/[B] de esa noche; habilita las filas con Rama A o B.
- Finales (prioridad C > B > A): `FINAL_C` = D02+D03+D04+D05 (Reina confiesa, N7_E06A); `NO_FINAL_C` = cualquier otro (N7_E06B); `FINAL_B` = D01+D03; si no, `FINAL_A`.
- `{nombre}` en cualquier línea se reemplaza por el nombre del jugador.

## Corcho de Anotaciones (L)
Todas las pistas, deducciones y gustos tienen su lugar desde el principio: lo que falta se ve como silueta.
Arte opcional en `Assets/_Game/Resources/Art/Board/` (ver LEEME.txt ahí). Boceto del layout: `Docs/corcho_boceto.png`.

## Atajo de prueba
En el Editor, **F5** salta a la noche siguiente.

## Sonido y ajustes (2026-11-26)
- `Resources/Audio/Music/noche_1..7.ogg`: un tema por noche (sin silencios al principio y al final). Al terminar baja de volumen, respira 1,5 s y vuelve a empezar. Asignación: 1 Coffee Jazz, 2 Piano Fog, 3 Late Train, 4 Feels Like Fall, 5 Windy Evening, 6 Light Tread, 7 Purring Night.
- `Resources/Audio/Sfx/door_open` (con campanita) + `door_close`: siempre juntos. Entra alguien: apertura fuerte, cierre suave. Se va: al revés. El retardo del cierre es `DoorCloseDelay` en `Scripts/Core/Sound.cs`.
- `Sfx/button_click`: suena en todos los botones de la interfaz (no en el clic para avanzar el diálogo).
- `Sfx/cook_loop` (loop sin corte) suena en COCINANDO…; `Sfx/cook_bell` al terminar.
- `Audio/Voices/<id>_1..N.wav` (kaoru, haru, tomo, reina, mika, protagonista): un blip cada 3 letras, al azar. Para cambiar una voz, reemplazá los archivos con el mismo nombre.
- Ajustes (Esc o botón arriba a la derecha): volumen general / música / efectos / voces, idioma, info de desarrollo (HUD y ayuda de teclas, apagada por defecto) y controles. Se guardan en PlayerPrefs.
- Idioma: la interfaz está en los dos idiomas. Para los diálogos en inglés hacen falta `Data/story_en.json` (y opcional `characters_en.json`, `cooking_en.json`); si no están, se usa el español.

## Diario, guardado y extras (2026-11-26)
- `Data/news.json`: diario que abre cada noche (cabecera, titular, bajada, cuerpo). Foto opcional en `Resources/Art/News/news_<noche>.png`; papel en `Resources/Art/Screens/newspaper.png` (la plantilla de Santiago: el texto se acomoda sobre sus zonas). Al abrirlo suena `Sfx/newspaper` (`newspaperVolume` en tuning.json).
- `Data/extra_lines.json`: líneas fuera del guion que se dicen antes (`before`) o después (`after`) de una línea del guion. Desde V8 está vacío: las transiciones de los pedidos pendientes ya están en el guion.
- Guardado (PlayerPrefs): al empezar cada noche y al terminarla. Menú: Nueva partida / Continuar (noche N) / Salir. Fin de noche: Siguiente noche / Volver al menú. Ajustes: Volver al menú.
- Botón de Anotaciones arriba a la derecha (arte opcional `Resources/Art/UI/notebook_button.png`, 256x256).
- Nombres: en la noche 1, visibles la primera vez que entra cada personaje; en el resto, solo al pasar el mouse (con contorno). Clic en un personaje: abre el corcho y su foto brilla.
- Pistas, deducciones, gustos y el aviso de recompensa usan el cartel grande; las pistas y deducciones suenan con `Sfx/clue_write`.

## Texto del final (2026-11-26)
- `Data/endings.json`: un texto por final (A, B, C) con `title` y `text`. Al terminar la noche 7 el texto sube despacio por la pantalla sobre `Art/Screens/ending_<a|b|c>` (si existe) y después aparece el cartel de fin.
- Mantener clic o Espacio acelera; botón Saltar. Velocidad: `endingCrawlSpeed` y `endingCrawlFastMultiplier` en tuning.json.
- Si `text` está vacío, ese final va directo al cartel.

## Platos (2026-11-27)
- `Resources/Art/Dishes/<id>.png`: vista de arriba, para la ventana de cocina.
- `Resources/Art/DishesServed/<id>.png`: vista de frente, el plato servido en la barra (recortado: el borde de abajo es la base del bol). Tamaño, altura y brillo en tuning.json (`dishWidthPx`, `dishBottomPx`, `dishBrightness`).
- Fotos del corcho (`Art/Board/photo_<id>.png`): las de Kaoru, Reina y Haru salen de sus retratos nuevos.
