"""
Convierte el guion de producción V6/V7 (Excel) en Assets/_Game/Resources/Data/story.json.

Uso:  python Tools/convertir_guion.py "Guion/The_Last_Service_Guion_Final_V8_Corregido.xlsm"
Requiere: pip install openpyxl

V6 es lineal y por eventos: cada fila de las hojas 01..07 es una línea que el juego ejecuta en
"Orden global" (columna S). La columna "Evento" (O) dice qué hace el juego:
  DIALOGO / SALUDO / PEDIDO / PEDIDO_PENDIENTE / DESPEDIDA   -> línea de diálogo
  ENTRADA  -> entra el actor (puerta + aparece el retrato)    SALIDA -> el actor se va
  COCINA_ELEGIR -> ventana de condimentos                     COCINA_ESPERA -> cartel COCINANDO…
  COCINA_FONDO  -> charla de fondo automática mientras se cocina
  COCINA_FIN / COCINA_SERVIR -> plato listo / servido (el plato aparece en la barra)
  REACCION -> IF_SPICE_X (acertó) o ELSE_SPICE_X (no acertó)
  PISTA_UNLOCK / PISTA_UPDATE / DEDUCCION / TABLERO_UNLOCK -> tablero de anotaciones
  ELECCION -> apoyo A/B de esa noche (flags sideN_A / sideN_B)
La columna "Rama" (T) filtra: TODAS, A, B, FINAL_A/B/C, NO_FINAL_C (y las viejas TABLERO_D05 / TABLERO_NO_D05).
08_Tablero = textos y requisitos de pistas/deducciones.

Al final imprime un control de "Personajes presentes" (columna Q) contra las entradas y salidas,
para detectar filas donde el guion y la puesta en escena no coinciden.
"""
import json
import re
import sys
from pathlib import Path

import openpyxl

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "_Game" / "Resources" / "Data" / "story.json"

# Columnas de las hojas de noche (0 = A)
C_SCENE, C_VOICE, C_TEXT, C_MOMENT, C_CLUE, C_EXPR, C_FLOW, C_EVENT, C_ACTOR, C_PRESENT, C_ORDER, C_BRANCH, C_ID = \
    0, 1, 2, 5, 9, 12, 13, 14, 15, 16, 18, 19, 20

TITLES = {1: "El incidente", 2: "El sospechoso", 3: "Los horarios", 4: "El caso parece cerrado",
          5: "El origen", 6: "Lo que sabían", 7: "La verdad"}
CAST = {"kaoru", "reina", "tomo", "haru", "mika"}
VOICES = {"Protagonista": "player", "Narrador": "", "Sistema": "system", "Jugador - elección": "player",
          "Fumio (voz)": "fumio", "Sota (teléfono)": "sota"}
# Etiquetas cortas que el guion usa en "Personajes presentes" -> nombre de rama
PRESENCE_ALIASES = {"C": "FINAL_C", "NO_C": "NO_FINAL_C"}
EXPRESSIONS = {"unconfortable": "uncomfortable"}
DISHES = {"arroz con caldo": "arroz_caldo", "caldo con huevo": "caldo_huevo", "arroz con huevo": "arroz_huevo",
          "arroz con verduras": "arroz_verduras", "sopa de verduras": "sopa_verduras",
          "tomo supremo": "tomo_supremo", "tomo supremo 2.0": "tomo_supremo"}

