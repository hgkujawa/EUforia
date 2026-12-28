# EUforia im Microsoft Store

Texte und Angaben für das Partner Center (Produkt > Store-Einträge). Polnisch ist die Hauptsprache, Deutsch und Englisch kommen als weitere Sprachen dazu.

## Allgemeine Angaben

- Store-Name: „EUforia Social“ (reserviert; „EUforia“ war vergeben). Im Startmenü heißt die App weiter „EUforia“.
- Kategorie: Soziale Netzwerke
- Datenschutz-URL: https://rentenbaer.de/euforia-datenschutz.html
- Website: https://rentenbaer.de
- Support-Kontakt: mail@rentenbaer.de
- Preis: kostenlos, keine In-App-Käufe, keine Werbung
- Altersfreigabe (IARC-Fragebogen): Die App zeigt Inhalte anderer Nutzer, erlaubt Austausch mit ihnen und uneingeschränkten Internetzugang über Links. Erwartet wird etwa „ab 12“ bzw. „Teen“.
- Systemanforderungen: Windows 11, x64
- Paket bauen: `dotnet build src/EUforia -c Release -p:Platform=x64 -p:Store=true`, hochladen wird `.build/store/EUforia_<Version>_x64.msixupload`.
- Für jedes Update in `src/EUforia/Package.appxmanifest` die Version erhöhen (erste Stelle mindestens 1, letzte Stelle immer 0, z. B. 1.0.1.0).

## Polski

**Nazwa:** EUforia Social

**Krótki opis:**
Lekki klient Eurosky i Bluesky dla Windows 11. Czytaj, komentuj i publikuj bez reklam i bez śledzenia.

**Opis:**
EUforia to szybki i przejrzysty program do sieci AT Protocol, na przykład dla kont Eurosky i Bluesky. Działa lokalnie na Twoim komputerze, nie ma własnego serwera i nie zbiera żadnych danych. EUforia to otwarte oprogramowanie na licencji EUPL-1.2: github.com/hgkujawa/EUforia

Logujesz się bezpiecznie w przeglądarce u swojego dostawcy. EUforia nigdy nie widzi Twojego hasła.

**Funkcje:**
- oś czasu, kanały i wyszukiwanie w przejrzystym układzie trzech kolumn
- komentarze w widoku drzewa, polubienia, podania dalej i cytaty
- nowe wpisy ze zdjęciami, filmami (z przycinaniem), GIF-ami i podglądem linków
- szkice, które możesz dokończyć później
- powiadomienia i profile
- czaty (wiadomości prywatne) i kilka kont z szybkim przełączaniem
- wyciszone słowa, listy moderacyjne, filtry treści i zgłaszanie
- filtr języka wpisów
- odtwarzanie YouTube, Spotify i innych serwisów dopiero po kliknięciu
- jasny i ciemny motyw, wybór koloru
- interfejs po polsku, niemiecku i angielsku

**Słowa kluczowe:** Bluesky, Eurosky, AT Protocol, sieć społecznościowa, media społecznościowe, klient, Europa

**Co nowego (pierwsze wydanie):** Pierwsza wersja w Sklepie Microsoft.

## Deutsch

**Name:** EUforia Social

**Kurzbeschreibung:**
Schlanker Client für Eurosky und Bluesky unter Windows 11. Lesen, kommentieren und posten, ohne Werbung und ohne Tracking.

**Beschreibung:**
EUforia ist ein schnelles und übersichtliches Programm für das AT Protocol, zum Beispiel für Konten bei Eurosky und Bluesky. Es läuft lokal auf deinem PC, hat keinen eigenen Server und sammelt keine Daten. EUforia ist Open Source unter der EU-Lizenz EUPL-1.2: github.com/hgkujawa/EUforia

Du meldest dich sicher im Browser bei deinem Anbieter an. EUforia sieht dein Passwort nie.

