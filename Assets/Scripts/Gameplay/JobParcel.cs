using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Paket eines Auftrags in der Hand oder lose in der Welt. Verschwindet, wenn der Auftrag endet.</summary>
    [RequireComponent(typeof(Pickup))]
    public sealed class JobParcel : MonoBehaviour
    {
        public string JobId { get; private set; }

        GameManager Game => GameManager.Instance;

        public static Pickup Spawn(string jobId)
        {
            var go = Instantiate(GameManager.Instance.ParcelTemplate);
            go.name = "Paket_" + jobId;
            go.GetComponent<JobParcel>().JobId = jobId;
            go.SetActive(true);
            return go.GetComponent<Pickup>();
        }

        /// <summary>Das Auftragspaket in der Hand des Spielers, sonst null.</summary>
        public static JobParcel HeldBy(Interactor i) => i.Held == null ? null : i.Held.GetComponent<JobParcel>();

        void Start() => Game.SimulationReplaced += Remove;

        void OnDestroy()
        {
            if (Game != null) Game.SimulationReplaced -= Remove;
        }

        void Update()
        {
            if (Game.Sim.ActiveJob(JobId) == null) Remove();
        }

        void Remove() => Destroy(gameObject);
    }
}