# Preguntas de deducción (aprobadas por Santiago). La opción correcta otorga la deducción.
QUESTIONS = {
    "D01": ("TABLERO: ¿Qué explica mejor lo que hizo Haru esa noche?", [
        ("Sacó la placa del depósito y ya estaba afuera antes de la explosión.", True),
        ("Entró con el bolso para dejar algo en el anexo.", False),
        ("Nunca estuvo en la estación: la foto es de otra persona.", False)]),
    "D02": ("TABLERO: ¿Qué no encaja entre el horario y lo que pasó?", [
        ("El tren salió antes de hora y la estación quedó vacía.", False),
        ("El último tren debía salir 22:30, pero a las 22:43 seguía ahí.", True),
        ("Esa noche no circuló ningún tren por el mantenimiento.", False)]),
    "D03": ("TABLERO: ¿Dónde empezó realmente el problema?", [
        ("En el andén, donde estaba el tren.", False),
        ("En la vía, por una falla del propio tren.", False),
        ("En el anexo de servicio, donde había cajas guardadas donde no debían.", True)]),
    "D04": ("TABLERO: ¿Qué une la carta con lo que contó Reina?", [
        ("Avisó de los riesgos, nadie respondió, y pensó en forzar que pararan el servicio.", True),
        ("Reina escribió las denuncias después de la explosión para cubrirse.", False),
        ("Kaoru escribió la carta para culpar a Reina.", False)]),
    "D05": ("TABLERO: ¿Quién pudo intervenir el anexo, y por qué?", [
        ("Haru: la cámara lo muestra entrando con un bolso.", False),
        ("Reina: conocía el acceso de servicio, creía que la estación estaba vacía y quería forzar el cierre.", True),
        ("Kaoru: sabía de las denuncias y prefirió no hacer nada.", False)]),
}
WRONG_ANSWER = "Lo anotás igual, pero algo no termina de encajar."


def cell(row, i):
    v = row[i] if i < len(row) else None
    return "" if v is None else str(v).strip()


def char_id(name):
    n = name.strip().lower()
    return n if n in CAST else ""


def parse_presence(text):
    """'Haru, Kaoru' | '—' | 'A: Haru, Kaoru / B: Kaoru' -> [{branch, ids}] ([] si la celda está vacía)."""
    text = text.strip()
    if not text:
        return []
    out = []
    for part in text.split(" / "):
        branch = ""
        m = re.match(r"^([A-Z_0-9]+):\s*(.*)$", part.strip())
        if m:
            branch, part = m.group(1), m.group(2)
        ids = [char_id(x) for x in re.split(r",\s*", part) if x.strip() and x.strip() != "—"]
        out.append({"branch": PRESENCE_ALIASES.get(branch, branch), "ids": [i for i in ids if i]})
    return out


def read_night(ws, number, problems):
    rows = []
    for r in ws.iter_rows(min_row=6, values_only=True):
        if not cell(r, C_SCENE).startswith("N"):
            continue
        rows.append(r)
    rows.sort(key=lambda r: float(cell(r, C_ORDER) or 0))

    lines = []
    for r in rows:
        voice = cell(r, C_VOICE)
        if voice in VOICES:
            speaker = VOICES[voice]
        else:
            speaker = char_id(voice)
            if not speaker:
                problems.append(f"{cell(r, C_ID)}: voz desconocida '{voice}'")
        event = cell(r, C_EVENT)
        flow = cell(r, C_FLOW)
        expr = cell(r, C_EXPR).lower()
        line = {
            "id": cell(r, C_ID),
            "scene": cell(r, C_SCENE),
            "moment": cell(r, C_MOMENT),
            "speaker": speaker,
            "text": cell(r, C_TEXT),
            "expression": EXPRESSIONS.get(expr, expr),
            "ev": event,
            "flow": flow,
            "actor": char_id(cell(r, C_ACTOR)),
            "branch": cell(r, C_BRANCH) or "TODAS",
            "clue": cell(r, C_CLUE),
            "presence": parse_presence(cell(r, C_PRESENT)),
        }
        if event == "COCINA_ELEGIR":
            m = re.search(r"para (.+?) de (\w+)\s*:", line["text"])
            if not m:
                problems.append(f"{line['id']}: no encuentro plato/cliente en «{line['text'][:60]}»")
            else:
                dish_name = m.group(1).strip()
                line["dishName"] = dish_name[0].upper() + dish_name[1:]
                line["dish"] = DISHES.get(dish_name.lower(), "")
                if not line["dish"]:
                    problems.append(f"{line['id']}: plato desconocido '{dish_name}'")
                if not line["actor"]:
                    line["actor"] = char_id(m.group(2))
        if event == "ELECCION":
            line["choices"] = [f"«{t.strip()}»" for _, t in re.findall(r"\[([AB])\]\s*«([^»]+)»", line["text"])]
            if len(line["choices"]) != 2:
                problems.append(f"{line['id']}: la elección no tiene [A] y [B]")
            line["clue"] = f"side{number}"
        if event in ("PISTA_UNLOCK", "PISTA_UPDATE", "DEDUCCION") and not re.match(r"^[PD]\d\d$", line["clue"]):
            m = re.search(r"\[([PD]\d\d)\]", line["text"])
            line["clue"] = m.group(1) if m else ""
        if event == "TABLERO_UNLOCK":
            line["clue"] = "tablero"
        lines.append(line)
    return lines


