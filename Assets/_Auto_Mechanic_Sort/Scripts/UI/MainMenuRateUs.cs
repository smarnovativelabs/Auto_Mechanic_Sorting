using UnityEngine;
using LabSorting.UI;

public sealed class MainMenuRateUs : MonoBehaviour
{
    public GameObject panel;
    public string androidPackage = "com.peri.games.auto.mechanic.tidy.up.simulator";
    [Tooltip("App Store listing URL when the iOS listing is available.")]
    public string iosStoreUrl;

    public string StoreUrl
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            return iosStoreUrl;
#else
            return "https://play.google.com/store/apps/details?id=" + androidPackage;
#endif
        }
    }

    public void Open()
    {
        if (!panel) return;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
    }

    public void Close()
    {
        if (!panel) return;
        var motion = panel.GetComponent<DesignerPanelMotion>();
        if (motion) motion.CloseAnimated(() => panel.SetActive(false));
        else panel.SetActive(false);
    }

    public void OpenStore()
    {
        if (!string.IsNullOrWhiteSpace(StoreUrl)) Application.OpenURL(StoreUrl);
    }
}
