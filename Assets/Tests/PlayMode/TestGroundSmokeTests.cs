using System.Collections;
using Gruenderzeit.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gruenderzeit.Tests
{
    /// <summary>Lädt die echte Testszene und prüft HUD, Blickstrahl und Kauf am Kiosk.</summary>
    public class TestGroundSmokeTests
    {
        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_IsBuilt()
        {
            var doc = Object.FindFirstObjectByType<UIDocument>();
            Assert.IsNotNull(doc.panelSettings, "UIDocument ohne PanelSettings");
            Assert.Greater(doc.rootVisualElement.childCount, 3, "HUD-Elemente fehlen");
            yield break;
        }

        [UnityTest]
        public IEnumerator Kiosk_AimShowsPrompt_AndBuyPutsItemInHand()
        {
            var interactor = Object.FindFirstObjectByType<Interactor>();
            var display = GameObject.Find("Display_sandwich");
            var player = interactor.GetComponentInParent<CharacterController>();
            player.enabled = false;
            player.transform.position = display.transform.position + new Vector3(0f, -1.65f + 0.4f, -1.2f);
            player.enabled = true;
            interactor.transform.LookAt(display.transform.position);
            yield return null;

            StringAssert.Contains("Sandwich", interactor.Prompt);
            long before = GameManager.Instance.Sim.State.Finance.BalanceCents;
            display.GetComponent<ShopItemDisplay>().Interact(interactor);
            Assert.IsNotNull(interactor.Held);
            Assert.AreEqual(before - 450, GameManager.Instance.Sim.State.Finance.BalanceCents);
        }
    }
}
