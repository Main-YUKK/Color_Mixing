using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shared modal for the main menu and the unauthenticated Init scene.
public sealed class DemoModePopup : MonoBehaviour
{
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private Button reconnect;
    [SerializeField] private Button demo;
    [SerializeField] private Button newGame;
    [SerializeField] private Button close;

    private Action retry;

    public static DemoModePopup Open(DemoModePopup prefab, Action retry = null)
    {
        if (!DemoSession.Enabled && retry == null) return null;

        var popup = Instantiate(prefab);
        popup.retry = retry;
        popup.reconnect.onClick.AddListener(popup.Reconnect);
        if (DemoSession.Enabled)
        {
            popup.demo.onClick.AddListener(() => popup.Show(false));
            popup.newGame.onClick.AddListener(popup.StartDemo);
            popup.close.onClick.AddListener(popup.Back);
        }
        else
        {
            var rect = (RectTransform)popup.reconnect.transform;
            rect.anchoredPosition = new Vector2(0, rect.anchoredPosition.y);
        }
        popup.Show(retry != null);
        popup.StartCoroutine(popup.ShowCard());
        return popup;
    }

    private IEnumerator ShowCard()
    {
        var size = card.localScale;
        for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 0.16f)
        {
            card.localScale = size * Mathf.SmoothStep(0.94f, 1f, t);
            yield return null;
        }
        card.localScale = size;
    }

    private void Show(bool recovery)
    {
        title.text = recovery ? "Gagal Terhubung" : "Demo Mode";
        if (!recovery)
            description.text = "Main offline.\n2 bot akan membantu.";
        else
            description.text = DemoSession.Enabled
                ? "Game Center belum terhubung.\nCoba lagi atau main offline di Demo Mode."
                : "Game Center belum terhubung.\nHubungkan kembali untuk bermain.";
        reconnect.gameObject.SetActive(recovery);
        demo.gameObject.SetActive(recovery && DemoSession.Enabled);
        newGame.gameObject.SetActive(!recovery);
        close.gameObject.SetActive(!recovery);
    }

    private void StartDemo()
    {
        if (DemoSession.OpenLobby(retry != null)) gameObject.SetActive(false);
    }

    private void Back()
    {
        if (retry != null) Show(true);
        else Destroy(gameObject);
    }

    private void Reconnect()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
        retry();
    }
}