**Funktionen:**
- Timeline, Feeds und Suche in einer übersichtlichen Ansicht mit drei Spalten
- Kommentare als Baum, Likes, Reposts und Zitate
- neue Beiträge mit Bildern, Videos (mit Zuschnitt), GIFs und Linkvorschau
- Entwürfe, die du später fertig schreibst
- Benachrichtigungen und Profile
- Chats (Direktnachrichten) und mehrere Konten mit schnellem Wechsel
- stummgeschaltete Wörter, Moderationslisten, Inhaltsfilter und Melden
- Sprachfilter für Beiträge
- YouTube, Spotify und andere Dienste spielen erst nach einem Klick
- helles und dunkles Design, Akzentfarbe wählbar
- Oberfläche auf Polnisch, Deutsch und Englisch

**Suchbegriffe:** Bluesky, Eurosky, AT Protocol, soziales Netzwerk, Social Media, Client, Europa

**Neuigkeiten (erste Version):** Erste Version im Microsoft Store.

## English

**Name:** EUforia Social

**Short description:**
A lean Eurosky and Bluesky client for Windows 11. Read, reply and post with no ads and no tracking.

**Description:**
EUforia is a fast, uncluttered app for the AT Protocol, for example for Eurosky and Bluesky accounts. It runs locally on your PC, has no server of its own and collects no data. EUforia is open source under the EU licence EUPL-1.2: github.com/hgkujawa/EUforia

You sign in securely in your browser with your provider. EUforia never sees your password.

**Features:**
- timeline, feeds and search in a clear three-column layout
- threaded replies, likes, reposts and quotes
- new posts with images, videos (with trimming), GIFs and link previews
- drafts you can finish later
- notifications and profiles
- chats (direct messages) and several accounts with quick switching
- muted words, moderation lists, content filters and reporting
- language filter for posts
- YouTube, Spotify and other services play only after a click
- light and dark theme, choice of accent colour
- interface in Polish, German and English

**Keywords:** Bluesky, Eurosky, AT Protocol, social network, social media, client, Europe

**What's new (first release):** First release in the Microsoft Store.

## Screenshots

Im Ordner `store/screenshots`, 1920×1080 aus dem Demo-Modus (keine echten Konten), je Sprache.

Die Beiträge, Personen und Bilder sind erfunden (`store/showcase`), damit keine Inhalte echter Personen im Store erscheinen. Neu erzeugen mit der Debug-Version:

- `perl store/tools/showjson.pl store/showcase` und `powershell -File store/tools/showimg.ps1 -Out store\showcase`
- `powershell -File store/tools/screenshots.ps1 -Exe <debug EUforia.exe> -OutDir store\screenshots -Lang pl -Show store\showcase` (ebenso `de`, `en`)

## Hinweise für die Zertifizierung (Übermittlungsoptionen)

EUforia braucht ein Konto im AT Protocol. Für die Prüfer ein eigenes Testkonto bei Bluesky anlegen (nicht das eigene) und hier angeben:

> EUforia is a client for Bluesky/Eurosky (AT Protocol). Sign-in happens in the browser via OAuth. Test account: handle `<Testkonto>.bsky.social`, password `<Passwort>`. Click "Przejdź do logowania" (Sign in), enter the handle, approve in the browser, and the timeline loads. The interface language can be switched under Ustawienia (Settings) → Wygląd i język. runFullTrust: packaged WinUI 3 desktop app (Windows App SDK).

## Neuigkeiten in Version 1.0.1

