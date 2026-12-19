using System.Collections.Generic;
using System.Linq;
using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.EditorTools
{
    /// <summary>Stadt aus roads.json: Straßen, Laternen, Bebauung je Zone, Wald am Rand. Dazu die Grundrisse für die Karte.</summary>
    public static partial class ProjectSetup
    {
        const float RoadWidth = 7f, WalkWidth = 2.5f, RoadY = 0.032f, WalkY = 0.02f;
        /// <summary>Abstand der Hausfront zur Straßenmitte.</summary>
        const float FrontDistance = 10.2f;
        static readonly Rect MapBounds = new Rect(-425f, -255f, 840f, 545f);

        static readonly Dictionary<RoadZone, int[]> ZoneBuildings = new Dictionary<RoadZone, int[]>
        {
            [RoadZone.Suburb] = new[] { 6, 8, 12, 6, 8, 14 },
            [RoadZone.Town] = new[] { 5, 14, 12, 11, 5, 14, 10 },
            [RoadZone.Center] = new[] { 11, 4, 7, 5, 3, 14 },
        };

        static List<WorldMap.Area> taken, footprints;
        static System.Random mapRandom;

        static float Rand(float min, float max) => Mathf.Lerp(min, max, (float)mapRandom.NextDouble());
        static Vector2 Dir(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        static float Yaw(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
        static WorldMap.Area AreaOf(float x0, float x1, float z0, float z1) =>
            new WorldMap.Area { center = new Vector2((x0 + x1) / 2f, (z0 + z1) / 2f), half = new Vector2((x1 - x0) / 2f, (z1 - z0) / 2f) };

        /// <summary>Trennachsen-Test zweier gedrehter Rechtecke.</summary>
        static bool Overlap(WorldMap.Area a, WorldMap.Area b)
        {
            foreach (float yaw in new[] { a.yaw, a.yaw + 90f, b.yaw, b.yaw + 90f })
            {
                Vector2 axis = Dir(yaw);
                float Reach(WorldMap.Area r) => Mathf.Abs(Vector2.Dot(Dir(r.yaw), axis)) * r.half.y + Mathf.Abs(Vector2.Dot(Dir(r.yaw + 90f), axis)) * r.half.x;
                if (Mathf.Abs(Vector2.Dot(b.center - a.center, axis)) > Reach(a) + Reach(b)) return false;
            }
            return true;
        }

        static bool Free(WorldMap.Area a) => !taken.Any(t => Overlap(a, t));

        /// <summary>Feste Flächen reservieren und Straßen bauen. Muss vor allen anderen Gebäuden laufen.</summary>
        static void BuildRoads(Transform root)
        {
            var data = LoadData();
            var roads = data.Roads;
            mapRandom = new System.Random(7);
            taken = new List<WorldMap.Area>
            {
                AreaOf(-34f, 20f, -6f, 92f),    // Park mit Haus der Mutter und Kiosk
                AreaOf(-44f, 44f, -56f, -16f),  // Halle, Tankstelle, Werkstatt
                AreaOf(-405f, -255f, 40f, 270f) // offene Wiese, auch Teststrecke
            };
            footprints = new List<WorldMap.Area>();
            foreach (var l in data.Locations.Locations)
            {
                Vector2 into = Dir((float)l.Yaw);
                taken.Add(new WorldMap.Area { center = new Vector2((float)l.X, (float)l.Z) + into * 11.5f, half = new Vector2(9.5f, 14.5f), yaw = (float)l.Yaw });
            }

            var asphalt = new GroundMesh();
            var walk = new GroundMesh();
            var kerb = new GroundMesh();
            var paint = new GroundMesh();
            Vector2 Node(int i) => new Vector2((float)roads.Nodes[i].X, (float)roads.Nodes[i].Z);

            foreach (var s in roads.Segments)
            {
                Vector2 a = Node(s.A), b = Node(s.B), dir = (b - a).normalized;
                float length = Vector2.Distance(a, b);
                bool town = s.Edge.Zone != RoadZone.None;
                taken.Add(new WorldMap.Area { center = (a + b) / 2f, half = new Vector2(RoadWidth / 2f + (town ? WalkWidth : 1f), length / 2f + 5f), yaw = Yaw(dir) });

                asphalt.Strip(a, b, RoadWidth, RoadY);
                for (float d = 9f; d + 3f < length - 8f; d += 6f) paint.Strip(a + dir * d, a + dir * (d + 3f), 0.14f, RoadY + 0.005f);
                if (!town)
                {
                    foreach (float side in new[] { -1f, 1f }) paint.Strip(a, b, 0.12f, RoadY + 0.005f, side * (RoadWidth / 2f - 0.25f));
                    continue;
                }
                walk.Strip(a, b, RoadWidth + 2f * WalkWidth, WalkY);
                float trimA = roads.Degree(s.A) > 2 ? 6f : 4f, trimB = roads.Degree(s.B) > 2 ? 6f : 4f;
                foreach (float side in new[] { -1f, 1f })
                    kerb.Kerb(a + dir * trimA, b - dir * trimB, 0.16f, 0.06f, side * (RoadWidth / 2f + 0.05f));
                // Zebrastreifen an Kreuzungen
                foreach (var (end, inward, node) in new[] { (a, dir, s.A), (b, -dir, s.B) })
                {
                    if (roads.Degree(node) < 3) continue;
                    for (int i = -3; i <= 3; i++) paint.Strip(end + inward * 5.6f, end + inward * 8.2f, 0.5f, RoadY + 0.006f, i * 0.95f);
                }
            }
            for (int i = 0; i < roads.Nodes.Count; i++)
            {
                bool town = roads.Segments.Any(s => (s.A == i || s.B == i) && s.Edge.Zone != RoadZone.None);
                asphalt.Disc(Node(i), roads.Degree(i) > 2 ? 5f : RoadWidth / 2f, RoadY);
                if (town) walk.Disc(Node(i), RoadWidth / 2f + WalkWidth, WalkY);
            }
            walk.Build("Sidewalks", root, Mat("Pavement", default), true);
            asphalt.Build("Roads", root, Mat("Asphalt", default), true);
            kerb.Build("Kerbs", root, TexturedMat("Kerb", "Concrete", 2f, new Color(0.85f, 0.84f, 0.82f)), false);
            paint.Build("RoadMarkings", root, PlainMat("RoadPaint", new Color(0.82f, 0.82f, 0.78f), 0.2f), false);

            // Unsichtbarer Rand
            foreach (var (pos, size) in new[] {
                (new Vector3(0f, 10f, 400f), new Vector3(1060f, 20f, 2f)), (new Vector3(0f, 10f, -380f), new Vector3(1060f, 20f, 2f)),
                (new Vector3(530f, 10f, 10f), new Vector3(2f, 20f, 800f)), (new Vector3(-530f, 10f, 10f), new Vector3(2f, 20f, 800f)) })
            {
                var wall = new GameObject("WorldEdge").AddComponent<BoxCollider>();
                wall.transform.SetParent(root, false);
                wall.transform.localPosition = pos;
                wall.size = size;
            }
        }

        /// <summary>Straßenlaternen auf der linken Seite, Ausleger zur Straße.</summary>
        static void BuildLamps(Transform root)
        {
            var roads = LoadData().Roads;
            foreach (var s in roads.Segments.Where(s => s.Edge.Zone != RoadZone.None))
            {
                Vector2 a = new Vector2((float)roads.Nodes[s.A].X, (float)roads.Nodes[s.A].Z), b = new Vector2((float)roads.Nodes[s.B].X, (float)roads.Nodes[s.B].Z);
                Vector2 dir = (b - a).normalized, left = new Vector2(-dir.y, dir.x);
                float length = Vector2.Distance(a, b);
                int count = Mathf.Max(1, Mathf.CeilToInt((length - 20f) / 38f));
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = a + dir * (10f + (length - 20f) * (i + 0.5f) / count) + left * (RoadWidth / 2f + 0.4f);
                    var pos = new Vector3(p.x, 0f, p.y);
                    var lamp = Model("Street_Light_A_05", "StreetLights", root, pos, 0f, 2f);
                    var arm = RendererBounds(lamp).center - lamp.transform.position;
                    lamp.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(new Vector3(arm.x, 0f, arm.z), new Vector3(-left.x, 0f, -left.y), Vector3.up), 0f) * lamp.transform.rotation;
                    ReplaceColliders(lamp, false);
                    Post("LampPost", root, pos + Vector3.up * 1.5f, 0.12f, 3f);
                }
            }
        }

        // ---------- Bebauung ----------

        static readonly Dictionary<int, Vector2> buildingSizes = new Dictionary<int, Vector2>();

        static Vector2 BuildingSize(int number)
        {
            if (buildingSizes.TryGetValue(number, out var size)) return size;
            var go = Model("Building " + number, "BuildingKit", null, Vector3.zero, 180f);
            var b = RendererBounds(go);
            Object.DestroyImmediate(go);
            return buildingSizes[number] = new Vector2(b.size.x, b.size.z);
        }

        /// <summary>Haus mit der Mitte seiner Front bei front. yaw: Richtung von der Straße ins Haus.</summary>
        static void PlaceHouse(int number, Transform parent, Vector3 front, float yaw, (string name, string tex, float tile, Color tint) wall)
        {
            var holder = new GameObject("House_" + number).transform;
            KitBuilding(number, holder, 0f, 0f, 1f, wall);
            holder.SetParent(parent, true);
            holder.SetPositionAndRotation(front, Quaternion.Euler(0f, yaw, 0f));
            var size = BuildingSize(number);
            AddFootprint(front, yaw, size.x, size.y);
        }

        static void AddFootprint(Vector3 front, float yaw, float width, float depth) => footprints.Add(new WorldMap.Area
        {
            center = new Vector2(front.x, front.z) + Dir(yaw) * depth / 2f, half = new Vector2(width, depth) / 2f, yaw = yaw,
        });

        /// <summary>Lücken entlang der Straßen mit Häusern und Gewerbe füllen, Bäume in die Zwischenräume.</summary>
        static void FillCity(Transform root)
        {
            var roads = LoadData().Roads;
            int houses = 0, halls = 0;
            foreach (var s in roads.Segments.Where(s => s.Edge.Zone != RoadZone.None))
            {
                Vector2 a = new Vector2((float)roads.Nodes[s.A].X, (float)roads.Nodes[s.A].Z), b = new Vector2((float)roads.Nodes[s.B].X, (float)roads.Nodes[s.B].Z);
                Vector2 dir = (b - a).normalized;
                float length = Vector2.Distance(a, b);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 into = new Vector2(-dir.y, dir.x) * side;
                    float yaw = Yaw(into);
                    for (float d = 10f; d < length - 10f;)
                    {
                        bool industry = s.Edge.Zone == RoadZone.Industry;
                        int number = industry ? 0 : ZoneBuildings[s.Edge.Zone][mapRandom.Next(ZoneBuildings[s.Edge.Zone].Length)];
                        Vector2 size = industry ? new Vector2(Rand(20f, 34f), Rand(16f, 24f)) : BuildingSize(number);
                        float gap = s.Edge.Zone == RoadZone.Suburb ? 7f : industry ? 9f : 2.5f;
                        Vector2 at = a + dir * (d + size.x / 2f);
                        float front = FrontDistance + (industry ? 5f : s.Edge.Zone == RoadZone.Suburb ? 2f : 0f);
                        var lot = new WorldMap.Area { center = at + into * (front + size.y / 2f), half = size / 2f + new Vector2(gap / 2f, 0.5f), yaw = yaw };
                        if (d + size.x > length - 4f || !Free(lot)) { d += 4f; continue; }
                        taken.Add(lot);
                        var pos = new Vector3(at.x + into.x * front, 0f, at.y + into.y * front);
                        if (industry) Warehouse(root, pos, yaw, size.x, size.y, halls++);
                        else
                        {
                            PlaceHouse(number, root, pos, yaw, Walls[mapRandom.Next(Walls.Length)]);
                            houses++;
                        }
                        Paved(root, at, into, yaw, s.Edge.Zone == RoadZone.Suburb ? 2.4f : size.x, front);
                        if (s.Edge.Zone == RoadZone.Suburb) TreeAt(root, at + dir * (size.x / 2f + gap / 2f) + into * (front + Rand(0f, 6f)), 1f, true);
                        d += size.x + gap;
                    }
                }
            }
            Debug.Log($"[Gruenderzeit] Testszene: {houses} Häuser, {halls} Gewerbehallen, {roads.Segments.Count} Straßenstücke");
        }

        /// <summary>Pflaster zwischen Gehweg und Haus.</summary>
        static void Paved(Transform root, Vector2 at, Vector2 into, float yaw, float width, float front)
        {
            float from = RoadWidth / 2f + WalkWidth - 0.1f;
            Vector2 c = at + into * ((from + front) / 2f);
            Box("Forecourt", root, new Vector3(c.x, 0.01f, c.y), new Vector3(width, 0.02f, front - from), Mat("Pavement", default)).transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Gewerbehalle mit Toren, Fensterband und Hof. front = Mitte der Vorderseite.</summary>
        static void Warehouse(Transform parent, Vector3 front, float yaw, float w, float d, int number)
        {
            var root = new GameObject("Warehouse").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(front, Quaternion.Euler(0f, yaw, 0f));
            float h = 6f + number % 3 * 1.2f;
            var wall = (number % 3) switch
            {
                0 => TexturedMat("IndustryBlock", "Block", 2f, new Color(0.86f, 0.86f, 0.84f)),
                1 => TexturedMat("IndustryBrick", "Brick", 1.8f, new Color(0.8f, 0.7f, 0.66f)),
                _ => TexturedMat("IndustryPlaster", "Plaster", 3f, new Color(0.72f, 0.76f, 0.78f)),
            };
            Box("Walls", root, new Vector3(0f, h / 2f, d / 2f), new Vector3(w, h, d), wall);
            Decor(Box("Plinth", root, new Vector3(0f, 0.3f, d / 2f), new Vector3(w + 0.12f, 0.6f, d + 0.12f), TexturedMat("Stone", "Concrete", 3f, new Color(0.78f, 0.75f, 0.7f))));
            Decor(Box("Roof", root, new Vector3(0f, h + 0.15f, d / 2f), new Vector3(w + 0.5f, 0.5f, d + 0.5f), TexturedMat("Roof", "ConcreteDark", 4f, new Color(0.7f, 0.7f, 0.72f))));
            var glass = PlainMat("Window", new Color(0.09f, 0.12f, 0.15f), 0.78f);
            Decor(Box("Windows", root, new Vector3(0f, h - 1.1f, -0.02f), new Vector3(w * 0.86f, 0.9f, 0.08f), glass));
            foreach (float x in new[] { -w / 2f, w / 2f }) Decor(Box("Windows", root, new Vector3(x, h - 1.1f, d / 2f), new Vector3(0.08f, 0.9f, d * 0.8f), glass));
            Color[] colors = { new Color(0.2f, 0.34f, 0.5f), new Color(0.5f, 0.2f, 0.16f), new Color(0.25f, 0.4f, 0.3f), new Color(0.62f, 0.5f, 0.2f) };
            var gate = PlainMat("IndustryGate" + number % colors.Length, colors[number % colors.Length], 0.35f);
            var trim = PlainMat("Trim", new Color(0.62f, 0.6f, 0.56f), 0.2f);
            int gates = w > 27f ? 3 : 2;
            for (int i = 0; i < gates; i++)
            {
                float x = (i - (gates - 1) / 2f) * 6.4f - 2f;
                Decor(Box("GateFrame", root, new Vector3(x, 1.95f, -0.03f), new Vector3(4.4f, 3.9f, 0.1f), trim));
                Decor(Box("Gate", root, new Vector3(x, 1.8f, -0.06f), new Vector3(4f, 3.6f, 0.12f), gate));
                for (int k = 1; k < 5; k++) Decor(Box("GateLine", root, new Vector3(x, k * 0.72f, -0.125f), new Vector3(4f, 0.04f, 0.02f), trim));
            }
            Decor(Box("Door", root, new Vector3(w / 2f - 1.6f, 1.05f, -0.05f), new Vector3(1f, 2.1f, 0.12f), gate));
            AddFootprint(front, yaw, w, d);

            // Hof: Container, Tanks oder Silos neben der Halle
            string[] containers = { "Container_01_Blue_Yellow", "Container_01_Green", "Container_01_White", "Container_01_Yellow", "Container_01_Red", "Container_01_Gray" };
            var side = front + root.right * (w / 2f + 2.2f);
            switch (number % 4)
            {
                case 0:
                case 1:
                    var go = YardProp(parent, containers[number % containers.Length], side + root.forward * 6f, yaw + Rand(-4f, 4f), 0.5f);
                    if (number % 2 == 0 && go != null) YardProp(parent, containers[(number + 2) % containers.Length], side + root.forward * 6f + Vector3.up * 2.55f, yaw + Rand(-3f, 3f), 0.5f);
                    break;
                case 2: YardProp(parent, "Silo_Small_1", side + root.forward * 8f, yaw, 0.6f); break;
                case 3: YardProp(parent, "Container_Small_Cylinder", side + root.forward * 2f, yaw, 0.6f); break;
            }
        }

        static GameObject YardProp(Transform root, string name, Vector3 pos, float yaw, float scale)
        {
            var go = Model(name, "IndustrialZone", root, Vector3.zero, 0f, scale);
            var b = RendererBounds(go);
            ReplaceColliders(go, true);
            go.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            var holder = new GameObject(name).transform;
            go.transform.SetParent(holder, true);
            holder.SetParent(root, true);
            holder.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return holder.gameObject;
        }

        // ---------- Grün ----------

        // Keine Kastanien: ihrem Paket fehlt die Blatt-Textur, sie wären weiß
        static readonly (string pack, string name)[] TreeKinds =
            { ("Ash", "Ash 4"), ("Ash", "Ash 8"), ("Birch", "Birch 2"), ("Ash", "Ash 5"), ("Birch", "Birch 3"), ("Ash", "Ash 4"), ("Spruce", "Spruce 4"), ("Spruce", "Spruce 7") };

        static bool TreeAt(Transform root, Vector2 p, float scale, bool town)
        {
            var spot = new WorldMap.Area { center = p, half = Vector2.one * (town ? 0.8f : 2f) };
            if (!Free(spot)) return false;
            int kind = mapRandom.Next(town ? TreeKinds.Length - 2 : TreeKinds.Length);
            var pos = new Vector3(p.x, 0f, p.y);
            var tree = Model(TreeKinds[kind].name, "Trees/Prefabs/URP", root, pos, Rand(0f, 360f), scale * Rand(1f, 1.35f));
            ReplaceColliders(tree, false);
            Post("Trunk", root, pos + Vector3.up * 1.2f, 0.25f, 2.6f);
            return true;
        }

        /// <summary>Wald rund um die Stadt und lockere Bäume an den Landstraßen.</summary>
        static void BuildForest(Transform root)
        {
            var roads = LoadData().Roads;
            int planted = 0;
            for (int i = 0; i < 1500 && planted < 260; i++)
            {
                var p = new Vector2(Rand(-470f, 470f), Rand(-320f, 345f));
                roads.Snap(new MapPoint(p.x, p.y), out int segment);
                var near = roads.Snap(new MapPoint(p.x, p.y), out _);
                float distance = (float)near.DistanceTo(new MapPoint(p.x, p.y));
                bool outside = roads.Segments[segment].Edge.Zone == RoadZone.None || distance > 60f;
                if (!outside || distance < 8f || distance > 95f) continue;
                if (!TreeAt(root, p, 1.3f, false)) continue;
                taken.Add(new WorldMap.Area { center = p, half = Vector2.one * 2.5f });
                planted++;
            }
        }

        static void BuildWorldMap()
        {
            WorldMap.Place At(string icon, string key, string objectName)
            {
                var p = GameObject.Find(objectName).transform.position;
                return new WorldMap.Place { icon = icon, textKey = key, position = new Vector2(p.x, p.z) };
            }
            var hall = AreaOf(-7f, 7f, -42f, -24f);
            footprints.AddRange(new[] { hall, AreaOf(-19f, -11f, 9f, 15f), AreaOf(10f, 14f, 8.5f, 11.5f), AreaOf(25f, 35f, -23.5f, -16.5f), AreaOf(-35f, -25f, -24f, -16f) });
            new GameObject("WorldMap").AddComponent<WorldMap>().EditorSetup(footprints.ToArray(), new[] { AreaOf(-34f, 20f, -6f, 92f) }, new[]
            {
                At("moon", "place.home", "MotherHouse"), At("food", "shop.kiosk", "Kiosk"), At("fuel", "shop.fuel", "GasStation"),
                At("wrench", "shop.workshop", "Workshop"), At("property", "property.hall_first", "Hall"),
            }, MapBounds);
        }
    }
}
