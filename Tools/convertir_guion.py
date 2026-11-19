"""
Convierte el guion (Excel) en Assets/_Game/Resources/Data/story.json.

Uso:  python Tools/convertir_guion.py "ruta/The_Last_Service_Guion_7_Noches.xlsx" [extras.xlsx]
Requiere: pip install openpyxl

extras.xlsx (opcional; por defecto Guion/The_Last_Service_Extras_Comida.xlsx) tiene las líneas
que aparecen solo cuando la comida sale excelente. Filas con Estado QA = "Borrar" se ignoran.

Las hojas 01..07 son las noches; 08_Tablero da los textos de pistas para la libreta.
Lo que el Excel describe en prosa (pedidos, condiciones, finales) se define abajo en OVERRIDES.
"""
import json
import re
import sys
from pathlib import Path

import openpyxl

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "_Game" / "Resources" / "Data" / "story.json"

PHASES = ["Apertura", "Primer servicio", "Mitad", "Últimos pedidos", "Cierre", "Epílogo"]
TYPES = {"Principal": "principal", "Opcional": "opcional", "Ambiental": "ambiental",
         "Condicional": "condicional", "Final variable": "final"}
CAST = {"Kaoru": "kaoru", "Reina": "reina", "Tomo": "tomo", "Haru": "haru", "Mika": "mika"}
VOICES = {"Fumio (voz)": "fumio", "Sota (teléfono)": "sota"}

# Pedido: escena -> (orden de la línea DESPUÉS de la cual se cocina, plato)
ORDERS = {
    "N1_E02": (9, "arroz_huevo"), "N1_E03": (4, "sopa_verduras"), "N1_E04": (6, "arroz_verduras"),
    "N1_E05": (1, "caldo_huevo"),
    "N2_E02": (14, "arroz_verduras"), "N2_E03": (11, "arroz_huevo"), "N2_E04": (9, "sopa_verduras"),
    "N2_E05": (11, "caldo_huevo"),
    "N3_E01": (13, "sopa_verduras"), "N3_E02": (11, "arroz_huevo"),
    "N4_E02": (12, "arroz_verduras"), "N4_E03": (10, "arroz_huevo"), "N4_E04": (5, "sopa_verduras"),
    "N4_E06": (10, "caldo_huevo"),
    "N5_E03": (10, "caldo_huevo"), "N5_E05": (3, "tomo_supremo"),
    "N6_E02": (14, "arroz_caldo"), "N6_E04": (12, "arroz_huevo"), "N6_E05": (8, "sopa_verduras"),
    "N6_E06": (8, "arroz_verduras"),
    "N7_E04": (8, "sopa_verduras"),
}

# Requisitos de las deducciones (líneas de Sistema con D0x). Solo se muestran/otorgan si se cumplen.
DEDUCTIONS = {
    "D01": {"requires": ["P02", "P03", "P06"]},
    "D02": {"requires": ["P04", "P05"]},
    "D03": {"requires": ["P08", "P09"]},
    "D04": {"requires": ["P12", "P13"]},
    "D05": {"requires": ["P05", "P08", "P12"], "requiresAny": ["P07", "P13"]},
    "D06": {"requires": ["D02", "D03", "D04", "D05"]},
}

# Condiciones de escenas y grupos exclusivos (se juega la primera del grupo que cumpla).
SCENES = {
    "N6_E07": {"requires": ["P04", "P05", "P12"]},
    "N7_E06A": {"requires": ["D05"], "group": "n7_reina"},
    "N7_E06B": {"group": "n7_reina"},
    "N7_E08C": {"requires": ["D02", "D03", "D04", "D05"], "group": "final"},
    "N7_E08B": {"requires": ["D01", "D03"], "group": "final"},
    "N7_E08A": {"group": "final"},
}
# Orden de prioridad dentro de los grupos (el Excel lista A, B, C; el final C se evalúa primero).
GROUP_ORDER = {"final": ["N7_E08C", "N7_E08B", "N7_E08A"]}


# Inserciones del nombre del jugador: (escena, orden) -> (texto original, texto nuevo)
NAME_INSERTS = {
    ("N1_E02", 1): ("Traigo novedades terribles", "{nombre}, traigo novedades terribles"),
    ("N1_E07", 3): ("No conviertas", "{nombre}, no conviertas"),
    ("N4_E06", 10): ("Perdón. A vos", "Perdón, {nombre}. A vos"),
    ("N7_E01", 7): ("Si descubrís algo, decidí", "Si descubrís algo, {nombre}, decidí"),
    ("N7_E05", 8): ("Eso espero. Te estoy", "Eso espero, {nombre}. Te estoy"),
}

DEFAULT_EXTRAS = ROOT / "Guion" / "The_Last_Service_Extras_Comida.xlsx"


def speaker_id(voice):
    if voice == "Narrador":
        return ""
    if voice == "Protagonista":
        return "player"
    if voice == "Sistema":
        return "system"
    return CAST.get(voice) or VOICES.get(voice) or voice.lower()


