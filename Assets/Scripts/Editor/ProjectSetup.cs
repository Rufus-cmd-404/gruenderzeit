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

            var game = new GameObject("GameManager").AddComponent<GameManager>();
            Set(game, "difficultyJson", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/difficulty.json"));
            Set(game, "balanceJson", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/balance.json"));
            Set(game, "itemsJson", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/items.json"));
            Set(game, "textsJson", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/texts/de.json"));

            var interactor = BuildPlayer(new Vector3(0f, 0f, 2f));

            var hud = new GameObject("HUD");
            hud.AddComponent<UIDocument>().panelSettings = panel;
            var hudController = hud.AddComponent<HudController>();
            Set(hudController, "styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Hud.uss"));
            Set(hudController, "interactor", interactor);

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
            var paint = Mat("VanPaint", new Color(0.85f, 0.85f, 0.82f));
            Box("Cargo", root, new Vector3(0f, 1.35f, -0.6f), new Vector3(2f, 2.1f, 3.6f), paint);
            Box("Cab", root, new Vector3(0f, 1.1f, 1.8f), new Vector3(2f, 1.6f, 1.3f), paint);
            Box("Windshield", root, new Vector3(0f, 1.5f, 2.46f), new Vector3(1.8f, 0.6f, 0.02f), Mat("Glass", new Color(0.2f, 0.25f, 0.3f)));
            var tire = Mat("Tire", new Color(0.08f, 0.08f, 0.08f));
            foreach (var p in new[] { new Vector3(-1f, 0.38f, 1.6f), new Vector3(1f, 0.38f, 1.6f), new Vector3(-1f, 0.38f, -1.6f), new Vector3(1f, 0.38f, -1.6f) })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = "Wheel";
                wheel.transform.SetParent(root, false);
                wheel.transform.localPosition = p;
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.75f, 0.15f, 0.75f);
                wheel.GetComponent<Renderer>().sharedMaterial = tire;
            }
            var info = root.gameObject.AddComponent<InfoInteractable>();
            Set(info, "promptText", "[E] Transporter");
            Set(info, "messageKey", "msg.van_locked");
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

        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new System.ArgumentException($"{target.GetType().Name}.{field} nicht gefunden");
            switch (value)
            {
                case string s: prop.stringValue = s; break;
                case Object o: prop.objectReferenceValue = o; break;
                default: throw new System.ArgumentException("Typ nicht unterstützt: " + value?.GetType());
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
