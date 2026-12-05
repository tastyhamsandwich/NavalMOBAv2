using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NavalMOBA.Client.UI
{
    public sealed class FloatingDamageNumber : MonoBehaviour
    {
        private RectTransform rectTransform;
        private TextMeshProUGUI label;
        private Canvas canvas;
        private Camera worldCamera;
        private Vector3 worldImpactPoint;
        private Color color;
        private float initialOffsetPixels;
        private float risePixels;
        private float riseDuration;
        private float pauseAtTopDuration;
        private float fallDuration;
        private float elapsed;

        public void Initialize(
            RectTransform popupRect,
            TextMeshProUGUI popupLabel,
            Canvas parentCanvas,
            Camera cameraForProjection,
            Vector3 impactPoint,
            Color popupColor,
            float initialOffset,
            float riseDistance,
            float riseTime,
            float pauseTime,
            float fallTime)
        {
            rectTransform = popupRect;
            label = popupLabel;
            canvas = parentCanvas;
            worldCamera = cameraForProjection;
            worldImpactPoint = impactPoint;
            color = popupColor;
            initialOffsetPixels = initialOffset;
            risePixels = riseDistance;
            riseDuration = riseTime;
            pauseAtTopDuration = pauseTime;
            fallDuration = fallTime;
            UpdateScreenPosition(initialOffsetPixels);
            rectTransform.localScale = Vector3.one * 0.25f;
            label.color = WithAlpha(color, 0f);
        }

        private void Update()
        {
            if (rectTransform == null || label == null || canvas == null || worldCamera == null)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Time.unscaledDeltaTime;
            float totalDuration = riseDuration + pauseAtTopDuration + fallDuration;
            if (elapsed >= totalDuration)
            {
                Destroy(gameObject);
                return;
            }

            float verticalOffset;
            float scale;
            float alpha;
            if (elapsed < riseDuration)
            {
                float progress = EaseOut(elapsed / riseDuration);
                verticalOffset = initialOffsetPixels + risePixels * progress;
                scale = Mathf.Lerp(0.25f, 1f, progress);
                alpha = Mathf.Clamp01(progress * 4f);
            }
            else if (elapsed < riseDuration + pauseAtTopDuration)
            {
                verticalOffset = initialOffsetPixels + risePixels;
                scale = 1f;
                alpha = 1f;
            }
            else
            {
                float progress = Mathf.SmoothStep(0f, 1f,
                    (elapsed - riseDuration - pauseAtTopDuration) / fallDuration);
                verticalOffset = initialOffsetPixels + risePixels * (1f - progress);
                scale = Mathf.Lerp(1f, 0.2f, progress);
                alpha = 1f - progress;
            }

            UpdateScreenPosition(verticalOffset);
            rectTransform.localScale = Vector3.one * scale;
            label.color = WithAlpha(color, alpha);
        }

        private void UpdateScreenPosition(float verticalOffset)
        {
            Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldImpactPoint);
            if (screenPoint.z <= 0f)
            {
                return;
            }

            screenPoint.y += verticalOffset;
            Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvas.transform as RectTransform,
                    screenPoint,
                    canvasCamera,
                    out Vector2 localPoint))
            {
                rectTransform.anchoredPosition = localPoint;
            }
        }

        private static float EaseOut(float value)
        {
            float inverse = 1f - Mathf.Clamp01(value);
            return 1f - inverse * inverse * inverse;
        }

        private static Color WithAlpha(Color source, float alpha)
        {
            source.a = alpha;
            return source;
        }
    }
}
