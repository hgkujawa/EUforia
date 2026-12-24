# EUforia

Ein schlanker Client für Eurosky/Bluesky (AT Protocol) unter Windows 11.

EUforia gibt es kostenlos im Microsoft Store: [EUforia Social](https://apps.microsoft.com/detail/9NZRF0BLRSKH)

## Funktionen

- Zweistufige Einstellungen: Konto, Sprachen, Info. Anmeldung im Browser direkt beim eigenen Anbieter (OAuth, nur die nötigen Rechte)
- Suche nach Beiträgen, Hashtags und Personen; Listen der Follower und Gefolgten im Profil
- Hochgeladene Videos starten ohne Ton von selbst, wenn sie in der Fenstermitte stehen, und laufen in einer Schleife (abschaltbar ist der automatische Start)
- Timeline lesen, mit Bildern, Links und zitierten Beiträgen
- Startseite mit "Folge ich" und angehefteten Feeds, Auswahl der Feeds in den Einstellungen (nur auf diesem PC gespeichert)
- Eigenes Profil und Profile anderer mit Banner, Beschreibung, Pronomen, Links und Beiträgen
- Neue Beiträge schreiben, mit Links, Hashtags und bis zu zehn Bildern oder PDF-Seiten, oder einem Video, jeweils mit Alternativtext; zu lange oder zu große Videos lassen sich zuschneiden (Anfang, Ende, 720p/1080p), das Original bleibt unverändert
- Lange Beiträge bis zu zehn Teilen: Andere Apps zeigen sie als Thread, EUforia setzt sie beim Lesen wieder zu einem Text zusammen
- Entwürfe: beim Verwerfen als Szkic speichern und später im Editor wieder öffnen
- Linkvorschau: der erste Link im Beitrag bekommt eine Karte mit Titel, Beschreibung und Bild (direkt von der Seite geladen, abwählbar)
- GIFs: Suche bei KLIPY wie in Bluesky, veröffentlicht als Linkkarte im Format von Bluesky (Schlüssel in secrets/klipy.key, nicht im Repository)
- Oberfläche auf Polnisch, Deutsch oder Englisch (Einstellungen > Darstellung und Sprache); das Zitat des Tages folgt der Sprache
- Design hell, dunkel oder wie Windows, dazu eine Akzentfarbe
- Wer kommentieren und zitieren darf, voreingestellt und für jeden neuen Beitrag
- Bilder groß in der App ansehen, @Handles in Beiträgen und Profilen mit Kurzinfo
- Kommentare als Baum oder als Liste nach Zeit
- Benachrichtigungen mit Zähler im Menü, Glocke im Profil für neue Beiträge eines Kontos
- Startseite zeigt Kommentare unter ihrem Beitrag, höchstens die letzten zwei; fremde Profile mit Folgen, „Obserwuje Cię“ und Menü (Link, Suche, Stummschalten, Blockieren)
- Kommentieren im Popup mit dem Beitrag darüber, Kommentarbaum mit Verbindungslinien
- Moderacja: stummgeschaltete Wörter und Tags (beim Konto gespeichert), stummgeschaltete und blockierte Konten, Weitergaben einzelner Konten ausblenden; Filter für Inhalte für Erwachsene und drastische Inhalte (Pokaż / Ostrzegaj / Ukryj, beim Konto gespeichert); Moderationslisten abbestellen, Konten zu eigenen Listen hinzufügen, Konten und Beiträge melden
- Unterhaltungen lesen, kommentieren, liken und weitergeben, eigene Beiträge löschen und anheften, fremde ausblenden und Konten stummschalten
- YouTube, Spotify und andere externe Medien auf Klick im Beitrag abspielen, je Dienst abschaltbar
- Drei Spalten, die sich bei schmalem Fenster stufenweise auf die mittlere reduzieren
- Alle Texte der Oberfläche stehen in `src/EUforia.Core/Texts.cs`
- Auswahl der Sprachen für Beiträge: alle 24 Amtssprachen der EU, gewählte oben, die übrigen aufklappbar

## Starten

Voraussetzung ist das .NET 10 SDK, `EUforia.slnx` lässt sich auch in Visual Studio 2026 öffnen.

```powershell
dotnet run --project src\EUforia
```

Mit `-- --demo` zeigt die Debug-Version einen öffentlichen Feed, ganz ohne Konto. Aktionen wirken dort nur in der Anzeige. Mit `--background` öffnet sich das Fenster hinter allen anderen.

```powershell
dotnet test tests\EUforia.Tests
```

## Aufbau

- `src/EUforia.Core`: Anmeldung, Abruf der Beiträge und Sprachfilter, ohne Oberfläche
- `src/EUforia`: Windows-App (C#, WinUI 3)
- `tests/EUforia.Tests`: Tests für den Kern
- `web`: Datenschutz und Bedingungen, liegen unter gleichem Namen auf rentenbaer.de

Einstellungen und die verschlüsselte Anmeldung liegen unter `%LOCALAPPDATA%\EUforia`. Build-Ausgaben landen in `.build`.

Flaggen zeigt die App mit der Schrift [Twemoji Mozilla](https://github.com/mozilla/twemoji-colr) (CC BY 4.0, Apache 2.0), weil sie in Windows fehlen.

## Lizenz

Copyright © 2026 Hans-Georg Kujawa. EUforia ist Open Source unter der
[Europäischen Lizenz für Open-Source-Software EUPL-1.2](LICENSE); die Lizenz gilt in allen Amtssprachen der EU
gleichermaßen ([Texte bei der EU-Kommission](https://joinup.ec.europa.eu/collection/eupl/eupl-text-eupl-12)).

Die Flaggen stammen aus Twemoji Mozilla (CC BY 4.0). Der KLIPY-Schlüssel für die GIF-Suche gehört nicht zum
Code: Wer selbst baut, legt einen eigenen in `secrets/klipy.key` ab, ohne ihn bleibt die GIF-Suche aus.
