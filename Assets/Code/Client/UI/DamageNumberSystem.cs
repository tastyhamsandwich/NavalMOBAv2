using NavalMOBA.Client.Controllers;
using NavalMOBA.Common.Enums;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NavalMOBA.Client.UI
{
    public sealed class DamageNumberSystem : MonoBehaviour
    {
        public enum DamageNumberType
        {
            Deck,
            Belt,
            Torpedo
        }

        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private TMP_FontAsset fontAsset;
        [SerializeField, Min(0f)] private float initialOffsetPixels = 10f;
        [SerializeField, Min(0f)] private float risePixels = 56f;
        [SerializeField, Min(0.01f)] private float riseDuration = 0.28f;
        [SerializeField, Min(0f)] private float pauseAtTopDuration = 0.32f;
        [SerializeField, Min(0.01f)] private float fallDuration = 0.42f;

        public static DamageNumberSystem Instance { get; private set; }

        private RectTransform canvasRect;

        private void Awake()
        {
            Instance = this;
            if (targetCanvas == null)
            {
                targetCanvas = GetComponent<Canvas>();
            }

            if (targetCanvas != null)
            {
                canvasRect = targetCanvas.transform as RectTransform;
            }

            if (fontAsset == null && TMP_Settings.instance != null)
            {
                fontAsset = TMP_Settings.defaultFontAsset;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnEnable()
        {
            ShipEntity.ShellImpactApplied += HandleShellImpact;
        }

        private void OnDisable()
        {
            ShipEntity.ShellImpactApplied -= HandleShellImpact;
        }

        private void HandleShellImpact(ShipDamageEvent damageEvent)
        {
            DamageNumberType type = damageEvent.Zone == ArmorZone.Deck ? DamageNumberType.Deck : DamageNumberType.Belt;
            ShowDamage(damageEvent.WorldPoint, damageEvent.Damage, type);
        }

        public void ShowDamage(Vector3 worldImpactPoint, float damage, DamageNumberType type)
        {
            if (damage <= 0f || targetCanvas == null || canvasRect == null)
            {
                return;
            }

            Camera worldCamera = targetCanvas.worldCamera != null ? targetCanvas.worldCamera : Camera.main;
            if (worldCamera == null)
            {
                return;
            }

            Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldImpactPoint);
            if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
                screenPoint.y < 0f || screenPoint.y > Screen.height)
            {
                return;
            }

            GameObject popupObject = new GameObject("DamageNumber", typeof(RectTransform));
            RectTransform popupRect = popupObject.GetComponent<RectTransform>();
            popupRect.SetParent(targetCanvas.transform, false);
            popupRect.anchorMin = new Vector2(0.5f, 0.5f);
            popupRect.anchorMax = new Vector2(0.5f, 0.5f);
            popupRect.pivot = new Vector2(0.5f, 0.5f);
            popupRect.sizeDelta = new Vector2(240f, 96f);

            TextMeshProUGUI label = popupObject.AddComponent<TextMeshProUGUI>();
            label.font = fontAsset;
            label.fontSize = CalculateFontSize(damage);
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            label.outlineWidth = 0.18f;
            label.text = Mathf.CeilToInt(damage).ToString();

            Color color = GetColor(type);
            label.color = color;
            FloatingDamageNumber popup = popupObject.AddComponent<FloatingDamageNumber>();
            popup.Initialize(
                popupRect,
                label,
                targetCanvas,
                worldCamera,
                worldImpactPoint,
                color,
                initialOffsetPixels,
                risePixels,
                riseDuration,
                pauseAtTopDuration,
                fallDuration);
        }

        private static float CalculateFontSize(float damage)
        {
            float normalized = Mathf.InverseLerp(100f, 9000f, damage);
            return Mathf.Lerp(28f, 64f, Mathf.Sqrt(normalized));
        }

        private static Color GetColor(DamageNumberType type)
        {
            switch (type)
            {
                case DamageNumberType.Belt:
                    return new Color(0.68f, 1f, 0.62f);
                case DamageNumberType.Torpedo:
                    return new Color(0.48f, 0.83f, 1f);
                default:
                    return Color.white;
            }
        }
    }
}
