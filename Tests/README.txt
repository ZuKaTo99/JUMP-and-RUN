Regressionstests - JUMP and RUN V5.6.9

Voraussetzungen: Windows, Visual Studio mit .NET-Desktopentwicklung und .NET Framework 4.8.
Keine zusätzlichen Pakete oder Internetverbindung erforderlich.

Im Projektordner in einer Developer PowerShell for Visual Studio:

  msbuild "Tests\RegressionTests.csproj" /t:Build /p:Configuration=Release
  & ".\Tests\bin\Release\RegressionTests.exe"

Pro Aufruf entsteht ein eigener Ergebnisordner unter Tests\bin\Release\TestResults.
Der Testprozess verwendet ausschließlich eigene Spielstände.
Optional: als einziges Argument einen neuen oder leeren Ausgabeordner angeben.
Exitcode 0 = Prüflauf ausgeführt, 1 = Testfehler, 2 = unzulässiger Ergebnisordner.
Bei Diagnosen bedeutet 0 keine fehlerfreie Strecke oder garantierte Bildrate;
result.txt und die jeweilige CSV-Auswertung beachten.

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
- stomper-render-times.csv: Zeichen-/Pufferübergabezeiten mit 0/6 sichtbaren und
  zusätzlich 300 unsichtbaren Stampfern, plus Kulissen/Übergänge mit sechs sichtbaren;
  scene-Spalte, verborgener nativer Puffer, keine Monitor-FPS
- stomper-ready/warning/dropping/down/rising.png: fünf Phasen der Gefahrenanzeige
- world-safe/warning/active.png und world-fullhd-0/1/2.png: Plattformmaterialien,
  Laser-/Bruchphasen und kompaktes Full-HD-HUD vor drei Umgebungen
- runner-animation-preview.png: acht vorbereitete Animationszustände
- bonus-entry-/bonus-rail-PNGs: Einstieg und erhöhte Bonusspur
- shop-*.png: Werkstatt, Gegenstandsvorschau, leere Suche und drei Fenstergrößen
- environment-0.png bis environment-7.png, environment-fullhd*.png: Kulissen/Themes
- transition-*.png: gerenderte Übergangsstufen, keine aufgezeichneten Live-Läufe

Prüfbereiche:
- Eventabschnitt: Vorbereitung bleibt unsichtbar, tatsächlicher Eintritt/Austritt,
  später erzeugte Hindernisse, keine leeren/zeitbasierten Prämien, echter Wind,
  mittiges Banner in sechs Auflösungen, Checkpoint-/Tod-Status und World-Rebase
- Debounced Coin-/Statistik-Writes laufen im Worker: blockierte Datei hält Gameplay
  nicht auf, jüngere Daten bleiben erhalten, Profile getrennt, Fehlerretry und Flush
- gesperrte Einstellungs-/Profildateien, Wiederholungen und Profiltrennung
- Eingabe-Aliase, Fokus/Pause, Sprung/Doppelsprung, Air-Dash, Shield und Lava
- echte UpdateGame-Durchläufe mit sieben Hindernisarten, vier Zufallsfolgen, zwei
  Geschwindigkeiten, drei Windrichtungen und normalem/Hardcore-Modus
- Laser-/Stampfer-Zeitübergänge einschließlich Restzeit und verschiedener Schrittgrößen
- Todesstrafen 100/200/400/800, danach maximal 800 und nur vorhandene Punkte;
  sieben echte Checkpoint-Tode, keine Minuspunkte/Schulden, neue Belohnungen,
  tatsächliche Abzüge in der Zusammenfassung und Rücksetzen beim neuen Run
- Fünf Stampfer-Zeichenphasen ohne Änderung an Zustand oder Geometrie
- Ellipsen-/Dreieckskollision: leere Ecken passieren, tatsächliche Kontakte töten
- zwölf reale Landungen mit anschließend 200ms Reaktionsweg: zwei Absprunghöhen,
  drei Windrichtungen und beide Modi; eigenständig auch mit --runway ausführbar
- zehn kleine Plattformbilder für fünf Materialien und zwei Höhen, begrenzter
  Cache, exakte Landekante und nur sichtbare Kacheln auch bei sehr langen Flächen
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

