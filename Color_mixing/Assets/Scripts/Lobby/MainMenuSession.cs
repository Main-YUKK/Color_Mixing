using UnityEngine;

public class MainMenuSession : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button demoButton;
    [SerializeField] private RectTransform savedFilesButton;
    [SerializeField] private DemoModePopup demoPopup;
    private DemoModePopup openPopup;

    private void ShowDemo()
    {
        if (openPopup == null && !SceneLoader.IsLoading)
            openPopup = DemoModePopup.Open(demoPopup);
    }

    private void Awake()
    {
        if (demoButton == null) return;
        demoButton.gameObject.SetActive(DemoSession.Enabled);
        if (DemoSession.Enabled)
            demoButton.onClick.AddListener(ShowDemo);
        else if (savedFilesButton != null)
            savedFilesButton.anchoredPosition = Vector2.Lerp(savedFilesButton.anchoredPosition,
                ((RectTransform)demoButton.transform).anchoredPosition, 0.5f);
    }

    private void Start()
    {
        DemoSession.End();
        MatchStarter.EndGame();
#if !UNITY_EDITOR
        GameNet.End();   // sesi game dari match sebelumnya (kalau ada) ikut ditutup
#endif
        SaveService.ClearActive();

        if (LobbyService.Instance != null)
        {
            LobbyService.Instance.LeaveRoom();
        }
    }
}
