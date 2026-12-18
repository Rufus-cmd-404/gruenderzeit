# CLAUDE.md – Gründerzeit

Paketdienst-Simulator in Unity 6 (URP, C#). Das vollständige Konzept steht hier:
https://claude.ai/artifact/2PsBXRJKcbTCre4mcjJQkw
Bei Widersprüchen gilt das Konzept. Sprache im Spiel und in Kommentaren: Deutsch. Code-Bezeichner: Englisch.

## Eckdaten
- Ich-Perspektive, halbrealistischer, leicht "schäbiger" Indie-Simulator-Look.
- Start: gebrauchter Transporter + 500 USD. Ziel: Börsenwert > 5 Billionen USD (~45 h Spielzeit).
- Aktiv gespielt, kein Idle- oder Offline-Fortschritt.
- Feste, erfundene Weltkarte (kein echtes Land), von Anfang an komplett befahrbar.
- Fahren: einfach, aber glaubwürdig; keine Verkehrsregeln, Kollisionen mit Schäden.
- Bedürfnisse der Spielfigur: Hunger, Durst, Energie.
- NPC-Gespräche nur als Text aus einem Index von 100 kombinierbaren Strängen. Keine KI-Aufrufe zur Laufzeit.
- Radio: echte Internet-Sender über die Radio-Browser-API, eingebauter Ersatzsender.
- 3 Schwierigkeitsgrade (einfach, normal, hart), Werte siehe Konzept.
- Nur Maus und Tastatur. Nur kostenlose Assets; Lizenz jedes Pakets in `Assets/ThirdParty/LICENSES.md` notieren.

## Architektur-Regeln
- Simulation (Wirtschaft, Personal, Börse, Ereignisse, Kredite) als reine C#-Klassen in `Assets/Scripts/Simulation/`, ohne `UnityEngine`-Abhängigkeit. Fester Tages-Tick, Zufall nur über einen gesetzten Seed.
- Nur die Simulation rechnet. 3D-Welt und UI schicken Aktionen und zeigen den Spielstand an.
- Inhalte (Aufträge, Sidejobs, Ereignisse, Gesprächsstränge, Bauteile, Gebäude) als Daten (JSON oder ScriptableObjects) in `Assets/Data/`, nicht im Code.
- Spielstand als JSON im Benutzerordner.
- Jede Simulationsregel bekommt Tests im Unity Test Framework (EditMode), ausführbar per Kommandozeile im Batchmode.
- UI mit UI Toolkit, möglichst auf Geräten in der Spielwelt (Handy, Büro-PC, Monitore).

## Ordnerstruktur (Vorschlag)
```
Assets/
  Scripts/
    Simulation/   reine C#-Logik
    Gameplay/     Spieler, Fahrzeuge, Interaktion, Bau-Modus
    UI/           HUD, Handy, PC, Karte, Minimap, Tutorial
  Data/           JSON / ScriptableObjects
  Scenes/
  ThirdParty/     importierte Gratis-Assets + LICENSES.md
  Tests/EditMode/
```

## Meilensteine
M0 Grundgerüst, M1 Das HQ, M2 Erste Pakete, M3 Kleiner Paketdienst (MVP), M4 Paketzentrum, M5 E-Commerce und Börse, M6 Weltkonzern und Feinschliff. Details im Konzept.

### M0 Grundgerüst (erster Auftrag)
1. Unity-6-Projekt mit URP anlegen.
2. First-Person-Controller (Unity Starter Assets), Fadenkreuz, Gegenstände aufheben und benutzen.
3. Tageszeit-Uhr, Kontostand (500 USD), Bedürfnisse Hunger/Durst/Energie mit HUD-Symbolen.
4. Speichern und Laden als JSON.
5. Testszene: kleines Grundstück mit Haus der Mutter (Schlafen), Kiosk (Essen/Trinken kaufen) und gebrauchtem Transporter.
6. Erste EditMode-Tests für Uhr, Geld und Bedürfnisse.

## Arbeitsweise
- Nach jedem Meilenstein spielbare Version bauen; der Spieler testet und gibt Feedback.
- Kleine, beschreibende Commits. Große Binärdateien laufen über Git LFS (`.gitattributes`).
