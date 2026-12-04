using UnityEngine;
using UnityEngine.UI;

/// <summary>Fits the reference composition inside the safe area while the garage art covers the screen.</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
public sealed class MainMenuLayout : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private RectTransform content;
    [SerializeField] private Vector2 referenceSize = new Vector2(1848f, 851f);

    private Rect lastCanvas;
    private Rect lastSafeArea;
    private Vector2Int lastScreen;
    private Sprite lastSprite;
    private bool refresh = true;

    private void OnEnable() => refresh = true;
    private void OnValidate() => refresh = true;
    private void OnRectTransformDimensionsChange() => refresh = true;

    private void LateUpdate()
    {
        if (background == null || background.sprite == null || content == null ||
            referenceSize.x <= 0f || referenceSize.y <= 0f) return;

        Rect canvas = ((RectTransform)transform).rect;
        if (canvas.width <= 0f || canvas.height <= 0f || Screen.width <= 0 || Screen.height <= 0) return;
        var screen = new Vector2Int(Screen.width, Screen.height);
        Rect safe = Application.isPlaying ? Screen.safeArea : new Rect(0, 0, screen.x, screen.y);
        if (!refresh && canvas == lastCanvas && safe == lastSafeArea && screen == lastScreen && lastSprite == background.sprite) return;
        refresh = false;
        lastCanvas = canvas;
        lastSafeArea = safe;
        lastScreen = screen;
        lastSprite = background.sprite;

        // Cover, rather than stretch: extra background is cropped outside the viewport.
        Vector2 artwork = background.sprite.rect.size;
        float cover = Mathf.Max(canvas.width / artwork.x, canvas.height / artwork.y);
        RectTransform backdrop = background.rectTransform;
        backdrop.anchorMin = backdrop.anchorMax = backdrop.pivot = Vector2.one * 0.5f;
        backdrop.anchoredPosition = Vector2.zero;
        backdrop.localScale = Vector3.one;
        backdrop.sizeDelta = artwork * cover;
        background.preserveAspect = true;

        // All controls share one uniform scale, keeping mockup spacing and typography intact.
        Vector2 safeSize = new Vector2(canvas.width * safe.width / screen.x, canvas.height * safe.height / screen.y);
        float fit = Mathf.Min(safeSize.x / referenceSize.x, safeSize.y / referenceSize.y);
        content.anchorMin = content.anchorMax = content.pivot = Vector2.one * 0.5f;
        content.sizeDelta = referenceSize;
        content.anchoredPosition = new Vector2(
            (safe.center.x / screen.x - 0.5f) * canvas.width,
            (safe.center.y / screen.y - 0.5f) * canvas.height);
        content.localScale = new Vector3(fit, fit, 1f);
        // Modal dimming covers the screen even when the menu composition is letterboxed.
        foreach (string modalName in new[] { "Quality Panel", "ReviewPrompt" })
        {
        var quality = content.Find(modalName) as RectTransform;
        if (quality != null && fit > 0f)
        {
            quality.anchorMin = quality.anchorMax = quality.pivot = Vector2.one * .5f;
            quality.sizeDelta = canvas.size / fit;
            quality.anchoredPosition = -content.anchoredPosition / fit;
        }
        }
    }
}
