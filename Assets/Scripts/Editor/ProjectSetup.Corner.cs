using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Ausgestaltete Ecke am Start (Vorlage für den Rest der Stadt): Park, Haus der Mutter, Kiosk, Ladenfronten, Straßenmöbel.</summary>
    public static partial class ProjectSetup
    {
        const string PolyHaven = "Assets/Models/PolyHaven/";
        static readonly string[] BenchParts = { "seat", "seat_back", "back_support_l", "back_support_r", "crossbar", "legs_double", "legs_single", "arm_rest_01", "arm_rest_02" };

        // ---------- Poly-Haven-Modelle ----------

        static Texture2D PhTexture(string path, bool normal)
        {
            path = path.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool leaf = path.EndsWith(".png");
            if ((normal && importer.textureType != TextureImporterType.NormalMap) || (leaf && !importer.mipMapsPreserveCoverage))
            {
                if (normal) importer.textureType = TextureImporterType.NormalMap;
                if (leaf)
                {
                    importer.alphaIsTransparency = true;
                    importer.mipMapsPreserveCoverage = true;
                    importer.alphaTestReferenceValue = 0.4f;
                }
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material PhMaterial(string id, string name)
        {
            if (name.EndsWith("_glass")) return GlassMat();
            if (name.EndsWith("_bulb")) return PlainMat("LampOff", new Color(0.72f, 0.73f, 0.72f), 0.5f);
            // Farbtextur mit passendem Teilnamen, z. B. ..._timber_diff
            string part = name.Replace(id, "").Trim('_');
            var colors = Directory.GetFiles(PolyHaven + id).Where(f => f.Contains("_diff") && !f.EndsWith(".meta")).OrderBy(f => f).ToArray();
            string color = colors.FirstOrDefault(f => part != "" && Path.GetFileName(f).Contains("_" + part + "_diff")) ?? colors[0];
            string prefix = Path.GetFileName(color);
            prefix = prefix.Substring(0, prefix.IndexOf("_diff"));
            var mat = LoadOrCreate($"Assets/Materials/Props/{prefix}.mat", "Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", PhTexture(color, false));
            string bump = Directory.GetFiles(PolyHaven + id, prefix + "_nor_gl*").FirstOrDefault(f => !f.EndsWith(".meta"));
            if (bump != null)
            {
                mat.SetTexture("_BumpMap", PhTexture(bump, true));
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetColor("_BaseColor", id.StartsWith("rollershutter") ? new Color(0.5f, 0.52f, 0.54f) : Color.white);
            if (color.EndsWith(".png"))
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.4f);
                mat.SetFloat("_Cull", 0f);
                mat.SetFloat("_Smoothness", 0.1f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            return mat;
        }

        /// <summary>Modell aufstellen. parts: nur diese Teile (leer = alles). Die Mitte der Teile kommt auf pos.</summary>
        static GameObject Ph(string id, Transform parent, Vector3 pos, float yaw, float scale, bool collider, params string[] parts)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PolyHaven}{id}/{id}.fbx");
            if (asset == null) throw new System.InvalidOperationException($"Modell fehlt: {id}. Tools/get_polyhaven.ps1 ausführen.");
            var go = Object.Instantiate(asset);
            var used = go.GetComponentsInChildren<Renderer>().Where(r => parts.Length == 0 || parts.Contains(r.name)).ToArray();
            if (used.Length == 0) throw new System.InvalidOperationException($"{id}: Teile nicht gefunden");
            var holder = new GameObject(id).transform;
            var b = used[0].bounds;
            foreach (var r in used)
            {
                b.Encapsulate(r.bounds);
                r.sharedMaterials = r.sharedMaterials.Select(m => PhMaterial(id, m.name)).ToArray();
            }
            foreach (var r in used)
            {
                r.transform.SetParent(holder, true);
                r.transform.position -= new Vector3(b.center.x, 0f, b.center.z);
            }
            if (go != null && !used.Any(r => r.gameObject == go)) Object.DestroyImmediate(go);
            if (collider)
            {
                var box = holder.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, b.center.y, 0f);
                box.size = b.size;
            }
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = Vector3.one * scale;
            // Kleinteile in der Ferne ausblenden
            var lod = holder.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.012f, used) });
            lod.RecalculateBounds();
            return holder.gameObject;
        }

        // ---------- Pflanzen ----------

        static Material[] Greens(string name, params Color[] colors) => colors.Select((c, i) =>
        {
            var m = PlainMat(name + i, c, 0.12f);
            m.SetFloat("_Cull", 0f);
            return m;
        }).ToArray();

        static Material[] GrassGreens() => Greens("Blade", new Color(0.2f, 0.3f, 0.08f), new Color(0.27f, 0.36f, 0.11f), new Color(0.36f, 0.4f, 0.17f));
        static Material[] ReedGreens() => Greens("Reed", new Color(0.14f, 0.25f, 0.09f), new Color(0.2f, 0.32f, 0.12f), new Color(0.28f, 0.38f, 0.16f));

        /// <summary>Geschnittene Hecke von a nach b.</summary>
        static void Hedge(Transform root, Vector2 a, Vector2 b, float height, float width)
        {
            Vector2 d = (b - a).normalized;
            float length = Vector2.Distance(a, b);
            var along = new Vector3(d.x, 0f, d.y);
            var across = new Vector3(d.y, 0f, -d.x);
            var middle = new Vector3((a.x + b.x) / 2f, 0f, (a.y + b.y) / 2f);
            var core = Box("HedgeCore", root, middle + Vector3.up * height * 0.48f, new Vector3(width * 0.86f, height * 0.94f, length), PlainMat("HedgeCore", new Color(0.07f, 0.11f, 0.04f), 0.05f));
            core.transform.localRotation = Quaternion.Euler(0f, Yaw(d), 0f);
            var leaves = new LeafMesh(3);
            int count = Mathf.RoundToInt((length * (2f * height + width) + 2f * height * width) * 230f);
            for (int i = 0; i < count; i++)
            {
                float s = Rand(-0.5f, 0.5f) * length, pick = Rand(0f, 2f * height + width);
                Vector3 n, p;
                if (pick < 2f * height)
                {
                    float side = pick < height ? -1f : 1f;
                    n = across * side;
                    p = across * side * width / 2f + Vector3.up * (pick % height);
                }
                else { n = Vector3.up; p = Vector3.up * height + across * (pick - 2f * height - width / 2f); }
                if (i % 25 == 0) { n = along * Mathf.Sign(s); p = Vector3.up * Rand(0f, height) + across * Rand(-0.5f, 0.5f) * width; s = Mathf.Sign(s) * length / 2f; }
                n = (n + new Vector3(Rand(-0.6f, 0.6f), Rand(-0.2f, 0.8f), Rand(-0.6f, 0.6f))).normalized;
                leaves.Leaf(middle + along * s + p + n * Rand(-0.03f, 0.05f), n, Vector3.Cross(n, new Vector3(Rand(-1f, 1f), Rand(-1f, 1f), Rand(-1f, 1f))), Rand(0.07f, 0.12f), mapRandom.Next(3));
            }
            leaves.Build("Hedge", root, Greens("HedgeLeaf", new Color(0.12f, 0.2f, 0.06f), new Color(0.17f, 0.27f, 0.08f), new Color(0.25f, 0.35f, 0.12f)), true);
        }

        /// <summary>Beet: Schilfstauden, Farne und Blumen im Rechteck (Mitte, halbe Maße).</summary>
        static void PlantBed(Transform root, Vector2 c, Vector2 half, float y, float density, bool tall)
        {
            int count = Mathf.RoundToInt(half.x * half.y * 4f * density);
            var reeds = new LeafMesh(3);
            string[] ferns = { "fern_02_b", "fern_02_c", "fern_02_a" };
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(c.x + Rand(-half.x, half.x), y, c.y + Rand(-half.y, half.y));
                int kind = i % 4;
                if (kind == 0) reeds.Tuft(mapRandom, p, 34, tall ? 0.75f : 0.4f, 0.2f, 0.035f, 3);
                else if (kind == 1) Ph("fern_02", root, p, Rand(0f, 360f), Rand(0.75f, 1.1f), false, ferns[i / 4 % 3]);
                else Flower(root, p);
            }
            reeds.Build("Reeds", root, ReedGreens(), true);
        }

        static void Flower(Transform root, Vector3 p) =>
            Ph("flower_gazania", root, p, Rand(0f, 360f), Rand(1.4f, 1.9f), false, $"flower_gazania_{"defgh"[mapRandom.Next(5)]}_LOD1");

        static void Soil(Transform root, Vector2 c, Vector2 half)
        {
            Decor(Box("Soil", root, new Vector3(c.x, 0.03f, c.y), new Vector3(half.x * 2f, 0.06f, half.y * 2f), TexturedMat("FieldSoil", "Concrete", 4f, new Color(0.36f, 0.25f, 0.17f))));
            var edge = TexturedMat("Kerb", "Concrete", 2f, new Color(0.85f, 0.84f, 0.82f));
            foreach (float s in new[] { -1f, 1f })
            {
                Decor(Box("BedEdge", root, new Vector3(c.x, 0.05f, c.y + s * half.y), new Vector3(half.x * 2f + 0.1f, 0.1f, 0.1f), edge));
                Decor(Box("BedEdge", root, new Vector3(c.x + s * half.x, 0.05f, c.y), new Vector3(0.1f, 0.1f, half.y * 2f), edge));
            }
        }

        // ---------- Kleine Bauteile ----------

        static void Pane(Transform root, Vector3 at, float yaw, float width, float height)
        {
            var w = new GameObject("WindowUnit").transform;
            w.SetParent(root, false);
            w.localPosition = at;
            w.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var trim = PlainMat("TrimWhite", new Color(0.86f, 0.85f, 0.81f), 0.2f);
            Decor(Box("Frame", w, Vector3.zero, new Vector3(width + 0.16f, height + 0.16f, 0.08f), trim));
            Decor(Box("Glass", w, new Vector3(0f, 0f, -0.01f), new Vector3(width, height, 0.1f), PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f)));
            Decor(Box("Bar", w, new Vector3(0f, 0f, -0.02f), new Vector3(0.05f, height, 0.11f), trim));
            Decor(Box("Bar", w, new Vector3(0f, height * 0.18f, -0.02f), new Vector3(width, 0.05f, 0.11f), trim));
            Decor(Box("Sill", w, new Vector3(0f, -height / 2f - 0.1f, -0.08f), new Vector3(width + 0.3f, 0.06f, 0.24f), trim));
        }

        /// <summary>Gestreifte Markise. at: Oberkante an der Wand, fällt nach -Z ab.</summary>
        static void Awning(Transform root, Vector3 at, float width, float depth, Color color)
        {
            var white = PlainMat("AwningWhite", new Color(0.85f, 0.83f, 0.77f), 0.1f);
            var stripe = PlainMat("Awning" + ColorUtility.ToHtmlStringRGB(color), color, 0.1f);
            int n = Mathf.Max(5, Mathf.RoundToInt(width / 0.4f)) | 1;
            var tilt = Quaternion.Euler(-20f, 0f, 0f);
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) / n * width - width / 2f;
                var mat = i % 2 == 0 ? stripe : white;
                var slat = Box("Awning", root, at + new Vector3(x, 0f, 0f) + tilt * new Vector3(0f, 0f, -depth / 2f), new Vector3(width / n, 0.04f, depth), mat);
                slat.transform.localRotation = tilt;
                Decor(slat);
                Decor(Box("AwningEdge", root, at + new Vector3(x, -0.1f, 0f) + tilt * new Vector3(0f, 0f, -depth), new Vector3(width / n, 0.24f, 0.03f), mat));
            }
        }

        static TextMesh SignText(Transform root, string text, Vector3 at, float yaw, float size, Color color)
        {
            var label = new GameObject("SignText").AddComponent<TextMesh>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = at;
            label.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            StyleText(label, text, color);
            label.characterSize = size;
            return label;
        }

        static readonly Color[] GoodsColors =
            { new Color(0.62f, 0.52f, 0.38f), new Color(0.5f, 0.22f, 0.16f), new Color(0.74f, 0.7f, 0.6f), new Color(0.24f, 0.34f, 0.26f), new Color(0.22f, 0.3f, 0.42f), new Color(0.66f, 0.48f, 0.18f) };

        static readonly Color[] ShopColors =
            { new Color(0.16f, 0.32f, 0.24f), new Color(0.5f, 0.14f, 0.12f), new Color(0.14f, 0.24f, 0.42f), new Color(0.55f, 0.36f, 0.1f), new Color(0.33f, 0.17f, 0.32f) };

        /// <summary>Ladenfront vor der Wand bei z = 0 (Straße bei -Z): zwei Schaufenster mit Ware, Tür, Markise.</summary>
        static void ShopFront(Transform root, float wallZ, float width, int number)
        {
            var front = new GameObject("ShopFront").transform;
            front.SetParent(root, false);
            front.localPosition = new Vector3(0f, 0f, wallZ);
            var color = ShopColors[number % ShopColors.Length];
            var frame = PlainMat("ShopFrame" + number % ShopColors.Length, color, 0.35f);
            var inside = PlainMat("ShopInside", new Color(0.78f, 0.7f, 0.56f), 0.1f);
            inside.SetColor("_EmissionColor", new Color(0.32f, 0.26f, 0.17f));
            inside.EnableKeyword("_EMISSION");
            inside.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            const float depth = 0.5f, low = 0.5f, high = 2.45f;
            float half = width / 2f;

            void Show(float x0, float x1)
            {
                float w = x1 - x0, x = (x0 + x1) / 2f, h = high - low;
                Box("ShopBase", front, new Vector3(x, low / 2f, -depth / 2f), new Vector3(w, low, depth), frame);
                Decor(Box("ShopBack", front, new Vector3(x, (low + high) / 2f, -0.04f), new Vector3(w, h, 0.06f), inside));
                foreach (float e in new[] { x0, x1 }) Decor(Box("ShopPost", front, new Vector3(e, (low + high) / 2f, -depth / 2f), new Vector3(0.09f, h, depth), frame));
                // Ware auf zwei Ebenen
                foreach (float y in new[] { low, low + 0.95f })
                {
                    if (y > low) Decor(Box("ShopShelf", front, new Vector3(x, y - 0.03f, -0.2f), new Vector3(w, 0.04f, 0.28f), inside));
                    for (float g = x0 + 0.25f; g < x1 - 0.15f; g += Rand(0.28f, 0.5f))
                    {
                        float gw = Rand(0.14f, 0.26f), gh = Rand(0.16f, 0.5f);
                        int tone = mapRandom.Next(6);
                        Decor(Box("Goods", front, new Vector3(g, y + gh / 2f, -0.22f), new Vector3(gw, gh, 0.16f), PlainMat("Goods" + tone, GoodsColors[tone], 0.3f)));
                    }
                }
                var glass = Box("ShopGlass", front, new Vector3(x, (low + high) / 2f, -depth + 0.02f), new Vector3(w, h, 0.03f), GlassMat());
                glass.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Show(-half, -1.2f);
            Show(2.75f, half);
            Box("ShopDoorFrame", front, new Vector3(1.95f, 1.2f, -0.06f), new Vector3(1.25f, 2.4f, 0.12f), frame);
            Decor(Box("ShopDoor", front, new Vector3(1.95f, 1.2f, -0.1f), new Vector3(0.95f, 2.1f, 0.12f), PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f)));
            Decor(Box("ShopHandle", front, new Vector3(1.58f, 1.1f, -0.2f), new Vector3(0.04f, 0.5f, 0.05f), PlainMat("Trim", new Color(0.62f, 0.6f, 0.56f), 0.2f)));
            Decor(Box("ShopFascia", front, new Vector3(0f, high + 0.35f, -0.04f), new Vector3(width + 0.1f, 0.75f, 0.1f), frame));
            Awning(front, new Vector3(0f, high + 1.15f, 0f), width + 0.3f, 1.5f, color);
        }

        // ---------- Die Ecke ----------

        static void BuildCorner()
        {
            var root = new GameObject("Corner").transform;
            mapRandom = new System.Random(21);
            BuildParkCorner(root);
            DressHouse(GameObject.Find("MotherHouse").transform, root);
            DressKiosk(GameObject.Find("Kiosk").transform, root);
            DressBusinesses(root);
        }

        static void BuildParkCorner(Transform root)
        {
            var plaza = new Vector2(0f, 22f);
            var paths = new GroundMesh();
            paths.Strip(new Vector2(0f, -6f), new Vector2(0f, 92f), 4f, 0.023f);
            paths.Disc(plaza, 7.5f, 0.025f);
            paths.Strip(new Vector2(-15f, 3f), new Vector2(-15f, 9f), 1.4f, 0.02f);          // zur Haustür
            paths.Strip(new Vector2(12f, 2f), new Vector2(12f, 8.6f), 11f, 0.02f);           // Platz vor dem Kiosk
            paths.Strip(new Vector2(-25f, -6f), new Vector2(-25f, 13f), 3.6f, 0.02f);        // Stellplatz
            paths.Build("CornerPaths", root, Mat("Pavement", default), false);
            var edges = new GroundMesh();
            foreach (float side in new[] { -1f, 1f })
                foreach (var (z0, z1) in new[] { (3.2f, 14.6f), (29.4f, 90f) })
                    edges.Kerb(new Vector2(0f, z0), new Vector2(0f, z1), 0.12f, 0.07f, side * 2.05f);
            edges.Build("PathEdges", root, TexturedMat("Kerb", "Concrete", 2f, new Color(0.85f, 0.84f, 0.82f)), false);

            // Rundes Beet in der Platzmitte
            GameObject Round(string name, float r, float h, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                Decor(go);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(plaza.x, h / 2f, plaza.y);
                go.transform.localScale = new Vector3(r * 2f, h / 2f, r * 2f);
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go;
            }
            Round("BedWall", 3.1f, 0.42f, TexturedMat("Stone", "Concrete", 3f, new Color(0.78f, 0.75f, 0.7f))).AddComponent<MeshCollider>();
            Round("BedSoil", 2.85f, 0.44f, TexturedMat("FieldSoil", "Concrete", 4f, new Color(0.36f, 0.25f, 0.17f)));
            var reeds = new LeafMesh(3);
            for (int i = 0; i < 9; i++) reeds.Tuft(mapRandom, new Vector3(Mathf.Sin(i * 2.4f) * i * 0.13f, 0.42f, 22f + Mathf.Cos(i * 2.4f) * i * 0.13f), 60, 1f, 0.28f, 0.045f, 3);
            reeds.Build("Reeds", root, ReedGreens(), true);
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 14 : 26;
                float r = ring == 0 ? 1.75f : 2.45f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + Rand(-0.2f, 0.2f)) * Mathf.PI * 2f / n;
                    var p = new Vector3(Mathf.Sin(a) * r, 0.43f, 22f + Mathf.Cos(a) * r);
                    if (ring == 0) Ph("fern_02", root, p, Rand(0f, 360f), 0.95f, false, i % 2 == 0 ? "fern_02_b" : "fern_02_c");
                    else Flower(root, p);
                }
            }

            // Bänke und Laternen
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                var dir = Dir(a);
                Ph("modular_street_seating", root, new Vector3(dir.x * 6.4f, 0.02f, 22f + dir.y * 6.4f), a + 180f, 1f, true, BenchParts);
            }
            Ph("modular_street_seating", root, new Vector3(-4.6f, 0f, 4f), 180f, 1f, true, BenchParts);
            Ph("modular_street_seating", root, new Vector3(5.2f, 0f, 4f), 180f, 1f, true, BenchParts);
            foreach (float z in new[] { 7f, 35f, 52f, 69f, 85f }) foreach (float x in new[] { -2.9f, 2.9f }) Lantern(root, new Vector3(x, 0f, z));
            foreach (float x in new[] { -7.8f, 7.8f }) Lantern(root, new Vector3(x, 0f, 22f));
            foreach (var p in new[] { new Vector3(-2.9f, 0f, 14.3f), new Vector3(3f, 0f, 29.8f), new Vector3(16.9f, 0f, 6.9f) }) Bin(root, p);

            // Beete am Weg und Hecken als Rand. Vor dem Transporter bleibt alles frei.
            foreach (float s in new[] { -1f, 1f })
                foreach (float z in new[] { 43.5f, 60.5f })
                {
                    Soil(root, new Vector2(s * 4.1f, z), new Vector2(1.1f, 4.5f));
                    PlantBed(root, new Vector2(s * 4.1f, z), new Vector2(0.9f, 4.2f), 0.04f, 1.5f, true);
                }
            Hedge(root, new Vector2(-33f, -5.2f), new Vector2(-27.2f, -5.2f), 1.1f, 0.7f);
            Hedge(root, new Vector2(-22.8f, -5.2f), new Vector2(-7f, -5.2f), 1.1f, 0.7f);
            Hedge(root, new Vector2(10f, -5.2f), new Vector2(19.2f, -5.2f), 1.1f, 0.7f);
            Hedge(root, new Vector2(-33.3f, -5f), new Vector2(-33.3f, 44f), 1.5f, 0.8f);
            Hedge(root, new Vector2(-33.3f, 46f), new Vector2(-33.3f, 91f), 1.5f, 0.8f);
            Hedge(root, new Vector2(19.4f, -5f), new Vector2(19.4f, 44f), 1.5f, 0.8f);
            Hedge(root, new Vector2(19.4f, 46f), new Vector2(19.4f, 91f), 1.5f, 0.8f);

            // Büsche unter den Bäumen
            string[] shrubs = { "shrub_02_a_LOD0", "shrub_02_b_LOD0", "shrub_02_c_LOD0", "shrub_02_d_LOD0" };
            float[,] spots = { { -30f, 18f }, { -31f, 30f }, { -24f, 33f }, { -29f, 55f }, { -18f, 47f }, { -22f, 72f }, { 16f, 20f }, { 15f, 33f }, { 17f, 50f }, { 14f, 68f }, { 17f, 77f }, { -10f, 31f }, { 8f, 36f } };
            for (int i = 0; i < spots.GetLength(0); i++)
                for (int k = 0; k < 3; k++)
                    Ph("shrub_02", root, new Vector3(spots[i, 0] + Rand(-0.9f, 0.9f), 0f, spots[i, 1] + Rand(-0.9f, 0.9f)), Rand(0f, 360f), Rand(0.8f, 1.15f), false, shrubs[(i + k) % 4]);

            BuildLawn(root);

            // Straßenmöbel
            Ph("utility_box_02", root, new Vector3(-8.8f, 0.02f, -6.2f), 180f, 1f, true);
            Ph("covered_car", root, new Vector3(-25f, 0.02f, 8.5f), 4f, 1f, true);
            foreach (var p in new[] { new Vector3(-14f, 0.012f, -10.4f), new Vector3(17f, 0.012f, -13.6f), new Vector3(64f, 0.012f, -10.4f) }) Ph("water_manhole_cover", root, p, Rand(0f, 90f), 1f, false);
        }

        static void Lantern(Transform root, Vector3 p)
        {
            Ph("street_lamp_01", root, p, 0f, 1f, false);
            Post("LanternPost", root, p + Vector3.up * 1.5f, 0.14f, 3f);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "ParkBulb";
            Decor(bulb);
            bulb.transform.SetParent(root, false);
            bulb.transform.localPosition = p + Vector3.up * 3.38f;
            bulb.transform.localScale = Vector3.one * 0.14f;
            var glow = PlainMat("LanternGlow", new Color(1f, 0.82f, 0.55f), 0.2f);
            glow.SetColor("_EmissionColor", new Color(3.2f, 2.1f, 1.1f));
            glow.EnableKeyword("_EMISSION");
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            bulb.GetComponent<Renderer>().sharedMaterial = glow;
            var light = new GameObject("ParkLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = p + Vector3.up * 3.2f;
            light.type = LightType.Point;
            light.range = 13f;
            light.intensity = 9f;
            light.shadows = LightShadows.None;
        }

        static void Bin(Transform root, Vector3 p) =>
            Ph("metal_trash_can", root, p, Rand(0f, 360f), 0.95f, true, "metal_trash_can", "metal_trash_can_handle_left", "metal_trash_can_handle_right");

        /// <summary>Echte Grasbüschel rund um den Start, in Kacheln zum Ausblenden.</summary>
        static void BuildLawn(Transform root)
        {
            bool Blocked(float x, float z) => Mathf.Abs(x) < 2.15f || (z > 0.9f && z < 3.1f && Mathf.Abs(x) < 17.1f) || (x * x + (z - 22f) * (z - 22f) < 58f)
                || (x > -19.2f && x < -10.8f && z > 8.8f && z < 15.2f) || (Mathf.Abs(x + 15f) < 0.8f && z < 9f) || (x > 6.4f && x < 17.6f && z > 1.9f && z < 12f)
                || (Mathf.Abs(x + 25f) < 1.9f && z < 13.1f) || (Mathf.Abs(Mathf.Abs(x) - 4.1f) < 1.2f && (Mathf.Abs(z - 43.5f) < 4.6f || Mathf.Abs(z - 60.5f) < 4.6f));
            var greens = GrassGreens();
            const float cell = 13f;
            for (float x0 = -33f; x0 < 19f; x0 += cell)
                for (float z0 = -5f; z0 < 60f; z0 += cell)
                {
                    var mesh = new LeafMesh(3);
                    int count = Mathf.RoundToInt(cell * cell * (z0 < 34f ? 3.4f : 1.6f));
                    for (int i = 0; i < count; i++)
                    {
                        float x = x0 + Rand(0f, cell), z = z0 + Rand(0f, cell);
                        if (Blocked(x, z)) continue;
                        mesh.Tuft(mapRandom, new Vector3(x, 0f, z), 9, Rand(0.07f, 0.17f), 0.1f, 0.014f, 3);
                    }
                    var go = mesh.Build("Lawn", root, greens, false);
                    var lod = go.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.16f, go.GetComponents<Renderer>()) });
                    lod.RecalculateBounds();
                }
            for (int i = 0; i < 70; i++)
            {
                float x = Rand(-32f, 18f), z = Rand(-4f, 58f);
                if (!Blocked(x, z)) Flower(root, new Vector3(x, 0f, z));
            }
        }

        static void DressHouse(Transform house, Transform root)
        {
            var wall = Mat("WallPlaster", default);
            GableRoof(house, 8f, 3.2f, 6f, 0f, 2.7f, wall, TexturedMat("CottageRoofRed", "Concrete", 2f, new Color(0.46f, 0.27f, 0.21f)));
            var brick = TexturedMat("WallBrickRed", "Brick", 1.6f, new Color(0.9f, 0.82f, 0.8f));
            Decor(Box("Chimney", house, new Vector3(2.3f, 5.4f, 0.9f), new Vector3(0.7f, 1.9f, 0.7f), brick));
            foreach (float s in new[] { -1f, 1f })
                Decor(Box("Plinth", house, new Vector3(s * 2.4f, 0.22f, -3.02f), new Vector3(3.3f, 0.44f, 0.24f), TexturedMat("Stone", "Concrete", 3f, new Color(0.78f, 0.75f, 0.7f))));
            foreach (float x in new[] { -2.4f, 2.4f })
            {
                Pane(house, new Vector3(x, 1.65f, -3.1f), 0f, 1.5f, 1.3f);
                Pane(house, new Vector3(x, 1.65f, 3.1f), 180f, 1.5f, 1.3f);
                var shutter = PlainMat("Shutter", new Color(0.2f, 0.33f, 0.27f), 0.25f);
                foreach (float s in new[] { -1f, 1f }) Decor(Box("Shutter", house, new Vector3(x + s * 1.1f, 1.65f, -3.13f), new Vector3(0.5f, 1.45f, 0.06f), shutter));
                Ph("planter_box_01", root, house.position + new Vector3(x, 0.02f, -3.55f), 0f, 1.3f, true);
                for (int k = 0; k < 4; k++) Flower(root, house.position + new Vector3(x - 0.42f + k * 0.28f, 0.5f, -3.55f));
            }
            Pane(house, new Vector3(-4.1f, 1.65f, 0f), 90f, 1.3f, 1.3f);
            Pane(house, new Vector3(4.1f, 1.65f, 0f), -90f, 1.3f, 1.3f);
            foreach (float x in new[] { -4.1f, 4.1f }) Pane(house, new Vector3(x, 4.3f, 0f), x < 0f ? 90f : -90f, 0.9f, 0.9f);
            // Türrahmen und Vordach
            var trim = PlainMat("TrimWhite", new Color(0.86f, 0.85f, 0.81f), 0.2f);
            foreach (float s in new[] { -1f, 1f }) Decor(Box("DoorFrame", house, new Vector3(s * 0.74f, 1.1f, -3.04f), new Vector3(0.12f, 2.2f, 0.3f), trim));
            Decor(Box("DoorFrame", house, new Vector3(0f, 2.24f, -3.04f), new Vector3(1.6f, 0.12f, 0.3f), trim));
            var porch = Box("Porch", house, new Vector3(0f, 2.62f, -3.65f), new Vector3(2.2f, 0.1f, 1.3f), TexturedMat("CottageRoofRed", "Concrete", 2f, new Color(0.46f, 0.27f, 0.21f)));
            porch.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            Decor(porch);
            // Vorgarten und Mülltonnen
            foreach (float s in new[] { -1f, 1f })
            {
                Soil(root, new Vector2(-15f + s * 3.4f, 5.4f), new Vector2(2.2f, 0.5f));
                PlantBed(root, new Vector2(-15f + s * 3.4f, 5.4f), new Vector2(2f, 0.35f), 0.04f, 4f, false);
            }
            Bin(root, new Vector3(-10.3f, 0f, 12.6f));
            Bin(root, new Vector3(-10.2f, 0f, 13.5f));
            Ph("trashbag", root, new Vector3(-10.1f, 0f, 11.8f), 30f, 1f, false);
        }

        static void DressKiosk(Transform kiosk, Transform root)
        {
            var red = new Color(0.5f, 0.14f, 0.12f);
            Awning(kiosk, new Vector3(0f, 2.82f, -2.05f), 4.8f, 1.2f, red);
            Decor(Box("KioskSign", kiosk, new Vector3(0f, 3.35f, -1.95f), new Vector3(3.6f, 0.75f, 0.14f), PlainMat("KioskSign", red, 0.3f)));
            SignText(kiosk, LoadData().Texts.Get("shop.kiosk"), new Vector3(0f, 3.35f, -2.04f), 0f, 0.085f, new Color(1f, 0.95f, 0.82f));
            Decor(Box("CounterTop", kiosk, new Vector3(0f, 0.985f, -1.4f), new Vector3(4.1f, 0.04f, 0.72f), Mat("Wood", default)));
            for (float x = -1.9f; x < 2f; x += 0.2f) Decor(Box("CounterSlat", kiosk, new Vector3(x, 0.48f, -1.72f), new Vector3(0.17f, 0.9f, 0.04f), Mat("Wood", default)));
            foreach (float y in new[] { 1.1f, 1.6f, 2.1f })
            {
                Decor(Box("Shelf", kiosk, new Vector3(0.5f, y, 1.2f), new Vector3(2.7f, 0.04f, 0.4f), Mat("Wood", default)));
                for (float x = -0.7f; x < 1.75f; x += Rand(0.16f, 0.26f))
                {
                    float h = Rand(0.14f, 0.32f);
                    int tone = mapRandom.Next(6);
                    Decor(Box("Goods", kiosk, new Vector3(x, y + 0.02f + h / 2f, 1.16f), new Vector3(0.12f, h, 0.14f), PlainMat("Goods" + tone, GoodsColors[tone], 0.3f)));
                }
            }
            Decor(Box("Fridge", kiosk, new Vector3(-1.4f, 1f, 1.05f), new Vector3(0.85f, 2f, 0.65f), PlainMat("TrimWhite", new Color(0.86f, 0.85f, 0.81f), 0.2f)));
            Decor(Box("FridgeDoor", kiosk, new Vector3(-1.4f, 1.1f, 0.71f), new Vector3(0.7f, 1.6f, 0.04f), PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f)));
            Ph("outdoor_table_chair_set_01", root, new Vector3(16.2f, 0.02f, 4.4f), 20f, 1f, true);
            Ph("outdoor_table_chair_set_01", root, new Vector3(7.8f, 0.02f, 10.6f), 100f, 1f, true);
            foreach (float x in new[] { -2.75f, 2.75f })
            {
                Ph("planter_box_03", root, kiosk.position + new Vector3(x, 0.02f, -1.3f), 0f, 0.95f, true);
                for (int k = 0; k < 3; k++) Flower(root, kiosk.position + new Vector3(x - 0.25f + k * 0.25f, 0.76f, -1.42f + k % 2 * 0.2f));
                Ph("fern_02", root, kiosk.position + new Vector3(x, 0.76f, -1.2f), 40f * x, 0.9f, false, "fern_02_a");
            }
        }

        static void DressBusinesses(Transform root)
        {
            var texts = LoadData().Texts;
            var white = new Color(0.95f, 0.94f, 0.9f);

            // Tankstelle: Dachkante, Zapfinsel, Laden, Preismast
            var gas = GameObject.Find("GasStation").transform;
            var band = PlainMat("GasBand", new Color(0.16f, 0.34f, 0.5f), 0.4f);
            foreach (float s in new[] { -1f, 1f })
            {
                Decor(Box("CanopyBand", gas, new Vector3(0f, 4.2f, s * 3.52f), new Vector3(10.1f, 0.62f, 0.1f), band));
                Decor(Box("CanopyBand", gas, new Vector3(s * 5.02f, 4.2f, 0f), new Vector3(0.1f, 0.62f, 7.1f), band));
                Box("Bollard", gas, new Vector3(s * 1.7f, 0.5f, 0f), new Vector3(0.18f, 1f, 0.18f), PlainMat("BollardYellow", new Color(0.8f, 0.6f, 0.1f), 0.3f));
            }
            SignText(gas, texts.Get("shop.fuel"), new Vector3(0f, 4.2f, 3.6f), 180f, 0.07f, white);
            Decor(Box("PumpIsland", gas, new Vector3(0f, 0.08f, 0f), new Vector3(3f, 0.16f, 0.95f), TexturedMat("Kerb", "Concrete", 2f, new Color(0.85f, 0.84f, 0.82f))));
            var pumpDark = PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f);
            foreach (float s in new[] { -1f, 1f })
            {
                Decor(Box("PumpPanel", gas, new Vector3(0f, 1.4f, s * 0.26f), new Vector3(0.62f, 0.42f, 0.03f), pumpDark));
                Decor(Box("PumpNozzle", gas, new Vector3(0.2f, 0.95f, s * 0.29f), new Vector3(0.1f, 0.3f, 0.1f), Mat("VanBlack", default)));
            }
            Decor(Box("PumpTop", gas, new Vector3(0f, 1.86f, 0f), new Vector3(0.9f, 0.14f, 0.6f), PlainMat("TrimWhite", new Color(0.86f, 0.85f, 0.81f), 0.2f)));
            var store = new GameObject("GasStore").transform;
            store.SetParent(gas, false);
            store.localPosition = new Vector3(0f, 0f, -8f);
            store.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Box("Walls", store, new Vector3(0f, 2f, 3.5f), new Vector3(12f, 4f, 7f), TexturedMat("IndustryPlaster", "Plaster", 3f, new Color(0.72f, 0.76f, 0.78f)));
            Decor(Box("Roof", store, new Vector3(0f, 4.1f, 3.5f), new Vector3(12.4f, 0.3f, 7.4f), TexturedMat("Roof", "ConcreteDark", 4f, new Color(0.7f, 0.7f, 0.72f))));
            ShopFront(store, 0f, 10.5f, 2);
            AddFootprint(gas.position + new Vector3(0f, 0f, -8f), 180f, 12f, 7f);

            // Werkstatt: Schild, Reifen, Fässer
            var shop = GameObject.Find("Workshop").transform;
            Decor(Box("WorkshopSign", shop, new Vector3(0f, 4.55f, 4.1f), new Vector3(9.8f, 0.95f, 0.16f), PlainMat("WorkshopSign", new Color(0.5f, 0.3f, 0.08f), 0.35f)));
            SignText(shop, texts.Get("shop.workshop"), new Vector3(0f, 4.55f, 4.2f), 180f, 0.1f, white);
            foreach (var (x, z, n) in new[] { (-4.1f, 2.9f, 4), (-4.1f, 2.1f, 3), (-3.3f, 2.9f, 2) })
                for (int i = 0; i < n; i++)
                {
                    var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tire.name = "TireStack";
                    Decor(tire);
                    tire.transform.SetParent(shop, false);
                    tire.transform.localPosition = new Vector3(x + Rand(-0.03f, 0.03f), 0.15f + i * 0.21f, z);
                    tire.transform.localScale = new Vector3(0.68f, 0.1f, 0.68f);
                    tire.GetComponent<Renderer>().sharedMaterial = Mat("VanBlack", default);
                }
            Decor(Box("Cabinet", shop, new Vector3(-3.4f, 0.95f, -3.55f), new Vector3(2.2f, 1.9f, 0.5f), PlainMat("CabinetRed", new Color(0.5f, 0.12f, 0.1f), 0.4f)));

            // Halle: Rollläden und Regenrinnen
            var hall = GameObject.Find("Hall").transform;
            foreach (float x in new[] { -4.7f, 4.7f }) Ph("rollershutter_window_01", hall, new Vector3(x, 1.1f, 9.3f), 0f, 1.1f, false, "rollershutter_window_01");
            foreach (float x in new[] { -6.85f, 6.85f }) Decor(Box("DownPipe", hall, new Vector3(x, 2.5f, 9.22f), new Vector3(0.12f, 5f, 0.12f), PlainMat("Trim", new Color(0.62f, 0.6f, 0.56f), 0.2f)));
            Ph("trashbag", hall, new Vector3(-6.2f, 0f, 9.9f), 70f, 1f, false);
            Ph("trashbag", hall, new Vector3(-5.6f, 0f, 10.2f), 200f, 0.9f, false);
            Bin(hall, new Vector3(-5f, 0f, 9.8f));
        }
    }
}
