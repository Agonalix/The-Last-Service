# The Last Service: lista de cosas para el guion V8

Base: `The_Last_Service_Guion_Final_V7_Corregido.xlsx`. El V8 se tiene que entregar en el mismo Excel y con el mismo formato (ver la sección 4), para que el juego lo pueda leer sin tocar código.

## 1. Problemas de diálogo a corregir

1. **Noche 3, entrada de Kaoru (N3_E04_L010 a L013).** El protagonista pregunta "¿Conocías a Reina de antes?" y Kaoru habla de ella en tercera persona ("La vi crecer en el trabajo…"), pero Reina está sentada en la barra en ese momento y no dice nada. Opciones: que Reina reaccione (una o dos líneas), que Kaoru le hable a ella directamente, o mover la charla a un momento en que Reina no esté.
2. **Noche 4, entrada de Tomo (N4_E03_L004 a L010).** Tomo habla de "la foto de Haru" y de lo que vio después de las 22:40, mientras Haru está en la barra (entró en N4_E02 y no se fue). Haru no reacciona. Igual que el punto 1: que Haru intervenga o que Tomo le hable a él.
3. **Revisar el mismo patrón en todo el guion:** un personaje que habla de otro que está presente sin que ese otro reaccione. Casos más leves que conviene mirar:
   - N2_E04_L002: Mika dice "el bolso de Haru" con Haru presente.
   - N3_E06_L022: Mika dice "Tomo recordó algo útil" con Tomo presente.
4. **Mantener la corrección de V7** en N3_E05_L013: "Fumio se retira. Haru permanece un momento mirando el plato de Mika."
5. **Pedidos pendientes.** En 6 noches un pedido queda anotado y se cocina más tarde (N1_E02_L014, N2_E02_L022, N3_E02_L018, N4_E02_L019, N5_E03_L015, N7_E02_L016). Hoy el juego agrega una línea de transición (borrador mío) justo antes de cocinarlo, para que no aparezca de golpe. Pasar estas líneas al guion como filas normales (revisarlas o reescribirlas), y que el cliente retome su pedido con una línea antes de la ventana de cocina:
   - Después de N1_E02_L013, Tomo: "Sin apuro, eh. Hacémelo cuando puedas; todavía estoy procesando el día."
   - Antes de N1_E06_L001, Tomo: "Bueno, ahora sí: mi estómago acaba de presentar una queja formal. ¿Sale ese arroz con huevo?"
   - Antes de N2_E06_L001, Haru: "Ahora sí tengo hambre. ¿Sale ese arroz con verduras?"
   - Antes de N3_E06_L001, Tomo: "¿Ya se liberó el fuego? Mi arroz con huevo me viene llamando hace rato."
   - Antes de N4_E07_L001, Haru: "Ya se despejó la barra. Si podés, ahora sí el arroz con verduras."
   - Antes de N5_E07_L001, Reina: "Ahora sí, si podés, el caldo. Creo que ya estoy lista para comer algo."
   - Antes de N7_E07_L001, Tomo: "Llegó el momento histórico, chef: Tomo Supremo 2.0, cuando quieras."
6. **Revisar que ninguna celda quede cortada:** textos que terminan sin punto final o empiezan en minúscula. En V7 hubo 7 casos.

## 2. Textos nuevos que hacen falta

1. **Texto final de cada final (A, B y C).** Se lee como texto que sube por la pantalla al terminar la noche 7, antes del cartel de "Fin". Para cada final: un título corto y un texto de unas 120 a 220 palabras, en 3 a 6 párrafos cortos, que cuente qué pasó después con cada personaje y qué entendió el jugador.
   - A = Comprensión limitada (no llegó a las deducciones clave).
   - B = Comprensión parcial (D01 + D03: entendió lo de Haru y el anexo, pero no lo de Reina).
   - C = Comprensión casi completa (D02 + D03 + D04 + D05). Reina confiesa solo en este final.

   Entregar aparte (no va en el Excel): se carga en `Data/endings.json`.
2. **Diario de cada noche (opcional revisar).** Hoy hay 7 titulares de borrador (titular + bajada + cuerpo de 1 o 2 frases). Si se reescriben, que no adelanten pistas antes de que el jugador las consiga, sobre todo en las noches 5 y 6.
   1. EXPLOSIÓN EN LA ESTACIÓN
   2. LA CÁMARA CAPTÓ A UN JOVEN CON UN BOLSO
   3. ¿A QUÉ HORA SALÍA EL ÚLTIMO TREN?
   4. EL CASO PARECE CERRADO
   5. PERITOS REVISAN LA ESTACIÓN
   6. HABÍA ADVERTENCIAS PREVIAS
   7. LA ESTACIÓN VUELVE A ABRIR

