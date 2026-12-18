using System;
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

        public GameData Data { get; private set; }
        public GameSimulation Sim { get; private set; }
        public bool Paused { get; private set; }

        /// <summary>Kurze Meldungen für das HUD.</summary>
        public event Action<string> Message;
        /// <summary>Neues Spiel oder Spielstand geladen; Welt-Objekte setzen sich zurück.</summary>
        public event Action SimulationReplaced;
        public event Action<bool> PausedChanged;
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
                if (kb.escapeKey.wasPressedThisFrame) SetPaused(!Paused);
                if (kb.f5Key.wasPressedThisFrame) SaveGame();
                if (kb.f9Key.wasPressedThisFrame) LoadGame();
            }
            if (!Paused) Sim.Advance(Sim.RealSecondsToGameMinutes(Time.deltaTime));
        }

        public string T(string key, params object[] args) => Data.Texts.Get(key, args);

        public void Show(ActionResult r) => Show(Sim.Text(r));

        public void Show(string text)
        {
            Debug.Log("[Gruenderzeit] " + text);
            Message?.Invoke(text);
        }

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
            PausedChanged?.Invoke(paused);
        }

        public void StartNewGame(DifficultyLevel level, bool announce = true)
        {
            Sim = GameSimulation.NewGame(Data, level, (ulong)DateTime.UtcNow.Ticks);
            SimulationReplaced?.Invoke();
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
                Sim = GameSimulation.LoadFromJson(Data, File.ReadAllText(SavePath));
                SimulationReplaced?.Invoke();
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
