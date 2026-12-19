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
    public static partial class ProjectSetup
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

            FontBaker.Ensure();
            EnsurePanelSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Nach NewScene neu laden: Unity verwirft beim Szenenwechsel die Referenz auf frisch erzeugte Assets.
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panel == null) throw new System.InvalidOperationException("PanelSettings fehlt");

            BuildEnvironment();
            BuildStreet();
            BuildMotherHouse(new Vector3(-15f, 0f, 12f));
            BuildKiosk(new Vector3(12f, 0f, 10f));
            BuildVan(new Vector3(0f, 0f, -7f));
            for (int i = 0; i < 3; i++) BuildBox(new Vector3(3f + i * 0.7f, 0.3f, -4f));
            BuildGasStation(new Vector3(30f, 0f, -22f));
            BuildWorkshop(new Vector3(-30f, 0f, -23f));
            for (int i = 0; i < 5; i++) // Betonblöcke zum Testen von Unfällen
                Box("ConcreteBlock", null, new Vector3(-40f + i * 2.2f, 0.6f, -30f), new Vector3(2f, 1.2f, 1f), Mat("Concrete", new Color(0.6f, 0.6f, 0.58f)));

            var game = new GameObject("GameManager").AddComponent<GameManager>();
            var dataFiles = System.Array.ConvertAll(AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Data" }),
                g => (Object)AssetDatabase.LoadAssetAtPath<TextAsset>(AssetDatabase.GUIDToAssetPath(g)));
            SetArray(game, "dataFiles", dataFiles);
            Set(game, "parcelTemplate", BuildParcelTemplate());
            BuildLocations();
            BuildHall();
            FillCity(GameObject.Find("Street").transform);
            BuildForest(GameObject.Find("Street").transform);
            BuildCorner();
            BuildWorldMap();

            var interactor = BuildPlayer(new Vector3(0f, 0f, 2f));

            Set(new GameObject("Navigator").AddComponent<Navigator>(), "viewer", interactor.transform);
            SetupLook(RenderSettings.sun, interactor.GetComponent<Camera>());
            BuildAudio();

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

            var worldMenu = new GameObject("WorldMenu");
            var worldMenuDoc = worldMenu.AddComponent<UIDocument>();
            worldMenuDoc.panelSettings = panel;
            worldMenuDoc.sortingOrder = 2;
            Set(worldMenu.AddComponent<WorldMenuController>(), "styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Hud.uss"));

            var map = new GameObject("Map");
            var mapDoc = map.AddComponent<UIDocument>();
            mapDoc.panelSettings = panel;
            mapDoc.sortingOrder = 3;
            Set(map.AddComponent<MapController>(), "styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Hud.uss"));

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

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(160f, 1f, 140f);
            ground.GetComponent<Renderer>().sharedMaterial = Mat("Grass", new Color(0.36f, 0.45f, 0.28f));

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
            Box("Roof", root, new Vector3(0f, h + 0.1f, 0f), new Vector3(w, 0.2f, d), roof);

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
            BuildCockpit(root, vc, root.gameObject.AddComponent<VehicleAudio>());
            Set(vc, "vehicleId", "van_1");
            SetArray(vc, "wheels", colliders);
            SetArray(vc, "wheelVisuals", visuals);
            var steering = FindDeep(model.transform, "SteeringWheel");
            if (steering == null) throw new System.InvalidOperationException("Lenkrad fehlt (siehe TransporterPostprocessor)");
            Set(vc, "steeringWheel", steering);
            var headlights = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                var light = new GameObject("Headlight").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = new Vector3(i == 0 ? -0.62f : 0.62f, 0.75f, localCenter.z + bounds.size.z / 2f + 0.05f);
                light.transform.localRotation = Quaternion.Euler(5f, 0f, 0f);
                light.type = LightType.Spot;
                light.range = 45f;
                light.spotAngle = 62f;
                light.innerSpotAngle = 25f;
                light.intensity = 60f;
                light.color = new Color(1f, 0.95f, 0.84f);
                light.enabled = false;
                headlights[i] = light;
            }
            SetArray(vc, "headlights", headlights);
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
            BoxVisual(box, box.transform.localScale, "grey");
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
            if (Textured.TryGetValue(name, out var t))
            {
                var textured = LoadOrCreate($"{MaterialDir}/{name}.mat", "Gruenderzeit/WorldTriplanar");
                ApplyTexture(textured, t.tex, t.tile, t.tint);
                return textured;
            }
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
            BoxVisual(parcel, parcel.transform.localScale, "brown");
            parcel.AddComponent<Rigidbody>().mass = 5f;
            Set(parcel.AddComponent<Pickup>(), "nameKey", "object.parcel");
            parcel.AddComponent<JobParcel>();
            parcel.SetActive(false);
            return parcel;
        }

        /// <summary>Graubox-Gebäude mit Abgabestelle für jede Adresse aus locations.json.</summary>
        static void BuildLocations()
        {
            var data = LoadData();
            var parent = new GameObject("Locations").transform;
            foreach (var l in data.Locations.Locations)
            {
                bool home = l.Kind == Simulation.LocationKind.Home;
                // Lokal liegt das Gebäude bei +Z, die Straße bei -Z
                var root = new GameObject(l.Id).transform;
                root.SetParent(parent, false);
                root.SetPositionAndRotation(new Vector3((float)l.X, 0f, (float)l.Z), Quaternion.Euler(0f, (float)l.Yaw, 0f));
                const float side = 1f;
                AddressBuilding(root, data.Locations.Locations.IndexOf(l), l.Building);

                var point = Box("Counter", root, new Vector3(0f, 0.5f, side * 0.6f), new Vector3(1.2f, 1f, 0.6f), Mat("Counter", default));
                point.name = "JobPoint";
                // Skalierung auf ein eigenes Objekt legen, damit Schild und Leuchtsäule nicht verzerrt werden
                var holder = new GameObject("JobPoint_" + l.Id).transform;
                holder.SetParent(root, false);
                point.transform.SetParent(holder, false);

                var label = new GameObject("Sign").AddComponent<TextMesh>();
                label.transform.SetParent(holder, false);
                label.transform.localPosition = new Vector3(0f, 2.75f, side * 0.98f);
                Decor(Box("SignBoard", holder, new Vector3(0f, 2.75f, side * 1.08f), new Vector3(5.2f, 0.75f, 0.16f),
                    home ? PlainMat("SignHome", new Color(0.2f, 0.24f, 0.22f), 0.3f) : PlainMat("SignBusiness", new Color(0.1f, 0.18f, 0.32f), 0.3f)));
                label.transform.localRotation = Quaternion.identity;
                StyleText(label, data.Texts.Get("location." + l.Id), Color.white);
                label.characterSize = 0.065f;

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

        static void StyleText(TextMesh label, string text, Color color)
        {
            label.font = AssetDatabase.LoadAssetAtPath<Font>(FontBaker.SourcePath);
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 64;
            label.characterSize = 0.08f;
            label.color = color;
            const string path = "Assets/Materials/WorldText.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Gruenderzeit/WorldText"));
                AssetDatabase.CreateAsset(mat, path);
            }
            Set(label.gameObject.AddComponent<WorldText>(), "material", mat);
        }

        // ---------- Halle (HQ) ----------

        /// <summary>Alte Halle zum Kaufen und Renovieren. Ursprung in der Mitte, Tor zur Straße (+Z).</summary>
        static void BuildHall()
        {
            var data = LoadData();
            const string id = "hall_first";
            var def = data.Properties.Find(id);
            var root = new GameObject("Hall").transform;
            root.position = new Vector3((float)def.X, 0f, (float)def.Z);
            const float w = 14f, d = 18f, h = 5f, t = 0.3f, gateW = 4.4f, gateH = 3.6f;
            var wall = Mat("HallWall", new Color(0.5f, 0.47f, 0.43f));
            Box("Base", root, new Vector3(0f, 0.02f, 0f), new Vector3(w, 0.04f, d), Mat("Concrete", default));
            Box("Back", root, new Vector3(0f, h / 2, -d / 2), new Vector3(w, h, t), wall);
            Box("Left", root, new Vector3(-w / 2, h / 2, 0f), new Vector3(t, h, d), wall);
            Box("Right", root, new Vector3(w / 2, h / 2, 0f), new Vector3(t, h, d), wall);
            float side = (w - gateW) / 2;
            Box("FrontL", root, new Vector3(-(gateW + side) / 2, h / 2, d / 2), new Vector3(side, h, t), wall);
            Box("FrontR", root, new Vector3((gateW + side) / 2, h / 2, d / 2), new Vector3(side, h, t), wall);
            Box("FrontTop", root, new Vector3(0f, (h + gateH) / 2, d / 2), new Vector3(gateW, h - gateH, t), wall);
            Box("Roof", root, new Vector3(0f, h + 0.1f, 0f), new Vector3(w + 0.6f, 0.2f, d + 0.6f), Mat("RoofTiles", default));
            Box("Driveway", root, new Vector3(0f, 0.01f, d / 2 + 4.25f), new Vector3(5f, 0.02f, 8.5f), Mat("Pavement", default));
            var gate = Box("Gate", root, new Vector3(0f, gateH / 2, d / 2), new Vector3(gateW, gateH, 0.12f), Mat("HallGate", new Color(0.42f, 0.3f, 0.22f)));

            var sign = new GameObject("SaleSign").transform;
            sign.SetParent(root, false);
            sign.localPosition = new Vector3(3.6f, 0f, d / 2 + 1.5f);
            Box("Post", sign, new Vector3(0f, 0.6f, 0f), new Vector3(0.1f, 1.2f, 0.1f), Mat("Wood", default));
            Box("Board", sign, new Vector3(0f, 1.5f, 0f), new Vector3(1.9f, 0.7f, 0.08f), Mat("SaleBoard", new Color(0.95f, 0.85f, 0.25f)));
            Set(sign.gameObject.AddComponent<SaleSign>(), "propertyId", id);
            var label = new GameObject("Text").AddComponent<TextMesh>();
            label.transform.SetParent(sign, false);
            label.transform.localPosition = new Vector3(0f, 1.5f, 0.06f);
            label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            StyleText(label, data.Texts.Get("sign.for_sale"), new Color(0.1f, 0.1f, 0.12f));
            label.characterSize = 0.035f;

            // Arbeitsstellen: Anzahl kommt aus properties.json, die Orte von hier.
            var floorOld = Mat("HallFloorOld", new Color(0.33f, 0.31f, 0.29f));
            for (int i = 0; i < def.FindWork("floor").Count; i++)
                Spot(Box("Floor_" + i, root, new Vector3(-4.55f + i % 3 * 4.55f, 0.05f, i < 3 ? 4.2f : -4.2f), new Vector3(4.5f, 0.02f, 8.3f), floorOld),
                    id, "floor", i, WorkSpot.Effect.Recolor, new Color(0.62f, 0.66f, 0.68f));
            var plaster = Mat("HallPlasterOld", new Color(0.55f, 0.5f, 0.42f));
            for (int i = 0; i < def.FindWork("paint").Count; i++)
                Spot(Box("Paint_" + i, root, new Vector3(i < 4 ? -6.82f : 6.82f, 2.1f, -6.3f + i % 4 * 4.2f), new Vector3(0.04f, 4f, 4.1f), plaster),
                    id, "paint", i, WorkSpot.Effect.Recolor, new Color(0.95f, 0.94f, 0.9f));
            var crackMat = Mat("HallCrack", new Color(0.12f, 0.1f, 0.09f));
            for (int i = 0; i < def.FindWork("crack").Count; i++)
            {
                float z = -6.3f + i % 4 * 4.2f + (i % 2 == 0 ? 0.7f : -0.8f);
                var crack = Box("Crack_" + i, root, new Vector3(i < 4 ? -6.79f : 6.79f, 1.3f + i % 3 * 0.35f, z), new Vector3(0.04f, 0.9f, 0.14f), crackMat);
                crack.transform.localRotation = Quaternion.Euler(i % 2 == 0 ? 25f : -35f, 0f, 0f);
                Spot(crack, id, "crack", i, WorkSpot.Effect.Vanish, default);
            }
            var dirt = Mat("HallDirt", new Color(0.16f, 0.12f, 0.08f));
            for (int i = 0; i < def.FindWork("dirt").Count; i++)
            {
                var spot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(spot.GetComponent<Collider>());
                spot.AddComponent<BoxCollider>();
                spot.name = "Dirt_" + i;
                spot.transform.SetParent(root, false);
                spot.transform.localPosition = new Vector3(i % 2 == 0 ? -3.2f + i % 3 * 0.6f : 2.6f + i % 3 * 0.7f, 0.07f, -6.2f + i * 1.4f);
                spot.transform.localScale = new Vector3(1.1f + i % 3 * 0.25f, 0.008f, 0.8f + i % 4 * 0.2f);
                spot.GetComponent<Renderer>().sharedMaterial = dirt;
                Spot(spot, id, "dirt", i, WorkSpot.Effect.Vanish, default);
            }
            string[] trashMats = { "Cardboard", "Tire", "HallGate" };
            for (int i = 0; i < def.FindWork("trash").Count; i++)
            {
                var trash = Box("Trash_" + i, root, new Vector3(i % 2 == 0 ? 5.3f - i * 0.1f : -5.4f + i * 0.1f, 0.28f, 6.5f - i * 1.6f),
                    new Vector3(0.5f + i % 3 * 0.15f, 0.42f, 0.45f + i % 2 * 0.25f), Mat(trashMats[i % 3], default));
                trash.transform.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
                Spot(trash, id, "trash", i, WorkSpot.Effect.Vanish, default);
            }
            var lampOff = Mat("HallLampOff", new Color(0.3f, 0.3f, 0.3f));
            for (int i = 0; i < def.FindWork("light").Count; i++)
            {
                var pos = new Vector3(i % 2 == 0 ? -3.3f : 3.3f, 3.3f, i < 2 ? 4.2f : -4.2f);
                Box("Cable", root, new Vector3(pos.x, (pos.y + h) / 2, pos.z), new Vector3(0.03f, h - pos.y, 0.03f), lampOff);
                var lamp = Box("Light_" + i, root, pos, new Vector3(1.3f, 0.12f, 0.3f), lampOff);
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = pos + Vector3.down * 0.2f;
                light.type = LightType.Point;
                light.range = 11f;
                light.intensity = 6f;
                light.color = new Color(1f, 0.96f, 0.88f);
                light.enabled = false;
                Spot(lamp, id, "light", i, WorkSpot.Effect.Light, new Color(1f, 0.98f, 0.85f), light);
            }

            Box("Workbench", root, new Vector3(2.5f, 0.5f, -8.3f), new Vector3(4.2f, 0.9f, 0.8f), Mat("Wood", default));
            Tool(root, "mop", 0.9f, new Vector3(0.12f, 0.1f, 0.7f), new Color(0.35f, 0.6f, 0.8f));
            Tool(root, "spatula", 1.9f, new Vector3(0.12f, 0.05f, 0.35f), new Color(0.75f, 0.75f, 0.78f));
            Tool(root, "roller", 2.9f, new Vector3(0.3f, 0.12f, 0.4f), new Color(0.95f, 0.95f, 0.9f));
            Tool(root, "toolkit", 4f, new Vector3(0.5f, 0.28f, 0.28f), new Color(0.8f, 0.15f, 0.12f));

            var bed = Box("FieldBed", root, new Vector3(-4.5f, 0.35f, -7.9f), new Vector3(2.1f, 0.4f, 1f), Mat("Blanket", default));
            bed.AddComponent<Bed>();

            var building = root.gameObject.AddComponent<PropertyBuilding>();
            Set(building, "propertyId", id);
            Set(building, "gate", gate);
            Set(building, "saleSign", sign.gameObject);
            Set(building, "finishedOnly", bed);
        }

        static void Spot(GameObject go, string property, string kind, int index, WorkSpot.Effect effect, Color done, Light light = null) =>
            go.AddComponent<WorkSpot>().EditorSetup(property, kind, index, effect, done, light);

        static void Tool(Transform root, string toolId, float x, Vector3 size, Color color)
        {
            var go = Box("Tool_" + toolId, root, new Vector3(x, 0.96f + size.y / 2, -8.25f), size, Mat("Tool_" + toolId, color));
            go.AddComponent<Rigidbody>().mass = 2f;
            var pickup = go.AddComponent<Pickup>();
            Set(pickup, "toolId", toolId);
            Set(pickup, "nameKey", "tool." + toolId);
            go.AddComponent<ToolHome>();
        }

        static Simulation.GameData LoadData() => Simulation.GameData.Load(name =>
            File.ReadAllText(Directory.GetFiles("Assets/Data", name + ".json", SearchOption.AllDirectories)[0]));

        static void BuildGasStation(Vector3 origin)
        {
            var root = new GameObject("GasStation").transform;
            root.position = origin;
            Box("Pad", root, new Vector3(0f, 0.02f, -0.5f), new Vector3(14f, 0.04f, 9f), Mat("Pavement", default));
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
            Box("Driveway", root, new Vector3(0f, 0.01f, 4.6f), new Vector3(10f, 0.03f, 1.2f), Mat("Concrete", default));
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
