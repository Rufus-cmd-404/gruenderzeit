using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Aussehen der Welt: Texturen, Häuser, Bäume, Licht, Geräusche. Pakete siehe Tools/import_packages.py.</summary>
    public static partial class ProjectSetup
    {
        const string Packs = "Assets/ThirdParty/";
        const string CityMaterialDir = "Assets/Materials/City";

        // ---------- Materialien ----------

        /// <summary>Graubox-Materialien, die eine Textur bekommen: Textur, Kachelgröße in m, Farbton.</summary>
        static readonly Dictionary<string, (string tex, float tile, Color tint)> Textured = new Dictionary<string, (string, float, Color)>
        {
            ["Grass"] = ("Grass", 2.2f, new Color(0.86f, 0.95f, 0.8f)),
            ["Asphalt"] = ("Asphalt", 3f, new Color(0.95f, 0.92f, 0.88f)),
            ["Pavement"] = ("Cobble", 2f, new Color(0.95f, 0.95f, 0.97f)),
            ["Concrete"] = ("Concrete", 3f, new Color(0.72f, 0.71f, 0.69f)),
            ["RoofTiles"] = ("ConcreteDark", 3f, new Color(0.7f, 0.66f, 0.64f)),
            ["WallPlaster"] = ("Plaster", 2.5f, new Color(1f, 0.93f, 0.78f)),
            ["KioskWall"] = ("Brick", 1.6f, new Color(1f, 0.92f, 0.88f)),
            ["KioskRoof"] = ("Concrete", 3f, new Color(0.9f, 0.87f, 0.78f)),
            ["WorkshopWall"] = ("Block", 2f, new Color(0.95f, 0.97f, 1f)),
            ["HallWall"] = ("Brick", 1.8f, new Color(0.82f, 0.76f, 0.74f)),
        };

        static Texture2D CityTexture(string name, bool normal)
        {
            string path = $"Assets/Textures/City/{name}_{(normal ? "Normal" : "Color")}.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Textur fehlt: " + path);
            if ((normal && importer.textureType != TextureImporterType.NormalMap) || importer.anisoLevel != 8)
            {
                if (normal) importer.textureType = TextureImporterType.NormalMap;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material LoadOrCreate(string path, string shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader.name != shader) mat.shader = Shader.Find(shader);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void ApplyTexture(Material mat, string tex, float tile, Color tint)
        {
            mat.SetTexture("_BaseMap", CityTexture(tex, false));
            mat.SetTexture("_BumpMap", CityTexture(tex, true));
            mat.SetFloat("_TileMeters", tile);
            mat.SetFloat("_Smoothness", 0.08f);
            mat.SetColor("_BaseColor", tint);
            if (tex != "Grass") return;
            mat.SetColor("_PatchColor", new Color(1.12f, 1.06f, 0.88f));
            mat.SetFloat("_PatchAmount", 0.3f);
        }

        static Material TexturedMat(string name, string tex, float tile, Color tint)
        {
            var mat = LoadOrCreate($"{CityMaterialDir}/{name}.mat", "Gruenderzeit/WorldTriplanar");
            ApplyTexture(mat, tex, tile, tint);
            return mat;
        }

        static Material PlainMat(string name, Color color, float smoothness)
        {
            var mat = LoadOrCreate($"{CityMaterialDir}/{name}.mat", "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        // ---------- Modelle aus den Paketen ----------

        static GameObject Model(string name, string pack, Transform parent, Vector3 pos, float yaw, float scale = 1f)
        {
            string path = Directory.Exists(Packs + pack)
                ? Directory.GetFiles(Packs + pack, name + ".prefab", SearchOption.AllDirectories).FirstOrDefault(p => !p.Contains("HDRP") && !p.Contains("Built"))
                : null;
            if (path == null)
                throw new System.InvalidOperationException($"Modell fehlt: {pack}/{name}. Pakete laden und Tools/import_packages.py ausführen.");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/'));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.localRotation;
            go.transform.localScale = asset.transform.localScale * scale;
            return go;
        }

        static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void ReplaceColliders(GameObject go, bool box)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (!box) return;
            var b = RendererBounds(go);
            var holder = new GameObject("Collision");
            holder.transform.position = b.center;
            holder.AddComponent<BoxCollider>().size = b.size;
            holder.transform.SetParent(go.transform, true);
        }

        static void Decor(GameObject go) => Object.DestroyImmediate(go.GetComponent<Collider>());

        /// <summary>Haus aus dem Building Kit: frontZ ist die Ebene der Vorderseite, side die Richtung nach hinten (+1 = +Z).</summary>
        static void KitBuilding(int number, Transform parent, float x, float frontZ, float side, (string name, string tex, float tile, Color tint) wall)
        {
            var go = Model("Building " + number, "BuildingKit", parent, Vector3.zero, side > 0 ? 180f : 0f);
            var b = RendererBounds(go);
            // Eingangsseite zeigt im Modell nach +Z
            go.transform.position += new Vector3(x - b.center.x, -b.min.y, frontZ - (side > 0 ? b.min.z : b.max.z));
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m =>
                {
                    string n = m != null ? m.name : "";
                    if (n.Contains("yellow")) return TexturedMat("Wall" + wall.name, wall.tex, wall.tile, wall.tint);
                    if (n.Contains("stone")) return TexturedMat("Stone", "Concrete", 3f, new Color(0.78f, 0.75f, 0.7f));
                    if (n.Contains("roof")) return TexturedMat("Roof", "ConcreteDark", 4f, new Color(0.7f, 0.7f, 0.72f));
                    if (n.Contains("reflective")) return PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f);
                    return PlainMat("Trim", new Color(0.62f, 0.6f, 0.56f), 0.2f);
                }).ToArray();
            ReplaceColliders(go, true);
        }

        static readonly (string name, string tex, float tile, Color tint)[] Walls =
        {
            ("BrickRed", "Brick", 1.6f, new Color(0.9f, 0.82f, 0.8f)),
            ("PlasterCream", "Plaster", 2.5f, new Color(1f, 0.92f, 0.76f)),
            ("BrickBrown", "Brick", 1.6f, new Color(0.62f, 0.55f, 0.5f)),
            ("PlasterGrey", "Plaster", 2.5f, new Color(0.78f, 0.8f, 0.82f)),
            ("PlasterOchre", "Plaster", 2.5f, new Color(0.9f, 0.7f, 0.48f)),
        };

        /// <summary>Haus und gepflasterter Vorplatz für eine Adresse.</summary>
        static void AddressBuilding(Transform root, int number, bool home, float side)
        {
            float front = root.position.z + side * 1.2f, edge = side > 0 ? -6f : -18f;
            KitBuilding(home ? (number % 2 == 0 ? 8 : 6) : 12, root, root.position.x, front, side, Walls[number % Walls.Length]);
            Box("Forecourt", root, new Vector3(0f, 0.01f, (edge + front) / 2f - root.position.z), new Vector3(15.6f, 0.02f, Mathf.Abs(front - edge)), Mat("Pavement", default));
        }

        // ---------- Straße ----------

        static void BuildStreet()
        {
            var root = new GameObject("Street").transform;
            Box("SidewalkNorth", root, new Vector3(0f, 0.015f, -7.25f), new Vector3(400f, 0.03f, 2.5f), Mat("Pavement", default));
            Box("SidewalkSouth", root, new Vector3(0f, 0.015f, -16.75f), new Vector3(400f, 0.03f, 2.5f), Mat("Pavement", default));
            var kerb = TexturedMat("Kerb", "Concrete", 2f, new Color(0.85f, 0.84f, 0.82f));
            foreach (float z in new[] { -8.55f, -15.45f })
                Decor(Box("Kerb", root, new Vector3(0f, 0.03f, z), new Vector3(400f, 0.06f, 0.16f), kerb));
            var paint = PlainMat("RoadPaint", new Color(0.82f, 0.82f, 0.78f), 0.2f);
            for (float x = -150f; x <= 150f; x += 6f)
                Decor(Box("Lane", root, new Vector3(x, 0.021f, -12f), new Vector3(3f, 0.012f, 0.14f), paint));

            // Laternen am nördlichen Gehweg, Ausleger zur Straße
            for (float x = -126f; x <= 126f; x += 36f)
            {
                var lamp = Model("Street_Light_A_05", "StreetLights", root, new Vector3(x, 0f, -8.1f), 0f, 2f);
                var arm = RendererBounds(lamp).center - lamp.transform.position;
                lamp.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(new Vector3(arm.x, 0f, arm.z), Vector3.back, Vector3.up), 0f) * lamp.transform.rotation;
                ReplaceColliders(lamp, false);
                Post("LampPost", root, new Vector3(x, 1.5f, -8.1f), 0.12f, 3f);
            }

            // Bäume: zwischen den Häusern und im Park; die Teststrecke vor dem Transporter bleibt frei
            (string pack, string name)[] trees = { ("Ash", "Ash 4"), ("Ash", "Ash 8"), ("Birch", "Birch 2"), ("Ash", "Ash 5"), ("Birch", "Birch 3") };
            float[,] spots =
            {
                { -36.5f, 3 }, { 36.5f, 3 }, { -19.6f, 3.5f }, { 18.5f, 4 }, { -22, 22 }, { -9, 22 }, { 9, 24 }, { 17, 27 },
                { -14, 34 }, { 13, 40 }, { 30, 34 }, { -40, 36 }, { 46, 30 }, { -60, 34 }, { 64, 36 }, { 14, -27 }, { -15, -27 }, { -18, -42 }, { 17, -44 },
                { 98, 4 }, { -98, 4 }, { 98, -26 }, { -98, -26 },
            };
            for (int i = 0; i < spots.GetLength(0); i++)
            {
                var pos = new Vector3(spots[i, 0], 0f, spots[i, 1]);
                var tree = Model(trees[i % trees.Length].name, "Trees/Prefabs/URP", root, pos, i * 67f, 1.15f + i % 4 * 0.12f);
                ReplaceColliders(tree, false);
                Post("Trunk", root, pos + Vector3.up * 1.2f, 0.25f, 2.6f);
            }

            // Baumreihen am Kartenrand verdecken den leeren Horizont
            for (int i = 0; i < 44; i++)
            {
                var tree = Model(trees[i % trees.Length].name, "Trees/Prefabs/URP", root,
                    new Vector3(-172f + i / 2 * 16.4f, 0f, (i % 2 == 0 ? 112f : -104f) + i * 7 % 11), i * 51f, 1.5f + i % 3 * 0.2f);
                ReplaceColliders(tree, false);
            }

            // Garten der Mutter und Bänke am Weg
            var wood = Mat("Wood", default);
            for (float x = -21f; x <= -9f; x += 0.3f)
            {
                if (x > -16.2f && x < -13.8f) continue; // Gartentor
                Decor(Box("Picket", root, new Vector3(x, 0.5f, 4.6f), new Vector3(0.11f, 1f, 0.03f), wood));
            }
            foreach (float x in new[] { -18.6f, -11.4f })
            {
                foreach (float y in new[] { 0.28f, 0.78f })
                    Decor(Box("Rail", root, new Vector3(x, y, 4.64f), new Vector3(4.9f, 0.08f, 0.05f), wood));
                var fence = new GameObject("Fence").AddComponent<BoxCollider>();
                fence.transform.SetParent(root, false);
                fence.transform.localPosition = new Vector3(x, 0.5f, 4.62f);
                fence.size = new Vector3(4.9f, 1f, 0.1f);
            }
            var metal = PlainMat("BenchMetal", new Color(0.1f, 0.11f, 0.11f), 0.4f);
            foreach (float x in new[] { -5f, 5.5f })
            {
                for (int k = 0; k < 4; k++) Box("BenchSeat", root, new Vector3(x, 0.45f, 3.5f + k * 0.12f), new Vector3(1.7f, 0.04f, 0.1f), wood);
                for (int k = 0; k < 3; k++) Box("BenchBack", root, new Vector3(x, 0.62f + k * 0.13f, 3.94f + k * 0.03f), new Vector3(1.7f, 0.1f, 0.04f), wood);
                foreach (float dx in new[] { -0.7f, 0.7f })
                {
                    Box("BenchLeg", root, new Vector3(x + dx, 0.215f, 3.68f), new Vector3(0.06f, 0.43f, 0.45f), metal);
                    Box("BenchArm", root, new Vector3(x + dx, 0.68f, 4f), new Vector3(0.05f, 0.5f, 0.04f), metal);
                }
            }

            // Gewerbe-Requisiten rund um die Halle
            Prop("Container_01_Red", new Vector3(11.5f, 0f, -35f), 0f, 0.5f);
            Prop("Container_01_Gray", new Vector3(-11.5f, 0f, -37f), 4f, 0.5f);
            Prop("Container_Small_Cylinder", new Vector3(8.2f, 0f, -24.8f), 0f, 0.6f);
            Prop("Container_Small_Cylinder", new Vector3(9f, 0f, -25.2f), 40f, 0.6f);
            Prop("Wooden_Plate", new Vector3(-8.6f, 0f, -25.2f), 12f, 0.6f);
            Prop("Cable_Spool", new Vector3(-9.2f, 0f, -27.4f), 30f, 0.6f);
            Prop("Cone_Small", new Vector3(22.4f, 0f, -16.2f), 0f, 0.75f);
            Prop("Cone_Small", new Vector3(37.6f, 0f, -16.2f), 20f, 0.75f);

            // Häuserzeilen im Hintergrund
            int[] back = { 5, 14, 10, 5, 14, 11 };
            float[] backX = { -96f, -62f, -26f, 26f, 58f, 94f };
            for (int i = 0; i < back.Length; i++)
            {
                KitBuilding(back[i], root, backX[i], 72f + i % 2 * 5f, 1f, Walls[(i * 2 + 1) % Walls.Length]);
                KitBuilding(back[(i + 2) % back.Length], root, backX[i], -62f - i % 2 * 6f, -1f, Walls[i * 3 % Walls.Length]);
            }

            void Prop(string name, Vector3 pos, float yaw, float scale)
            {
                var go = Model(name, "IndustrialZone", root, pos, yaw, scale);
                go.transform.position += Vector3.up * -RendererBounds(go).min.y;
                ReplaceColliders(go, true);
            }
        }

        static void Post(string name, Transform parent, Vector3 pos, float radius, float height)
        {
            var col = new GameObject(name).AddComponent<CapsuleCollider>();
            col.transform.SetParent(parent, false);
            col.transform.localPosition = pos;
            col.radius = radius;
            col.height = height;
        }

        // ---------- Licht ----------

        static void SetupLook(Light sun, Camera cam)
        {
            sun.transform.rotation = Quaternion.Euler(38f, -48f, 0f);
            sun.intensity = 1.9f;
            sun.color = new Color(1f, 0.945f, 0.85f);
            sun.shadowStrength = 0.92f;

            var sky = LoadOrCreate(CityMaterialDir + "/Sky.mat", "Skybox/Procedural");
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetColor("_SkyTint", new Color(0.52f, 0.5f, 0.46f));
            sky.SetColor("_GroundColor", new Color(0.62f, 0.64f, 0.66f));
            sky.SetFloat("_Exposure", 2.3f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.84f, 0.9f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.74f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.43f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.75f, 0.81f, 0.87f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 420f;

            const string profilePath = "Assets/Settings/GameLook.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            AddEffect<Tonemapping>(profile).mode.value = TonemappingMode.Neutral;
            var bloom = AddEffect<Bloom>(profile);
            bloom.intensity.value = 0.25f;
            bloom.threshold.value = 1.1f;
            var grade = AddEffect<ColorAdjustments>(profile);
            grade.postExposure.value = 0.1f;
            grade.contrast.value = 12f;
            grade.saturation.value = 6f;
            AddEffect<Vignette>(profile).intensity.value = 0.2f;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volume = new GameObject("Look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            BuildDayCycle(sun);

            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam.farClipPlane = 600f;

            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            rp.shadowDistance = 110f;
            rp.mainLightShadowmapResolution = 4096;
            EditorUtility.SetDirty(rp);
        }

        /// <summary>Laternen und Hauslampe hängen an der Uhr.</summary>
        static void BuildDayCycle(Light sun)
        {
            var lamps = new List<Light>();
            var bulbs = new List<Renderer>();
            foreach (Transform child in GameObject.Find("Street").transform)
            {
                if (child.name != "Street_Light_A_05") continue;
                foreach (var old in child.GetComponentsInChildren<Light>()) old.gameObject.SetActive(false); // Licht des Pakets ist viel zu schwach
                var own = child.GetComponentsInChildren<Renderer>().Where(r => r.sharedMaterials.Length == 1 && r.sharedMaterial != null && r.sharedMaterial.name == "Light").ToArray();
                if (own.Length == 0) continue;
                bulbs.AddRange(own);
                var light = new GameObject("LampLight").AddComponent<Light>();
                light.transform.SetPositionAndRotation(own[0].bounds.center + Vector3.down * 0.15f, Quaternion.Euler(90f, 0f, 0f));
                light.transform.SetParent(child, true);
                light.type = LightType.Spot;
                light.range = 26f;
                light.spotAngle = 140f;
                light.innerSpotAngle = 60f;
                light.intensity = 160f;
                light.shadows = LightShadows.None;
                lamps.Add(light);
            }
            if (lamps.Count == 0 || bulbs.Count == 0) throw new System.InvalidOperationException("Laternen ohne Licht oder Leuchtmittel");
            foreach (var l in lamps) l.color = new Color(1f, 0.84f, 0.62f);
            lamps.Add(GameObject.Find("MotherHouse").GetComponentInChildren<Light>());
            new GameObject("DayCycle").AddComponent<DayCycle>()
                .EditorSetup(sun, lamps.ToArray(), bulbs.ToArray(), PlainMat("LampOff", new Color(0.72f, 0.73f, 0.72f), 0.5f));
            Debug.Log($"[Gruenderzeit] Testszene: {lamps.Count} Lampen an der Uhr");
        }

        static T AddEffect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---------- Kartons ----------

        /// <summary>Ersetzt die Anzeige eines Kollisionskastens durch den Karton aus dem Paket, auf dessen Maße gebracht.</summary>
        static void BoxVisual(GameObject box, Vector3 size, string variant)
        {
            var go = Model("box_1_" + variant + "tape", "CardboardBoxes", null, Vector3.zero, 0f);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(rb);
            ReplaceColliders(go, false);

            string tex = Packs + "CardboardBoxes/Textures/T_box1_" + variant;
            var mat = LoadOrCreate($"{CityMaterialDir}/Cardboard_{variant}.mat", "Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_AlbedoTransparency.png"));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "_Normal.png"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.15f);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();

            var b = RendererBounds(go);
            var wrap = new GameObject("Visual").transform;
            go.transform.position -= b.center;
            go.transform.SetParent(wrap, true);
            wrap.localScale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            wrap.SetPositionAndRotation(box.transform.position, box.transform.rotation);
            wrap.SetParent(box.transform, true);
            box.GetComponent<MeshRenderer>().enabled = false;
        }

        // ---------- Geräusche ----------

        sealed class SoundFile
        {
            public int SchemaVersion { get; set; }
            public List<SoundEntry> Sounds { get; set; }
        }

        sealed class SoundEntry
        {
            public string Id { get; set; }
            /// <summary>Anfang der Dateinamen; alle passenden Clips werden zufällig abgewechselt.</summary>
            public List<string> Clips { get; set; }
            public float Volume { get; set; }
            public float PitchVariation { get; set; }
            public List<string> Messages { get; set; }
        }

        static void BuildAudio()
        {
            var file = JsonConvert.DeserializeObject<SoundFile>(File.ReadAllText("Assets/Data/sounds.json"), JsonConfig.DataSettings);
            var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio", "Assets/ThirdParty" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var texts = LoadData().Texts;
            var sounds = file.Sounds.Select(s =>
            {
                foreach (var m in s.Messages)
                    if (!texts.Has(m)) throw new System.InvalidOperationException($"sounds.json: unbekannte Meldung {m}");
                var found = clips.Where(c => s.Clips.Any(p => c.name.StartsWith(p))).ToArray();
                if (found.Length == 0) throw new System.InvalidOperationException("sounds.json: keine Datei für " + s.Id);
                return new GameAudio.Sound { id = s.Id, clips = found, volume = s.Volume, pitchVariation = s.PitchVariation, messages = s.Messages.ToArray() };
            }).ToArray();
            new GameObject("Audio").AddComponent<GameAudio>().EditorSetup(sounds);
        }
    }
}
