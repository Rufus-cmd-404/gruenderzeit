using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    public interface IInteractable
    {
        /// <summary>Text für den Hinweis unter dem Fadenkreuz, null = nichts anzeigen.</summary>
        string GetPrompt(Interactor interactor);
        void Interact(Interactor interactor);
    }
}
