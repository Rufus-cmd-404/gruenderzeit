using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Zeigt beim Benutzen nur einen Text an (Platzhalter, z. B. Transporter in M0).</summary>
    public sealed class InfoInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] string promptText = "[E] Ansehen";
        [SerializeField] string messageKey;

        public string GetPrompt(Interactor i) => promptText;
        public void Interact(Interactor i) => GameManager.Instance.Show(GameManager.Instance.T(messageKey));
    }
}
