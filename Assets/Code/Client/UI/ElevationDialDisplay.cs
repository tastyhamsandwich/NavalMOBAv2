using NavalMOBA.Client.Loadout;
using NavalMOBA.Client.Ship;
using NavalMOBA.Common.SODefs;
using TMPro;
using UnityEngine;

namespace NavalMOBA.Client.UI
{
    public sealed class ElevationDialDisplay : MonoBehaviour
    {
        [Header("Source")] [SerializeField] private ShipSpawner shipSpawner;

        [Header("Primary Battery")] [SerializeField]
        private TMP_Text priFrontElevText;

        [SerializeField] private RectTransform priFrontNeedle;
        [SerializeField] private TMP_Text priRearElevText;
        [SerializeField] private RectTransform priRearNeedle;

        [Header("Secondary Battery")] [SerializeField]
        private TMP_Text secFrontElevText;

        [SerializeField] private RectTransform secFrontNeedle;
        [SerializeField] private TMP_Text secRearElevText;
        [SerializeField] private RectTransform secRearNeedle;

        [Header("Needle")] [Tooltip("Z rotation at the lowest elevation the guns allow.")] [SerializeField]
        private float needleMinAngle = -118f;

        [Tooltip("Z rotation at the highest elevation the guns allow.")] [SerializeField]
        private float needleMaxAngle = 0f;

        [Tooltip("Smooths the needle between 30Hz simulation ticks.")] [SerializeField, Min(0f)]
        private float needleSmoothTime = 0.05f;

        private sealed class Dial
        {
            public GunEnd End;
            public BatteryRole Battery;
            public TMP_Text Text;
            public RectTransform Needle;
            public float Angle;
            public float Velocity;
            public int LastTenths = int.MinValue;
        }

        private Dial[] dials;
        private ShipMountSystem mounts;

        private void Awake() {
            dials = new[]
            {
                new Dial
                {
                    End = GunEnd.Forward, Battery = BatteryRole.Primary, Text = priFrontElevText,
                    Needle = priFrontNeedle, Angle = needleMinAngle
                },
                new Dial
                {
                    End = GunEnd.Aft, Battery = BatteryRole.Primary, Text = priRearElevText, Needle = priRearNeedle,
                    Angle = needleMinAngle
                },
                new Dial
                {
                    End = GunEnd.Forward, Battery = BatteryRole.Secondary, Text = secFrontElevText,
                    Needle = secFrontNeedle, Angle = needleMinAngle
                },
                new Dial
                {
                    End = GunEnd.Aft, Battery = BatteryRole.Secondary, Text = secRearElevText, Needle = secRearNeedle,
                    Angle = needleMinAngle
                }
            };
        }

        private bool reportedStage;

        private void Update() {
            if (mounts == null) {
                if (shipSpawner == null) {
                    Report("shipSpawner is not assigned on the Panel component.");

                    return;
                }

                if (!shipSpawner.HasShipSpawned()) {
                    Report("ShipSpawner has not spawned a ship yet.");

                    return;
                }

                mounts = shipSpawner.MountSystem;

                if (mounts == null) {
                    Report("Spawned ship has no ShipMountSystem on its root.");

                    return;
                }
            }

            for (int i = 0; i < dials.Length; i++) {
                UpdateDial(dials[i]);
            }
        }

        private void Report(string message) {
            if (reportedStage) return;

            reportedStage = true;
            Debug.LogWarning($"ElevationDialDisplay: {message}", this);
        }

        private void UpdateDial(Dial dial) {
            float targetAngle = needleMinAngle;

            if (mounts.TryGetElevationReadout(dial.End, dial.Battery, out ElevationReadout readout)) {
                targetAngle = Mathf.Lerp(needleMinAngle, needleMaxAngle, readout.Normalized);

                // Only rebuild the string when the displayed tenth changes.
                int tenths = Mathf.RoundToInt(readout.ElevationDegrees * 10f);

                if (dial.Text != null && tenths != dial.LastTenths) {
                    dial.LastTenths = tenths;
                    dial.Text.text = $"{tenths / 10f:F1}°";
                }
            }
            else if (dial.Text != null && dial.LastTenths != int.MaxValue) {
                dial.LastTenths = int.MaxValue;
                dial.Text.text = "--";
            }

            dial.Angle = Mathf.SmoothDamp(dial.Angle, targetAngle, ref dial.Velocity, needleSmoothTime);

            if (dial.Needle != null) {
                dial.Needle.localRotation = Quaternion.Euler(0f, 0f, dial.Angle);
            }
        }
    }
}