Enthalten ist ein durchgehender 100m-Lauf mit regulären Eingaben: Checkpoint,
Landung vor einem Laser, Coin-Reihen, absichtlicher Fehlversuch und echter Respawn.
Die tatsächlich eingesammelten Coin-IDs werden erfasst und nach dem Respawn auf
Nicht-Wiedererscheinen geprüft; keine feste Annahme über IDs 0/1 oder Coin-Orte.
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
Separat wird der neue Stampfer im verborgenen nativen Windows-Puffer mit 0/6
sichtbaren und zusätzlichen 300 außerhalb des Bilds liegenden Hindernissen gemessen.
Auch Fabrik, Ruinen und beide Übergänge werden mit sechs sichtbaren Stampfern
auf diesem nativen Puffer gemessen; Bitmap-/Windows-Pufferzeiten getrennt auswerten.
Je Szene werden 200 Bilder gezeichnet, die ersten 20 nicht ausgewertet; die
Pufferübergabe wird getrennt erfasst. Rechnerabhängige Zeiten sind Diagnosewerte.
Dies misst keine DWM-/Monitor-FPS oder Eingabelatenz.
Sichtbares Laufgefühl weiterhin im Spiel prüfen. Audioladen wird ohne Abspielen geprüft.

Eventablauf und mittige HUD-Anzeige gezielt prüfen:

  & ".\Tests\bin\Release\RegressionTests.exe" --events

EventPhaseTests.cs prüft Vorbereitung, realen Phasenbeginn/-abschluss, Stillstand,
nachträgliche Hindernisse, Wind, keine Doppelprämie, Checkpoint/Tod und Rebase.
Phasen sind räumliche Abschnitte; die interne Timerzahl ist keine feste Ablaufzeit.

Bonus-/Full-HD-Last gezielt messen, ohne sichtbares Fenster:

  & ".\Tests\bin\Release\RegressionTests.exe" --performance-bonus
  & ".\Tests\bin\Release\RegressionTests.exe" --bonus-autosaves
  & ".\Tests\bin\Release\RegressionTests.exe" --autosave-check

bonus-generation.csv trennt Bonus- und Hauptstreckenerzeugung über 32 Fälle.
bonus-render.csv misst Einstieg, obere Spur, 360 Funken und Übergang mit Funken
auf nativen Puffern bei 900x500 und 1920x1080. Keine Monitor-Bildratenmessung.
--bonus-autosaves führt zwölf Sekunden lang einen echten UI-Nachrichtentakt ohne
sichtbares Fenster aus: reguläre Eingaben/Münzen, Rendering und beide Dateispeicher-
Timer werden gemeinsam erfasst. bonus-autosaves.csv trennt frame/profile/stats.
--autosave-check prüft blockierte Writes, neuesten Dateistand, Profile, Retry und Flush.

Nur bei freiem Hauptmonitor: sichtbarer 20s-Bonus-Vollbildvergleich mit sehr leisen
Sounds, eigenem Spielstand und Escape zum Abbrechen:

  & ".\Tests\bin\Release\RegressionTests.exe" --live-bonus

native-fullscreen.csv enthält scene/on_bonus/coins/deaths zusätzlich zu Tick- und
Zeichenzeiten. Dieser Bonus-/Übergangsstress beginnt auf einer erzeugten oberen
Plattform und setzt die Kulisse auf den Übergang. Keine teleportierten Schritte im
laufenden Test; Resets sind echte Checkpoint-Respawns. Die ersten 500ms getrennt
auswerten, da erster Geräte-/Frameworkaufruf und Vorbereitungen enthalten sein können.

Zusätzlich Aktionslatenzen und Windows-Puffer prüfen (kein sichtbares Fenster):

  & ".\Tests\bin\Release\RegressionTests.exe" --performance-actions

