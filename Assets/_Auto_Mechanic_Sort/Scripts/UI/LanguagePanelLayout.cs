using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class LanguagePanelLayout : MonoBehaviour
{
    public RectTransform panel;
    private void LateUpdate()
    {
        if (!panel || Screen.width <= 0 || Screen.height <= 0) return;
        var root = (RectTransform)transform;
        var safe = Application.isPlaying ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);
        float width = root.rect.width * safe.width / Screen.width;
        float height = root.rect.height * safe.height / Screen.height;
        float scale = Mathf.Min(1f, Mathf.Min(width / 820f, height / 650f));
        panel.localScale = new Vector3(scale, scale, 1);
        panel.anchoredPosition = new Vector2((safe.center.x / Screen.width - .5f) * root.rect.width,
            (safe.center.y / Screen.height - .5f) * root.rect.height);
    }
}
