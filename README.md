# KNX Reader

Windows-Desktopanwendung zur grafischen Darstellung von KNX-ETS-Projektdateien.

## Funktionen

- Öffnen einer ETS6-Datei mit der Endung `.knxproj`
- Darstellung von Bereichen, Linien und Teilnehmern
- Grüne, pfeilfreie Buslinien mit schematischen Kopplern und Spannungsversorgungen, falls diese nicht in der ETS-Datei stehen
- Vorschau mit Zoom, Zoomen mit `Strg + Mausrad` und "Passend"
- Verschieben von Knoten per Drag-and-Drop
- Teilnehmer-Kästchen in übersichtlichen Reihen und Linienästen
- Export als skalierbares, großformatiges PDF-Schema

## Start

```powershell
dotnet run --project KNXReader\KNXReader.csproj
```
