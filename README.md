# Automatisierter Smoke-Test mit TIA Portal und PLCSIM Advanced

Dieses kleine C#-Projekt verbindet TIA Portal Openness mit PLCSIM Advanced Runtime. Es liest Eingangssignale aus einer CSV-Datei, führt die simulierte S7-CPU zyklusweise aus und schreibt die ausgewählten Ausgangssignale in eine Ergebnisdatei.

## Voraussetzungen

- TIA Portal V20
- PLCSIM Advanced
- .NET-SDK in einer Version, die zu den Siemens-Assemblies passt
- Siemens-Runtime-/Openness-DLLs in den Projektreferenzen
- Ein lokales TIA-Projekt mit der CPU `PLC_1`
- Eine virtuelle PLC-Instanz namens `plc_test3`

## CSV-Eingang

Die Datei `inputs.csv` hat folgendes Format:

```csv
t;inA:Int16;inB:Int16
0.0;0;0
0.5;10;5
1.0;100;-20
```

Die erste Spalte enthält entweder eine Zeit in Sekunden oder einen ISO-8601-Zeitstempel. Weitere Spalten bestehen aus `TagName:Datentyp`. Unterstützte Datentypen sind `Bool`, `Int16`, `Int32`, `Real` und `LReal`.

ISO-8601-Zeitstempel werden ab dem ersten Messpunkt auf die relative SPS-Zeit normalisiert:

```csv
t;inA:Int16;inB:Int16
2026-12-14T10:00:00.000Z;0;0
2026-12-14T10:00:00.500Z;10;5
2026-12-14T10:00:01.000Z;100;-20
```

Die erste Zeile beginnt intern bei 0 Sekunden, danach folgen 0,5 Sekunden und 1,0 Sekunden. Verwende nicht gleichzeitig Zahlen und Zeitstempel in derselben CSV-Datei.

## Konfiguration

Passe in `Automation.cs` in der Klasse `Config` die folgenden Werte an:

- `SimInstanceName`: Name der virtuellen PLCSIM-CPU, zum Beispiel `plc_test3`
- `PlcSoftwareName`: Name der PLC-Software im TIA-Projekt, zum Beispiel `PLC_1`
- `TagA`, `TagB`, `TagC`: SPS-Tags für Eingänge und Ausgang
- `ProjectPath`: vollständiger Pfad zur `.ap20`-Projektdatei
- `InputCsv`: vollständiger Pfad zur Eingabe-Zeitreihe
- `ResultCsv`: vollständiger Pfad für die erzeugte Ergebnisdatei
- `CycleTime_ns`: virtuelle SPS-Zykluszeit in Nanosekunden
- `PlotHtml`: Pfad zur interaktiven Plotly-Ausgabe im Browser

Die Beispiel-Zykluszeit beträgt `10_000_000` ns, also 10 ms.

## CSV-Datei vorbereiten

1. Öffne `inputs.csv` oder erstelle eine neue Datei mit derselben Struktur.
2. Verwende als Trennzeichen `;` und als Dezimaltrennzeichen `.`.
3. Trage in die erste Zeile `t` und danach die Eingangstags als `TagName:Datentyp` ein.
4. Ergänze für jeden Zeitpunkt eine Zeile.
5. Behalte die Zeitwerte aufsteigend und in Sekunden bei.

Das erste Feld gilt für die virtuelle Zeit. Ein Eingangswert bleibt gültig, bis eine spätere Zeile beginnt.

## Schritt-für-Schritt-Anleitung

