using NavalMOBA.Client.Controllers;
using NavalMOBA.Client.Loadout;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace NavalMOBA.Client.UI
{
    public sealed class PlayerHealthDisplay : MonoBehaviour
    {
        [SerializeField] private ShipSpawner shipSpawner;
        [SerializeField, Min(0f)] private float debugDamagePoints = 1000f;

        private ShipEntity playerShip;
        private PanelRenderer panelRenderer;
        private PanelRenderer.VersionedUIReloadCallback reloadCallback;
        private VisualElement healthBar;
        private Label healthLabel;

        private void OnEnable() {
            panelRenderer = GetComponent<PanelRenderer>();

            if (panelRenderer == null) {
                Debug.LogError("PlayerHealthDisplay requires a PanelRenderer on the same GameObject.", this);
                enabled = false;

                return;
            }

            reloadCallback = OnUIReloaded;
            panelRenderer.RegisterUIReloadCallback(reloadCallback);
        }

        private void OnDisable() {
            if (panelRenderer != null && reloadCallback != null) {
                panelRenderer.UnregisterUIReloadCallback(reloadCallback);
            }
        }

        private void OnUIReloaded(PanelRenderer renderer, VisualElement root, int version) {
            healthBar = root.Q<VisualElement>("HealthBar");
            healthLabel = root.Q<Label>("lblHealth");
            RefreshDisplay();
        }

        private void Update() {
            if (Keyboard.current != null && Keyboard.current.backslashKey.wasPressedThisFrame && playerShip != null) {
                playerShip.ApplyDamage(debugDamagePoints);
            }

            if (playerShip == null && shipSpawner != null && shipSpawner.HasShipSpawned()) {
                playerShip = shipSpawner.SpawnedShip.GetComponent<ShipEntity>();
            }

            if (playerShip == null) {
                return;
            }

            RefreshDisplay();
        }

        private void RefreshDisplay() {
            if (playerShip == null) {
                return;
            }

            float fraction = playerShip.HealthFraction;

            if (healthBar != null) {
                healthBar.style.width = Length.Percent(fraction * 100f);
            }

            if (healthLabel != null) {
                healthLabel.text = $"{playerShip.CurrentDamagePoints:0} / {playerShip.MaxDamagePoints:0}";
            }
        }
    }
}