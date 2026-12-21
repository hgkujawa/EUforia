# EUforia

Ein schlanker Client für Eurosky/Bluesky (AT Protocol) unter Windows 11.

## Funktionen

- Anmeldung in den Einstellungen, im Browser direkt beim eigenen Anbieter (OAuth, nur Leserechte)
- Timeline lesen, mit Bildern, Links und zitierten Beiträgen
- Auswahl der Sprachen für Beiträge (nur EU-Sprachen, zunächst Deutsch und Polnisch)

## Starten

Voraussetzung ist das .NET 10 SDK, `EUforia.slnx` lässt sich auch in Visual Studio 2026 öffnen.

```powershell
dotnet run --project src\EUforia
```

Mit `-- --demo` zeigt die Debug-Version einen öffentlichen Feed, ganz ohne Konto.

```powershell
dotnet test tests\EUforia.Tests
```

## Aufbau

- `src/EUforia.Core`: Anmeldung, Abruf der Beiträge und Sprachfilter, ohne Oberfläche
- `src/EUforia`: Windows-App (C#, WinUI 3)
- `tests/EUforia.Tests`: Tests für den Kern

Einstellungen und die verschlüsselte Anmeldung liegen unter `%LOCALAPPDATA%\EUforia`. Build-Ausgaben landen in `.build`.

## Vor einer Weitergabe

Die App meldet sich derzeit als Entwicklungs-Client an. Vor einer Veröffentlichung braucht sie eine öffentlich
erreichbare `client-metadata.json`, deren Adresse in `OAuthClient.ClientId` eingetragen wird.