action-frames.csv enthält Eingabe-, Update-, Zeichen- und Übergabezeiten für
Bewegung, Sprung/Doppelsprung und Dash bei 900x500 und Full HD. Verglichen werden
Bitmap und nativer WinForms-Zeichenpuffer eines unsichtbaren Fensterhandles.
native-audio.csv misst SoundPlayer.Play mit stummen PCM-Daten auf dem echten
Windows-Audiopfad. Die Messdaten sind Diagnosen, kein Nachweis subjektiver Flüssigkeit.
Der Modus prüft auch Callback-Begrenzung, UI-Thread, Pause/Dispose und blockierte
Erfolgsschreibzugriffe einschließlich Profiltrennung und Fehlerwiederholung.

Sichtbaren Vollbildlauf acht Sekunden lang automatisch aufzeichnen:

  & ".\Tests\bin\Release\RegressionTests.exe" --live-performance

Nur starten, wenn der Hauptmonitor kurz frei ist. Der Test zeigt eine eigene
flache Teststrecke, springt und dasht mit regulären Eingaben und schließt selbst.
ESC beendet früher. Effekte werden mit Lautstärke 1 im isolierten Testprofil gespielt.
native-fullscreen.csv enthält Tick-Abstände sowie Eingabe-, Update- und Paint-Zeiten.
Der Test misst die native Message-Loop, aber keine Monitor-Present-Zeit oder komplette
prozedurale Strecke. Native Vorher-/Nachhermessungen ohne parallele Builds ausführen.
Die Testhost-Messuhr startet vor der Laufvorbereitung. Für vergleichbare Laufwerte
die ersten 500ms getrennt auswerten; der erste Tick-Abstand enthält auch Warmup.
Die Spieluhr selbst startet nach der Vorbereitung.

Erkundende längere Eingabeläufe aufzeichnen:

  & ".\Tests\bin\Release\RegressionTests.exe" --playthrough

Diese Aufzeichnung verwendet einen einfachen Testspieler ohne Versetzen der Figur.
Er verfolgt die Hauptstrecke; die anspruchsvolleren optionalen Bonus-Einstiege
werden durch die eigenen Eingabesequenzen in --gameplay geprüft.
Sie umfasst zwölf feste Zufallsfolgen in beiden Modi mit einem Ziel von je 900m.
Nach echten Checkpoint-Respawns werden bis zu sechs Eingabestrategien verwendet,
einschließlich unterschiedlich langer Sprünge, Boden-/Air-Dash und Doppelsprung.
Die sechste Strategie berücksichtigt zusätzlich die sichtbare Stampferphase.
Maximal 18 Tode und 60000 Physikschritte pro Fall; keine Änderungen an der Spielwelt.
Erreichte Strecke, Abbruchgrund und goal_meters stehen in playthroughs.csv. Ein Abbruch kann
auch an der Steuerungsstrategie liegen und ist kein Nachweis eines Spielfehlers.
Es handelt sich um Diagnoseaufzeichnungen, nicht um fehlerfreie oder todfreie Langläufe.
CSV-Verläufe enthalten die Eingabeentscheidungen; PNGs und Geometrieaufzeichnungen
halten den Endzustand und den ersten Respawn fest.

Gezielte erkundende Suche nach Checkpoint-Sprungfolgen:

  & ".\Tests\bin\Release\RegressionTests.exe" --sequence

Spielt Seed 3 mit regulären Eingaben bis 710m und probiert danach vom tatsächlichen
Checkpoint aus Sprungdauer, Anflug und Dash-Zeitpunkte vor dem nächsten Stampfer.
CSV protokolliert jede Strategie, bei Erfolg zusätzlich Verlauf/PNG, andernfalls
den weitesten Versuch. Eine erfolglose Suche ist kein Beweis der Unpassierbarkeit.
Der Modus gehört nicht zur normalen Suite und kann mehrere Minuten dauern.

Sichtbarer Schritt-Test mit eigenen Spielständen:

  msbuild "Tests\LivePlaytest.csproj" /t:Build /p:Configuration=Debug
  & ".\Tests\bin\Debug\LivePlaytest.exe"

Die Testleiste hält dieselben Eingaben wie die Tastatur. F10 blendet sie aus/ein.
"Nach Impuls pausieren" hält den Test zwischen Aktionen an; ungeprüft läuft das Spiel
normal weiter. Die Leiste und der Schrittmodus sind ausschließlich im Test-Host.
