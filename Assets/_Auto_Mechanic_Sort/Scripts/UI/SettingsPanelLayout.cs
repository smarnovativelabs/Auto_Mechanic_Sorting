using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
public sealed class SettingsPanelLayout : MonoBehaviour
{
    public RectTransform panel;
    public Dropdown qualityDropdown;
    public Image qualityHighlight;
    public Text[] qualityLabels;
    [Tooltip("Extra offset applied after centering the panel in the safe area (canvas units).")]
    public Vector2 positionOffset = new Vector2(0f, -40f);
    private readonly Vector2 referenceSize = new Vector2(1672f, 941f);

    private void LateUpdate()
    {
        if (panel == null || Screen.width <= 0 || Screen.height <= 0) return;
        Rect canvas = ((RectTransform)transform).rect;
        Rect safe = Application.isPlaying ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);
        float width = canvas.width * safe.width / Screen.width;
        float height = canvas.height * safe.height / Screen.height;
        float scale = Mathf.Min(width / referenceSize.x, height / referenceSize.y);
        panel.localScale = new Vector3(scale, scale, 1f);
        panel.anchoredPosition = new Vector2((safe.center.x / Screen.width - .5f) * canvas.width,
            (safe.center.y / Screen.height - .5f) * canvas.height) + positionOffset;
        RefreshQualitySelection();
    }

    private void RefreshQualitySelection()
    {
        int selected = qualityDropdown != null ? qualityDropdown.value : 1;
        if (qualityHighlight != null)
            qualityHighlight.rectTransform.anchoredPosition = new Vector2((selected - 1) * 166f, 0f);
        if (qualityLabels != null)
            for (int i = 0; i < qualityLabels.Length; i++)
                if (qualityLabels[i] != null)
                    qualityLabels[i].color = i == selected ? new Color(.015f, .09f, .16f) : Color.white;
    }

    public void SelectQuality(int value)
    {
        value = Mathf.Clamp(value, 0, 2);
        if (qualityDropdown != null) qualityDropdown.SetValueWithoutNotify(value);
        if (Application.isPlaying && GameManager.instance)
            GameManager.instance.UpdateQualitySettings(value);
        RefreshQualitySelection();
    }
}
