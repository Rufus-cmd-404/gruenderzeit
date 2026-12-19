using System;
using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Armaturen im Fahrzeug: Tacho, Drehzahl, Tank, Warnlampen, Kilometerstand und Uhr im Radio. Gebaut von ProjectSetup.Cockpit.</summary>
    public sealed class VehicleCockpit : MonoBehaviour
    {
        /// <summary>Zeiger laufen von -Sweep bis +Sweep Grad, 0 = oben.</summary>
        public const float Sweep = 130f, FuelSweep = 55f;
        public const float MaxKmh = 160f, MaxRpm = 5000f;
        const float NeedleSpeed = 9f;

        [SerializeField] VehicleController vehicle;
        [SerializeField] VehicleAudio sound;
        [SerializeField] Transform speedNeedle, revNeedle, fuelNeedle;
        [SerializeField] TextMesh odometer, clock;
        [SerializeField] GameObject engineLamp, fuelLamp, repairLamp, radioDisplay;
        /// <summary>Skalen und Ziffern: selbstleuchtend, deshalb im Dunkeln nur bei besetztem Fahrzeug sichtbar.</summary>
        [SerializeField] GameObject illuminated;

        float speedAngle = -Sweep, revAngle = -Sweep, fuelAngle = -FuelSweep;
        int shownKm = -1, shownMinute = -1;

        public float SpeedAngle => speedAngle;

        static float Angle(float ratio, float sweep) => Mathf.Lerp(-sweep, sweep, ratio);

        void Update()
        {
            var sim = GameManager.Instance.Sim;
            var state = sim.Vehicle(vehicle.VehicleId);
            bool on = vehicle.Occupied;
            float fuel = (float)(state.FuelLiters / sim.Definition(state).TankLiters);

            Turn(speedNeedle, ref speedAngle, Angle(Mathf.Abs(vehicle.SpeedKmh) / MaxKmh, Sweep));
            Turn(revNeedle, ref revAngle, Angle(sound.Rpm / MaxRpm, Sweep));
            Turn(fuelNeedle, ref fuelAngle, Angle(on ? fuel : 0f, FuelSweep));

            Show(engineLamp, on && !vehicle.EngineRunning);
            Show(fuelLamp, on && fuel < 0.25f);
            Show(repairLamp, on && state.Condition < 0.25);
            Show(radioDisplay, on);
            Show(illuminated, on || !DayCycle.IsDark);

            int km = (int)state.OdometerKm, minute = (int)sim.State.Clock.MinuteOfDay;
            if (km != shownKm) odometer.text = (shownKm = km).ToString("000000");
            if (minute != shownMinute) clock.text = Format.TimeOfDay(shownMinute = minute);
        }

        static void Show(GameObject go, bool visible)
        {
            if (go.activeSelf != visible) go.SetActive(visible);
        }

        static void Turn(Transform needle, ref float angle, float target)
        {
            angle = Mathf.Lerp(angle, target, 1f - Mathf.Exp(-NeedleSpeed * Time.deltaTime));
            needle.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }
}
