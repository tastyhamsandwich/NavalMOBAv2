using NavalMOBA.Client.Controllers;
using NavalMOBA.Client.Loadout;
using TMPro;
using UnityEngine;

namespace NavalMOBA.Client.UI
{
    public sealed class SpeedDialDisplay : MonoBehaviour
    {
        [Header("Source")] [SerializeField] private ShipSpawner shipSpawner;

        [Header("Dial")] [SerializeField] private RectTransform throttleNeedle;
        [SerializeField] private RectTransform speedDialNeedle;
        [SerializeField] private TMP_Text speedText;
        [SerializeField, Min(0f)] private float needleSmoothTime = 0.05f;

        private ShipEntity ship;
        private float throttleNeedleAngle = 145f;
        private float throttleNeedleVelocity;
        private float speedNeedleAngle = 120f;
        private float speedNeedleVelocity;

        private void Update() {
            if (ship == null) {
                if (shipSpawner == null || !shipSpawner.HasShipSpawned()) {
                    return;
                }

                ship = shipSpawner.SpawnedShip.GetComponent<ShipEntity>();

                if (ship == null) {
                    Debug.LogWarning("SpeedDialDisplay: spawned ship has no ShipEntity component.", this);
                    enabled = false;

                    return;
                }
            }

            UpdateSpeedText();
            UpdateNeedles();
        }

        private void UpdateSpeedText() {
            if (speedText != null) {
                speedText.text = $"{ship.SpeedKnots:F1} kn";
            }
        }

        private void UpdateNeedles() {
            float speedKnots = ship.SpeedKnots;
            float throttle = ship.ThrottlePercent;

            float throttleAngle = throttle > 100f
                ? Mathf.Lerp(-35f, -125f, Mathf.Clamp01((throttle - 100f) / 15f))
                : throttle < 0f
                    ? Mathf.Lerp(145f, 200f, Mathf.Clamp01(-throttle / 100f))
                    : Mathf.Lerp(145f, -35f, Mathf.Clamp01(throttle / 100f));

            float speedAngle = speedKnots < 0f
                ? Mathf.Lerp(120f, 172f, ship.MaxReverseSpeedKnots > 0f
                    ? Mathf.Clamp01(-speedKnots / ship.MaxReverseSpeedKnots)
                    : 0f)
                : Mathf.Lerp(120f, -60f, ship.MaxForwardSpeedKnots > 0f
                    ? Mathf.Clamp01(speedKnots / ship.MaxForwardSpeedKnots)
                    : 0f);

            if (throttleNeedle != null) {
                throttleNeedleAngle = Mathf.SmoothDampAngle(throttleNeedleAngle, throttleAngle,
                    ref throttleNeedleVelocity, needleSmoothTime);

                throttleNeedle.localRotation = Quaternion.Euler(0f, 0f, throttleNeedleAngle);
            }

            if (speedDialNeedle != null) {
                speedNeedleAngle = Mathf.SmoothDampAngle(speedNeedleAngle, speedAngle,
                    ref speedNeedleVelocity, needleSmoothTime);

                speedDialNeedle.localRotation = Quaternion.Euler(0f, 0f, speedNeedleAngle);
            }
        }
    }
}