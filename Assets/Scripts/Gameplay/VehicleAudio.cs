using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>
    /// Fahrzeuggeräusche nacheinander: Tür, Anlasser, Motor. Den Ablauf gibt der VehicleController vor.
    /// Die Tonhöhe des Motors folgt dem Tempo innerhalb gedachter Gänge.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleAudio : MonoBehaviour
    {
        static readonly float[] GearTopKmh = { 18f, 38f, 62f, 92f, 130f };
        /// <summary>Einstieg in die lange Startaufnahme: kurz bevor der Motor bei 2,0 s anspringt.</summary>
        const float StarterFrom = 1.5f;
        const float EffectFadeSeconds = 0.2f;

        VehicleController vehicle;
        /// <summary>Tür und Anlasser teilen sich eine Quelle und können sich so nie überlappen.</summary>
        AudioSource effects, engine;
        float engineVolume;
        bool occupied, cranking;

        /// <summary>Drehzahl für die Anzeige, abgeleitet aus der Tonhöhe.</summary>
        public float Rpm => vehicle.EngineRunning ? Mathf.Lerp(900f, 4000f, Mathf.InverseLerp(0.9f, 1.9f, engine.pitch)) : cranking ? 300f : 0f;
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
            if (vehicle.Cranking != cranking)
            {
                cranking = vehicle.Cranking;
                if (cranking) PlayEffect("engine_start", StarterFrom);
                else if (occupied && !vehicle.EngineRunning) effects.Stop(); // Tank beim Starten leer
            }
            if (vehicle.EngineRunning)
            {
                if (engine.clip != null && !engine.isPlaying) engine.Play();
                FadeOutEffects();
            }
            UpdateEngine();
        }

        void FadeOutEffects()
        {
            if (!effects.isPlaying) return;
            effects.volume = Mathf.MoveTowards(effects.volume, 0f, Time.deltaTime / EffectFadeSeconds);
            if (effects.volume <= 0f) effects.Stop();
        }

        void UpdateEngine()
        {
            engine.volume = Mathf.MoveTowards(engine.volume, vehicle.EngineRunning ? engineVolume : 0f, Time.deltaTime * 1.5f);
            if (!vehicle.EngineRunning && engine.volume <= 0f && engine.isPlaying) engine.Stop();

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
