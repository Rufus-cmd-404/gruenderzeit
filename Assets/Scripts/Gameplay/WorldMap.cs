using System;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Was die Karte außer Straßen zeigt: Grundrisse, Grünflächen und feste Orte. Befüllt von ProjectSetup.</summary>
    public sealed class WorldMap : MonoBehaviour
    {
        /// <summary>Gedrehtes Rechteck: Mitte, halbe Maße, Drehung in Grad (wie Welt-Y).</summary>
        [Serializable]
        public struct Area
        {
            public Vector2 center, half;
            public float yaw;

            public Vector2 Corner(int i)
            {
                float x = i == 0 || i == 3 ? -half.x : half.x, y = i < 2 ? half.y : -half.y;
                float a = yaw * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
                return center + new Vector2(x * c + y * s, -x * s + y * c);
            }
        }

        [Serializable]
        public struct Place
        {
            public string icon, textKey;
            public Vector2 position;
        }

        [SerializeField] Area[] buildings = new Area[0];
        [SerializeField] Area[] parks = new Area[0];
        [SerializeField] Area[] fields = new Area[0];
        [SerializeField] Place[] places = new Place[0];
        [SerializeField] Rect bounds;

        public static WorldMap Instance { get; private set; }

        public Area[] Buildings => buildings;
        public Area[] Parks => parks;
        public Area[] Fields => fields;
        public Place[] Places => places;
        /// <summary>Ausschnitt für die große Karte.</summary>
        public Rect Bounds => bounds;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

#if UNITY_EDITOR
        public void EditorSetup(Area[] houses, Area[] green, Area[] farmland, Place[] fixedPlaces, Rect view)
        {
            buildings = houses; parks = green; fields = farmland; places = fixedPlaces; bounds = view;
        }
#endif
    }
}
