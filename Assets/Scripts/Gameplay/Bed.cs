using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Bett im Haus der Mutter: Schlafen = Zeitsprung bis zum Morgen.</summary>
    public sealed class Bed : MonoBehaviour, IInteractable
    {
        public string GetPrompt(Interactor i) => GameManager.Instance.T("prompt.sleep");
        public void Interact(Interactor i) => GameManager.Instance.Show(GameManager.Instance.Sim.Sleep());
    }
}