- pl: Wszystkie 24 języki urzędowe UE do filtrowania i oznaczania wpisów. Cytat dnia w języku aplikacji. Wersja dla komputerów z procesorem ARM. Wyszukiwarka GIF-ów z wyższym limitem. Kilka kont i szybkie przełączanie między nimi. Czaty (wiadomości prywatne). Otwarte oprogramowanie na licencji EUPL-1.2. W prawej kolumnie popularne hashtagi i najaktywniejsze konta z Twojej osi czasu. Kanały bezpośrednio w menu głównym, symbole zastępcze podczas ładowania. Opinie i zgłoszenia błędów prosto z aplikacji. Edycja własnego profilu. Zapisywanie wpisów w „Zapisane“. Długie wpisy w kilku częściach (1/n). Edycja wpisów i komentarzy przez 5 minut. Cytowanie wpisów. Podpowiedzi po wpisaniu „@“, wyszukiwarka znajduje też konta.
- de: Alle 24 Amtssprachen der EU für den Sprachfilter und eigene Beiträge. Zitat des Tages in der Sprache der App. Version für PCs mit ARM-Prozessor. GIF-Suche mit höherem Kontingent. Mehrere Konten mit schnellem Wechsel. Chats (Direktnachrichten). Open Source unter der EUPL-1.2. In der rechten Spalte beliebte Hashtags und aktivste Konten aus deiner Timeline. Feeds direkt im Hauptmenü, Platzhalter beim Laden. Feedback und Fehlermeldungen direkt aus der App. Eigenes Profil bearbeiten. Beiträge speichern und unter „Gespeichert“ wiederfinden. Lange Beiträge in mehreren Teilen (1/n). Beiträge und Kommentare 5 Minuten lang bearbeiten. Beiträge zitieren. Vorschläge beim Tippen von „@“, Suche findet auch Konten.
- en: All 24 official EU languages for the language filter and your own posts. Quote of the day in the app's language. Version for PCs with ARM processors. GIF search with a higher quota. Several accounts with quick switching. Chats (direct messages). Open source under the EUPL-1.2. Popular hashtags and most active accounts from your timeline in the right column. Feeds right in the main menu, placeholders while loading. Feedback and bug reports right from the app. Edit your own profile. Save posts and find them under “Saved”. Long posts in several parts (1/n). Edit posts and comments for 5 minutes. Quote posts. Suggestions while typing “@”, search also finds accounts.

## Neuerungen nach 1.5.0 (noch ohne Versionsnummer)

- pl: Linki do filmów z YouTube pokazują znów tytuł i obraz filmu zamiast pytania o pliki cookie. Lista wpisów odświeża się przy każdym otwarciu aplikacji i przy zmianie kanału lub widoku, a podczas czytania pojawia się przycisk „Nowe wpisy”. Wiek wpisów jest zawsze aktualny. Nowe okno emoji z flagami, wyszukiwaniem i kolorami skóry. Nowe ustawienie: uruchamianie przy starcie systemu Windows.
- de: Links zu YouTube-Videos zeigen wieder Titel und Bild des Videos statt der Frage nach Cookies. Die Beiträge werden bei jedem Öffnen der App und beim Wechsel von Feed oder Ansicht aktualisiert, und beim Lesen erscheint der Knopf „Neue Beiträge“. Das Alter der Beiträge stimmt immer. Neues Emoji-Fenster mit Flaggen, Suche und Hautfarben. Neue Einstellung: beim Start von Windows ausführen.
- en: Links to YouTube videos show the title and picture of the video again instead of the cookie question. Posts refresh whenever you open the app or switch feeds or views, and a “New posts” button appears while you read. The age of posts is always up to date. New emoji window with flags, search and skin tones. New setting: run when Windows starts.

## Neuerungen 1.5.0

- pl: Po przywróceniu okna z zasobnika systemowego EUforia pobiera nowe wpisy, powiadomienia i czaty. Miejsce czytania zostaje zachowane. Wpisy w innych językach przetłumaczysz z menu „…”: tekst otwiera się w DeepL w przeglądarce. W kanałach, które to obsługują, menu ma nowe punkty „Więcej takich wpisów” i „Mniej takich wpisów”: tak uczysz kanał, co lubisz. Wymaga to jednorazowego ponownego zalogowania. Profile pokazują teraz także kanały i pakiety startowe danej osoby. Kanał możesz obejrzeć przed przypięciem, a wszystkie konta z pakietu zaobserwować jednym kliknięciem.
- de: Holst du das Fenster aus dem Infobereich zurück, lädt EUforia neue Beiträge, Mitteilungen und Chats. Deine Lesestelle bleibt erhalten. Fremdsprachige Beiträge übersetzt du über das Menü „…“: Der Text öffnet sich bei DeepL im Browser. In Feeds, die das unterstützen, gibt es dort auch „Mehr davon anzeigen“ und „Weniger davon anzeigen“: So lernt der Feed, was dir gefällt. Dafür musst du dich einmal neu anmelden. Profile zeigen jetzt auch die Feeds und Startpakete eines Kontos. Einen Feed kannst du vor dem Anheften ansehen, und allen Konten eines Startpakets folgst du auf einen Klick.
- en: When you bring the window back from the notification area, EUforia loads new posts, notifications and chats. Your reading position is kept. Translate posts in other languages from the “…” menu: the text opens in DeepL in your browser. In feeds that support it, the menu also offers “Show more like this” and “Show less like this”, so the feed learns what you like. You need to sign in again once for this. Profiles now also show an account’s feeds and starter packs. You can look at a feed before pinning it and follow everyone in a starter pack with one click.

