using UnityEngine;

// Menyesuaikan RectTransform dengan Screen.safeArea (notch / Dynamic Island / home indicator).
// Taruh di objek "SafeArea" di bawah Canvas; semua UI yang harus menempel ke tepi layar
// (tombol back, judul, dll.) dijadikan anak objek ini dan di-anchor ke sudut/tepinya.
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    private RectTransform rectTransform;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void OnEnable() => Apply(force: true);

    private void Update() => Apply(force: false);

    private void OnRectTransformDimensionsChange() => Apply(force: false);

    private void Apply(bool force)
    {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();

        Rect safe = Screen.safeArea;
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        if (!force && safe == lastSafeArea && screenSize == lastScreenSize) return;
        if (screenSize.x <= 0 || screenSize.y <= 0) return;

        lastSafeArea = safe;
        lastScreenSize = screenSize;

        // Anchor dalam rasio 0..1 terhadap Canvas, sehingga bekerja berapa pun CanvasScaler-nya.
        Vector2 min = safe.position;
        Vector2 max = safe.position + safe.size;
        min.x /= screenSize.x; min.y /= screenSize.y;
        max.x /= screenSize.x; max.y /= screenSize.y;

        rectTransform.anchorMin = min;
        rectTransform.anchorMax = max;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }
}