## 3. Cosas que el guion tiene que mantener

- **Verdad fija:** Reina intervino el anexo de servicio para forzar un cierre, creyendo que el último tren (22:30) ya había salido. Se demoró y a las 22:43 seguía ahí. El almacenamiento irregular empeoró todo. La explosión fue a las 22:46 y murió Eiji Morita. Haru solo se llevó una placa histórica. Kaoru ignoró advertencias.
- **Preguntas de deducción D01 a D05:** están fijas en el juego. Si el V8 cambia algún hecho (horarios, quién hizo qué, el anexo, la carta), avisar, porque hay que actualizar las preguntas.
- **Finales:** C si D02+D03+D04+D05; B si D01+D03; si no, A. C tiene prioridad sobre B, y B sobre A.
- **Elección de apoyo** en las noches 2 a 5, después de servir, con dos opciones. La opción elegida abre una charla privada al final de la noche (ramas A / B).
- **Cada plato tiene 2 reacciones:** una si acertó el condimento favorito (IF) y otra si no (ELSE).
- **`{nombre}`** = nombre del jugador. Se escribe así, con llaves y en minúscula. Hoy aparece en 3 líneas de la noche 1.
- **Cada personaje que entra tiene que salir** (ENTRADA / SALIDA) antes de que termine la noche.

## 4. Reglas de formato (para que el convertidor siga funcionando)

- **Hojas y columnas:** mismas hojas (00_Guia, 01 a 07 noches, 08_Tablero, 09_Cocina, 10_Apoyos, 12_Direccion_Escenas) y mismas columnas y en el mismo orden: Escena (A), Voz (B), Diálogo (C), Momento (F), Pista (J), Expresión (M), Flujo (N), Evento (O), Actor (P), Personajes presentes (Q), Orden global (S), Rama (T), ID línea (U). Las filas de datos empiezan en la fila 6 y la escena empieza con "N".
- **Voz:** Kaoru, Reina, Tomo, Haru, Mika, Protagonista, Narrador, Sistema, Jugador - elección, Fumio (voz), Sota (teléfono). Otra voz no se reconoce.
- **Expresión** (solo en líneas de personajes): neutral, happy, sad, surprised, uncomfortable.
- **Evento:** DIALOGO, SALUDO, PEDIDO, PEDIDO_PENDIENTE, DESPEDIDA, ENTRADA, SALIDA, COCINA_ELEGIR, COCINA_ESPERA, COCINA_FONDO, COCINA_FIN, COCINA_SERVIR, REACCION, PISTA_UNLOCK, PISTA_UPDATE, DEDUCCION, ELECCION, TABLERO_UNLOCK.
- **ENTRADA / SALIDA:** el personaje va en la columna Actor.
- **COCINA_ELEGIR:** el texto tiene que tener la forma "… para <plato> de <Personaje>: …". Platos válidos: arroz con caldo, caldo con huevo, arroz con huevo, arroz con verduras, sopa de verduras, Tomo Supremo / Tomo Supremo 2.0. Un plato nuevo hay que avisarlo.
- **COCINA_ESPERA:** Flujo COOK_WAIT_SHORT (espera corta) o COOK_WAIT_START (la charla de fondo, filas COCINA_FONDO, corre mientras se cocina).
- **REACCION:** Flujo IF_SPICE_<CONDIMENTO> / ELSE_SPICE_<CONDIMENTO> (por ejemplo IF_SPICE_TOASTED_SESAME).
- **ELECCION:** el texto lleva las dos opciones así: [A] «…» [B] «…».
- **PISTA_UNLOCK / PISTA_UPDATE / DEDUCCION:** el id (P01 a P13, D01 a D06) en la columna Pista, o entre corchetes en el texto, por ejemplo [P03].
- **Rama:** TODAS, A, B, FINAL_A, FINAL_B, FINAL_C, NO_FINAL_C.
- **Personajes presentes:** quién queda en la barra después de esa fila, separados por coma ("Haru, Kaoru"), "—" si no hay nadie. Si depende de la rama: "A: Haru, Kaoru / B: Kaoru" (también sirven "C:" y "NO_C:"). Tiene que coincidir con las entradas y salidas: el convertidor avisa si no.
- **Orden global:** número que define el orden real de las filas en la noche.
- **ID línea:** único, con la forma N<noche>_E<escena>_L<línea> (por ejemplo N3_E04_L010).
- **Tablero (08_Tablero):** id en la columna A (P01… / D01…), texto en B, escena en C y requisitos en D (para las D, los P/D que necesita antes del ";").
