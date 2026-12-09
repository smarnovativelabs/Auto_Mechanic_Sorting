using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Internet gate ported from Can_Em_All. MainMenu waits on it at launch; afterwards it keeps
/// monitoring and blocks gameplay (time, player input, cursor) behind the No Internet panel
/// whenever the connection drops.
/// </summary>
public sealed class LaunchInternetGate : MonoBehaviour
{
    public static bool HasConnection { get; private set; }
    public static LaunchInternetGate Instance { get; private set; }
    public static bool IsBlocking => Instance && Instance.blocking;
    public string[] checkUrls = { "https://www.google.com/generate_204", "https://cp.cloudflare.com/generate_204" };
    GameObject panel;
    UnityEngine.UI.Button retryButton;
    UnityEngine.UI.Button.ButtonClickedEvent originalRetry;
    bool retryRequested;
    bool blocking;
    float savedTimeScale;
    bool savedInputBlocked;
    LabSorting.Sorting.SortingSession blockedSession;
    CursorLockMode savedCursorLock;
    bool savedCursorVisible;

#if UNITY_EDITOR
    /// <summary>Editor-only test hook: treat every check as offline. Kept in SessionState so it survives entering play mode.</summary>
    public static bool EditorSimulateOffline
    {
        get => UnityEditor.SessionState.GetBool("LaunchInternetGate.SimulateOffline", false);
        set => UnityEditor.SessionState.SetBool("LaunchInternetGate.SimulateOffline", value);
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetConnection() { HasConnection = false; Instance = null; }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void Configure(GameObject existingPanel)
    {
        panel = existingPanel;
        if (!panel) return;
        retryButton = panel.GetComponentInChildren<UnityEngine.UI.Button>(true);
        if (retryButton)
        {
            originalRetry = retryButton.onClick;
            // The original button dismisses a localization error; while offline it must recheck instead.
            retryButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            retryButton.onClick.AddListener(OnRetryClicked);
        }
        if (!panel.GetComponent<Canvas>()) panel.AddComponent<Canvas>();
        if (!panel.GetComponent<UnityEngine.UI.GraphicRaycaster>())
            panel.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        panel.SetActive(false);
    }

    void ShowPanel()
    {
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        // overrideSorting set while the panel is inactive is dropped by Unity, so apply it once it is active.
        var canvas = panel.GetComponent<Canvas>();
        if (canvas && (!canvas.overrideSorting || canvas.sortingOrder != 32760))
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;
        }
    }

    public IEnumerator WaitForConnection()
    {
        HasConnection = false;
        GameManager.instance.EnableLoadingScreen(true, "Checking internet connection...");
        while (!HasConnection)
        {
            if (retryButton) retryButton.interactable = false;
            retryRequested = false;
            bool connected = false;
            yield return Probe(result => connected = result);
            HasConnection = connected;
            if (HasConnection) break;
            if (panel)
            {
                GameManager.instance.EnableLoadingScreen(false);
                ShowPanel();
            }
            else
                GameManager.instance.EnableLoadingScreen(true, "No internet. Turn on Wi-Fi or mobile data to continue. Retrying...");
            if (retryButton) retryButton.interactable = true;
            float retryAt = Time.realtimeSinceStartup + 5f;
            while (!retryRequested && Time.realtimeSinceStartup < retryAt)
                yield return null;
        }
        if (panel) panel.SetActive(false);
        StartCoroutine(MonitorConnection());
    }

    IEnumerator MonitorConnection()
    {
        while (true)
        {
            float nextCheck = Time.realtimeSinceStartup + 5f;
            while (!retryRequested && Time.realtimeSinceStartup < nextCheck &&
                   (blocking || Application.internetReachability != NetworkReachability.NotReachable))
                yield return null;
            retryRequested = false;
            if (retryButton && blocking) retryButton.interactable = false;
            bool connected = false;
            yield return Probe(result => connected = result);
            HasConnection = connected;
            if (connected) ReleaseBlock();
            else ShowBlock();
            if (retryButton) retryButton.interactable = true;
        }
    }

    IEnumerator Probe(System.Action<bool> done)
    {
        bool connected = false;
        if (Application.internetReachability != NetworkReachability.NotReachable)
            foreach (string url in checkUrls)
            {
                using (var request = UnityWebRequest.Get(url))
                {
                    request.timeout = 5;
                    request.redirectLimit = 0;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success && request.responseCode == 204)
                    { connected = true; break; }
                }
            }
#if UNITY_EDITOR
        if (EditorSimulateOffline) connected = false;
#endif
        done(connected);
    }

    void ShowBlock()
    {
        if (!blocking)
        {
            blocking = true;
            savedTimeScale = Time.timeScale;
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            blockedSession = FindFirstObjectByType<LabSorting.Sorting.SortingSession>();
            if (blockedSession && blockedSession.player)
            {
                var input = blockedSession.player;
                savedInputBlocked = input.blocked && !input.NetworkBlocked && !input.TutorialBlocked;
                input.SetBlocked(true);
                input.Clear();
            }
            if (GameManager.instance) GameManager.instance.CallFireBase("NoInternet_Show");
        }
        if (panel) ShowPanel();
        else if (GameManager.instance)
            GameManager.instance.EnableLoadingScreen(true, "No internet. Turn on Wi-Fi or mobile data to continue. Retrying...");
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void LateUpdate() { if (blocking) ShowBlock(); }

    void ReleaseBlock()
    {
        if (!blocking) return;
        blocking = false;
        if (panel) panel.SetActive(false);
        else if (GameManager.instance) GameManager.instance.EnableLoadingScreen(false);
        Time.timeScale = savedTimeScale;
        Cursor.lockState = savedCursorLock;
        Cursor.visible = savedCursorVisible;
        if (blockedSession && blockedSession.player)
        {
            blockedSession.player.SetBlocked(savedInputBlocked);
            blockedSession.player.Clear();
        }
        blockedSession = null;
        if (GameManager.instance) GameManager.instance.CallFireBase("NoInternet_Restored");
    }

    public void Retry() => retryRequested = true;

    void OnRetryClicked()
    {
        // While online the same panel is the localization-error popup: keep its original close action.
        if (!blocking && HasConnection && originalRetry != null) originalRetry.Invoke();
        else Retry();
    }

    void OnApplicationFocus(bool focused) { if (focused) Retry(); }
    void RestoreRetry()
    {
        if (!retryButton || originalRetry == null) return;
        retryButton.onClick = originalRetry;
        retryButton.interactable = true;
        originalRetry = null;
    }
    void OnDestroy()
    {
        if (Instance != this) return;
        ReleaseBlock(); RestoreRetry();
        if (panel) panel.SetActive(false);
        Instance = null;
    }
}