## Neuerungen 1.4.0

- pl: Listy wpisów doczytują się same podczas przewijania. Przy publikowaniu zdjęć i wideo widać postęp i można przerwać przesyłanie, a duże pliki wideo nie przerywają się już przy wolniejszym łączu. Kliknięcie zdjęcia profilowego lub banera pokazuje je w dużym rozmiarze. Prawą kolumnę ustawisz po swojemu: pogoda z prognozą, aktualności, nowe tematy „W ATmosferze”, hashtagi i najaktywniejsze konta, każde do wyłączenia. Pasek odtwarzacza wideo jest półprzezroczysty (stopień do ustawienia), a w jasnym motywie jasny z ciemnymi przyciskami.
- de: Listen laden beim Scrollen von selbst weiter. Beim Veröffentlichen von Bildern und Videos siehst du den Fortschritt und kannst abbrechen, und große Videos brechen bei langsamer Leitung nicht mehr ab. Ein Klick auf Profilbild oder Banner zeigt sie groß. Die rechte Spalte stellst du dir selbst zusammen: Wetter mit Vorhersage, Aktuelles, neue Themen „In der ATmosphäre“, Hashtags und aktivste Konten, alles einzeln abschaltbar. Die Leiste im Videoplayer ist durchscheinend (einstellbar), im hellen Design hell mit dunklen Knöpfen.
- en: Lists now keep loading as you scroll. When you publish images or videos you can see the progress and cancel, and large videos no longer fail on slower connections. Click a profile picture or banner to see it full size. Set up the right column your way: weather with forecast, news, new topics “In the ATmosphere”, hashtags and most active accounts, each can be turned off. The bar in the video player is translucent (adjustable), and in the light theme it is light with dark buttons.

## Neuerungen 1.3.2

- pl: Pole „Co leży Ci na sercu?” przewija się teraz razem z wpisami, a pasek z kanałami na stronie głównej wyraźniej się od nich odcina. Krótka informacja o osobie pojawia się od razu ze zdjęciem i nazwą, gdy najedziesz myszą na zdjęcie profilowe. W jasnym motywie przyciski okna są dobrze widoczne także wtedy, gdy Windows używa ciemnego.
- de: Das Feld „Was gibt's Neues?“ rollt jetzt mit den Beiträgen mit, und die Leiste mit den Feeds hebt sich auf der Startseite deutlicher von ihnen ab. Die kurze Info zu einer Person erscheint sofort mit Bild und Name, wenn du mit der Maus über ein Profilbild fährst. Im hellen Design sind die Fensterknöpfe auch dann gut zu sehen, wenn Windows selbst dunkel ist.
- en: The “What's up?” box now scrolls along with the posts, and the bar with your feeds stands out more clearly from them on the home page. The short summary of a person appears right away with picture and name when you hover over a profile picture. In the light theme, the window buttons are now easy to see even when Windows itself uses the dark theme.

## Neuerungen 1.3.1