1. Öffne das TIA-Projekt auf dem TIA-Rechner.
2. Stelle sicher, dass die CPU `PLC_1` und die Tags `inA`, `inB` und `outC` vorhanden sind.
3. Erstelle bzw. starte in PLCSIM Advanced eine virtuelle CPU namens `plc_test3`.
4. Passe `ProjectPath`, `InputCsv` und `ResultCsv` in der Klasse `Config` an.
5. Passe die Siemens-DLL-Pfade in `tia_openness_smoke.csproj` an deine installierte TIA-/PLCSIM-Version an.
6. Passe bei Bedarf die Zykluszeit `CycleTime_ns` an.
7. Öffne eine Entwicklerkonsole im Projektordner und führe `dotnet restore` sowie `dotnet build` aus.
8. Starte die erzeugte EXE.
9. Das Programm öffnet oder verbindet das TIA-Projekt, kompiliert die PLC-Software und setzt die virtuelle CPU auf RUN.
10. Danach wird `inputs.csv` Zeile für Zeile in den Single-Step-Zyklus eingespielt.
11. Die gemessenen Ausgangswerte werden in `result.csv` geschrieben.
12. Danach öffnet das Programm `result_plot.html` im Browser. Die Inputs und Outputs erscheinen in getrennten Subplots. Über die Dropdown-Menüs können einzelne Signale eingeblendet oder ausgeblendet werden. Tooltip, Zoom und Export sind direkt in Plotly verfügbar.

Der deterministische Modus läuft standardmäßig über `RunStepped`. Dabei wird jeder PLC-Zyklus einzeln ausgeführt und die virtuelle SPS-Zeit verwendet.

Die erzeugte `result.csv` wird absichtlich nicht in Git versioniert. Sie wird lokal beim Lauf erzeugt und überschrieben.

## Dateien

- `Automation.cs`: TIA-, PLCSIM-, Konfigurations- und Hauptablaufcode
- `TimeSeries.cs`: CSV-Parsierung, Zeitreihen-Simulation und Ergebnisexport
- `inputs.csv`: Beispiel-Eingangsdaten
- `tia_openness_smoke.csproj`: .NET-Projekt, Siemens-Paket- und PLCSIM-DLL-Referenzen
- `nuget.config`: verwendet den öffentlichen NuGet-Feed

## Build

In einer VS-Code- oder Visual-Studio-Entwicklungsshell kann das Projekt mit NuGet-Paketwiederherstellung gebaut werden:

```powershell
dotnet restore tia_openness_smoke.csproj
dotnet build tia_openness_smoke.csproj
dotnet run --project tia_openness_smoke.csproj
```

Passe die Pfade in `Config` und die Siemens-DLL-Pfade in der `.csproj` an deine installierte Siemens-Version an.

## Häufige Probleme

- **`PLC Software 'PLC_1' not found`**: Prüfe den Projektnamen unter Geräte & Netzwerke. Der Device-Name muss mit `PlcSoftwareName` übereinstimmen.
- **`SPS ist nicht in RUN`**: Prüfe, ob die virtuelle CPU eingeschaltet ist und ob kein Stopp-/Fehlerzustand besteht.
- **Tag nicht gefunden**: Prüfe Schreibweise und Tag-Typ. Die Tags müssen im laufenden Projekt als `inA`, `inB` und `outC` verfügbar sein.
- **CSV-Lesefehler**: Verwende `;` als Trennzeichen, `.` als Dezimalpunkt und die Kopfzeile `t;TagName:Datentyp`.
- **Wert außerhalb des Typs**: Für `Int16` sind Werte von -32768 bis 32767 zulässig, für `Int32` entsprechend der größere 32-Bit-Bereich.
- **DLL wurde nicht gefunden**: Prüfe die Siemens-Installationspfade und passe `tia_openness_smoke.csproj` exakt an deine TIA-/PLCSIM-Version an.

Der aktuelle Stand lädt das kompilierten SPS-Programm absichtlich nicht in PLCSIM. Das passende Programm muss daher bereits in der virtuellen CPU vorhanden sein oder `tia.Download()` zusammen mit den Download-Callbacks aktiviert werden.

Auf dem TIA-Rechner sollte das Paket `Siemens.Collaboration.Net.TiaPortal.Openness` in der konfigurierten NuGet-Quelle verfügbar sein. Falls der Paketfeed nicht erreichbar ist, stellt Siemens die DLLs über die lokale TIA-Installation bereit und der Projektverweis muss entsprechend auf die öffentliche Siemens-API umgestellt werden.

Die PLCSIM-Runtime-DLL wird zusätzlich über den lokalen Referenzpfad eingebunden. Der .NET-Build kann ohne TIA-Portal und PLCSIM Advanced nicht vollständig gegen die Siemens-APIs validiert werden.
