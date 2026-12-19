# Entwicklungsfahrplan – Gründerzeit

Grundlage: `CLAUDE.md` und das Konzept (https://claude.ai/artifact/2PsBXRJKcbTCre4mcjJQkw). Bei Widersprüchen gilt das Konzept.
Stand: 19.12.2026. Dieser Fahrplan wird nach jedem Meilenstein mit dem Spieler-Feedback aktualisiert.

## 1. Leitlinien für jeden Meilenstein

- **Simulation zuerst:** Jede neue Regel entsteht zuerst als reine C#-Klasse in `Assets/Scripts/Simulation/` mit EditMode-Tests. Danach erst kommen 3D-Welt und UI dazu.
- **Inhalte als Daten:** Aufträge, Ereignisse, Gesprächsstränge, Bauteile, Gebäude, Fahrzeuge als JSON in `Assets/Data/`. Der Code liest nur Schemas.
- **Jeder Meilenstein endet spielbar:** Windows-Build, kurze Testanleitung („Was ist neu, was soll getestet werden“), Feedback-Runde.
- **Kleine Commits**, ein Feature-Branch pro Meilenstein, Merge nach `main` nach der Abnahme.
- **Platzhalter-Grafik ist erlaubt:** Graubox-Modelle zuerst, Assets nachziehen, wenn die Mechanik sitzt.

## 2. Technisches Fundament (Teil von M0)

| Bereich | Festlegung |
|---|---|
| Engine | Unity 6 (installiert: 6000.7.1f1), URP-Vorlage, Linear Color Space |
| Pakete | URP 17.7, Input System 6.7, UI Toolkit, Unity Test Framework 1.9, `com.unity.nuget.newtonsoft-json` 3.2.1. First-Person-Controller selbst geschrieben (CharacterController) statt Starter Assets: kein Asset-Store-Import, keine Cinemachine-Abhängigkeit |
| Editor-Steuerung | unity-mcp (Coplay) für Szenenaufbau; alles Wichtige zusätzlich per Batchmode reproduzierbar |
| Assembly-Definitionen | `Gruenderzeit.Simulation` mit `noEngineReferences: true` (erzwingt die UnityEngine-Freiheit), `Gruenderzeit.Gameplay`, `Gruenderzeit.UI`, `Gruenderzeit.Tests.EditMode` |
| Tests per Kommandozeile | `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults TestResults/editmode.xml -logFile -` (ohne `-quit`) |
| Build per Kommandozeile | Editor-Skript `BuildScript.BuildWindows()` über `-executeMethod`, Ausgabe nach `Builds/` (in `.gitignore`) |
| Spielstand | `%USERPROFILE%/AppData/LocalLow/<Firma>/<Produkt>/saves/slot1.json` (`Application.persistentDataPath`), mit `saveVersion` für spätere Migrationen |
| Zufall | eigener `SimRandom` (z. B. PCG/xorshift) mit Seed im Spielstand, nie `UnityEngine.Random` oder `System.Random` ohne Seed in der Simulation |

### Simulations-Kern (Skizze)

```
GameState            // gesamter Spielstand, serialisierbar
  Clock              // Tag, Uhrzeit; ein Spieltag ≈ 20 min, Nacht = Pause/Schlafen
  Finance            // Konto, Buchungen, später GuV, Kredite, Steuern
  PlayerNeeds        // Hunger, Durst, Energie
  Reputation         // Kunden, Mitarbeiter, Presse, Anleger (getrennt)
  Flags              // Gedächtnis für Ereignisse und NPCs
  Difficulty         // Werte aus Assets/Data/difficulty.json
Simulation
  BuyItem(), Sleep() … // Aktionen als Methoden mit ActionResult (Text-Schlüssel); einziger Weg, den Zustand zu ändern
  Advance(minutes)   // Echtzeit-Anteil (Uhr, Bedürfnisse)
  OnDayTick()        // feste Tagesrechnung: Löhne, Raten, Markt, Ereignisse
```

Gameplay und UI rufen nur Aktionen und `Advance` auf und lesen `GameState`. So bleiben Tests, Balance-Läufe und Spielstände unabhängig von der Grafik.

## 3. Zuordnung der Konzept-Systeme zu Meilensteinen

Einige Systeme aus dem Konzept sind im Meilenstein-Abschnitt nicht genannt. Vorschlag für die Zuordnung:

| System | Meilenstein |
|---|---|
| Schwierigkeitsgrade (Datenstruktur, Startkapital, Bedürfnis-Rate) | M0, restliche Werte jeweils mit dem System |
| Fahrzeugphysik, Schäden, Sprit, Tankstelle | M1 |
| Große Karte, Minimap mit Route | M1 |
| Tutorial-Aufgabenliste oben rechts | M1, wird in jedem Meilenstein erweitert |
| Radio (Radio-Browser-API, Ersatzsender) | M1 (Transporter), Büro in M3 |
| NPC-Gesprächssystem + erste ~30 Stränge | M1, auf 100 Stränge bis M4 |
| Ruf (Kunden) und Flags | M1, weitere Ruf-Achsen ab M3 |
| Auswirkungen der Bedürfnisse (langsamer, Fehler) | M2 |
| Firmenname, Börsenkürzel, Logo-Baukasten | M3 (Firmengründung beim ersten Händler-Vertrag) |
| Ereignis-Engine und Entscheidungskarten | M3 (Grundsystem), Inhalte wachsen ab M4 |
| Tipp-App (Handbuch) | M3 |
| Tourenplanung am PC | M3, Routen-Software in M4 |
| Makler-App, mehrere Grundstücke, Gebäudekatalog S–XL | M3 (eingeschränkt), voll in M4 |
| Paketarten: Standard / Express / Sperrgut, Kühlware / Gefahrgut | M2 / M3 / M4 / M6 |
| Fahrzeugklassen: Transporter / Lastenrad / 7,5-Tonner, Sattelzug / Frachtflugzeug | M1 / M3 / M4 / M6 |
| Konjunktur, Energie- und Lohnschwankungen, Spitzenzeiten | M4 |
| Paketshops und Paketautomaten | M4 |
| Insolvenz-Ablauf (je nach Schwierigkeit) | M4 (mit Krediten) |
| Betriebsrat, Streiks | M5 |
| Nachhaltigkeit (E-Flotte, Solar) | M5 |
| Kartellbehörde | M5 |
| Eigenes Aktiendepot | M5 |
| Hintergrund-Simulation der Pakete (nur nahe Pakete als 3D-Objekte) | M4 |
| Endlosmodus nach dem Sieg | M6 |

## 4. Meilensteine

### M0 Grundgerüst

**Ziel:** Laufen, umschauen, Dinge aufheben; Uhr, Geld und Bedürfnisse laufen und werden gespeichert.

- Projekt: Unity-Projekt mit URP, Ordnerstruktur, Assembly-Definitionen, `.gitignore` für Unity, LFS prüfen, `Assets/ThirdParty/LICENSES.md`.
- Simulation: `Clock`, `Finance` (Startkonto aus Schwierigkeit), `PlayerNeeds` (Abfall pro Spielminute, Auffüllen durch Essen/Trinken/Schlafen), `Difficulty`, `SimRandom`, `SaveGame` (JSON rein/raus).
- Gameplay: First-Person-Controller, Fadenkreuz, Interaktion per Raycast (`IInteractable`: aufheben, benutzen, kaufen, schlafen), Gegenstand in der Hand.
- UI: HUD mit Uhrzeit, Kontostand, drei Bedürfnis-Symbolen; Pause-Menü mit Speichern/Laden, Schwierigkeitswahl beim neuen Spiel.
- Testszene: Grundstück mit Haus der Mutter (Bett → schlafen bis morgens), Kiosk (Sandwich, Wasser, Kaffee), geparkter Transporter (noch nicht fahrbar).
- Tests: Uhr (Tageswechsel, Nachtpause), Geld (keine negativen Käufe), Bedürfnisse (Abfall, Grenzen 0–100, Schwierigkeitsfaktor), Spielstand (Speichern → Laden ergibt denselben Zustand).
- **Spielbar, wenn:** Du kannst einen Tag lang herumlaufen, am Kiosk essen und trinken, bei Mutter schlafen, speichern, das Spiel beenden und denselben Stand wieder laden.

### M1 Das HQ

**Ziel:** Phase 1 des Konzepts: als Ein-Mann-Kurier Geld verdienen und die eigene Halle herrichten.

- Simulation: `Job`-System (Angebot, Annahme, Frist, Bezahlung, Strafe), Jobs aus `Assets/Data/jobs/*.json` (Paket austragen, Abholung, Umzug); Fahrzeugzustand und Sprit; Kundenruf; Halle als Besitz mit Zustand (Dreck- und Renovierungsgrad).
- Fahren: Transporter mit WheelColliders, Cockpit-Ansicht, Laderaum, Gewicht beeinflusst Fahrverhalten, Kollisionsschäden am Fahrzeug, Tankstelle, Werkstatt.
- Welt: erste Ausbaustufe der festen Karte (ein Viertel der Großstadt + Gewerbegebiet), Graubox-Gebäude, Abgabepunkte.
- Handy: Auftrags-App, Kontostand, Karte.
- Karte und Minimap mit Markierung, Routenlinie und Entfernung (NavMesh oder eigenes Straßengraph-Routing).
- NPC-Gespräche: Strang-Datenformat (Kategorie, Bedingungen, Tonfall-Varianten, Platzhalter, Antworten mit Wirkungen), Auswahl-Logik, Gesprächs-UI, ~30 Stränge (Begrüßung, Aufträge, Abschied).
- HQ: Halle kaufen, putzen (Wischmopp, Müllsäcke, Flecken) und renovieren (spachteln, streichen, Licht); Fortschritt in der Simulation.
- Radio im Transporter: Senderliste über Radio-Browser-API, Stream-Wiedergabe, eingebauter Ersatzsender.
- Tutorial-Aufgabenliste mit den ersten Schritten.
- Grundgeräusche (vorgezogen aus M6): Schritte je Boden (Gras, Asphalt, Holz), Umgebung (Vögel, Stadt), Aufheben, Kaufen, Essen/Trinken, Motor/Bremse/Unfall. Quellen: Car & Transportation Sounds, Kenney Audio (CC0), Freesound (CC0). Eigene `SoundLibrary` mit IDs in `Assets/Data/sounds.json`.
- Tests: Job-Lebenszyklus, Fristen, Strafen, Spritverbrauch, Schadensberechnung, Gesprächsauswahl nach Bedingungen, Platzhalter-Ersetzung.
- **Spielbar, wenn:** Vom Start mit 500 USD lassen sich in etwa 1,5 Stunden Jobs fahren, die Halle kaufen und vollständig renovieren.

### M2 Erste Pakete

**Ziel:** Der Paket-Kernablauf in einer Halle: annehmen → scannen → sortieren → verladen → zustellen.

- Simulation: `Parcel` (Absender, Ziel, Größe, Gewicht, Zustand, Frist), Paketfluss-Zustände, erster Händler-Vertrag, Preis pro Paket, Zustellversuch/Nicht-zu-Hause, Schäden durch Unfälle.
- Gameplay: Handscanner, Pakete physisch tragen, Regalfächer nach Zielgebiet, Transporter beladen (Reihenfolge zählt), Zustellung an Haustüren.
- Bedürfnisse wirken: Hunger/Müdigkeit → langsamer, mehr Sortierfehler, unsichereres Fahren.
- Weitere Stadtviertel, Kunden-Adressen als Daten.
- Kennzahlen-Grundlage: Pakete pro Tag, Zustellquote beim ersten Versuch.
- Tests: Paketzustände, Vertragsabrechnung, Zustellquote, Wirkung der Bedürfnisse.
- **Spielbar, wenn:** Ein kompletter Arbeitstag mit 30–50 eigenen Paketen fühlt sich rund an, Phase 1 endet mit dem ersten Händler-Vertrag (insgesamt ca. 3 h).

### M3 Kleiner Paketdienst – MVP

**Ziel:** Phase 2: Vom Fahrer zum Chef. Erste Automatisierung.

- Simulation: `Personal` (Fahrer, Sortierer, Reinigung; Lohn, Zufriedenheit, Krankheit), Flotte (Kauf, Verschleiß, Werkstatt), Reinigungsfirma, einfache GuV und Steuern, Tages-Tick mit Lohn- und Kostenabbuchung, Ereignis-Engine mit Bedingungen + Entscheidungskarten (erste ~15 Ereignisse), Ruf-Achsen Mitarbeiter und Presse.
- KI-Fahrer: fahren Touren sichtbar in der Welt in deiner Nähe, sonst abstrakt gerechnet.
- Bau-Modus: Ansicht von oben mit Raster, Katalog (Regale, Förderband gerade/Kurve, Rutsche, Ladetor), drehen, setzen, abreißen (Erstattung nach Schwierigkeit); Pakete laufen sichtbar über die Bänder, Durchsatz pro Stunde.
- Büro-PC: Personal, Einkauf, Fahrzeuge, Buchhaltung, Tourenplanung (Stopps ziehen), Tipp-App; Radio im Büro.
- Firma gründen: Name, Kürzel, Logo-Baukasten (auf Transportern sichtbar).
- Express-Pakete, Lastenrad.
- Balance-Test: Headless-Lauf über 365 Spieltage mit einfacher Bot-Strategie prüft, dass Phase 2 in etwa 7 h erreichbar ist und keine Endlos-Geldquelle existiert.
- **Spielbar (MVP), wenn:** 5 Fahrer, 500 Pakete am Tag, erste Förderbänder laufen, und es macht Spaß, Aufgaben abzugeben. Ausführlicher Spieltest, danach Entscheidung über Änderungen vor M4.

### M4 Paketzentrum

**Ziel:** Phase 3: Logistik-Manager mit Hub-and-Spoke-Netz.

- Bau-Modus erweitert: Scanner-Tunnel, Sortierweichen, Laderampen, Strom und Wartung, Engpässe leuchten rot.
- Hintergrund-Simulation der Pakete (Durchsatzmodell), nur nahe Pakete als 3D-Objekte – Leistungsziel: 10.000 Pakete/Tag bei stabilen FPS.
- Schichten, Depots in Nachbarstädten, Nachtlinien-LKW (7,5-Tonner, Sattelzug), Laufzeitversprechen mit Vertragsstrafen.
- Kredite (Rahmen, Zinsen, Raten, Sondertilgung, Mahnung, Pfändung, Insolvenz je nach Schwierigkeit).
- Konkurrenz: KI-Paketdienste mit Kasse, Kosten, Strategie; Preisreaktion, Marktanteile, Übernahme kleiner Konkurrenten.
- Markt: Konjunktur, Sprit- und Strompreise, Lohninflation, Preisempfindlichkeit, Black Friday/Weihnachten.
- Paketshops/-automaten, Sperrgut und Kühlware, Routen-Software, Kooperationen mit Händlern (Sidejob → Rahmenvertrag → Kooperation).
- Makler-App voll, Gebäudekatalog S–XL, mehrere Grundstücke, restliche Karte (Kleinstädte, Hafen, Flughafen als Kulisse).
- NPC-Stränge auf 100 vervollständigen.
- Tests: Kreditregeln, Insolvenz-Ablauf, Nachfragefunktion, Konkurrenz-Reaktion, Engpass-Rechnung; Balance-Lauf Phase 3.

### M5 E-Commerce und Börse

**Ziel:** Phase 4: Vorstand eines börsennotierten Konzerns.

- Onlineshop und Marktplatz (Sortiment, Gebühren), Fulfillment-Lager, Retouren.
- Börse: Bewertungsmodell (Gewinn, Wachstum, Marge, Umsatz/Mitarbeiter, Schulden, Stimmung), erfundene Konzerne mit eigenen Kursen, Rangliste, Börsengang, Quartalszahlen mit Prognose, Kapitalerhöhung, Rückkauf, Dividende.
- Übernahmen (bar oder in Aktien), Joint Ventures mit Gewinnbeteiligung, Kartellbehörde ab ~40 % Marktanteil.
- Eigenes Aktiendepot, Nachrichten-Ticker, Aktientipps in Gesprächen.
- Betriebsrat und Streiks, Nachhaltigkeit (E-Flotte, Ladestationen, Solar).
- Monitorwand im HQ (Paketströme, Kurse), Konzernzentrale mit Chefetage.
- Tests: Bewertungsformel (Beispielwege aus dem Konzept: 200 Mrd. Gewinn × KGV 25, 500 Mrd. Umsatz × KUV 10), Verwässerung, Übernahmepreise.

### M6 Weltkonzern und Feinschliff

**Ziel:** Phase 5 und ein rundes Gesamtspiel von ca. 45 h.

- Internationale Hubs über Büro-PC und Frachtflughafen, Luftfracht, Roboterarme, autonome Transporter und Drohnen, Gefahrgut, Regulierung/Politik/Medien-Ereignisse.
- Siegbedingung > 5 Billionen USD, Siegbildschirm, Endlosmodus.
- Automatisierte Balance-Läufe über das ganze Spiel und alle drei Schwierigkeitsgrade (Zielzeiten 3/7/12/13/10 h).
- Grafik-Feinschliff (einheitliche Asset-Pakete, Licht), Sound (Kenney, Freesound CC0, Sonniss), Performance, Lizenzliste vollständig.

## 5. Risiken und Gegenmaßnahmen

| Risiko | Gegenmaßnahme |
|---|---|
| Spielwelt (Karte) wird zum Zeitfresser | Karte in Ausbaustufen bauen (M1 ein Viertel, M4 vollständig), modulare Straßen-Kacheln |
| Fahrphysik fühlt sich schlecht an | Früh in M1 eigenen Spieltest nur fürs Fahren einplanen |
| Performance bei vielen Paketen | Durchsatzmodell in der Simulation, Objekt-Pooling, sichtbare Pakete nur in Spielernähe (ab M4 Pflicht) |
| Balance über 45 h schwer überschaubar | Headless-Balance-Läufe ab M3, Werte ausschließlich in JSON |
| Assets passen stilistisch nicht zusammen | Wenige Paketlinien festlegen (vor M1), Graubox bis dahin |
| Radio-Streams (Formate, Ausfälle) | Nur MP3/AAC-Streams filtern, Zeitlimit, sofortiger Wechsel auf Ersatzsender |
| Spielstand-Format ändert sich ständig | `saveVersion` und Migrationsschritte ab M0 |

## 6. Entscheidungen

| # | Frage | Entscheidung |
|---|---|---|
| 1 | Gratis-Asset-Grundlinie | **teilweise festgelegt** – siehe Asset-Liste unten; fehlt noch: Lagerhalle (HQ), Transporter mit Innenraum, Kartons/Putzzeug |
| 2 | Routing | **Eigenes Straßennetz** (Graph aus Knoten/Kanten, A*), genutzt für Minimap, Tourenplanung, KI-Fahrer |
| 3 | Schlafen | **Zeitsprung bis zum Morgen**, dabei läuft die Tagesrechnung |

### Asset-Liste (geprüft 18.12.2026, alle kostenlos, Standard Unity Asset Store EULA)

**Übernommen:**

| Paket | Zweck | URP | Link |
|---|---|---|---|
| Dine & Dash (Retro Diner) | Imbiss/Kiosk | ✅ | https://assetstore.unity.com/packages/3d/environments/dine-dash-free-retro-american-diner-exterior-with-neon-and-parki-422952 |
| Street Lights Pack 01 | Straßenlaternen | ✅ | https://assetstore.unity.com/packages/3d/props/exterior/street-lights-pack-01-309482 |
| Traffic Cones and Barriers | Absperrungen | ✅ | https://assetstore.unity.com/packages/3d/environments/urban/traffic-cones-and-barriers-407504 |
| Car Garage Shop (4,3 GB) | Werkstatt, Requisiten | ✅ | https://assetstore.unity.com/packages/3d/environments/car-garage-shop-game-environment-353008 |
| Car & Transportation Sounds | Fahrzeug-Sounds | ✅ | https://assetstore.unity.com/packages/audio/sound-fx/car-and-transportation-sounds-collection-322871 |
| European Forests – Realistic Trees | Bäume | ✅ | https://assetstore.unity.com/packages/3d/vegetation/trees/european-forests-realistic-trees-229716 |
| WasteOvergrowth (Müll) | Putzen, Dreck (Stil prüfen: eher stylized) | ✅ | https://assetstore.unity.com/packages/3d/environments/wasteovergrowth-comprehensive-trash-and-waste-pack-290387 |
| Cardboard Boxes with Tape | Pakete, Kartons (realistisch, PBR) | ✅ | https://assetstore.unity.com/packages/3d/props/cardboard-boxes-with-tape-305511 |
| Industrial Set v3.0 (modular) | HQ-Halle, Paketzentrum (Stil prüfen: Low-Poly) | ✅ | https://assetstore.unity.com/packages/3d/environments/industrial/rpg-fps-game-assets-for-pc-mobile-industrial-set-v3-0-101429 |
| Industrial Zone Modular Pack v1.0 (749 MB) | Gewerbegebiet, HQ-Halle außen | ✅ | https://assetstore.unity.com/packages/3d/environments/industrial-zone-modular-pack-v1-0-142157 |
| Versatile Building Kit (15 Gebäude, Medium Poly) | Stadtgebäude, Hochhäuser | ✅ | https://assetstore.unity.com/packages/3d/props/versatile-building-kit-15-medium-poly-models-for-game-developmen-303398 |
| Transporter Van (Sketchfab, CC BY-NC 4.0) | Transporter des Spielers, aufbereitet per Blender-Skript | ✅ | https://sketchfab.com/3d-models/transporter-van-free-download-8c4e2162cea4498395cc5bc8064a6c20 |

**Platzhalter mit Vorbehalt** (URP unbekannt, nach Import mit Render Pipeline Converter prüfen):

| Paket | Zweck | Link |
|---|---|---|
| Town Houses Pack (2016) | Wohnhäuser | https://assetstore.unity.com/packages/3d/environments/urban/town-houses-pack-42717 |
| Furnished Cabin | Innenraum Haus der Mutter | https://assetstore.unity.com/packages/3d/environments/urban/furnished-cabin-71426 |
| Van (2014) | Transporter-Platzhalter, vermutlich ohne Innenraum | https://assetstore.unity.com/packages/3d/vehicles/van-22061 |
| Yughues Free Bushes | Büsche | https://assetstore.unity.com/packages/3d/vegetation/plants/yughues-free-bushes-13168 |
| Rocks FREE pack | Steine, Deko | https://assetstore.unity.com/packages/3d/props/exterior/rocks-free-pack-98219 |
| American Sedans (Low-Poly) | geparkte Autos als Kulisse | https://assetstore.unity.com/packages/3d/vehicles/land/american-sedans-taxi-police-classic-317900 |
| POLYGON Office Building (2018) | Bürogebäude, erst ab M4/M5 | https://assetstore.unity.com/packages/3d/environments/urban/polygon-office-building-82282 |

**Verworfen:** EasyRoads3D (eigenes Straßennetz), Procedural Building Builder, Free Plane Tree (nur HDRP), Bus/Tram (nur Built-in), Hatchback and Sedan (Comic-Stil), City Street Skyboxes, Terrain Textures Pack (ambientCG reicht), Simple City Pack und Building Constructor (Low-Poly), o3n UMA Races (nur Built-in, braucht UMA 3). Unity Warehouse (nur HDRP), Apartment Kit (nur Built-in), Simple Ambulance Van (Comic-Stil, alt). Figuren: Starter-Assets-Figur, NPCs ab M3 über Mixamo.

### Asset-Quellen (nur kostenlos)
- Unity Asset Store – Filter „Free Assets“ + Render Pipeline „URP“
- Fab (fab.com) – Filter „Free“, Format für Unity (FBX), Lizenz je Paket prüfen
- Poly Haven, ambientCG – CC0-Modelle, Texturen, HDRIs
- Kenney, Quaternius – CC0, eher Low-Poly (nur, wenn es zum Stil passt)
- Audio: Kenney Audio, Freesound (nur CC0), Sonniss GDC-Bundles

## 7. Feste Vorgaben (gelten für alle Meilensteine, nicht ohne Grund ändern)

| Bereich | Vorgabe |
|---|---|
| Maßstab | 1 Unity-Einheit = 1 m, Y oben |
| Spielzeit | Aktiver Tag 06:00–22:00 = 960 Spielminuten in 20 Echtminuten (1 Spielminute = 1,25 s); 22:00–06:00 nur per Schlafen |
| Geld | intern `long` in Cent, Anzeige „1.234,56 USD“ |
| Prozentwerte | intern `double` 0–1, Bedürfnisse 0–100 |
| Daten-IDs | `snake_case`-Strings (`job_umzug_klein`), nie Listen-Index |
| JSON | Newtonsoft, camelCase, Enums als String, jede Datei mit `schemaVersion` |
| Straßennetz | Knoten (Position, ID) + Kanten (Spuren, Tempo-Richtwert) in `Assets/Data/roads.json`, von Hand gepflegt; `ProjectSetup.Map.cs` baut daraus Straßen, Laternen und Häuser. Adressen liegen 9 m neben der Straßenmitte |
| Tastenbelegung | WASD, Maus, Shift rennen, Leertaste springen, E benutzen/aufheben, linke Maus Gegenstand verwenden, G ablegen, F ein-/aussteigen, Tab Handy, M Karte, B Bau-Modus, R Radio, F5 speichern, F9 laden, Esc Menü |
| Namen | Code Englisch, Spieltexte Deutsch in `Assets/Data/texts/de.json` (keine Texte im Code) |

## 8. Aktueller Stand

M0 ist abgenommen und in `main`. M1 läuft auf dem Branch `m1-das-hq`. Testkette: `Tools/unity.sh all` (Setup, Tests, Build; der Unity Hub muss laufen, er liefert die Lizenz).

**M1 fertig (wartet auf Spieltest):**
- Transporter fahren, Sprit, Unfallschaden, Tankstelle, Werkstatt
- Aufträge über das Handy (Tab): Angebote, Fristen, Strafen, Kundenruf, Pakete tragen, ein- und ausladen, Leuchtsäulen und Auftragsanzeige

- Fahrwerk nach Spielerfeedback vom 19.12.2026: Federung, Haftung, Stabilisatoren und tempoabhängiger Lenkeinschlag aus `vehicles.json`, Lenkrad dreht sich (`TransporterPostprocessor` löst es beim Import aus dem Modell)
- Handy mit Startbildschirm und Apps (Aufträge, Bank, Fahrzeug, Immobilien). Es hält weder Zeit noch Figur an; umsehen mit gehaltener rechter Maustaste
- Auswahlmenüs (`WorldMenu`) an Kiosk, Tankstelle, Werkstatt und Verkaufsschild. Neue Orte nutzen dasselbe Menü statt reiner Texthinweise
- Halle kaufen (1.200 USD), putzen und renovieren (Material ca. 600 USD), danach Feldbett zum Schlafen; Werte in `properties.json`

- Karte, erste Stufe: Stadt (rund 65 % der Fläche) mit Stadtpark, dazu Dorf mit Feldern und Hof, Wald und Industriegebiet, 32 Adressen. Bebauung je Straße über `zone` in `roads.json`
- Wege über das Straßennetz (`RoadNetwork`), große Karte (M oder Handy), Minimap mit Route (`Navigator`, `MapView`)
- Gestaltete Ecke am Start als Vorlage (`ProjectSetup.Corner.cs`): Park mit Beeten, Hecken, Laternen, Haus der Mutter, Kiosk, Tankstelle, Werkstatt. `ShopFront` gilt für alle Läden der Stadt

**Asset-Pakete:** `node Tools/import_packages.js [Name ...]` holt sie aus dem Asset-Store-Cache nach `Assets/ThirdParty/`. Elf neue Pakete (Scheune, Werkstatt, Diner, Tankstellen, Häuser, Büsche, Kiosk) liegen dort, sind aber noch nicht in Unity geöffnet und nicht in der Szene verbaut.

**UI-Stil (Vorgabe vom 19.12.2026):** Symbol oder Zahl vor Text, keine Sätze im HUD. Farben, Abstände und Klassen stehen oben in `Assets/UI/Hud.uss`, Bausteine in `Ui.cs`, Symbole in `Icon.cs` (in Texten als `:food:`, Tasten als `[E]`). Erfolge, die man ohnehin sieht, bekommen nur ein Geräusch (`GameManager.Quiet`). Bedienhinweise verschwinden nach fünf Malen (`Hints`).

**Licht:** `DayCycle` steuert Sonne, Himmel, Laternen und Scheinwerfer nach der Spieluhr. Neue Nachtlampen dort anmelden (`ProjectSetup.BuildDayCycle`).

**Schrift:** UI-Text nutzt die vorgebackene Schrift `Assets/UI/Fonts/InterUI.asset` mit dem Textgenerator `standard`. Nicht auf dynamische Schrift oder `advanced` umstellen: dann fehlten oder verzerrten sich Zeichen in der EXE bei etwa jedem siebten Start. Neue Sonderzeichen in `FontBaker.cs` ergänzen und `InterUI.asset` löschen, dann `Tools/unity.sh setup`.

**EXE prüfen:** `Gruenderzeit.exe -autoshot <Ordner> [-autohall] [-shots "name:x,z,yaw;..."]` speichert Screenshots samt UI und beendet sich.

**M1 offen, in dieser Reihenfolge:**
1. Assets und Sounds einbinden (vorgezogen, Entscheidung vom 19.12.2026): Stilprobe einer Straßenecke nach `Referenzgrafik.gif` (Rasen, Pflaster, Häuser, Bäume, Licht, Geldbörse als Geldanzeige), Grundgeräusche
2. ~~Straßennetz, größere Karte, große Karte und Minimap mit Route~~ (fertig, wartet auf Spieltest)
3. NPC-Gespräche (~30 Stränge), mit Mixamo-Figuren (vorgezogen aus M3)
4. Tutorial-Aufgabenliste, Radio
5. Balance: Halle nach etwa 1,5 h erreichbar