- pl: Najedź myszą na zdjęcie profilowe obok wpisu, a zobaczysz krótką informację o tej osobie. W powiadomieniach kliknięcie zdjęcia otwiera teraz profil. Gdy wpis polubiło lub udostępniło wiele osób, przycisk z liczbą, na przykład „+6”, pokazuje je wszystkie. Informacja o nowej wersji prowadzi teraz prosto do strony z aktualizacjami w Microsoft Store.
- de: Fahre mit der Maus über das Profilbild neben einem Beitrag, und du siehst eine kurze Info zu dieser Person. In den Mitteilungen öffnet ein Klick auf ein Bild jetzt das Profil. Gefällt ein Beitrag vielen Personen oder haben ihn viele geteilt, zeigt ein Knopf mit der Zahl, zum Beispiel „+6“, sie alle. Der Hinweis auf eine neue Version führt jetzt direkt zu den Updates im Microsoft Store.
- en: Hover over the profile picture next to a post to see a short summary of that person. In notifications, clicking a picture now opens the profile. When many people liked or reposted a post, a button with a number, such as “+6”, shows all of them. The notice about a new version now takes you straight to the updates page in the Microsoft Store.

## Neuerungen 1.3.0

- pl: Powiadomienia systemu Windows o nowych odpowiedziach, wzmiankach, polubieniach, obserwujących i wiadomościach na czacie, a liczba nieprzeczytanych na ikonie. Po zamknięciu okna EUforia działa dalej w zasobniku obok zegara, więc niczego nie przegapisz. Kończysz ją prawym przyciskiem myszy na ikonie. Jedno i drugie można wyłączyć w Ustawieniach w sekcji „Powiadomienia”. Wpisy, komentarze i wiadomości złożone z samych emoji są teraz większe. 😊
- de: Benachrichtigungen von Windows bei neuen Antworten, Erwähnungen, „Gefällt mir“, Followern und Chatnachrichten, dazu die Zahl der ungelesenen am Symbol. Nach dem Schließen des Fensters läuft EUforia im Infobereich neben der Uhr weiter, damit du nichts verpasst. Beenden kannst du es mit einem Rechtsklick auf das Symbol. Beides lässt sich in den Einstellungen unter „Mitteilungen“ abschalten. Beiträge, Kommentare und Nachrichten nur aus Emojis erscheinen jetzt größer. 😊
- en: Windows notifications for new replies, mentions, likes, followers and chat messages, plus the number of unread ones on the icon. After you close the window, EUforia keeps running in the notification area next to the clock, so you don't miss anything. Right-click its icon to quit. You can turn off both in Settings under “Notifications”. Posts, comments and messages made up only of emojis are now shown larger. 😊

## Neuerungen 1.2.9 (enthält 1.2.1 bis 1.2.8)

- pl: Nowa pozycja w menu: Aktualności, wiadomości z polskich, niemieckich i angielskich mediów od najnowszych, ze źródłami do wyboru. Profil ma teraz karty: wpisy, odpowiedzi, multimedia i wideo, a we własnym profilu także polubione. Nowy motyw „Czarny“ z czarnym tłem. Kilka zdjęć we wpisie widać teraz w całości, bez obcinania. Wpisy z więcej niż czterema zdjęciami pokazują wszystkie zdjęcia. Gdy kanał na chwilę nie odpowiada, EUforia sama pyta ponownie. Pasek sterowania wideo pojawia się dopiero po najechaniu myszą, a krótkie filmy powtarzają się bez przerwy. We własnym wpisie zmieści się do 10 zdjęć lub stron pliku PDF; można je też przeciągnąć myszą i powiększyć przed publikacją.
- de: Neu im Menü: Aktuelles, Nachrichten polnischer, deutscher und englischer Medien, neueste zuerst, mit wählbaren Quellen. Profile haben jetzt Tabs: Beiträge, Antworten, Medien und Videos, im eigenen Profil auch „Gefällt mir“. Neues Design „Schwarz“ mit schwarzem Hintergrund. Mehrere Bilder in einem Beitrag sind jetzt ganz zu sehen, statt beschnitten zu werden. Beiträge mit mehr als vier Bildern zeigen alle Bilder. Antwortet ein Feed kurz nicht, fragt EUforia von selbst noch einmal nach. Die Steuerleiste von Videos erscheint erst, wenn man die Maus darüber bewegt, und kurze Videos wiederholen sich ohne Pause. Eigene Beiträge können bis zu 10 Bilder oder PDF-Seiten enthalten; sie lassen sich auch hineinziehen und vor dem Veröffentlichen groß ansehen.
- en: New in the menu: News from Polish, German and English outlets, newest first, with sources you can choose. Profiles now have tabs: posts, replies, media and videos, plus likes in your own profile. New “Black” theme with a black background. Several images in a post are now shown whole instead of cropped. Posts with more than four images show all of them. If a feed briefly fails to respond, EUforia asks again by itself. Video controls appear only when you move the mouse over the video, and short videos repeat without a pause. Your own posts can contain up to 10 images or PDF pages; you can also drag them in and view them larger before posting.

