Regressionstests - JUMP and RUN V5.6.9

Voraussetzungen: Windows, Visual Studio mit .NET-Desktopentwicklung und .NET Framework 4.8.
Keine zusätzlichen Pakete oder Internetverbindung erforderlich.

Im Projektordner in einer Developer PowerShell for Visual Studio:

  msbuild "Tests\RegressionTests.csproj" /t:Build /p:Configuration=Release
  & ".\Tests\bin\Release\RegressionTests.exe"

Pro Aufruf entsteht ein eigener Ergebnisordner unter Tests\bin\Release\TestResults.
Der Testprozess verwendet ausschließlich eigene Spielstände.
Optional: als einziges Argument einen neuen oder leeren Ausgabeordner angeben.
Exitcode 0 = bestanden, 1 = Testfehler, 2 = unzulässiger Ergebnisordner.

Nur Hindernis-Durchläufe und Phasentimer prüfen:

  & ".\Tests\bin\Release\RegressionTests.exe" --hazards

Ein optionaler neuer Ergebnisordner kann zusätzlich angegeben werden.

Ergebnisse:
- result.txt: Gesamtergebnis
- long-run.csv: Objektzahlen, verwalteter Speicher, GDI-Handles und Update-Zeit
- PNGs: Menüs, Popups und HUD in verschiedenen Auflösungen
- hazard-traversals.csv: 768 Durchläufe, verwendete Steuerfolgen und Zeitphasen
- render-times.csv: Zeichenzeiten pro Auflösung/Szene aus --performance,
  Spalten width,height,scene,frames,mean_ms,p95_ms,max_ms; ohne Fensterdarstellung
- environment-cache.csv: Vorbereitungszeit und Pixelpuffergröße des begrenzten Caches
- runner-animation-preview.png: acht vorbereitete Animationszustände
- bonus-entry-/bonus-rail-PNGs: Einstieg und erhöhte Bonusspur
- shop-*.png: Werkstatt, Gegenstandsvorschau, leere Suche und drei Fenstergrößen
- environment-0.png bis environment-7.png, environment-fullhd*.png: Kulissen/Themes
- transition-*.png: gerenderte Übergangsstufen, keine aufgezeichneten Live-Läufe

Prüfbereiche:
- gesperrte Einstellungs-/Profildateien, Wiederholungen und Profiltrennung
- Eingabe-Aliase, Fokus/Pause, Sprung/Doppelsprung, Air-Dash, Shield und Lava
- echte UpdateGame-Durchläufe mit sieben Hindernisarten, vier Zufallsfolgen, zwei
  Geschwindigkeiten, drei Windrichtungen und normalem/Hardcore-Modus
- Laser-/Stampfer-Zeitübergänge einschließlich Restzeit und verschiedener Schrittgrößen
- Highscores einzeln löschen
- Lautstärke, Stummschaltung und erzeugte PCM-Audiodaten
- Menübeschriftungen und Popup-Kombinationen einschließlich Warteschlange
- 48 feste Zufallsfolgen, Hauptstrecken mit Gegen-/Rückenwind und dynamische Plattformen
- Verbindungen an beiden Enden der horizontalen/vertikalen Bewegungsbereiche
- optische Effekte verändern den Streckenzufall nicht
- 300000 Physikschritte mit Objekt-, Speicher- und Renderprüfungen
- Viewportwechsel, Checkpoint-Geometrie, Lava, fahrende Plattformen und echte Quetschungen
- HUD in sechs Auflösungen sowie Vollbild auf allen vorhandenen Monitoren

Die Streckentests prüfen berechnete Erreichbarkeit mit gehaltenem und kurzem Sprung.
Doppelsprung und Dash bleiben auf der Hauptstrecke zusätzliche Möglichkeiten.
Der erhöhte Einstieg in die optionale Bonusspur benötigt einen Doppelsprung.
Der Langzeittest setzt die Figur zwischen Messblöcken auf das nächste Abschnittsende,
um viele Abschnitte und Weltverschiebungen zu prüfen. Er prüft Physik, Objektbereinigung
und Rendering unter Last; Hindernisse werden dabei nicht vollständig durchgespielt.
Laufzeiten gelten für den jeweiligen Testrechner. Der Langzeittest misst weder die
Bildrate auf anderen Rechnern noch subjektives Spielgefühl.
Die Audiotests bleiben stumm; die Tonvorschau im Einstellungsmenü dient der Hörprobe.

Offline-Shop und Hintergrundgrafik ohne sichtbares Spielfenster prüfen:

  & ".\Tests\bin\Release\RegressionTests.exe" --shop

