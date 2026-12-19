using Gruenderzeit.Simulation;
using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Wird bearbeitet, solange E gehalten wird.</summary>
    public interface IWorkable : IInteractable
    {
        void Work(Interactor interactor, float seconds);
    }

    /// <summary>Eine Stelle zum Putzen oder Renovieren. Zeigt nur den Fortschritt aus der Simulation.</summary>
    public sealed class WorkSpot : MonoBehaviour, IWorkable
    {
        /// <summary>Vanish: schrumpft und verschwindet. Recolor: färbt sich um. Light: Lampe geht an.</summary>
        public enum Effect { Vanish, Recolor, Light }

        [SerializeField] string propertyId;
        [SerializeField] string kind;
        [SerializeField] int index;
        [SerializeField] Effect effect;
        [SerializeField] Color doneColor = Color.white;
        [SerializeField] Light lamp;

        GameManager Game => GameManager.Instance;
        GameSimulation bound;
        Renderer rend;
        Color startColor;
        Vector3 startScale;
        float shown = -1f;
        static float nextSound;

        public string Kind => kind;
        public int Index => index;

#if UNITY_EDITOR
        public void EditorSetup(string property, string workKind, int i, Effect e, Color done, Light l)
        {
            propertyId = property; kind = workKind; index = i; effect = e; doneColor = done; lamp = l;
        }
#endif

        void Start()
        {
            rend = GetComponent<Renderer>();
            startColor = rend.sharedMaterial.color;
            startScale = transform.localScale;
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
            float t = (float)bound.SpotProgress(propertyId, kind, index);
            if (t == shown) return;
            shown = t;
            switch (effect)
            {
                case Effect.Vanish:
                    gameObject.SetActive(t < 1f);
                    transform.localScale = startScale * (1f - 0.6f * t);
                    break;
                case Effect.Recolor:
                    rend.material.color = Color.Lerp(startColor, doneColor, t);
                    break;
                case Effect.Light:
                    rend.material.color = t < 1f ? startColor : doneColor;
                    lamp.enabled = t >= 1f;
                    break;
            }
        }

        static string ToolOf(Interactor i) => i.Held == null ? null : i.Held.ToolId;

        public string GetPrompt(Interactor i)
        {
            var check = Game.Sim.CanWork(propertyId, kind, index, ToolOf(i));
            if (check.MessageKey == "msg.spot_done") return null;
            string text = Game.Sim.Text(check);
            if (!check.Success) return text;
            double progress = Game.Sim.SpotProgress(propertyId, kind, index);
            if (progress > 0) return text + "  " + Mathf.FloorToInt((float)progress * 100f) + " %";
            long cost = Game.Data.Properties.Find(propertyId).FindWork(kind).MaterialCents;
            return cost > 0 ? text + "  " + Game.T("prompt.material", Format.Money(cost), Game.T("currency")) : text;
        }

        public void Interact(Interactor i)
        {
            var check = Game.Sim.CanWork(propertyId, kind, index, ToolOf(i));
            if (!check.Success && check.MessageKey != "msg.spot_done") Game.Show(check);
        }

        public void Work(Interactor i, float seconds)
        {
            if (!Game.Sim.Work(propertyId, kind, index, ToolOf(i), seconds).Success || Time.unscaledTime < nextSound) return;
            nextSound = Time.unscaledTime + 0.4f;
            GameAudio.Play("work");
        }
    }
}
