# OutlineText

Text aus Umrissen zurückgewinnen. Wenn Schrift als Kurven gespeichert ist, lässt sie sich weder durchsuchen noch markieren noch vorlesen. Das betrifft ePaper-Vektorebenen sowie PDFs und SVGs mit „in Pfade umgewandelter“ Schrift. OutlineText macht daraus wieder Text: Wort für Wort, mit Position auf der Seite und in Lesereihenfolge.

```csharp
var page = OutlinePageJson.Load("seite.json");   // oder: new OutlinePage(w, h).Add(outline, x, y, scale)
var engine = new OutlineTextEngine(new TesseractCliRecognizer());

var result = await engine.ReadAsync(page);

Console.WriteLine(result.Page.Text);              // Blöcke in Lesereihenfolge
foreach (var word in result.Page.Words)           // jedes Wort mit Rechteck, Glyphen und Konfidenz
    Highlight(word.Bounds);
```

## Warum nicht einfach OCR auf einen Screenshot?

Weil die Vektorebene viel mehr weiß als ein Bild:

| | Screenshot-OCR | OutlineText |
|---|---|---|
| Glyphen finden | Segmentierung im Bild, mit Fehlern bei enger Schrift | jede Glyphe ist eine eigene Form mit exaktem Rechteck |
| Gleiche Buchstaben | jedes Vorkommen wird neu geraten | gleiche Form = gleicher Buchstabe, auf der ganzen Seite |
| Zeilen, Spalten | aus Pixeln geschätzt | aus exakten Glyphen-Rechtecken berechnet |
| Auflösung | so gut wie der Screenshot | beliebig: Glyphen werden in idealer Größe gezeichnet |
| Ergebnis | Text mit ungefähren Boxen | Text mit exakten Boxen und den Formen jedes Wortes |

## So funktioniert es

1. **Glyphen auswählen.** Formen, die wie Glyphen aussehen, also weder Bilder noch Linien.
2. **Layout analysieren.** Aus Glyphen werden Wörter, Zeilen und Blöcke. Alle Schwellen sind relativ zur Glyphengröße, sodass dasselbe für 7-pt-Text und 60-pt-Schlagzeilen gilt.
   - **Spaltenrinnen statt Lückenbreite.** Eine Lücke trennt Spalten nur, wenn dahinter eine Spaltenkante liegt. An einer Spaltenkante beginnen fast alle Nachbarzeilen exakt an derselben x-Position. Gedehnte Wortabstände im Blocksatz wandern dagegen von Zeile zu Zeile, auch wenn sie breiter sind als die Rinne.
   - **Lesereihenfolge** per rekursivem XY-Schnitt. Zuerst wird an Spalten geschnitten, nur wenn keine Spalte durchgeht, horizontal an der breitesten Lücke. Absätze, die in Nachbarspalten zufällig auf gleicher Höhe enden, werden so nicht quer gelesen.
3. **Zeilenbögen zeichnen.** Jede Zeile wird gerade und in einheitlicher Glyphenhöhe (40 px) auf einen Bogen gerastert. Ein Bogen ist höchstens so groß, wie der Erkenner annimmt (`ITextRecognizer.MaxImageSize`). Längere Seiten verteilen sich auf mehrere Bögen, überbreite Zeilen werden kleiner gezeichnet. Dafür gibt es einen eigenen Scanline-Rasterizer mit 4×4-Supersampling, ohne native Abhängigkeit.
4. **Erkennen.** Ein `ITextRecognizer` liest die Bögen. Mitgeliefert ist `OutlineText.Tesseract`, das die Tesseract-Kommandozeile aufruft (Tesseract 4 oder 5, ohne native Bindung).
5. **Abstimmen.** Erkannte Wörter werden über ihre Lage den Layout-Wörtern zugeordnet, und jede Glyphe stimmt für ihren Buchstaben. Jede Form erhält per Mehrheitsentscheid genau einen Buchstaben, und der gilt dann überall auf der Seite. Einzelne Lesefehler werden so überstimmt.
6. **Text zusammensetzen.** Gleiche Formen werden gleich gelesen. Bindestriche, Halbgeviert- und Geviertstriche werden an ihrer tatsächlichen Länge unterschieden. Trennungen werden wieder zusammengefügt („Bürger-“ + „meister“), Ergänzungsstriche bleiben stehen („Fußgänger- und Radbrücke“).

## Projekte

| Projekt | Inhalt |
|---|---|
| `OutlineText` | Engine, Geometrie (SVG-Pfade), Rasterizer, Layout, Abstimmung. Keine Abhängigkeiten. |
| `OutlineText.Tesseract` | `TesseractCliRecognizer`: Tesseract als externer Prozess (`TesseractOptions`: Sprache, Seitensegmentierung, Variablen) |
| `OutlineText.Cli` | `dotnet run --project src/OutlineText.Cli -- seite.json [--lang deu] [--words]` |

### Eingabeformat

Seiten lassen sich im Code aufbauen (`OutlinePage.Add`) oder als JSON laden:

```json
{
  "width": 595, "height": 842,
  "outlines": { "a": "M 0 0 L 10 0 ... Z" },
  "shapes": [ ["a", 72.0, 100.5], ["a", 80.3, 100.5, 1.25] ]
}
```

Umrisse sind SVG-Pfaddaten mit y nach unten. Jede Form ist ein Umriss-Schlüssel mit Versatz und optionaler Skalierung.

## Entwicklung

Voraussetzungen: .NET 10 SDK, für die Ende-zu-Ende-Tests `tesseract-ocr` und `tesseract-ocr-deu`. Ohne Tesseract werden diese Tests übersprungen.

```sh
dotnet test OutlineText.slnx
```

Die Testseiten in `tests/OutlineText.Tests/Fixtures` erzeugt `tools/make_page.py` mit fontTools und Liberation-Schriften. Das Skript setzt Schlagzeile, Unterzeile und Spalten mit Glyphen-Umrissen und schreibt den Sollwert-Text daneben:

```sh
python3 tools/make_page.py tests/OutlineText.Tests/Fixtures/zeitung.json
python3 tools/make_page.py tests/OutlineText.Tests/Fixtures/blocksatz.json --body sans --size 8 --columns 4 --justify --indent
```

| Testseite | Inhalt | Ergebnis |
|---|---|---|
| `zeitung` | 3 Spalten Serif 9,5 pt, Flattersatz | fehlerfrei |
| `blocksatz` | 4 Spalten Sans 8 pt, Blocksatz mit Wortabständen bis 19 pt (breiter als die 12-pt-Rinne), Einzüge | fehlerfrei |
| `zeitung` mit verfälschter Erkennung (jedes 8. Wort) | Mehrheitsentscheid gegen Lesefehler | 0,19 % Zeichenfehler |
