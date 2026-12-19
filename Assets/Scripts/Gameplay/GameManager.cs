using System;
using System.Collections.Generic;
using System.IO;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Verbindet Unity mit der Simulation: lädt Daten, treibt die Uhr, speichert und lädt.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>Alle JSON-Dateien aus Assets/Data (wird von ProjectSetup befüllt).</summary>
        [SerializeField] TextAsset[] dataFiles;
        [SerializeField] DifficultyLevel startDifficulty = DifficultyLevel.Normal;

        /// <summary>Inaktive Vorlage für Auftragspakete (siehe JobParcel.Spawn).</summary>
        [SerializeField] GameObject parcelTemplate;

        public GameObject ParcelTemplate => parcelTemplate;
        public GameData Data { get; private set; }
        public GameSimulation Sim { get; private set; }
        public bool Paused { get; private set; }
        public bool PhoneOpen { get; private set; }
        public bool MapOpen { get; private set; }
        /// <summary>Offenes Auswahlmenü an einem Ort der Welt, sonst null.</summary>
        public WorldMenu Menu { get; private set; }
        /// <summary>Menü offen: Figur und Fahrzeug reagieren nicht auf Eingaben. Das Handy blockiert nichts.</summary>
        public bool InputBlocked => Paused || Menu != null;
        /// <summary>Der Mauszeiger ist frei (Menü oder Handy), Klicks gehören der Oberfläche.</summary>
        public bool CursorFree => InputBlocked || PhoneOpen || MapOpen;

        /// <summary>Kurze Meldungen für das HUD.</summary>
        public event Action<string> Message;
        /// <summary>Ergebnis jeder angezeigten Aktion, z. B. für Geräusche.</summary>
        public event Action<ActionResult> ActionDone;
        /// <summary>Neues Spiel oder Spielstand geladen; Welt-Objekte setzen sich zurück.</summary>
        public event Action SimulationReplaced;
        public event Action<bool> PausedChanged;
        public event Action<bool> PhoneChanged;
        public event Action<bool> MapChanged;
        public event Action<WorldMenu> MenuChanged;
        /// <summary>Vor dem Speichern: Welt-Objekte schreiben ihre Position in den Spielstand.</summary>
        public event Action BeforeSave;

        static string SaveDir => Path.Combine(Application.persistentDataPath, "saves");
        static string SavePath => Path.Combine(SaveDir, "slot1.json");

        void Awake()
        {
            Instance = this;
            Data = GameData.Load(name =>
                (Array.Find(dataFiles, f => f != null && f.name == name)
                 ?? throw new InvalidOperationException("Datendatei fehlt in GameManager: " + name)).text);
            StartNewGame(startDifficulty, announce: false);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (Menu != null) CloseMenu();
                    else if (MapOpen) SetMapOpen(false);
                    else if (PhoneOpen) SetPhoneOpen(false);
                    else SetPaused(!Paused);
                }
                if (kb.tabKey.wasPressedThisFrame && !Paused)
                {
                    if (Menu != null) CloseMenu();
                    else SetPhoneOpen(!PhoneOpen);
                }
                if (kb.mKey.wasPressedThisFrame && !Paused && Menu == null) SetMapOpen(!MapOpen);
                if (kb.f5Key.wasPressedThisFrame) SaveGame();
                if (kb.f9Key.wasPressedThisFrame) LoadGame();
            }
            if (!Paused) Sim.Advance(Sim.RealSecondsToGameMinutes(Time.deltaTime));
        }

        public string T(string key, params object[] args) => Data.Texts.Get(key, args);

        /// <summary>Erfolge, die HUD, Geldbörse oder Welt schon zeigen. Sie bekommen nur ihr Geräusch, keinen Text.</summary>
        static readonly HashSet<string> Quiet = new HashSet<string>
        {
            "msg.bought", "msg.consumed", "msg.refueled", "msg.repaired", "msg.job_accepted",
            "msg.parcel_taken", "msg.parcel_loaded", "msg.parcel_unloaded", "msg.parcel_delivered",
        };

        public void Show(ActionResult r)
        {
            if (!r.Success || !Quiet.Contains(r.MessageKey)) Show(Sim.Text(r));
            ActionDone?.Invoke(r);
        }

        public void Show(string text)
        {
            Debug.Log("[Gruenderzeit] " + text);
            Message?.Invoke(text);
        }

        public void SetPaused(bool paused)
        {
            if (paused) { SetPhoneOpen(false); SetMapOpen(false); CloseMenu(); }
            Paused = paused;
            UpdateCursor();
            PausedChanged?.Invoke(paused);
        }

        public void OpenMenu(WorldMenu menu)
        {
            SetPhoneOpen(false);
            SetMapOpen(false);
            Menu = menu;
            UpdateCursor();
            MenuChanged?.Invoke(menu);
        }

        public void CloseMenu()
        {
            if (Menu == null) return;
            Menu = null;
            UpdateCursor();
            MenuChanged?.Invoke(null);
        }

        /// <summary>Das Handy hält weder die Zeit noch die Spielfigur an.</summary>
        public void SetPhoneOpen(bool open)
        {
            if (PhoneOpen == open) return;
            if (open) SetMapOpen(false);
            PhoneOpen = open;
            UpdateCursor();
            PhoneChanged?.Invoke(open);
        }

        /// <summary>Große Karte. Wie beim Handy läuft alles weiter.</summary>
        public void SetMapOpen(bool open)
        {
            if (MapOpen == open) return;
            if (open) SetPhoneOpen(false);
            MapOpen = open;
            UpdateCursor();
            MapChanged?.Invoke(open);
        }

        void UpdateCursor()
        {
            Cursor.lockState = CursorFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = CursorFree;
        }

        void ReplaceSimulation(GameSimulation sim)
        {
            CloseMenu();
            if (Sim != null) Sim.Notice -= Show;
            Sim = sim;
            Sim.Notice += Show;
            SimulationReplaced?.Invoke();
        }

        public void StartNewGame(DifficultyLevel level, bool announce = true)
        {
            ReplaceSimulation(GameSimulation.NewGame(Data, level, (ulong)DateTime.UtcNow.Ticks));
            if (announce) Show(T("msg.new_game", T("difficulty." + level.ToString().ToLowerInvariant())));
        }

        public void SaveGame()
        {
            BeforeSave?.Invoke();
            Directory.CreateDirectory(SaveDir);
            string tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, Sim.SaveToJson());
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(tmp, SavePath);
            Show(T("msg.saved"));
        }

        public void LoadGame()
        {
            if (!File.Exists(SavePath)) { Show(T("msg.no_save")); return; }
            try
            {
                ReplaceSimulation(GameSimulation.LoadFromJson(Data, File.ReadAllText(SavePath)));
                Show(T("msg.loaded"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Show(T("msg.load_failed"));
            }
        }
    }
}
