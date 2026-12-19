using Gruenderzeit.Gameplay;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Innenraum des Transporters. Die Maße passen in die leeren Aussparungen des Modells (Koordinaten im Fahrzeug).</summary>
    public static partial class ProjectSetup
    {
        static Material UnlitMat(string name, Color color)
        {
            var mat = LoadOrCreate($"{CityMaterialDir}/{name}.mat", "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            return mat;
        }

        /// <summary>Bezugsebene einer Blende. tilt: Grad, um die sie nach hinten geneigt ist.</summary>
        static Transform Panel(string name, Transform parent, Vector3 pos, float tilt)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            return t;
        }

        static TextMesh PanelText(Transform parent, string text, float x, float y, float z, float height, Color color)
        {
            var label = new GameObject("Text").AddComponent<TextMesh>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = new Vector3(x, y, z);
            StyleText(label, text, color);
            label.fontSize = 32;
            label.characterSize = height * 10f / 32f;
            label.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return label;
        }

        static void BuildCockpit(Transform van, VehicleController vehicle, VehicleAudio sound)
        {
            var root = new GameObject("Cockpit").transform;
            root.SetParent(van, false);
            var cockpit = root.gameObject.AddComponent<VehicleCockpit>();
            Set(cockpit, "vehicle", vehicle);
            Set(cockpit, "sound", sound);

            var plastic = PlainMat("CockpitPlastic", new Color(0.085f, 0.085f, 0.09f), 0.3f);
            var face = PlainMat("CockpitFace", new Color(0.025f, 0.025f, 0.028f), 0.2f);
            var button = PlainMat("CockpitButton", new Color(0.17f, 0.17f, 0.18f), 0.35f);
            var metal = PlainMat("CockpitMetal", new Color(0.55f, 0.55f, 0.54f), 0.6f);
            var white = UnlitMat("CockpitScale", new Color(0.82f, 0.82f, 0.76f));

            BuildCluster(root, cockpit, plastic, face, metal, white);
            BuildCenter(root, cockpit, plastic, face, button, metal, white);
            BuildTunnel(root, plastic, face, button, metal);
            BuildPassengerSide(root, plastic, face, metal);
        }

        // ---------- Tacho ----------

        static void BuildCluster(Transform root, VehicleCockpit cockpit, Material plastic, Material face, Material metal, Material white)
        {
            var p = Panel("Cluster", root, new Vector3(-0.44f, 1.322f, 1.438f), 32.6f);
            const float speedX = -0.065f, revX = 0.082f, fuelX = 0.186f, fuelY = -0.018f, lampX = -0.182f, big = 0.062f, small = 0.036f, z = -0.003f;

            new PanelMesh().Plate(0f, 0f, 0.5f, 0.15f, 0.012f, 0f, 0.03f).Build("Board", p, plastic);
            new PanelMesh().Disc(speedX, 0f, big, -0.002f, 0.01f, 0.0005f).Disc(revX, 0f, big, -0.002f, 0.01f, 0.0005f)
                .Disc(fuelX, fuelY, small, -0.002f, 0.01f, 0.0005f).Build("Faces", p, face);
            new PanelMesh().Ring(speedX, 0f, big + 0.003f, 0.0035f, -0.009f, 0.005f).Ring(revX, 0f, big + 0.003f, 0.0035f, -0.009f, 0.005f)
                .Ring(fuelX, fuelY, small + 0.003f, 0.003f, -0.007f, 0.005f).Build("Rings", p, metal);

            var lit = new GameObject("Illuminated").transform;
            lit.SetParent(p, false);
            new PanelMesh().Scale(speedX, 0f, VehicleCockpit.Sweep, 16, 4, big * 0.95f, z).Scale(revX, 0f, VehicleCockpit.Sweep, 10, 2, big * 0.95f, z)
                .Scale(fuelX, fuelY, VehicleCockpit.FuelSweep, 4, 2, small * 0.92f, z).Build("Scales", lit, white);
            var ink = new Color(0.92f, 0.92f, 0.86f);
            for (int i = 0; i <= 4; i++) DialNumber(lit, speedX, i / 4f, big * 0.6f, i * VehicleCockpit.MaxKmh / 4f, ink);
            for (int i = 0; i <= 5; i++) DialNumber(lit, revX, i / 5f, big * 0.63f, i, ink);
            var odometer = PanelText(lit, "000000", speedX, -0.044f, z - 0.0005f, 0.0125f, ink);
            PumpSymbol(lit, fuelX, fuelY - 0.018f, white);
            Set(cockpit, "illuminated", lit.gameObject);
            Set(cockpit, "odometer", odometer);

            var red = UnlitMat("CockpitNeedle", new Color(0.95f, 0.27f, 0.1f));
            Set(cockpit, "speedNeedle", Needle("SpeedNeedle", p, speedX, 0f, big * 0.86f, red, plastic, VehicleCockpit.Sweep));
            Set(cockpit, "revNeedle", Needle("RevNeedle", p, revX, 0f, big * 0.86f, red, plastic, VehicleCockpit.Sweep));
            Set(cockpit, "fuelNeedle", Needle("FuelNeedle", p, fuelX, fuelY, small * 0.82f, red, plastic, VehicleCockpit.FuelSweep));

            // Warnlampen: dunkle Fassung, darüber das leuchtende Feld
            var amber = UnlitMat("CockpitAmber", new Color(1f, 0.6f, 0.08f));
            var bright = UnlitMat("CockpitRed", new Color(1f, 0.12f, 0.06f));
            var sockets = new PanelMesh();
            string[] fields = { "engineLamp", "fuelLamp", "repairLamp" };
            for (int i = 0; i < 3; i++)
            {
                float y = 0.034f - i * 0.034f;
                sockets.Plate(lampX, y, 0.034f, 0.022f, 0.004f, -0.002f, 0.01f, 0.0005f);
                var lamp = new PanelMesh().Plate(lampX, y, 0.026f, 0.014f, 0.003f, -0.003f, 0f, 0.0005f).Build(fields[i], p, i == 0 ? bright : amber);
                lamp.SetActive(false);
                Set(cockpit, fields[i], lamp);
            }
            sockets.Build("LampSockets", p, face);
        }

        static void DialNumber(Transform parent, float x, float ratio, float radius, float value, Color color)
        {
            float a = Mathf.Lerp(-VehicleCockpit.Sweep, VehicleCockpit.Sweep, ratio) * Mathf.Deg2Rad;
            PanelText(parent, Mathf.RoundToInt(value).ToString(), x + Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, -0.0035f, 0.0165f, color);
        }

        static void PumpSymbol(Transform parent, float x, float y, Material mat) =>
            new PanelMesh().Plate(x - 0.001f, y, 0.0075f, 0.011f, 0.001f, -0.003f, -0.001f, 0.0002f)
                .Plate(x + 0.0052f, y, 0.0016f, 0.009f, 0.0005f, -0.003f, -0.001f, 0.0002f).Build("PumpSymbol", parent, mat);

        static Transform Needle(string name, Transform parent, float x, float y, float length, Material mat, Material hub, float sweep)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, 0f);
            t.localRotation = Quaternion.Euler(0f, 0f, sweep);
            new PanelMesh().Tick(0f, 0f, 0f, -length * 0.15f, length, 0.0024f, -0.006f).Build("Pointer", t, mat);
            new PanelMesh().Disc(0f, 0f, length * 0.15f, -0.008f, -0.002f).Build("Hub", t, hub);
            return t;
        }

        // ---------- Lüftung, Radio, Heizung ----------

        static void BuildCenter(Transform root, VehicleCockpit cockpit, Material plastic, Material face, Material button, Material metal, Material white)
        {
            // Nullebene 2 cm hinter dem Rahmen der Aussparung
            var p = Panel("CenterStack", root, new Vector3(0.008f, 1.04f, 1.28f), 7.4f);
            new PanelMesh().Plate(0f, -0.008f, 0.305f, 0.345f, 0.004f, 0f, 0.05f).Build("Board", p, plastic);

            Vent(p, -0.071f, 0.12f, 0.13f, 0.062f, face, button);
            Vent(p, 0.071f, 0.12f, 0.13f, 0.062f, face, button);

            // Radio
            const float ry = 0.036f;
            new PanelMesh().Plate(0f, ry, 0.272f, 0.086f, 0.005f, -0.012f, 0.01f, 0.002f).Build("RadioBody", p, face);
            new PanelMesh().Frame(0f, ry, 0.278f, 0.092f, 0.007f, 0.003f, -0.007f, 0.005f).Frame(0f, ry + 0.016f, 0.154f, 0.038f, 0.004f, 0.002f, -0.0145f, -0.01f)
                .Disc(-0.107f, ry + 0.012f, 0.015f, -0.027f, -0.01f, 0.002f).Disc(0.107f, ry + 0.012f, 0.015f, -0.027f, -0.01f, 0.002f).Build("RadioTrim", p, metal);
            var keys = new PanelMesh();
            for (int i = 0; i < 6; i++) keys.Plate(-0.0625f + i * 0.025f, ry - 0.026f, 0.021f, 0.013f, 0.002f, -0.0165f, -0.01f);
            keys.Plate(-0.107f, ry - 0.026f, 0.03f, 0.013f, 0.002f, -0.0165f, -0.01f).Plate(0.107f, ry - 0.026f, 0.03f, 0.013f, 0.002f, -0.0165f, -0.01f);
            keys.Build("RadioKeys", p, button);
            var display = new GameObject("RadioDisplay").transform;
            display.SetParent(p, false);
            new PanelMesh().Plate(0f, ry + 0.016f, 0.148f, 0.032f, 0.002f, -0.0128f, -0.01f, 0.0003f).Build("Screen", display, UnlitMat("RadioScreen", new Color(0.03f, 0.1f, 0.12f)));
            var clock = PanelText(display, "00:00", 0f, ry + 0.016f, -0.0134f, 0.031f, new Color(0.45f, 0.95f, 0.9f));
            Set(cockpit, "radioDisplay", display.gameObject);
            Set(cockpit, "clock", clock);

            // Tastenreihe mit Warnblinker in der Mitte
            const float by = -0.036f;
            var buttons = new PanelMesh();
            foreach (int i in new[] { -2, -1, 1, 2 }) buttons.Plate(i * 0.05f, by, 0.042f, 0.024f, 0.003f, -0.006f, 0.005f);
            buttons.Build("Buttons", p, button);
            new PanelMesh().Plate(0f, by, 0.042f, 0.024f, 0.003f, -0.007f, 0.005f).Build("Hazard", p, PlainMat("CockpitHazard", new Color(0.7f, 0.07f, 0.05f), 0.4f));

            // Heizung: drei Drehregler mit Skala
            const float hy = -0.102f;
            var knobs = new PanelMesh();
            var marks = new PanelMesh();
            float[] turned = { -40f, 15f, 70f };
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.09f;
                knobs.Disc(x, hy, 0.027f, -0.005f, 0.005f).Disc(x, hy, 0.021f, -0.022f, 0f, 0.003f);
                marks.Scale(x, hy, 120f, 6, 3, 0.035f, -0.0008f).Tick(x, hy, turned[i], 0.006f, 0.0175f, 0.0025f, -0.0224f);
            }
            knobs.Build("HeaterKnobs", p, button);
            marks.Build("HeaterMarks", p, PlainMat("CockpitPrint", new Color(0.75f, 0.75f, 0.72f), 0.2f));

            // Untere Aussparung: Aschenbecher und Steckdose
            var lower = Panel("LowerTray", root, new Vector3(0.01f, 0.68f, 1.243f), 34.6f);
            new PanelMesh().Plate(0f, 0f, 0.27f, 0.125f, 0.004f, 0f, 0.03f).Build("Board", lower, plastic);
            new PanelMesh().Plate(-0.04f, 0f, 0.16f, 0.085f, 0.006f, -0.009f, 0.005f, 0.003f).Build("Ashtray", lower, button);
            new PanelMesh().Plate(-0.04f, 0.026f, 0.06f, 0.008f, 0.004f, -0.014f, -0.005f).Ring(0.09f, 0f, 0.019f, 0.004f, -0.006f, 0.005f).Build("Trim", lower, metal);
            new PanelMesh().Disc(0.09f, 0f, 0.015f, -0.003f, 0.005f).Build("Socket", lower, face);
        }

        static void Vent(Transform p, float x, float y, float w, float h, Material dark, Material slat)
        {
            new PanelMesh().Plate(x, y, w - 0.006f, h - 0.006f, 0.005f, -0.0005f, 0.01f, 0.0002f).Build("VentHole", p, dark);
            var m = new PanelMesh().Frame(x, y, w, h, 0.008f, 0.005f, -0.012f, 0.005f);
            for (int i = 0; i < 4; i++) m.Plate(x, y + (i - 1.5f) * (h - 0.014f) / 4f, w - 0.012f, 0.0045f, 0.001f, -0.009f, 0f, 0.0008f);
            m.Plate(x, y, 0.012f, 0.018f, 0.002f, -0.014f, -0.006f).Build("Vent", p, slat);
        }

        // ---------- Mitteltunnel ----------

        static void BuildTunnel(Transform root, Material plastic, Material face, Material button, Material metal)
        {
            // Liegende Blende: Blick von oben, y der Blende zeigt nach vorn
            var p = Panel("Tunnel", root, new Vector3(0.005f, 0.665f, 0.545f), 90f);
            new PanelMesh().Plate(0f, 0f, 0.19f, 0.46f, 0.02f, 0f, 0.15f, 0.008f).Build("Box", p, plastic);
            new PanelMesh().Frame(0.042f, 0.14f, 0.086f, 0.086f, 0.043f, 0.005f, -0.006f, 0.004f).Frame(0.042f, 0.045f, 0.086f, 0.086f, 0.043f, 0.005f, -0.006f, 0.004f)
                .Frame(0f, -0.12f, 0.16f, 0.17f, 0.012f, 0.005f, -0.01f, 0.004f).Build("Rims", p, button);
            new PanelMesh().Disc(0.042f, 0.14f, 0.039f, -0.001f, 0.004f, 0.0003f).Disc(0.042f, 0.045f, 0.039f, -0.001f, 0.004f, 0.0003f)
                .Plate(0f, -0.12f, 0.152f, 0.162f, 0.01f, -0.001f, 0.004f, 0.0003f).Plate(-0.05f, 0.1f, 0.036f, 0.2f, 0.012f, -0.001f, 0.004f, 0.0003f).Build("Insets", p, face);

            // Pappbecher im vorderen Halter
            var cup = Panel("CoffeeCup", p, new Vector3(0.042f, 0.14f, 0f), 0f);
            new PanelMesh().Disc(0f, 0f, 0.033f, -0.1f, 0f, 0.002f).Build("Cup", cup, PlainMat("CupPaper", new Color(0.85f, 0.82f, 0.74f), 0.1f));
            new PanelMesh().Disc(0f, 0f, 0.0345f, -0.075f, -0.03f, 0.0005f).Build("Sleeve", cup, PlainMat("CupSleeve", new Color(0.42f, 0.27f, 0.16f), 0.1f));
            new PanelMesh().Disc(0f, 0f, 0.036f, -0.108f, -0.098f, 0.002f).Plate(0f, 0.018f, 0.016f, 0.006f, 0.003f, -0.11f, -0.1f).Build("Lid", cup, face);

            // Handbremse, leicht angezogen: Hebel zeigt nach vorn oben
            var brake = Panel("Handbrake", root, new Vector3(-0.045f, 0.665f, 0.56f), -14f);
            new PanelMesh().Plate(0f, 0.012f, 0.018f, 0.02f, 0.006f, 0f, 0.1f, 0.003f).Build("Lever", brake, metal);
            new PanelMesh().Plate(0f, 0.012f, 0.032f, 0.034f, 0.015f, 0.08f, 0.2f, 0.006f).Build("Grip", brake, plastic);
            new PanelMesh().Disc(0f, 0.012f, 0.009f, 0.195f, 0.212f).Build("Button", brake, button);
        }

        // ---------- Beifahrerseite ----------

        static void BuildPassengerSide(Transform root, Material plastic, Material face, Material metal)
        {
            var p = Panel("GloveBox", root, new Vector3(0.45f, 1.06f, 1.387f), -12.3f);
            new PanelMesh().Plate(0f, 0f, 0.37f, 0.2f, 0.016f, -0.004f, 0.02f, 0.001f).Build("Gap", p, face);
            new PanelMesh().Plate(0f, 0f, 0.36f, 0.19f, 0.014f, -0.013f, 0.01f, 0.004f).Build("Lid", p, plastic);
            new PanelMesh().Plate(0f, 0.066f, 0.075f, 0.02f, 0.006f, -0.019f, -0.005f, 0.002f).Build("Latch", p, metal);
            var upper = Panel("SideVent", root, new Vector3(0.56f, 1.205f, 1.357f), -12.3f);
            Vent(upper, 0f, 0f, 0.13f, 0.055f, face, plastic);
        }
    }
}
