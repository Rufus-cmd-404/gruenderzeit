using System;
using System.Collections.Generic;
using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Handy (Tab): Auftrags-App mit Angeboten und laufenden Aufträgen.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PhoneController : MonoBehaviour
    {
        [SerializeField] StyleSheet styleSheet;

        VisualElement phone;
        Label clockLabel, reputationLabel;
        ScrollView list;
        bool dirty = true;
        GameSimulation bound;
        /// <summary>Texte, die sich jede Spielminute ändern, ohne dass die Liste neu gebaut wird.</summary>
        readonly List<(Label label, Func<string> text)> liveLabels = new List<(Label, Func<string>)>();

        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.StretchToParentSize();
            root.styleSheets.Add(styleSheet);
            root.pickingMode = PickingMode.Ignore;

            phone = Add(root, new VisualElement(), "phone");
            var bar = Add(phone, new VisualElement(), "phone-bar");
            clockLabel = Add(bar, new Label(), "label-small");
            reputationLabel = Add(bar, new Label(), "label-small");
            Add(phone, new Label(Game.T("phone.title")), "phone-title");
            list = Add(phone, new ScrollView(), "phone-list");

            Game.PhoneChanged += OnPhoneChanged;
            Game.SimulationReplaced += Bind;
            Bind();
            OnPhoneChanged(Game.PhoneOpen);
        }

        void OnDestroy()
        {
            if (bound != null) bound.JobsChanged -= MarkDirty;
            if (Game == null) return;
            Game.PhoneChanged -= OnPhoneChanged;
            Game.SimulationReplaced -= Bind;
        }

        void Bind()
        {
            if (bound != null) bound.JobsChanged -= MarkDirty;
            bound = Game.Sim;
            bound.JobsChanged += MarkDirty;
            MarkDirty();
        }

        void MarkDirty() => dirty = true;

        void OnPhoneChanged(bool open) => phone.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

        void Update()
        {
            if (!Game.PhoneOpen) return;
            if (dirty) Rebuild();
            clockLabel.text = Format.TimeOfDay(Game.Sim.State.Clock.MinuteOfDay);
            foreach (var (label, text) in liveLabels) label.text = text();
        }

        void Rebuild()
        {
            dirty = false;
            liveLabels.Clear();
            list.Clear();
            var sim = Game.Sim;
            reputationLabel.text = Game.T("phone.reputation", Math.Round(sim.State.Reputation.Customers));

            Add(list, new Label(Game.T("phone.active")), "phone-section");
            if (sim.State.Jobs.Active.Count == 0) Add(list, new Label(Game.T("phone.none_active")), "label-small");
            foreach (var job in sim.State.Jobs.Active)
            {
                var card = Card(job);
                var remaining = Add(card, new Label(), "label-small");
                liveLabels.Add((remaining, () => RemainingText(job)));
                string penalty = Format.Money(sim.Definition(job).PenaltyCents);
                Add(card, new Button(() => Game.Show(Game.Sim.CancelJob(job.Id))) { text = Game.T("phone.cancel", penalty, Game.T("currency")) }, "phone-cancel");
            }

            Add(list, new Label(Game.T("phone.offers")), "phone-section");
            if (sim.State.Jobs.Offers.Count == 0) Add(list, new Label(Game.T("phone.none_offers")), "label-small");
            foreach (var job in sim.State.Jobs.Offers)
            {
                var card = Card(job);
                Add(card, new Label(Game.T("phone.duration", Format.TimeOfDay(job.DurationMinutes))), "label-small");
                Add(card, new Button(() => Game.Show(Game.Sim.AcceptJob(job.Id))) { text = Game.T("phone.accept") });
            }
        }

        VisualElement Card(JobState job)
        {
            var sim = Game.Sim;
            var card = Add(list, new VisualElement(), "phone-card");
            Add(card, new Label(sim.JobTitle(job)), "label");
            Add(card, new Label(Game.T("phone.route", sim.LocationName(job.FromId), sim.LocationName(job.ToId))), "label-small");
            Add(card, new Label(Game.T("phone.details", job.ItemCount, Math.Round(sim.DistanceKm(job.FromId, job.ToId) * 1000),
                Format.Money(job.PayCents), Game.T("currency"))), "label-small");
            return card;
        }

        /// <summary>Restzeit als "noch 01:20" oder "zu spät!".</summary>
        public static string RemainingText(JobState job)
        {
            var game = GameManager.Instance;
            return game.Sim.IsLate(job)
                ? game.T("phone.late")
                : game.T("phone.remaining", Format.TimeOfDay(job.DueAt - game.Sim.Now));
        }

        static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) child.AddToClassList(c);
            parent.Add(child);
            return child;
        }
    }
}
