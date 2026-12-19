using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Motorgeräusch: Tonhöhe folgt dem Tempo innerhalb gedachter Gänge.</summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class VehicleAudio : MonoBehaviour
    {
        static readonly float[] GearTopKmh = { 18f, 38f, 62f, 92f, 130f };

        VehicleController vehicle;
        AudioSource engine;
        float volume;
        bool running;

        void Start()
        {
            vehicle = GetComponent<VehicleController>();
            var sound = GameAudio.Find("engine_loop");
            if (sound == null) { enabled = false; return; }
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = sound.clips[0];
            engine.loop = true;
            engine.spatialBlend = 0.6f;
            engine.minDistance = 4f;
            engine.volume = 0f;
            volume = sound.volume;
        }

        void Update()
        {
            bool on = vehicle.Occupied && GameManager.Instance.Sim.HasFuel(vehicle.VehicleId);
            if (on != running)
            {
                running = on;
                if (on) { GameAudio.Play("engine_start"); engine.PlayDelayed(0.6f); }
            }
            engine.volume = Mathf.MoveTowards(engine.volume, on ? volume : 0f, Time.deltaTime * 1.5f);
            if (!on && engine.volume <= 0f && engine.isPlaying) engine.Stop();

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
