using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Abhol- und Abgabestelle an einer Adresse. Die Leuchtsäule zeigt, wo gerade etwas zu tun ist.</summary>
    public sealed class JobPoint : MonoBehaviour, IInteractable
    {
        [SerializeField] string locationId;
        [SerializeField] GameObject beacon;

        GameManager Game => GameManager.Instance;
        GameSimulation bound;

        public string LocationId => locationId;

        void Start()
        {
            Game.SimulationReplaced += Bind;
            Bind();
        }

        void OnDestroy()
        {
            if (Game != null) Game.SimulationReplaced -= Bind;
            if (bound != null) bound.JobsChanged -= UpdateBeacon;
        }

        void Bind()
        {
            if (bound != null) bound.JobsChanged -= UpdateBeacon;
            bound = Game.Sim;
            bound.JobsChanged += UpdateBeacon;
            UpdateBeacon();
        }

        void UpdateBeacon() =>
            beacon.SetActive(bound.State.Jobs.Active.Exists(j => bound.NextLocation(j).Id == locationId));

        public string GetPrompt(Interactor i)
        {
            var parcel = JobParcel.HeldBy(i);
            if (parcel != null)
            {
                var job = Game.Sim.ActiveJob(parcel.JobId);
                if (job == null) return null;
                return job.ToId == locationId
                    ? Game.T("prompt.deliver")
                    : Game.T("prompt.wrong_address", Game.Sim.LocationName(job.ToId));
            }
            var pickup = Game.Sim.JobToPickUpAt(locationId);
            return pickup == null
                ? null // Name steht auf dem Schild
                : Game.T("prompt.take_parcel", pickup.AtPickup, Game.Sim.LocationName(pickup.ToId));
        }

        public void Interact(Interactor i)
        {
            var parcel = JobParcel.HeldBy(i);
            if (parcel != null)
            {
                var delivered = Game.Sim.DeliverParcel(parcel.JobId, locationId);
                if (delivered.Success) i.RemoveHeld();
                Game.Show(delivered);
                return;
            }
            if (i.Held != null) { Game.Show(Game.T("msg.hands_full")); return; }
            var job = Game.Sim.JobToPickUpAt(locationId);
            if (job == null) { Game.Show(Game.T("msg.nothing_to_pick_up")); return; }
            var taken = Game.Sim.TakeParcel(job.Id);
            if (taken.Success) i.TryHold(JobParcel.Spawn(job.Id));
            Game.Show(taken);
        }
    }
}
