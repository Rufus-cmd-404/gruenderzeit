using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>
    /// Fahrzeuggeräusche nacheinander: Tür, Anlasser, Motor. Wer sofort losfährt, hört gleich den Motor.
    /// Die Tonhöhe des Motors folgt dem Tempo innerhalb gedachter Gänge.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleAudio : MonoBehaviour
    {
        static readonly float[] GearTopKmh = { 18f, 38f, 62f, 92f, 130f };
        /// <summary>Ausschnitt der Startaufnahme: ab hier dreht der Anlasser, dann springt der Motor an. Der Rest ist Leerlauf.</summary>
        const float StarterFrom = 1f, StarterFires = 2f;
        const float MovingKmh = 2f;
        const float EffectFadeSeconds = 0.2f;

        VehicleController vehicle;
        /// <summary>Tür und Anlasser teilen sich eine Quelle und können sich so nie überlappen.</summary>
        AudioSource effects, engine;
        float engineVolume;
        bool occupied, starting;

        public bool EngineRunning { get; private set; }
        public bool EffectPlaying => effects != null && effects.isPlaying;

        void Start()
        {
            vehicle = GetComponent<VehicleController>();
            effects = AddSource();
            engine = AddSource();
            engine.loop = true;
            engine.volume = 0f;
            var sound = GameAudio.Find("engine_loop");
            if (sound == null) return;
            engine.clip = sound.clips[0];
            engineVolume = sound.volume;
        }

        AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.6f;
            source.minDistance = 4f;
            return source;
        }

        void PlayEffect(string id, float from = 0f)
        {
            effects.Stop();
            var s = GameAudio.Find(id);
            if (s == null) return;
            effects.clip = s.clips[Random.Range(0, s.clips.Length)];
            effects.volume = s.volume;
            effects.pitch = 1f + Random.Range(-s.pitchVariation, s.pitchVariation);
            effects.time = from;
            effects.Play();
        }

        void Update()
        {
            if (vehicle.Occupied != occupied)
            {
                occupied = vehicle.Occupied;
                PlayEffect("car_door");
            }
            UpdateIgnition(occupied && GameManager.Instance.Sim.HasFuel(vehicle.VehicleId));
            UpdateEngine();
        }

        void UpdateIgnition(bool on)
        {
            if (!on)
            {
                if (starting && occupied) effects.Stop(); // Tank leer während des Startens
                EngineRunning = starting = false;
                return;
            }
            if (!EngineRunning)
            {
                if (Mathf.Abs(vehicle.SpeedKmh) > MovingKmh) EngineRunning = true;
                else if (starting) EngineRunning = !effects.isPlaying || effects.time >= StarterFires;
                else if (!effects.isPlaying)
                {
                    starting = true;
                    PlayEffect("engine_start", StarterFrom);
                }
                if (!EngineRunning) return;
                starting = false;
                if (engine.clip != null && !engine.isPlaying) engine.Play();
            }
            // Läuft der Motor, blenden Tür und Anlasser aus
            if (!effects.isPlaying) return;
            effects.volume = Mathf.MoveTowards(effects.volume, 0f, Time.deltaTime / EffectFadeSeconds);
            if (effects.volume <= 0f) effects.Stop();
        }

        void UpdateEngine()
        {
            engine.volume = Mathf.MoveTowards(engine.volume, EngineRunning ? engineVolume : 0f, Time.deltaTime * 1.5f);
            if (!EngineRunning && engine.volume <= 0f && engine.isPlaying) engine.Stop();

            float speed = Mathf.Abs(vehicle.SpeedKmh), low = 0f, pitch = 1f;
            foreach (float top in GearTopKmh)
            {
                pitch = Mathf.Lerp(low > 0f ? 1.2f : 0.9f, 1.9f, Mathf.InverseLerp(low, top, speed));
                if (speed < top) break;
                low = top;
            }
            engine.pitch = Mathf.Lerp(engine.pitch, pitch, Time.deltaTime * 6f);
        }
    }
}