def load_extras(path):
    extras = {}
    if not path or not Path(path).exists():
        return extras
    ws = openpyxl.load_workbook(path, data_only=True).worksheets[0]
    for row in ws.iter_rows(min_row=2, values_only=True):
        row = [cell(c) for c in row[:5]] + [""] * 5
        sid, _, voice, text, status = row[:5]
        if not sid or not text or status.lower() == "borrar":
            continue
        extras.setdefault(sid, []).append((voice, text))
    return extras


def cell(v):
    return "" if v is None else str(v).strip()


def parse_choice(text):
    parts = re.findall(r"\[([A-Z])\]\s*«([^»]+)»", text)
    return parts or [("A", text)]


def convert(xlsx, extras_path=None):
    wb = openpyxl.load_workbook(xlsx, data_only=True)
    extras = load_extras(extras_path or DEFAULT_EXTRAS)
    nights = []
    for ws in wb.worksheets:
        m = re.match(r"0(\d)_Noche_(\d)", ws.title)
        if not m:
            continue
        number = int(m.group(2))
        header = cell(ws.cell(1, 1).value)
        title = header.split("/")[-1].strip().capitalize() if "/" in header else header
        scenes = {}
        for row in ws.iter_rows(min_row=5, values_only=True):
            row = [cell(c) for c in row[:12]] + [""] * max(0, 12 - len(row))
            sid, voice, text, order, block, moment, kind, activation, cond, clue = row[:10]
            if not sid or sid == "Escena" or not text:
                continue
            s = scenes.setdefault(sid, {"id": sid, "title": block, "phase": PHASES.index(moment),
                                        "type": TYPES[kind], "activation": activation, "rows": []})
            s["rows"].append((int(float(order)) if order else len(s["rows"]) + 1, voice, text, clue))

        out_scenes = []
        for sid, s in scenes.items():
            rows = sorted(s["rows"], key=lambda r: r[0])
            participants = []
            for _, voice, _, _ in rows:
                if voice in CAST and CAST[voice] not in participants:
                    participants.append(CAST[voice])
            nodes = []
            order_at = ORDERS.get(sid)
            for i, (num, voice, text, clue) in enumerate(rows):
                node = {"id": f"n{num}", "next": f"n{rows[i + 1][0]}" if i + 1 < len(rows) else ""}
                if voice == "Jugador - elección":
                    node["speaker"] = "player"
                    node["text"] = ""
                    node["choices"] = [{"text": t, "next": node["next"], "setFlag": f"{sid}_{k}"}
                                       for k, t in parse_choice(text)]
                elif voice == "Sistema":
                    node["speaker"] = "system"
                    node["text"] = text
                    if clue:
                        node["setFlag"] = clue
                        if clue in DEDUCTIONS:
                            node.update(DEDUCTIONS[clue])
                    elif "TABLERO DESBLOQUEADO" in text:
                        node["setFlag"] = "tablero"
                elif voice == "Narrador":
                    node["speaker"] = ""
                    node["text"] = text
                elif voice == "Protagonista":
                    node["speaker"] = "player"
                    node["text"] = text
                else:
                    node["speaker"] = CAST.get(voice) or VOICES.get(voice) or voice.lower()
                    node["text"] = text
                ins = NAME_INSERTS.get((sid, num))
                if ins and ins[0] in node.get("text", ""):
                    node["text"] = node["text"].replace(ins[0], ins[1], 1)
                if order_at and order_at[0] == num:
                    node["order"] = order_at[1]
                nodes.append(node)

            extra = SCENES.get(sid, {})
            host = participants[0] if participants and s["type"] in ("opcional", "principal") else ""
            out_scenes.append({
                "id": sid, "title": s["title"], "phase": s["phase"], "type": s["type"],
                "host": host, "participants": participants,
                "requires": extra.get("requires", []), "requiresAny": extra.get("requiresAny", []),
                "group": extra.get("group", ""),
                "conversation": {"id": sid, "owner": host, "nodes": nodes},
                "onGreat": {"id": sid + "_excelente", "owner": host, "nodes": [
                    {"id": f"x{i + 1}", "speaker": speaker_id(v), "text": t,
                     "next": f"x{i + 2}" if i + 1 < len(extras.get(sid, [])) else ""}
                    for i, (v, t) in enumerate(extras.get(sid, []))]},
            })

        for group, order in GROUP_ORDER.items():
            members = [sc for sc in out_scenes if sc["group"] == group]
            if members:
                first = out_scenes.index(members[0])
                rest = [sc for sc in out_scenes if sc["group"] != group]
                members.sort(key=lambda sc: order.index(sc["id"]))
                out_scenes = rest[:first] + members + rest[first:]
        nights.append({"night": number, "title": title, "scenes": out_scenes})

    clues = []
    if "08_Tablero" in wb.sheetnames:
        for row in wb["08_Tablero"].iter_rows(min_row=4, values_only=True):
            cid, text = cell(row[0]), cell(row[1])
            if re.match(r"^[PD]\d\d$", cid):
                clues.append({"id": cid, "text": text, "kind": "pista" if cid[0] == "P" else "deduccion"})

    nights.sort(key=lambda n: n["night"])
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps({"nights": nights, "clues": clues}, ensure_ascii=False, indent=1), encoding="utf-8")
    total = sum(len(n["scenes"]) for n in nights)
    print(f"OK: {len(nights)} noches, {total} escenas, {len(clues)} pistas -> {OUT}")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    convert(sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else None)