## Neuerungen 1.2.0 (enthält 1.0.2 bis 1.1.0)

- pl: Filmy dodane bezpośrednio do wpisów odtwarzają się teraz w aplikacji, także na pełnym ekranie. Nowe: ostrzeżenia o treści przy zdjęciach i filmach, zapamiętany ostatni kanał, przycisk „Do góry” i przewijanie kółkiem myszy także obok środkowej kolumny. Poprawka: przy edycji profilu widać cały opis, a cytowane wpisy pokazują zdjęcia, filmy i linki. Wpisy ładują się szybciej, filmy można wyciszyć, a zamiast daty widać wiek wpisu. W prawej kolumnie: najnowsze nagłówki w wybranych językach (polski, niemiecki, angielski). Zdjęcia można wklejać ze schowka, a wpis może mieć do trzech języków. Długie wpisy, które inne aplikacje pokazują w częściach, EUforia pokazuje jako jeden tekst. Wyszukiwanie ma zakładki Wpisy, Hasztagi i Osoby, a w profilu można otworzyć listy obserwujących i obserwowanych. Filmy zaczynają się same bez dźwięku i odtwarzają się w pętli; automatyczny start można wyłączyć. EUforia informuje o nowej wersji w Store.
- de: Direkt hochgeladene Videos laufen jetzt in der App, auch im Vollbild. Neu: Inhaltswarnungen für Bilder und Videos, der zuletzt geöffnete Feed bleibt gemerkt, Knopf „Nach oben“ und Scrollen mit dem Mausrad auch neben der mittleren Spalte. Behoben: Beim Bearbeiten des Profils ist die ganze Beschreibung zu sehen, und zitierte Beiträge zeigen ihre Bilder, Videos und Links. Beiträge laden schneller, Videos lassen sich stummschalten, und statt des Datums steht das Alter des Beitrags da. In der rechten Spalte: aktuelle Schlagzeilen in den gewählten Sprachen (Polnisch, Deutsch, Englisch). Bilder lassen sich aus der Zwischenablage einfügen, und ein Beitrag kann bis zu drei Sprachen haben. Lange Beiträge, die andere Apps in Teilen zeigen, erscheinen in EUforia als ein Text. Die Suche hat Tabs für Beiträge, Hashtags und Personen, und im Profil öffnen sich Listen der Follower und Gefolgten. Videos starten von selbst ohne Ton und laufen in einer Schleife; der automatische Start lässt sich abschalten. EUforia meldet neue Versionen im Store.
- en: Videos uploaded directly to posts now play in the app, also in full screen. New: content warnings for images and videos, the last opened feed is remembered, a “Back to top” button, and mouse wheel scrolling beside the middle column too. Fixed: the full description is shown when editing your profile, and quoted posts show their images, videos and links. Posts load faster, videos can be muted, and posts show their age instead of the date. In the right column: current headlines in your chosen languages (Polish, German, English). Images can be pasted from the clipboard, and a post can have up to three languages. Long posts that other apps show in parts appear as one text in EUforia. Search has tabs for posts, hashtags and people, and profiles open lists of followers and followed accounts. Videos start by themselves without sound and play in a loop; automatic playback can be turned off. EUforia tells you when a new version is in the Store.
