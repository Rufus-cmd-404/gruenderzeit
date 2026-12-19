using System;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Licht nach der Spieluhr: Sonnenstand, Himmel, Dunst und Laternen. Zeigt nur an, die Uhr läuft in der Simulation.</summary>
    public sealed class DayCycle : MonoBehaviour
    {
        const float Sunrise = 270f, Sunset = 1215f; // 04:30 und 20:15
        const float MaxElevation = 52f;
        /// <summary>Unter diesem Sonnenstand (Grad) brennen Laternen und Scheinwerfer.</summary>
        const float LampElevation = 5f;

        [SerializeField] Light sun;
        [SerializeField] Light[] lamps = Array.Empty<Light>();
        [SerializeField] Renderer[] bulbs = Array.Empty<Renderer>();
        [SerializeField] Material bulbOff;

        public static bool IsDark { get; private set; }

        Material sky;
        Material[] bulbOn;
        float skyExposure, sunIntensity;
        Color ambientSky, ambientEquator, ambientGround, fog;
        bool lampsSet;

#if UNITY_EDITOR
        public void EditorSetup(Light sunLight, Light[] nightLamps, Renderer[] nightBulbs, Material off)
        {
            sun = sunLight; lamps = nightLamps; bulbs = nightBulbs; bulbOff = off;
        }
#endif

        void Awake()
        {
            IsDark = false;
            sky = new Material(RenderSettings.skybox); // Kopie: das Asset bleibt unverändert
            RenderSettings.skybox = sky;
            skyExposure = sky.GetFloat("_Exposure");
            sunIntensity = sun.intensity;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            bulbOn = Array.ConvertAll(bulbs, b => b.sharedMaterial);
        }

        void OnDestroy()
        {
            IsDark = false;
            Destroy(sky);
        }

        void Update() => Apply((float)GameManager.Instance.Sim.State.Clock.MinuteOfDay);

        /// <summary>Sonnenhöhe in Grad, nachts negativ.</summary>
        public static float Elevation(float minute)
        {
            float t = (minute - Sunrise) / (Sunset - Sunrise);
            return t < 0f ? t * 60f : t > 1f ? (1f - t) * 60f : Mathf.Sin(t * Mathf.PI) * MaxElevation;
        }

        void Apply(float minute)
        {
            float elevation = Elevation(minute);
            float t = Mathf.InverseLerp(Sunrise, Sunset, minute);
            sun.transform.rotation = Quaternion.Euler(elevation, Mathf.Lerp(-100f, 60f, t), 0f);

            float direct = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1f, 14f, elevation));
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-5f, 12f, elevation));
            float golden = day * (1f - Mathf.InverseLerp(6f, 26f, elevation));

            sun.intensity = sunIntensity * direct;
            sun.color = Color.Lerp(new Color(1f, 0.955f, 0.88f), new Color(1f, 0.66f, 0.38f), golden);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.27f, 0.33f, 0.5f), Tint(ambientSky, golden, 0.2f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.2f, 0.23f, 0.34f), Tint(ambientEquator, golden, 0.35f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.11f, 0.11f, 0.14f), ambientGround, day);
            RenderSettings.fogColor = Color.Lerp(new Color(0.05f, 0.07f, 0.13f), Tint(fog, golden, 0.6f), day);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.12f, 1f, day);
            sky.SetFloat("_Exposure", Mathf.Lerp(0.5f, skyExposure, day));

            SetLamps(elevation < LampElevation);
        }

        static Color Tint(Color color, float golden, float strength) => Color.Lerp(color, new Color(0.98f, 0.72f, 0.52f), golden * strength);

        void SetLamps(bool on)
        {
            if (lampsSet && on == IsDark) return;
            lampsSet = true;
            IsDark = on;
            foreach (var l in lamps) l.enabled = on;
            for (int i = 0; i < bulbs.Length; i++) bulbs[i].sharedMaterial = on ? bulbOn[i] : bulbOff;
        }
    }
}
