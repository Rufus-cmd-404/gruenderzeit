using System.Collections.Generic;
using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>
    /// Ziel und Route für Minimap und Karte. Ohne eigene Markierung zeigt sie zum nächsten Auftragsziel.
    /// Koordinaten: x = Osten, y = Norden (Welt-Z).
    /// </summary>
    public sealed class Navigator : MonoBehaviour
    {
        const float RefreshSeconds = 0.25f;
        const float ArrivalMeters = 12f;

        [SerializeField] Transform viewer;

        public static Navigator Instance { get; private set; }

        readonly List<Vector2> route = new List<Vector2>();
        GameSimulation bound;
        float nextRefresh;

        public bool HasTarget { get; private set; }
        /// <summary>Vom Spieler gesetzt statt automatisch vom Auftrag.</summary>
        public bool Manual { get; private set; }
        public Vector2 Target { get; private set; }
        public float Distance { get; private set; }
        public IReadOnlyList<Vector2> Route => route;
        /// <summary>Zählt hoch, wenn sich Ziel oder Aufträge ändern: Markierungen neu bauen.</summary>
        public int Version { get; private set; }

        public Vector2 Position => new Vector2(viewer.position.x, viewer.position.z);
        /// <summary>Blickrichtung in Grad (0 = Norden), im Fahrzeug die Fahrtrichtung.</summary>
        public float Heading => VehicleController.Driven != null ? VehicleController.Driven.transform.eulerAngles.y : viewer.eulerAngles.y;

        GameManager Game => GameManager.Instance;

        void Awake() => Instance = this;

        void Start()
        {
            Game.SimulationReplaced += Bind;
            Bind();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Game != null) Game.SimulationReplaced -= Bind;
            if (bound != null) bound.JobsChanged -= OnJobsChanged;
        }

        void Bind()
        {
            if (bound != null) bound.JobsChanged -= OnJobsChanged;
            bound = Game.Sim;
            bound.JobsChanged += OnJobsChanged;
            ClearTarget();
        }

        void OnJobsChanged()
        {
            Version++;
            if (!Manual) PickJob();
        }

        static Vector2 ToVector(MapPoint p) => new Vector2((float)p.X, (float)p.Z);
        static MapPoint ToPoint(Vector2 v) => new MapPoint(v.x, v.y);

        public static Vector2 PositionOf(LocationDefinition l) => new Vector2((float)l.X, (float)l.Z);

        /// <summary>Fahrstrecke von hier in Metern.</summary>
        public float DistanceTo(Vector2 target) => (float)Game.Data.Roads.Route(ToPoint(Position), ToPoint(target)).Length;

        public void SetTarget(Vector2 target)
        {
            Manual = true;
            Use(target);
        }

        /// <summary>Eigene Markierung löschen; danach gilt wieder das nächste Auftragsziel.</summary>
        public void ClearTarget()
        {
            Manual = false;
            PickJob();
        }

        void PickJob()
        {
            HasTarget = false;
            float best = float.MaxValue;
            Vector2 nearest = default;
            foreach (var job in bound.State.Jobs.Active)
            {
                var p = PositionOf(bound.NextLocation(job));
                float d = DistanceTo(p);
                if (d < best) { best = d; nearest = p; }
            }
            if (best < float.MaxValue) Use(nearest);
            else { route.Clear(); Version++; }
        }

        void Use(Vector2 target)
        {
            Target = target;
            HasTarget = true;
            Version++;
            Refresh();
        }

        void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            var r = Game.Data.Roads.Route(ToPoint(Position), ToPoint(Target));
            route.Clear();
            foreach (var p in r.Points) route.Add(ToVector(p));
            Distance = (float)r.Length;
        }

        void Update()
        {
            if (!HasTarget || Time.unscaledTime < nextRefresh) return;
            Refresh();
            if (Manual && Vector2.Distance(Position, Target) < ArrivalMeters) ClearTarget();
        }
    }
}
