#!/usr/bin/env python3
"""Sets a newspaper-like test page from real font outlines and writes it as OutlineText JSON.

    python3 tools/make_page.py <out.json> [--body serif|sans] [--size 9.5] [--columns 3] [--justify] [--indent]

Next to the JSON it writes <out>.txt with the expected text in reading order (blocks separated by
blank lines), which the tests compare the recognised text against. The text is set with fontTools
from Liberation fonts (SIL Open Font License), so the outlines are what a real vector layer holds:
one outline per glyph and size, placed many times.
"""
import json
import sys
from pathlib import Path

from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont

FONTS = Path("/usr/share/fonts/truetype/liberation")

HEADLINE = "Neue Brücke über die Weser soll 2029 fertig sein"
SUBHEAD = "Stadt und Land einigen sich auf Finanzierung – Anwohner fordern mehr Lärmschutz"

PARAGRAPHS = [
    "Die neue Fußgänger- und Radbrücke zwischen der Neustadt und dem Stadtwerder soll im Frühjahr 2029 "
    "eröffnet werden. Darauf haben sich Senat und Bund am Montag verständigt. Die Kosten werden auf "
    "rund 48 Millionen Euro geschätzt, etwa ein Drittel davon übernimmt der Bund.",
    "„Wir haben lange auf diese Verbindung gewartet“, sagte die Ortsamtsleiterin nach der Sitzung. "
    "Besonders für Schülerinnen und Schüler werde der Weg zur Schule deutlich kürzer und sicherer.",
    "Kritik kommt dagegen von einer Bürgerinitiative am Deich. Sie befürchtet, dass während der "
    "Bauzeit von gut drei Jahren schwere Fahrzeuge durch die engen Straßen fahren. Die Behörde "
    "kündigte an, die Baustelle über das Wasser zu versorgen, wo immer das möglich sei.",
    "Der Entwurf stammt von einem Büro aus Hamburg. Die Brücke wird 312 Meter lang und an der "
    "breitesten Stelle 6,5 Meter breit. Geplant sind Sitzstufen am Ufer, eine neue Beleuchtung und "
    "zwei Aufzüge, damit auch Menschen mit Rollator oder Kinderwagen bequem hinaufkommen.",
    "Bis zum Sommer sollen die Pläne öffentlich ausliegen. Einwände können schriftlich oder per "
    "E-Mail beim Amt für Straßen und Verkehr eingereicht werden. Eine Informationsveranstaltung ist "
    "für den 17. März im Bürgerhaus geplant; Beginn ist um 18.30 Uhr.",
    "Auch der Fährverkehr soll während der Bauzeit weiterlaufen. Die Verkehrsbetriebe prüfen, ob "
    "zusätzliche Abfahrten am Wochenende möglich sind. Genaue Zahlen will man im Herbst vorlegen.",
]


class Font:
    def __init__(self, file):
        self.font = TTFont(FONTS / file)
        self.glyphs = self.font.getGlyphSet()
        self.cmap = self.font.getBestCmap()
        self.units = self.font["head"].unitsPerEm
        self.hmtx = self.font["hmtx"]

    def glyph(self, char):
        return self.cmap.get(ord(char))

    def advance(self, char, size):
        name = self.glyph(char)
        return 0 if name is None else self.hmtx[name][0] * size / self.units

    def path(self, char, size):
        name = self.glyph(char)
        pen = SVGPathPen(self.glyphs)
        scale = size / self.units
        # Font units are y-up; the page is y-down.
        self.glyphs[name].draw(TransformPen(pen, (scale, 0, 0, -scale, 0, 0)))
        return pen.getCommands()


class Page:
    def __init__(self, width, height):
        self.width, self.height = width, height
        self.outlines, self.keys, self.shapes = {}, {}, []

    def text(self, font, size, x, baseline, text):
        for char in text:
            if char != " " and font.glyph(char) is not None:
                key = (id(font), char, size)
                if key not in self.keys:
                    path = font.path(char, size)
                    if path:
                        self.keys[key] = f"g{len(self.keys)}"
                        self.outlines[self.keys[key]] = path
                if key in self.keys:
                    self.shapes.append([self.keys[key], round(x, 3), round(baseline, 3)])
            x += font.advance(char, size)
        return x

    def width_of(self, font, size, text):
        return sum(font.advance(c, size) for c in text)

    def flow(self, font, size, leading, x, y, width, text, justify=False, indent=0.0):
        """Left aligned or justified lines, the first one indented; returns them and the last baseline."""
        words, lines, line = text.split(" "), [], ""
        for word in words:
            candidate = word if not line else f"{line} {word}"
            room = width - (indent if not lines else 0)
            if self.width_of(font, size, candidate) <= room:
                line = candidate
            else:
                lines.append(line)
                line = word
        if line:
            lines.append(line)
        for index, line_text in enumerate(lines):
            y += leading
            start = x + (indent if index == 0 else 0)
            room = width - (indent if index == 0 else 0)
            words_in_line = line_text.split(" ")
            if justify and index < len(lines) - 1 and len(words_in_line) > 1:
                # Spread the remaining width over the word gaps, as justified newspaper text does.
                extra = (room - self.width_of(font, size, line_text)) / (len(words_in_line) - 1)
                cursor = start
                for word in words_in_line:
                    cursor = self.text(font, size, cursor, y, word) + font.advance(" ", size) + extra
            else:
                self.text(font, size, start, y, line_text)
        return lines, y

    def json(self):
        return {"width": self.width, "height": self.height, "outlines": self.outlines, "shapes": self.shapes}


def main():
    out = Path(sys.argv[1])

    def option(name, default):
        return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default

    body_size = float(option("--size", "9.5"))
    columns = int(option("--columns", "3"))
    justify = "--justify" in sys.argv
    indent = body_size if "--indent" in sys.argv else 0.0

    serif = Font("LiberationSerif-Regular.ttf")
    bold = Font("LiberationSans-Bold.ttf")
    sans = Font("LiberationSans-Regular.ttf")
    body = sans if option("--body", "serif") == "sans" else serif

    page = Page(595, 842)
    margin, gutter = 36, 12
    column_width = (page.width - 2 * margin - (columns - 1) * gutter) / columns

    expected = []

    _, y = page.flow(bold, 26, 30, margin, margin, page.width - 2 * margin, HEADLINE)
    expected.append(HEADLINE)
    _, y = page.flow(sans, 12, 16, margin, y + 4, page.width - 2 * margin, SUBHEAD)
    expected.append(SUBHEAD)

    top = y + 18
    # Read column by column: the paragraphs in the order they are placed.
    per_column = [[] for _ in range(columns)]
    for index, paragraph in enumerate(PARAGRAPHS):
        per_column[index * columns // len(PARAGRAPHS)].append(paragraph)

    for column, items in enumerate(per_column):
        x = margin + column * (column_width + gutter)
        y = top
        for paragraph in items:
            _, y = page.flow(body, body_size, body_size * 1.22, x, y, column_width, paragraph, justify, indent)
            y += body_size * 0.8
            expected.append(paragraph)

    out.write_text(json.dumps(page.json(), ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    out.with_suffix(".txt").write_text("\n\n".join(expected) + "\n", encoding="utf-8")
    print(f"{out}: {len(page.shapes)} glyphs, {len(page.outlines)} outlines")


if __name__ == "__main__":
    main()
