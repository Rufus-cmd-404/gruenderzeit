using System.IO;
using Gruenderzeit.Gameplay;
using Gruenderzeit.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.EditorTools
{
    /// <summary>
    /// Baut die M0-Testszene komplett aus Code (Graybox). Aufruf: Menü "Gründerzeit/Testszene neu bauen"
    /// oder Batchmode: -executeMethod Gruenderzeit.EditorTools.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/TestGround.unity";
        const string MaterialDir = "Assets/Materials/Graybox";
        const string PanelSettingsPath = "Assets/UI/PanelSettings.asset";

        [MenuItem("Gründerzeit/Testszene neu bauen")]
        public static void Run()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();

            EnsurePanelSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Nach NewScene neu laden: Unity verwirft beim Szenenwechsel die Referenz auf frisch erzeugte Assets.
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panel == null) throw new System.InvalidOperationException("PanelSettings fehlt");

            BuildEnvironment();
            BuildMotherHouse(new Vector3(-15f, 0f, 12f));
            BuildKiosk(new Vector3(12f, 0f, 10f));
            BuildVan(new Vector3(0f, 0f, -7f));
            for (int i = 0; i < 3; i++) BuildBox(new Vector3(3f + i * 0.7f, 0.3f, -4f));
            BuildGasStation(new Vector3(30f, 0f, -20f));
            BuildWorkshop(new Vector3(-30f, 0f, -20f));
            for (int i = 0; i < 5; i++) // Betonblöcke zum Testen von Unfällen
                Box("ConcreteBlock", null, new Vector3(-40f + i * 2.2f, 0.6f, -30f), new Vector3(2f, 1.2f, 1f), Mat("Concrete", new Color(0.6f, 0.6f, 0.58f)));

            var game = new GameObject("GameManager").AddComponent<GameManager>();
            var dataFiles = System.Array.ConvertAll(AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Data" }),
                g => (Object)AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(g)));
            SetArray(game, "dataFiles", dataFiles);
            Set(game, "parcelTemplate", BuildParcelTemplate());
            BuildLocations();

            var interactor = BuildPlayer(new Vector3(0f, 0f, 2f));

            var hud = new GameObject("HUD");
            hud.AddComponent<UIDocument>().panelSettings = panel;
            var hudController = hud.AddComponent<HudController>();
            Set(hudController, "styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Hud.uss"));
            Set(hudController, "interactor", interactor);

            var phone = new GameObject("Phone");
            var phoneDoc = phone.AddComponent<UIDocument>();
            phoneDoc.panelSettings = panel;
            phoneDoc.sortingOrder = 1;
            Set(phone.AddComponent<PhoneController>(), "styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Hud.uss"));

            if (hud.GetComponent<UIDocument>().panelSettings == null) throw new System.InvalidOperationException("HUD ohne PanelSettings");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Gruenderzeit] Testszene gebaut: " + ScenePath);
        }

        // ---------- Welt ----------

        static void BuildEnvironment()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            ground.GetComponent<Renderer>().sharedMaterial = Mat("Grass", new Color(0.36f, 0.45f, 0.28f));

            Box("Road", null, new Vector3(0f, 0.01f, -12f), new Vector3(200f, 0.02f, 7f), Mat("Asphalt", new Color(0.22f, 0.22f, 0.23f)));
            Box("Path", null, new Vector3(0f, 0.01f, 2f), new Vector3(34f, 0.02f, 2f), Mat("Pavement", new Color(0.55f, 0.54f, 0.5f)));
        }

        static void BuildMotherHouse(Vector3 origin)
        {
            var root = new GameObject("MotherHouse").transform;
            root.position = origin;
            var wall = Mat("WallPlaster", new Color(0.82f, 0.76f, 0.62f));
            var roof = Mat("RoofTiles", new Color(0.45f, 0.22f, 0.18f));
            const float w = 8f, d = 6f, h = 3f, t = 0.2f, door = 1.4f;

            Box("Floor", root, new Vector3(0f, 0.05f, 0f), new Vector3(w, 0.1f, d), Mat("Wood", new Color(0.5f, 0.36f, 0.22f)));
            Box("WallBack", root, new Vector3(0f, h / 2, d / 2), new Vector3(w, h, t), wall);
            Box("WallLeft", root, new Vector3(-w / 2, h / 2, 0f), new Vector3(t, h, d), wall);
            Box("WallRight", root, new Vector3(w / 2, h / 2, 0f), new Vector3(t, h, d), wall);
            float side = (w - door) / 2;
            Box("WallFrontL", root, new Vector3(-(door + side) / 2, h / 2, -d / 2), new Vector3(side, h, t), wall);
            Box("WallFrontR", root, new Vector3((door + side) / 2, h / 2, -d / 2), new Vector3(side, h, t), wall);
            Box("WallFrontTop", root, new Vector3(0f, h - 0.4f, -d / 2), new Vector3(door, 0.8f, t), wall);
            Box("Roof", root, new Vector3(0f, h + 0.1f, 0f), new Vector3(w + 0.6f, 0.2f, d + 0.6f), roof);

            var bed = Box("Bed", root, new Vector3(-2.6f, 0.35f, 1.6f), new Vector3(1.2f, 0.5f, 2.1f), Mat("Blanket", new Color(0.3f, 0.4f, 0.65f)));
            bed.AddComponent<Bed>();
            Box("Pillow", bed.transform, new Vector3(0f, 0.6f, 0.38f), new Vector3(0.8f, 0.3f, 0.18f), Mat("Pillow", Color.white));
            Box("Table", root, new Vector3(2f, 0.4f, 1.5f), new Vector3(1.2f, 0.8f, 0.8f), Mat("Wood", default));

            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, h - 0.3f, 0f);
            lamp.type = LightType.Point;
            lamp.range = 8f;
            lamp.intensity = 2f;
            lamp.color = new Color(1f, 0.9f, 0.75f);
        }

        static void BuildKiosk(Vector3 origin)
        {
            var root = new GameObject("Kiosk").transform;
            root.position = origin;
            var wall = Mat("KioskWall", new Color(0.75f, 0.32f, 0.22f));
            Box("Back", root, new Vector3(0f, 1.4f, 1.5f), new Vector3(4f, 2.8f, 0.2f), wall);
            Box("Left", root, new Vector3(-2f, 1.4f, 0f), new Vector3(0.2f, 2.8f, 3f), wall);
            Box("Right", root, new Vector3(2f, 1.4f, 0f), new Vector3(0.2f, 2.8f, 3f), wall);
            Box("Roof", root, new Vector3(0f, 2.9f, -0.2f), new Vector3(4.6f, 0.2f, 3.8f), Mat("KioskRoof", new Color(0.9f, 0.85f, 0.7f)));
            Box("Counter", root, new Vector3(0f, 0.5f, -1.4f), new Vector3(4f, 1f, 0.6f), Mat("Counter", new Color(0.6f, 0.6f, 0.58f)));

            Display(root, "sandwich", new Vector3(-1.3f, 1.08f, -1.4f), PrimitiveType.Cube, new Vector3(0.2f, 0.08f, 0.12f), new Color(0.95f, 0.8f, 0.4f));
            Display(root, "water", new Vector3(-0.45f, 1.13f, -1.4f), PrimitiveType.Cylinder, new Vector3(0.08f, 0.13f, 0.08f), new Color(0.4f, 0.7f, 1f));
            Display(root, "coffee", new Vector3(0.45f, 1.06f, -1.4f), PrimitiveType.Cylinder, new Vector3(0.09f, 0.06f, 0.09f), new Color(0.35f, 0.2f, 0.12f));
            Display(root, "chocolate_bar", new Vector3(1.3f, 1.03f, -1.4f), PrimitiveType.Cube, new Vector3(0.18f, 0.03f, 0.06f), new Color(0.45f, 0.2f, 0.5f));
        }

        static void Display(Transform parent, string itemId, Vector3 localPos, PrimitiveType shape, Vector3 size, Color color)
        {
            var display = new GameObject("Display_" + itemId);
            display.transform.SetParent(parent, false);
            display.transform.localPosition = localPos;
            var visual = GameObject.CreatePrimitive(shape);
            visual.name = itemId;
            visual.transform.SetParent(display.transform, false);
            visual.transform.localScale = size;
            visual.GetComponent<Renderer>().sharedMaterial = Mat("Item_" + itemId, color);
            var shop = display.AddComponent<ShopItemDisplay>();
            Set(shop, "itemId", itemId);
            Set(shop, "visualTemplate", visual);
        }

        static void BuildVan(Vector3 origin)
        {
            var root = new GameObject("Van").transform;
            root.position = origin;
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(TransporterModelPath);
            if (modelAsset == null) throw new System.InvalidOperationException("Modell fehlt: " + TransporterModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.transform.SetParent(root, false);

            // Ausrichtung prüfen: Vorderräder müssen bei +Z liegen, sonst um 180° drehen.
            var fl = FindDeep(model.transform, "Wheel_FL");
            var rl = FindDeep(model.transform, "Wheel_RL");
            if (fl == null || rl == null) throw new System.InvalidOperationException("Räder im Modell nicht gefunden");
            if (root.InverseTransformPoint(fl.position).z < root.InverseTransformPoint(rl.position).z)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            // Linkslenker: linkes Vorderrad muss bei -X liegen.
            if (root.InverseTransformPoint(fl.position).x > 0f)
                Debug.LogWarning("[Gruenderzeit] Transporter: Wheel_FL liegt rechts – Seiten im Modell vertauscht?");

            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = VanMaterial(mats[i] != null ? mats[i].name : "");
                r.sharedMaterials = mats;
            }

            // Kollision: ein Kasten um die Karosserie (Innenraum begehbar ab M1)
            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            // Karosserie-Kollision beginnt über den Rädern, damit nur die WheelCollider den Boden berühren.
            const float bodyBottom = 0.45f;
            var col = root.gameObject.AddComponent<BoxCollider>();
            var localCenter = root.InverseTransformPoint(bounds.center);
            col.center = new Vector3(localCenter.x, (bodyBottom + bounds.max.y - root.position.y) / 2f, localCenter.z);
            col.size = new Vector3(bounds.size.x, bounds.max.y - root.position.y - bodyBottom, bounds.size.z);

            var rb = root.gameObject.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            string[] names = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            var colliders = new Object[4];
            var visuals = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var visual = FindDeep(model.transform, names[i]);
                var wc = new GameObject("WC_" + names[i].Substring(6)).AddComponent<WheelCollider>();
                wc.transform.SetParent(root, false);
                var local = root.InverseTransformPoint(visual.GetComponent<Renderer>().bounds.center);
                const float suspension = 0.2f;
                wc.transform.localPosition = local + Vector3.up * suspension * 0.5f;
                wc.radius = visual.GetComponent<Renderer>().bounds.extents.y;
                wc.mass = 25f;
                wc.suspensionDistance = suspension;
                wc.suspensionSpring = new JointSpring { spring = 45000f, damper = 4500f, targetPosition = 0.5f };
                var fwd = wc.forwardFriction; fwd.stiffness = 1.5f; wc.forwardFriction = fwd;
                var side = wc.sidewaysFriction; side.stiffness = 1.6f; wc.sidewaysFriction = side;
                colliders[i] = wc;
                visuals[i] = visual;
            }

            var seat = new GameObject("DriverSeat").transform; // Augenpunkt des Fahrers (Linkslenker)
            seat.SetParent(root, false);
            seat.localPosition = new Vector3(-0.42f, 1.62f, 0.6f);
            var exitLeft = new GameObject("ExitLeft").transform;
            exitLeft.SetParent(root, false);
            exitLeft.localPosition = new Vector3(-1.8f, 0f, 0.6f);
            var exitRight = new GameObject("ExitRight").transform;
            exitRight.SetParent(root, false);
            exitRight.localPosition = new Vector3(1.8f, 0f, 0.6f);

            var vc = root.gameObject.AddComponent<VehicleController>();
            Set(vc, "vehicleId", "van_1");
            SetArray(vc, "wheels", colliders);
            SetArray(vc, "wheelVisuals", visuals);
            Set(vc, "driverSeat", seat);
            SetArray(vc, "exitPoints", new Object[] { exitLeft, exitRight });
        }

        const string TransporterModelPath = "Assets/Models/Vehicles/Transporter.fbx";

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>Ersetzt die Modell-Materialien (Texturen fehlen) durch eigene, nach Material-Namen.</summary>
        static Material VanMaterial(string name)
        {
            name = name.Replace(" (Instance)", "");
            switch (name)
            {
                case "VW_Lack_Blau": return Mat("VanPaint", new Color(0.86f, 0.86f, 0.82f));
                case "Autoglas": return GlassMat();
                case "Innenraum": return Mat("VanInterior", new Color(0.36f, 0.36f, 0.35f));
                case "Fahrerarmatur": return Mat("VanDashboard", new Color(0.14f, 0.14f, 0.15f));
                case "Sitz_1":
                case "Sitz_2": return Mat("VanSeat", new Color(0.24f, 0.24f, 0.27f));
                case "Spiegel": return Mat("VanMirror", new Color(0.65f, 0.68f, 0.72f));
                case "Wheel_Felge": return Mat("VanRim", new Color(0.62f, 0.62f, 0.6f));
                case "Blinker": return Mat("VanIndicator", new Color(1f, 0.55f, 0.1f));
                case "Licht_rot_2": return Mat("VanTailLight", new Color(0.75f, 0.08f, 0.06f));
                case "Licht_Weiss": return Mat("VanHeadLight", new Color(0.95f, 0.95f, 0.9f));
                default: return Mat("VanBlack", new Color(0.07f, 0.07f, 0.07f)); // Reifen, Gummi, Wischer, Lenkrad, Rest
            }
        }

        static Material GlassMat()
        {
            var m = Mat("VanGlass", new Color(0.25f, 0.3f, 0.35f, 0.35f));
            m.SetFloat("_Surface", 1f); // transparent
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.9f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildBox(Vector3 pos)
        {
            var box = Box("Karton", null, pos, new Vector3(0.45f, 0.35f, 0.35f), Mat("Cardboard", new Color(0.66f, 0.5f, 0.32f)));
            box.AddComponent<Rigidbody>().mass = 3f;
            box.AddComponent<Pickup>();
        }

        static Interactor BuildPlayer(Vector3 pos)
        {
            var player = new GameObject("Player");
            player.layer = 2; // Ignore Raycast: eigener Körper darf den Blickstrahl nicht blockieren
            player.transform.position = pos;
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            var pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(player.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = pivot.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 70f;
            pivot.tag = "MainCamera";
            pivot.AddComponent<AudioListener>();

            var hand = new GameObject("HandAnchor");
            hand.transform.SetParent(pivot.transform, false);
            hand.transform.localPosition = new Vector3(0.3f, -0.28f, 0.55f);

            var interactor = pivot.AddComponent<Interactor>();
            Set(interactor, "handAnchor", hand.transform);
            var controller = player.AddComponent<PlayerController>();
            Set(controller, "cameraPivot", pivot.transform);
            return interactor;
        }

        // ---------- Hilfsfunktionen ----------

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Lädt oder erzeugt ein URP-Lit-Material. color = default lässt ein bestehendes unverändert.</summary>
        static Material Mat(string name, Color color)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            if (color != default)
            {
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", 0.15f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static PanelSettings EnsurePanelSettings()
        {
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (ps != null) return ps;
            ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Theme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            AssetDatabase.CreateAsset(ps, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            return ps;
        }

        static GameObject BuildParcelTemplate()
        {
            var parcel = Box("ParcelTemplate", null, Vector3.zero, new Vector3(0.4f, 0.3f, 0.3f), Mat("Parcel", new Color(0.74f, 0.58f, 0.36f)));
            parcel.AddComponent<Rigidbody>().mass = 5f;
            Set(parcel.AddComponent<Pickup>(), "nameKey", "object.parcel");
            parcel.AddComponent<JobParcel>();
            parcel.SetActive(false);
            return parcel;
        }

        /// <summary>Graubox-Gebäude mit Abgabestelle für jede Adresse aus locations.json.</summary>
        static void BuildLocations()
        {
            var data = Simulation.GameData.Load(name =>
                File.ReadAllText(Directory.GetFiles("Assets/Data", name + ".json", SearchOption.AllDirectories)[0]));
            var parent = new GameObject("Locations").transform;
            foreach (var l in data.Locations.Locations)
            {
                bool home = l.Kind == Simulation.LocationKind.Home;
                var root = new GameObject(l.Id).transform;
                root.SetParent(parent, false);
                root.position = new Vector3((float)l.X, 0f, (float)l.Z);
                float side = l.BuildingSide;
                var size = home ? new Vector3(8f, 4f, 6f) : new Vector3(11f, 5.5f, 8f);
                var wall = home ? Mat("HomeWall", new Color(0.78f, 0.74f, 0.66f)) : Mat("BusinessWall", new Color(0.5f, 0.56f, 0.62f));
                float center = side * (1.2f + size.z / 2f);
                Box("Building", root, new Vector3(0f, size.y / 2f, center), size, wall);
                Box("Roof", root, new Vector3(0f, size.y + 0.15f, center), new Vector3(size.x + 0.5f, 0.3f, size.z + 0.5f), Mat("RoofTiles", default));
                Box("Door", root, new Vector3(1.6f, 1.05f, side * 1.18f), new Vector3(1f, 2.1f, 0.1f), Mat("Wood", default));

                var point = Box("Counter", root, new Vector3(0f, 0.5f, side * 0.6f), new Vector3(1.2f, 1f, 0.6f), Mat("Counter", default));
                point.name = "JobPoint";
                // Skalierung auf ein eigenes Objekt legen, damit Schild und Leuchtsäule nicht verzerrt werden
                var holder = new GameObject("JobPoint_" + l.Id).transform;
                holder.SetParent(root, false);
                point.transform.SetParent(holder, true);

                var label = new GameObject("Sign").AddComponent<TextMesh>();
                label.transform.SetParent(holder, false);
                label.transform.localPosition = new Vector3(0f, 2.8f, side * 1.1f);
                label.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
                label.text = data.Texts.Get("location." + l.Id);
                label.anchor = TextAnchor.MiddleCenter;
                label.fontSize = 64;
                label.characterSize = 0.08f;
                label.color = home ? new Color(0.1f, 0.1f, 0.12f) : Color.white;

                var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.name = "Beacon";
                Object.DestroyImmediate(beacon.GetComponent<Collider>());
                beacon.transform.SetParent(holder, false);
                beacon.transform.localPosition = new Vector3(0f, 12f, 0f);
                beacon.transform.localScale = new Vector3(0.35f, 9f, 0.35f);
                var beaconRenderer = beacon.GetComponent<Renderer>();
                beaconRenderer.sharedMaterial = Mat("Beacon", new Color(1f, 0.8f, 0.15f));
                beaconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beacon.SetActive(false);

                var jobPoint = holder.gameObject.AddComponent<JobPoint>();
                Set(jobPoint, "locationId", l.Id);
                Set(jobPoint, "beacon", beacon);
            }
        }

        static void BuildGasStation(Vector3 origin)
        {
            var root = new GameObject("GasStation").transform;
            root.position = origin;
            Box("Pad", root, new Vector3(0f, 0.02f, 0f), new Vector3(14f, 0.04f, 10f), Mat("Pavement", default));
            Box("Canopy", root, new Vector3(0f, 4.2f, 0f), new Vector3(10f, 0.3f, 7f), Mat("Canopy", new Color(0.9f, 0.9f, 0.85f)));
            foreach (var x in new[] { -4.5f, 4.5f })
                Box("Pillar", root, new Vector3(x, 2.1f, 0f), new Vector3(0.3f, 4.2f, 0.3f), Mat("Canopy", default));
            var pump = Box("FuelPump", root, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 1.8f, 0.5f), Mat("Pump", new Color(0.85f, 0.25f, 0.2f)));
            Set(pump.AddComponent<ServicePoint>(), "kind", 0);
        }

        static void BuildWorkshop(Vector3 origin)
        {
            var root = new GameObject("Workshop").transform;
            root.position = origin;
            var wall = Mat("WorkshopWall", new Color(0.55f, 0.58f, 0.62f));
            Box("Floor", root, new Vector3(0f, 0.02f, 0f), new Vector3(10f, 0.04f, 8f), Mat("Concrete", default));
            Box("Back", root, new Vector3(0f, 2.5f, -4f), new Vector3(10f, 5f, 0.3f), wall);
            Box("Left", root, new Vector3(-5f, 2.5f, 0f), new Vector3(0.3f, 5f, 8f), wall);
            Box("Right", root, new Vector3(5f, 2.5f, 0f), new Vector3(0.3f, 5f, 8f), wall);
            Box("Roof", root, new Vector3(0f, 5.1f, 0f), new Vector3(10.6f, 0.2f, 8.6f), Mat("RoofTiles", default));
            var desk = Box("ServiceDesk", root, new Vector3(3.8f, 0.55f, -3f), new Vector3(1.6f, 1.1f, 0.8f), Mat("Wood", default));
            Set(desk.AddComponent<ServicePoint>(), "kind", 1);
        }

        static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name}.{field} nicht gefunden");
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} nicht gefunden");
            switch (value)
            {
                case string s: prop.stringValue = s; break;
                case Object o: prop.objectReferenceValue = o; break;
                case int n: prop.enumValueIndex = n; break;
                default: throw new System.ArgumentException("Typ nicht unterstützt: " + value?.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
