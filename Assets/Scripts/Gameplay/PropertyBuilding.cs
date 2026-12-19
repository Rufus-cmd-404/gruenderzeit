using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Kaufbares Gebäude: Tor und Verkaufsschild bis zum Kauf, Belohnung nach der Renovierung.</summary>
    public sealed class PropertyBuilding : MonoBehaviour
    {
        [SerializeField] string propertyId;
        [SerializeField] GameObject gate;
        [SerializeField] GameObject saleSign;
        /// <summary>Erscheint, wenn alles renoviert ist (Feldbett).</summary>
        [SerializeField] GameObject finishedOnly;

        GameSimulation bound;
        GameManager Game => GameManager.Instance;

        void Start()
        {
            Game.SimulationReplaced += Bind;
            Bind();
        }

        void OnDestroy()
        {
            if (Game != null) Game.SimulationReplaced -= Bind;
            if (bound != null) bound.PropertiesChanged -= Refresh;
        }

        void Bind()
        {
            if (bound != null) bound.PropertiesChanged -= Refresh;
            bound = Game.Sim;
            bound.PropertiesChanged += Refresh;
            Refresh();
        }

        void Refresh()
        {
            bool owned = bound.Property(propertyId).Owned;
            gate.SetActive(!owned);
            saleSign.SetActive(!owned);
            finishedOnly.SetActive(owned && bound.IsPropertyFinished(propertyId));
        }
    }
}
