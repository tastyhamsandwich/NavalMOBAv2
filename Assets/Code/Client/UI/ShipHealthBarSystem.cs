using System.Collections.Generic;
using NavalMOBA.Client.Controllers;
using NavalMOBA.Client.Vision;
using UnityEngine;
using UnityEngine.UI;

namespace NavalMOBA.Client.UI
{
    /// <summary>
    /// Draws screen-space health bars above every ship not controlled by the local player.
    /// Bars are anchored to the top of each hull's projected render bounds, so they sit above
    /// the ship regardless of hull size, camera zoom or camera pitch.
    /// </summary>
    public sealed class ShipHealthBarSystem : MonoBehaviour
    {
        [Tooltip("Stretched RectTransform under a Canvas that holds the bars. Defaults to this object.")]
        [SerializeField] private RectTransform barContainer;

        [Header("Layout")]
        [SerializeField] private Vector2 barSizePixels = new Vector2(90f, 9f);
        [SerializeField, Min(0f)] private float borderPixels = 1.5f;
        [SerializeField, Min(0f)] private float verticalOffsetPixels = 10f;
        [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.7f);

        [Header("Health Colors")]
        [Tooltip("At or above this fraction the bar is fully the healthy color.")]
        [SerializeField, Range(0f, 1f)] private float healthyThreshold = 0.7f;
        [Tooltip("At or below this fraction the bar is fully the critical color.")]
        [SerializeField, Range(0f, 1f)] private float criticalThreshold = 0.25f;
        [SerializeField] private Color healthyColor = new Color(0.2f, 0.85f, 0.25f);
        [SerializeField] private Color criticalColor = new Color(0.9f, 0.12f, 0.1f);

        private readonly Dictionary<ShipEntity, ShipHealthBar> bars = new Dictionary<ShipEntity, ShipHealthBar>();
        private readonly List<ShipEntity> staleShips = new List<ShipEntity>();
        private readonly Vector3[] boundsCorners = new Vector3[8];
        private Canvas canvas;

        private void Awake() {
            if (barContainer == null) {
                barContainer = transform as RectTransform;
            }

            canvas = barContainer != null ? barContainer.GetComponentInParent<Canvas>() : null;

            if (canvas == null) {
                Debug.LogError("ShipHealthBarSystem must sit under a Canvas with a RectTransform container.", this);
                enabled = false;
            }
        }

        private void OnDisable() {
            foreach (ShipHealthBar bar in bars.Values) {
                bar.Destroy();
            }

            bars.Clear();
        }

        private void LateUpdate() {
            Camera worldCamera = Camera.main;
            int frame = Time.frameCount;
            IReadOnlyList<ShipEntity> ships = ShipEntity.ActiveShips;

            for (int i = 0; i < ships.Count; i++) {
                ShipEntity ship = ships[i];

                if (ship == null || ship.PlayerControlled || ship.IsDestroyed || ship.MaxDamagePoints <= 0f) {
                    continue;
                }

                if (!bars.TryGetValue(ship, out ShipHealthBar bar)) {
                    bar = CreateBar(ship);
                    bars.Add(ship, bar);
                }

                bar.LastSeenFrame = frame;

                // Kept alive but hidden while out of sight, so a ship flickering on the
                // edge of a vision circle does not rebuild its bar every time.
                if (!FogOfWarView.IsRevealedToLocalPlayer(ship)) {
                    bar.SetVisible(false);

                    continue;
                }

                UpdateBar(ship, bar, worldCamera);
            }

            RemoveStaleBars(frame);
        }

        /// <summary>Green at or above the healthy threshold, red at or below the critical one, hue-blended between.</summary>
        public Color EvaluateHealthColor(float healthFraction) {
            float t = Mathf.InverseLerp(criticalThreshold, healthyThreshold, healthFraction);

            Color.RGBToHSV(criticalColor, out float criticalHue, out float criticalSaturation, out float criticalValue);
            Color.RGBToHSV(healthyColor, out float healthyHue, out float healthySaturation, out float healthyValue);

            // Take the short way around the hue wheel so red to green passes through orange and
            // yellow, not magenta and blue. A straight RGB lerp would pass through muddy olive.
            if (healthyHue - criticalHue > 0.5f) {
                criticalHue += 1f;
            }
            else if (criticalHue - healthyHue > 0.5f) {
                healthyHue += 1f;
            }

            float hue = Mathf.Repeat(Mathf.Lerp(criticalHue, healthyHue, t), 1f);

            return Color.HSVToRGB(
                hue,
                Mathf.Lerp(criticalSaturation, healthySaturation, t),
                Mathf.Lerp(criticalValue, healthyValue, t));
        }

        private void UpdateBar(ShipEntity ship, ShipHealthBar bar, Camera worldCamera) {
            if (worldCamera == null || !TryGetScreenAnchor(ship, bar, worldCamera, out Vector2 screenPoint)) {
                bar.SetVisible(false);

                return;
            }

            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(barContainer, screenPoint, canvasCamera, out Vector2 localPoint)) {
                bar.SetVisible(false);

                return;
            }

            float fraction = Mathf.Clamp01(ship.HealthFraction);
            bar.SetVisible(true);
            bar.Root.anchoredPosition = localPoint;
            bar.Fill.anchorMax = new Vector2(fraction, 1f);
            bar.FillImage.color = EvaluateHealthColor(fraction);
        }