Der Shop-Test verwendet ein eigenes Profil mit Test-Coins. Er prüft Vorschau ohne
Kauf, Kaufen/Ausrüsten, Schutz gegen doppelte Abbuchungen, Auswahl, Kategorien,
Inventarfilter, Suche, fehlende Coins und Profilneuladen. Gerendert wird bei
1080x660, 900x600 und 1280x760. Stadt, Fabrik und Ruinen werden als unterschiedliche
eingebettete Grafiken geprüft, mit acht Theme-Plätzen und Full-HD-Renderings.
UpdateGame-Prüfungen prüfen die Grenzen 300/600/900/2400/2700m. Fünf Übergangs-
stufen werden auf vollständig gezeichnete Flächen, korrekte Anfangs-/Endbilder
und Cache-Wiederverwendung geprüft. Größenwechsel tauschen den Cache aus;
die Streckengeometrie bleibt beim Zeichnen unverändert.
Die Hintergrundprüfung läuft auch in --gameplay.
Shop-Testimplementierung: Tests/ShopEnvironmentTests.cs.

Die Hindernisprüfung sucht konkrete sichere Eingabefolgen mit Sprung, Doppelsprung
und Dash. Sie berücksichtigt bei Bedarf den Absprung von der vorherigen Plattform.
Ein erfolgreicher Fall belegt die getestete Steuerfolge; er garantiert keine beliebige
Ankunftssituation und bewertet keine menschliche Reaktionszeit. Fehlgeschlagene Suchen
liefern zusätzlich eine Verlaufsgrafik zur Untersuchung.

Gameplay-Prüfungen ohne sichtbare Menü-/Monitorfenster:

  & ".\Tests\bin\Release\RegressionTests.exe" --gameplay

Enthalten ist ein durchgehender 50m-Lauf mit regulären Eingaben: Checkpoint,
Landung vor einem Laser, Coin-Reihe, absichtlicher Fehlversuch und echter Respawn.
Zusätzlich werden 24 Rückwege von oberen Plattformen mit generierten Sägen,
beiden Spielmodi, zwei Geschwindigkeiten und drei Windrichtungen durchlaufen.
Die Platzierung oberer Wege berücksichtigt den gesamten Bewegungsbereich
fahrender Plattformen und die Reihenfolge der Hinderniserzeugung.
Weitere Prüfungen: 300m-Stufen, Sub-Step-Frames, Aufholen eines 80ms-Hängers,
interpolierte Darstellung, 20 Bonusstrecken mit Abschlussbelohnung und zwölf
echte Doppelsprung-Einstiege bei Wind und beiden Geschwindigkeiten/Modi.
Der zusätzliche Full-HD-Fall prüft den Aufstieg ins obere Bildschirmdrittel
und die Erreichbarkeit aller einzelnen Stufen bei drei Windrichtungen.

Frame-Timing und Zeichenzeiten messen:

  & ".\Tests\bin\Release\RegressionTests.exe" --performance

Gemessen wird das Zeichnen auf ein Bitmap bei 900x500 und 1920x1080 nach
Aufwärmen der Ressourcen, jeweils für Stadt, Fabrik, Ruinen und die Mitte beider
neuen Übergänge. Zusätzlich werden Vorbereitung und Pixelpuffergröße erfasst.
Dies misst keine DWM-/Monitor-FPS oder Eingabelatenz.
Sichtbares Laufgefühl weiterhin im Spiel prüfen. Audioladen wird ohne Abspielen geprüft.

Erkundende längere Eingabeläufe aufzeichnen:

  & ".\Tests\bin\Release\RegressionTests.exe" --playthrough

Diese Aufzeichnung verwendet einen einfachen Testspieler ohne Versetzen der Figur.
Er verfolgt die Hauptstrecke; die anspruchsvolleren optionalen Bonus-Einstiege
werden durch die eigenen Eingabesequenzen in --gameplay geprüft.
Sie umfasst zwölf feste Zufallsfolgen in beiden Modi mit einem Ziel von je 600m.
Erreichte Strecke und Abbruchgrund stehen in playthroughs.csv. Ein Abbruch kann
auch an der Steuerungsstrategie liegen und ist kein Nachweis eines Spielfehlers.
Es handelt sich um Diagnoseaufzeichnungen, nicht um bestandene 600m-Regressionen.
CSV-Verläufe enthalten die Eingabeentscheidungen; PNGs und Geometrieaufzeichnungen
halten den Endzustand und den ersten Respawn fest.

Sichtbarer Schritt-Test mit eigenen Spielständen:

  msbuild "Tests\LivePlaytest.csproj" /t:Build /p:Configuration=Debug
  & ".\Tests\bin\Debug\LivePlaytest.exe"

Die Testleiste hält dieselben Eingaben wie die Tastatur. F10 blendet sie aus/ein.
"Nach Impuls pausieren" hält den Test zwischen Aktionen an; ungeprüft läuft das Spiel
normal weiter. Die Leiste und der Schrittmodus sind ausschließlich im Test-Host.