def read_clues(ws):
    clues = []
    for r in ws.iter_rows(min_row=1, values_only=True):
        cid = cell(r, 0)
        if not re.match(r"^[PD]\d\d$", cid):
            continue
        source = cell(r, 3)
        requires = re.findall(r"[PD]\d\d", source.split(";")[0]) if cid.startswith("D") else []
        clues.append({"id": cid, "text": cell(r, 1), "kind": "deduccion" if cid.startswith("D") else "pista",
                      "scene": cell(r, 2), "source": source, "requires": requires})
    return clues


def check_presence(night, lines, problems):
    """Simula entradas/salidas por rama y compara con la columna de personajes presentes."""
    branch_sets = [{"A"}, {"B"}] if any(l["branch"] in ("A", "B") for l in lines) else [set()]
    if any(l["branch"].startswith("TABLERO") for l in lines):
        branch_sets = [{"TABLERO_D05", "FINAL_C"}, {"TABLERO_NO_D05", "FINAL_A"}]
    if any(l["branch"] in ("FINAL_C", "NO_FINAL_C") for l in lines):
        branch_sets = [{"FINAL_C"}, {"NO_FINAL_C", "FINAL_A"}, {"NO_FINAL_C", "FINAL_B"}]
    for active in branch_sets:
        here = set()
        for l in lines:
            if l["branch"] != "TODAS" and l["branch"] not in active:
                continue
            if l["ev"] == "ENTRADA" and l["actor"]:
                here.add(l["actor"])
            if l["ev"] == "SALIDA" and l["actor"]:
                here.discard(l["actor"])
            if l["speaker"] in CAST and l["speaker"] not in here:
                problems.append(f"N{night} {l['id']}: habla {l['speaker']} pero no está en la barra")
            for p in l["presence"]:
                if p["branch"] and p["branch"] not in active:
                    continue
                if set(p["ids"]) != here:
                    problems.append(f"N{night} {l['id']} ({'/'.join(sorted(active)) or 'TODAS'}): "
                                    f"columna Presentes {sorted(p['ids'])} vs entradas/salidas {sorted(here)}")
        if here:
            problems.append(f"N{night} ({'/'.join(sorted(active)) or 'TODAS'}): al final quedan en la barra {sorted(here)}")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    wb = openpyxl.load_workbook(sys.argv[1], data_only=True)
    problems, nights = [], []
    for ws in wb.worksheets:
        m = re.match(r"^0(\d)_Noche_\d$", ws.title)
        if not m:
            continue
        n = int(m.group(1))
        lines = read_night(ws, n, problems)
        check_presence(n, lines, problems)
        nights.append({"night": n, "title": TITLES.get(n, ""), "lines": lines})
    nights.sort(key=lambda x: x["night"])

    clues = read_clues(wb["08_Tablero"])
    questions = [{"id": cid, "text": q, "options": [t for t, _ in opts],
                  "correct": next(i for i, (_, ok) in enumerate(opts) if ok)}
                 for cid, (q, opts) in QUESTIONS.items()]

    data = {"nights": nights, "clues": clues, "questions": questions, "wrongAnswer": WRONG_ANSWER}
    OUT.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    total = sum(len(x["lines"]) for x in nights)
    print(f"OK: {len(nights)} noches, {total} líneas, {len(clues)} pistas/deducciones -> {OUT}")
    if problems:
        print(f"\n{len(problems)} avisos:")
        for p in problems:
            print("  -", p)


if __name__ == "__main__":
    main()
