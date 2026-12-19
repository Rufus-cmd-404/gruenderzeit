using System;
using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Spielt Geräusche nach ID (Assets/Data/sounds.json). Befüllt von ProjectSetup.</summary>
    public sealed class GameAudio : MonoBehaviour
    {
        [Serializable]
        public sealed class Sound
        {
            public string id;
            public AudioClip[] clips;
            public float volume = 1f;
            public float pitchVariation;
            /// <summary>Erfolgsmeldungen der Simulation, die dieses Geräusch auslösen.</summary>
            public string[] messages;
        }

        [SerializeField] Sound[] sounds = new Sound[0];

        static GameAudio instance;
        readonly AudioSource[] voices = new AudioSource[6];
        int nextVoice;
        GameManager Game => GameManager.Instance;

#if UNITY_EDITOR
        public void EditorSetup(Sound[] all) => sounds = all;
#endif

        void Awake()
        {
            instance = this;
            for (int i = 0; i < voices.Length; i++) voices[i] = gameObject.AddComponent<AudioSource>();
        }

        void Start()
        {
            Game.ActionDone += OnAction;
            Game.PhoneChanged += OnPhone;
            var ambience = Find("ambience");
            if (ambience == null) return;
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = ambience.clips[0];
            source.volume = ambience.volume;
            source.loop = true;
            source.Play();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (Game == null) return;
            Game.ActionDone -= OnAction;
            Game.PhoneChanged -= OnPhone;
        }

        void OnAction(ActionResult r)
        {
            if (!r.Success) { Play("denied"); return; }
            foreach (var s in sounds)
                if (Array.IndexOf(s.messages, r.MessageKey) >= 0) { Play(s.id); return; }
        }

        void OnPhone(bool open) => Play(open ? "phone_open" : "phone_close");

        /// <summary>Eintrag mit mindestens einem Clip, sonst null.</summary>
        public static Sound Find(string id)
        {
            if (instance == null) return null;
            var s = Array.Find(instance.sounds, x => x.id == id);
            return s == null || s.clips.Length == 0 ? null : s;
        }

        public static void Play(string id)
        {
            var s = Find(id);
            if (s == null) return;
            var voice = instance.voices[instance.nextVoice++ % instance.voices.Length];
            voice.Stop();
            voice.clip = s.clips[UnityEngine.Random.Range(0, s.clips.Length)];
            voice.volume = s.volume;
            voice.pitch = 1f + UnityEngine.Random.Range(-s.pitchVariation, s.pitchVariation);
            voice.Play();
        }
    }
}
