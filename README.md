# JUMP and RUN

Ein Jump-and-Run-Spiel mit C#, Windows Forms und .NET Framework 4.8.
Das Projekt befindet sich in Entwicklung.

## Bauen und starten

Benötigt werden Windows, Visual Studio mit dem Workload **.NET-Desktopentwicklung**
und dem .NET Framework 4.8 Developer Pack.

1. `JUMP and RUN.sln` in Visual Studio öffnen.
2. `JUMP and RUN` als Startprojekt auswählen und mit **F5** starten.

Alternativ in einer Developer PowerShell for Visual Studio:

```powershell
msbuild "JUMP and RUN.sln" /t:Build /p:Configuration=Debug
& ".\JUMP and RUN\bin\Debug\JUMP and RUN.exe"
```

Die Grafiken sind in der Anwendung eingebettet. Persönliche Spielstände liegen
im Windows-Benutzerprofil und gehören nicht ins Repository.

## Standardsteuerung

| Aktion | Tastatur |
| --- | --- |
| Bewegen | A/D oder Pfeiltasten |
| Sprung / Doppelsprung | Leertaste / erneut in der Luft |
| Dash | Shift |
| Pause | Escape |
| Neuer Run | R |
| Vollbild / Fenster | F11 |

Unter **Steuerung > Tasten anpassen** lassen sich die Tasten ändern.
XInput-Controller: linker Stick/Steuerkreuz zum Bewegen, A zum Springen,
X oder RB für Dash und Start für Pause. In Menüs bestätigt A; B geht zurück.

Die Meilensteine zeigen Fortschritt und Ziele als filterbare Karten. Die Übersicht
lässt sich mit Maus, Tastatur und Controller bedienen. Auf den erhöhten Bonuswegen
liegen dichtere Münzbahnen als auf dem parallelen Hauptweg; ihr Magnetbereich ist
gegen Einsammeln vom darunterliegenden Hauptweg geschützt.

## Tests

Die Tests verwenden isolierte Spielstände. Aus dem Projektordner:

```powershell
msbuild "Tests\RegressionTests.csproj" /t:Build /p:Configuration=Release
& ".\Tests\bin\Release\RegressionTests.exe" ".\Tests\TestResults\Gesamt"
```

Optional vor dem Ergebnisordner einen Prüfbereich angeben:

| Argument | Prüfbereich |
| --- | --- |
| `--gameplay` | Physik, Eingaben, Strecken, Hindernisse, Checkpoints und HUD |
| `--balance` | Aufgabenprofile, Münzbahnen, Bonusdurchläufe und Belohnungen |
| `--flow` | Native Menüwechsel, Pause, Fensterwechsel und Steuerung |
| `--hazards` | Hindernisformen, Zeitphasen und konkrete sichere Eingabefolgen |
| `--checkpoint-routes` | Wiederholungen generierter Checkpointpassagen |
| `--endurance` | Aufzeichnung zusammenhängender 2.400-Meter-Läufe |
| `--performance-actions` | Messung von Bewegung, Sprüngen, Dash und Audiopfad |
| `--performance-bonus` | Messung von Bonuswegen und Umgebungswechseln |
| `--live-run` | Sichtbarer 20-Sekunden-Vollbildlauf mit echter Streckenerzeugung und Controllerabfrage |
| `--live-bonus` | Sichtbarer 20-Sekunden-Vollbildtest auf einem Bonusweg mit Umgebungswechsel |

Je Aufruf einen neuen oder leeren Ergebnisordner verwenden. Testausgaben sowie
`bin`/`obj` werden von Git ignoriert. Alte Testausgaben können gelöscht werden.
Diagnoseläufe sind anhand ihrer CSV-Ergebnisse zu bewerten: Ein abgeschlossener
Messlauf garantiert weder eine bestimmte Bildrate noch eine fehlerfreie Strecke.
Sichtbare Vollbildtests und Tests mit einem physischen Controller ergänzen die
automatischen Prüfungen.
Die beiden `--live-*`-Aufrufe übernehmen kurz den Hauptmonitor, schließen sich
selbst und lassen sich mit Escape beenden. Messungen bleiben auf den getesteten
Rechner und die jeweilige Build-Konfiguration begrenzt.

## Grafik und Ton

Die für dieses Projekt erstellten Runner-, Plattform-, Pickup-, Hindernis- und
Umgebungsgrafiken wurden mit dem eingebauten OpenAI-Werkzeug `image_gen` erzeugt.
Die Original-PNGs liegen in `JUMP and RUN/Assets`. Zuschnitt, Formmasken,
Einfärbung und Animation erfolgen im Spielcode. Die kurzen Toneffekte werden
prozedural erzeugt. Eine zusätzliche Musikgestaltung steht noch aus.
