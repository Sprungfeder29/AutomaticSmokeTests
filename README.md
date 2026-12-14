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

Die erste Spalte enthält die Zeit in Sekunden. Weitere Spalten bestehen aus `TagName:Datentyp`. Unterstützte Datentypen sind `Bool`, `Int16`, `Int32`, `Real` und `LReal`.

## Konfiguration

Passe in `Automation.cs` in der Klasse `Config` die Pfade zum TIA-Projekt, zur Eingabe-CSV und zur Ergebnisdatei an.

## Ausführung

Der deterministische Modus läuft standardmäßig über `RunStepped`. Dabei wird jeder PLC-Zyklus einzeln ausgeführt und die virtuelle SPS-Zeit verwendet.

Die erzeugte `result.csv` wird absichtlich nicht versioniert. Sie kann lokal in der simulierten Zeitreihe erzeugt werden.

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
```

Passe die Pfade in `Config` und die Siemens-DLL-Pfade in der `.csproj` an deine installierte Siemens-Version an.

Der aktuelle Stand lädt das kompilierten SPS-Programm absichtlich nicht in PLCSIM. Das passende Programm muss daher bereits in der virtuellen CPU vorhanden sein oder `tia.Download()` zusammen mit den Download-Callbacks aktiviert werden.

Auf dem TIA-Rechner sollten nach einer ersten Buildprüfung insbesondere die Openness-DLL und die PLCSIM-Runtime-DLL unter den hinterlegten Pfaden vorhanden sein. Der .NET-Build kann nur ohne diese Assemblies nicht gegen die Siemens-APIs validiert werden.