        private bool TryGetScreenAnchor(ShipEntity ship, ShipHealthBar bar, Camera worldCamera, out Vector2 screenPoint) {
            screenPoint = default;

            Bounds bounds = CalculateRenderBounds(ship, bar.Renderers);
            Vector3 center = worldCamera.WorldToScreenPoint(bounds.center);

            if (center.z <= 0f) {
                return false;
            }

            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            boundsCorners[0] = new Vector3(min.x, min.y, min.z);
            boundsCorners[1] = new Vector3(min.x, min.y, max.z);
            boundsCorners[2] = new Vector3(min.x, max.y, min.z);
            boundsCorners[3] = new Vector3(min.x, max.y, max.z);
            boundsCorners[4] = new Vector3(max.x, min.y, min.z);
            boundsCorners[5] = new Vector3(max.x, min.y, max.z);
            boundsCorners[6] = new Vector3(max.x, max.y, min.z);
            boundsCorners[7] = new Vector3(max.x, max.y, max.z);

            float topY = center.y;

            for (int i = 0; i < boundsCorners.Length; i++) {
                Vector3 corner = worldCamera.WorldToScreenPoint(boundsCorners[i]);

                if (corner.z > 0f && corner.y > topY) {
                    topY = corner.y;
                }
            }

            screenPoint = new Vector2(center.x, topY + verticalOffsetPixels);

            // Cull bars that would be fully off-screen.
            float halfWidth = barSizePixels.x * 0.5f;

            return screenPoint.x >= -halfWidth && screenPoint.x <= Screen.width + halfWidth &&
                   screenPoint.y >= 0f && screenPoint.y <= Screen.height + barSizePixels.y;
        }

        private static Bounds CalculateRenderBounds(ShipEntity ship, Renderer[] renderers) {
            bool hasBounds = false;
            Bounds bounds = new Bounds(ship.transform.position, Vector3.zero);

            for (int i = 0; i < renderers.Length; i++) {
                Renderer shipRenderer = renderers[i];

                if (shipRenderer == null || !shipRenderer.enabled || !shipRenderer.gameObject.activeInHierarchy) {
                    continue;
                }

                if (hasBounds) {
                    bounds.Encapsulate(shipRenderer.bounds);
                }
                else {
                    bounds = shipRenderer.bounds;
                    hasBounds = true;
                }
            }

            return bounds;
        }

        private void RemoveStaleBars(int frame) {
            foreach (KeyValuePair<ShipEntity, ShipHealthBar> entry in bars) {
                if (entry.Value.LastSeenFrame != frame) {
                    staleShips.Add(entry.Key);
                }
            }

            for (int i = 0; i < staleShips.Count; i++) {
                bars[staleShips[i]].Destroy();
                bars.Remove(staleShips[i]);
            }

            staleShips.Clear();
        }

        private ShipHealthBar CreateBar(ShipEntity ship) {
            // Child anchors sit on the container pivot so anchoredPosition equals the local
            // point returned by ScreenPointToLocalPointInRectangle.
            Vector2 containerPivot = barContainer.pivot;

            RectTransform root = CreateRect($"HealthBar_{ship.name}", barContainer);
            root.anchorMin = containerPivot;
            root.anchorMax = containerPivot;
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = barSizePixels;
            CreateImage(root, backgroundColor);

            RectTransform fillArea = CreateRect("FillArea", root);
            fillArea.anchorMin = Vector2.zero;
            fillArea.anchorMax = Vector2.one;
            fillArea.offsetMin = new Vector2(borderPixels, borderPixels);
            fillArea.offsetMax = new Vector2(-borderPixels, -borderPixels);

            RectTransform fill = CreateRect("Fill", fillArea);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            Image fillImage = CreateImage(fill, healthyColor);

            // Hull meshes only. Aimlines, waypoint lines and tracers would inflate the bounds.
            var meshRenderers = new List<Renderer>();
            meshRenderers.AddRange(ship.GetComponentsInChildren<MeshRenderer>(true));
            meshRenderers.AddRange(ship.GetComponentsInChildren<SkinnedMeshRenderer>(true));

            return new ShipHealthBar(root, fill, fillImage, meshRenderers.ToArray());
        }

        private static RectTransform CreateRect(string objectName, Transform parent) {
            var rectObject = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)rectObject.transform;
            rect.SetParent(parent, false);

            return rect;
        }

        private static Image CreateImage(RectTransform rect, Color color) {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            return image;
        }

        private sealed class ShipHealthBar
        {
            public readonly RectTransform Root;
            public readonly RectTransform Fill;
            public readonly Image FillImage;
            public readonly Renderer[] Renderers;
            public int LastSeenFrame;

            public ShipHealthBar(RectTransform root, RectTransform fill, Image fillImage, Renderer[] renderers) {
                Root = root;
                Fill = fill;
                FillImage = fillImage;
                Renderers = renderers;
            }

            public void SetVisible(bool visible) {
                if (Root != null && Root.gameObject.activeSelf != visible) {
                    Root.gameObject.SetActive(visible);
                }
            }

            public void Destroy() {
                if (Root != null) {
                    Object.Destroy(Root.gameObject);
                }
            }
        }
    }
}
