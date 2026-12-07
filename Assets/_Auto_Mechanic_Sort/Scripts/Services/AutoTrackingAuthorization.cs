using System.Runtime.InteropServices;
using UnityEngine;

// Shared by ads and attribution so they do not request ATT independently.
// Uses the native bridge pattern verified in Lab Sorting.
public static class AutoTrackingAuthorization
{
    public const float TimeoutSeconds = 10f;
    public enum AuthorizationTrackingStatus { NOT_DETERMINED, RESTRICTED, DENIED, AUTHORIZED }
    private static bool requested;
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int AutoMechanicTrackingStatus();
    [DllImport("__Internal")] private static extern void AutoMechanicRequestTracking();
#endif

    public static AuthorizationTrackingStatus GetAuthorizationTrackingStatus()
    {
#if UNITY_IOS && !UNITY_EDITOR
        return (AuthorizationTrackingStatus)AutoMechanicTrackingStatus();
#else
        return AuthorizationTrackingStatus.DENIED;
#endif
    }

    public static void RequestAuthorizationTracking()
    {
#if UNITY_IOS && !UNITY_EDITOR
        if (requested || !Application.isFocused || GetAuthorizationTrackingStatus() != AuthorizationTrackingStatus.NOT_DETERMINED) return;
        requested = true;
        AutoMechanicRequestTracking();
#endif
    }
}
