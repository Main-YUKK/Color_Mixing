using System;
using System.Collections;
using System.Threading.Tasks;
using Apple.GameKit;
using UnityEngine;

public class GameCenterLogin : MonoBehaviour
{
    [SerializeField] private string mainMenuScene = "MainMenu";
    [SerializeField, Min(1)] private float timeoutSeconds = 10f;
    [SerializeField] private DemoModePopup popup;
    private bool waiting;

#if UNITY_IOS && !UNITY_EDITOR
    private static Task<GKLocalPlayer> pending;
#endif

    public static bool IsAuthenticated
    {
        get
        {
#if UNITY_IOS && !UNITY_EDITOR
            try { return GKLocalPlayer.Local.IsAuthenticated; }
            catch (Exception e) { Debug.LogWarning("[GC] " + e.Message); return false; }
#else
            return true;
#endif
        }
    }

    private void Start()
    {
        if (DemoSession.ConsumeRecovery()) ShowRecovery();
        else Connect();
    }

    private void Connect()
    {
        if (!waiting && !DemoSession.Active) StartCoroutine(Authenticate());
    }

    private IEnumerator Authenticate()
    {
        waiting = true;
        while (SceneLoader.IsLoading) yield return null;
#if UNITY_IOS && !UNITY_EDITOR
        // GameKit owns a single native handler. Timeout stops waiting, not the native request.
        // Only this scene's coroutine can navigate, never a late native callback.
        if (!IsAuthenticated)
        {
            try
            {
                if (pending == null || pending.IsCompleted)
                {
                    pending = GKLocalPlayer.Authenticate();
                    pending.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GC] " + e.Message);
                pending = null;
            }

            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (pending != null && !pending.IsCompleted && Time.realtimeSinceStartup < deadline)
                yield return null;
        }
#endif
        waiting = false;
        if (DemoSession.Active) yield break;
        if (!IsAuthenticated || !SceneLoader.Load(mainMenuScene)) ShowRecovery();
    }

    private void ShowRecovery() => DemoModePopup.Open(popup, Connect);
}
