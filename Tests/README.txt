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
Doppelsprung und Dash bleiben zusätzliche Bewegungsmöglichkeiten.
Der Langzeittest setzt die Figur zwischen Messblöcken auf das nächste Abschnittsende,
um viele Abschnitte und Weltverschiebungen zu prüfen. Er prüft Physik, Objektbereinigung
und Rendering unter Last; Hindernisse werden dabei nicht vollständig durchgespielt.
Laufzeiten gelten für den jeweiligen Testrechner. Der Langzeittest misst weder die
Bildrate auf anderen Rechnern noch subjektives Spielgefühl.
Die Audiotests bleiben stumm; die Tonvorschau im Einstellungsmenü dient der Hörprobe.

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

Erkundende längere Eingabeläufe aufzeichnen:

  & ".\Tests\bin\Release\RegressionTests.exe" --playthrough

Diese Aufzeichnung verwendet einen einfachen Testspieler ohne Versetzen der Figur.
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
