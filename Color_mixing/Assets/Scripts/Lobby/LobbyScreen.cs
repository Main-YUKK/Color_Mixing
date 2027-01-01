using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyScreen : MonoBehaviour
{
    [Header("Teks")]
    [SerializeField] private TMP_Text roomNameText;
    [SerializeField] private TMP_Text roomCodeText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private GameObject statusFrame;             // StatusTextFrame (parent StatusText), hanya tampil di host sebelum Play muncul

    [Header("Slot (kiri, tengah=host, kanan)")]
    [SerializeField] private PlayerSlotView leftSlot;
    [SerializeField] private PlayerSlotView hostSlot;
    [SerializeField] private PlayerSlotView rightSlot;

    [Header("Tombol")]
    [SerializeField] private Button playButton;                  // hanya tampil di host
    [SerializeField] private Button readyButton;                 // hanya tampil di client
    [SerializeField] private TMP_Text readyButtonLabel;          // opsional: "Ready", disembunyikan setelah ready

    [Header("Sprite Ready Button")]
    [SerializeField] private Sprite readySprite;                 // belum ready (bisa ditekan)
    [SerializeField] private Sprite waitingSprite;               // sudah ready, pemain lain belum semua ready (waitingMessage)
    [SerializeField] private Sprite waitingHostSprite;           // sudah ready, semua ready, tunggu host (waitingHostMessage)
    [Tooltip("Pengali ukuran sprite waitingMessage. Kedua pesan tunggu (waiting & waitingHost) memakai ukuran ini supaya sama persis. Hanya berlaku saat pesan tampil; ukuran ReadyButton biasa tidak berubah.")]
    [SerializeField, Min(0.1f)] private float waitingScale = 1.5f;

    [Header("Edit nama room (khusus host)")]
    [SerializeField] private Button editRoomNameButton;          // ikon pensil
    [SerializeField] private TMP_InputField roomNameInput;       // awalnya boleh aktif, dimatikan otomatis
    [Tooltip("Font teks yang diketik & placeholder. Kosong = pakai font yang sudah terpasang di RoomNameInput.")]
    [SerializeField] private TMP_FontAsset roomNameFont;
    [Tooltip("Ukuran kartu putih (pill) saat mengetik nama room, dalam unit canvas.")]
    [SerializeField] private Vector2 roomNameInputSize = new Vector2(1180f, 115f);
    [SerializeField] private float roomNameFontSize = 72f;

    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private const string HostLeftAlertPrefab = "HostLeftLobby";   // Resources/Alerts/HostLeftLobby.prefab

    // Harus sama dengan LobbyService.RequiredPlayers (ubah ke 2 kalau tes dengan 2 device).
    private const int RequiredPlayers = 3;

    [Header("Mulai game")]
    [SerializeField] private string gameSceneName = "ClientArrival";

    private LobbyService service;
    private RectTransform readyRect;        // RectTransform ReadyButton
    private Vector2 readyOriginalSize;      // ukuran asli ReadyButton (dipulihkan saat belum ready)
    private bool leaving;   // mencegah LoadScene dua kali

    private void Start()
    {
        MatchStarter.EndGame();   // masuk lobby dari jalur mana pun = game sebelumnya selesai
        AutoWireMissingReferences();
        CheckReferences();
        SyncStatusFrameSize();

        if (DemoSession.Active)
        {
            ShowDemoLobby(DemoSession.Current);
            return;
        }

        service = LobbyService.Instance;
        if (service == null)
        {
            Debug.LogError("[LobbyScreen] LobbyService.Instance kosong. Cek error compile di LobbyService.cs.");
            return;
        }

        // Room device ini sudah ditutup saat layar lobby belum terbuka (mis. host hilang di tengah game).
        // Tampilkan alasannya dan keluar. Tanpa ini, Mode None di bawah membuat device ini diam-diam jadi host
        // room baru dengan kode acak.
        if (service.Mode == LobbyMode.None && !string.IsNullOrEmpty(service.ClosedWhileAway))
        {
            string reason = service.ClosedWhileAway;
            service.ClearClosedWhileAway();
            HandleRoomClosed(reason);
            return;
        }

        // Masuk lobby tanpa Join dulu = host baru. Client sudah punya Mode.Client dari JoinRoom().
        if (service.Mode == LobbyMode.None)
        {
            service.CreateRoom();
        }

        Debug.Log($"[LobbyScreen] Mode={service.Mode}, RoomCode={service.RoomCode}");

#if !UNITY_EDITOR
        // Di device: pesan game lewat match Game Center ini. Dipasang sekali, dipakai ulang sampai keluar ke menu.
        GameKitTransport.EnsureSession(service.GameLink);
#endif

        if (readyButton != null)
        {
            readyButton.onClick.AddListener(OnReadyClicked);
            readyRect = readyButton.transform as RectTransform;
            if (readyRect != null) readyOriginalSize = readyRect.sizeDelta;
        }

        if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
        if (editRoomNameButton != null) editRoomNameButton.onClick.AddListener(OnEditRoomNameClicked);
        if (roomNameInput != null)
        {
            roomNameInput.characterLimit = LobbyService.MaxRoomNameLength;
            StyleRoomNameInput();
            roomNameInput.onEndEdit.AddListener(OnRoomNameEndEdit);
            roomNameInput.gameObject.SetActive(false);
        }

        if (leftSlot != null) leftSlot.OnKickClicked += HandleKick;
        if (hostSlot != null) hostSlot.OnKickClicked += HandleKick;
        if (rightSlot != null) rightSlot.OnKickClicked += HandleKick;

        service.OnPlayersChanged += Refresh;
        service.OnRoomClosed += HandleRoomClosed;
        Refresh();
    }

    private void ShowDemoLobby(DemoSession demo)
    {
        // Use the normal roster visuals without subscribing to room events or enabling kicks.
        hostSlot.Show(demo.Players[0], false);
        leftSlot.Show(demo.Players[1], false);
        rightSlot.Show(demo.Players[2], false);
        roomNameText.text = "Demo Mode";
        roomCodeText.enableAutoSizing = true;
        roomCodeText.fontSizeMax = 50;
        roomCodeText.fontSizeMin = 32;
        roomCodeText.text = "Kamu + 2 bot";
        if (editRoomNameButton != null)
        {
            editRoomNameButton.gameObject.SetActive(false);
            CenterRoomTitle(false);
        }
        if (roomNameInput != null) roomNameInput.gameObject.SetActive(false);
        (statusFrame != null ? statusFrame : statusText.gameObject).SetActive(false);
        readyButton.gameObject.SetActive(false);
        playButton.gameObject.SetActive(true);
        playButton.interactable = demo.OwnsNetwork;
        playButton.onClick.AddListener(OnPlayClicked);
    }

    private void OnDestroy()
    {
        if (readyButton != null) readyButton.onClick.RemoveListener(OnReadyClicked);
        if (playButton != null) playButton.onClick.RemoveListener(OnPlayClicked);
        if (editRoomNameButton != null) editRoomNameButton.onClick.RemoveListener(OnEditRoomNameClicked);
        if (roomNameInput != null) roomNameInput.onEndEdit.RemoveListener(OnRoomNameEndEdit);

        if (leftSlot != null) leftSlot.OnKickClicked -= HandleKick;
        if (hostSlot != null) hostSlot.OnKickClicked -= HandleKick;
        if (rightSlot != null) rightSlot.OnKickClicked -= HandleKick;

        if (service == null) return;
        service.OnPlayersChanged -= Refresh;
        service.OnRoomClosed -= HandleRoomClosed;
    }

    // Dipanggil dari BackButton (On Before Back)
    public void LeaveRoom()
    {
        if (!DemoSession.Active) LobbyService.Instance.LeaveRoom();
    }

    private void HandleRoomClosed(string reason)
    {
        if (leaving) return;
        leaving = true;

        // Host keluar: tampilkan alert dan tetap di lobby. Pindah ke main menu hanya setelah tombol Oke ditekan
        // (tanpa batas waktu: seconds = tak hingga).
        if (reason == LobbyService.HostLeftReason)
        {
            AlertService.Show(HostLeftAlertPrefab, 1, () => SceneLoader.Load(mainMenuSceneName),
                float.PositiveInfinity, fallbackText: "Host sudah pergi. Kamu bakal dipindah ke Home ya");
            return;
        }

        // TODO (tiket ML-6): tampilkan alert popup di main menu memakai alasan ini
        // (termasuk "Kamu dikeluarkan oleh host.").
        SceneLoader.Load(mainMenuSceneName);
    }

    // ---------- Aksi tombol ----------

    // Ready satu arah: sekali tekan = ready (ReadyIcon menyala di semua device), tidak bisa dibatalkan.
    private void OnReadyClicked()
    {
        if (service == null || !service.CanSetReady || service.IsLocalReady) return;
        service.MarkReady();

        // Perbarui tampilan tombol langsung di device ini
        // (jaga-jaga kalau OnPlayersChanged tidak terpanggil untuk perubahan lokal).
        Refresh();
    }

    private void HandleKick(LobbyPlayer player)
    {
        if (player == null) return;
        service.KickPlayer(player.name);
    }

    private void OnEditRoomNameClicked()
    {
        if (service == null || service.Mode != LobbyMode.Host || roomNameInput == null) return;

        roomNameInput.gameObject.SetActive(true);
        // Mulai dari nama yang sedang tampil (termasuk default "Ruang <host>") supaya isi kartu sama dengan judul.
        string current = service.RoomName;
        if (string.IsNullOrEmpty(current))
        {
            var host = service.Players.Find(p => p.isHost);
            current = host != null ? $"Ruang {host.name}" : "";
        }
        Refresh();
        PillInputStyle.BeginEdit(this, roomNameInput, current, LobbyService.MaxRoomNameLength);
    }

    // Tampilan mode edit nama room: kartu putih (pill) di posisi judul, teks di tengah. Lihat PillInputStyle.
    private void StyleRoomNameInput()
    {
        PillInputStyle.Apply(roomNameInput, roomNameFont, roomNameInputSize, roomNameFontSize,
            TextAlignmentOptions.Center);
    }

    // Keyboard ditutup / fokus hilang: simpan nama (kosong = kembali ke default), lalu sembunyikan input.
    private void OnRoomNameEndEdit(string text)
    {
        if (service != null) service.SetRoomName(text);
        if (roomNameInput != null) roomNameInput.gameObject.SetActive(false);
        Refresh();
    }

    // ---------- Tampilan ----------

    private void Refresh()
    {
        if (service == null) return;

        var players = service.Players;
        bool isHost = service.Mode == LobbyMode.Host;
        bool isClient = service.Mode == LobbyMode.Client;

        var host = players.Find(p => p.isHost);

        // Urutan slot ditentukan host (urutan datang), jadi P2/P3 tidak bertukar tempat
        // ketika ada pemain baru dan posisinya sama di semua device.
        var others = service.GetOthersInSlotOrder();

        if (roomCodeText != null)
            roomCodeText.text = $"Kode Ruang: {service.RoomCode}";

        bool editing = roomNameInput != null && roomNameInput.gameObject.activeSelf;

        if (roomNameText != null)
        {
            roomNameText.gameObject.SetActive(!editing);

            if (host == null)
                roomNameText.text = "Bergabung...";
            else if (!string.IsNullOrEmpty(service.RoomName))
                roomNameText.text = service.RoomName;
            else
                roomNameText.text = $"Ruang {Shorten(host.name)}";
        }

        if (editRoomNameButton != null)
        {
            bool showPencil = isHost && !editing && roomNameInput != null;
            editRoomNameButton.gameObject.SetActive(showPencil);
            CenterRoomTitle(showPencil);
        }

        // Frame status hanya di host, dan disembunyikan saat Play sudah bisa ditekan (posisinya sama dengan PlayButton).
        bool showStatus = isHost && !service.CanStart;
        if (statusFrame != null) statusFrame.SetActive(showStatus);
        else if (statusText != null) statusText.gameObject.SetActive(showStatus);

        if (statusText != null)
        {
            bool allReady = players.TrueForAll(p => p.isHost || p.isReady);

            if (players.Count < RequiredPlayers)
                statusText.text = $"Perlu total ({players.Count}/{RequiredPlayers}) pemain untuk mulai";
            else if (!allReady)
                statusText.text = "Menunggu semua pemain siap";
            else
                statusText.text = isHost ? "Semua sudah siap! Tekan Play untuk mulai." : "Menunggu host memulai game...";
        }

        // Slot: ReadyIcon / Kick diatur di PlayerSlotView.Show() berdasarkan LobbyPlayer.isReady.
        if (hostSlot != null) hostSlot.Show(host, isHost);
        if (leftSlot != null) leftSlot.Show(others.Count > 0 ? others[0] : null, isHost, "Pemain 2");
        if (rightSlot != null) rightSlot.Show(others.Count > 1 ? others[1] : null, isHost, "Pemain 3");

        // Client: ReadyButton (aktif setelah host terdengar). Setelah ditekan, gambarnya diganti pesan tunggu
        // dan tombol tidak bisa ditekan lagi. Host: PlayButton (aktif kalau semua siap).
        if (readyButton != null)
        {
            bool localReady = isClient && service.IsLocalReady;

            readyButton.gameObject.SetActive(isClient);
            // enabled=false (bukan interactable=false) supaya gambar pesan tidak ikut diwarnai abu-abu.
            readyButton.enabled = !localReady;
            readyButton.interactable = service.CanSetReady;

            var img = readyButton.image;
            if (img != null)
            {
                Sprite target = readySprite;
                if (localReady)
                    target = service.AllClientsReady ? waitingHostSprite : waitingSprite;

                if (target != null) img.sprite = target;
                img.preserveAspect = true;   // rasio gambar selalu terkunci (ukuran ReadyButton = ukuran asli sprite)

                // Kedua pesan tunggu memakai ukuran waitingMessage (ukuran sprite x waitingScale) supaya sama persis.
                // Sprite waitingHostMessage harus seresolusi waitingMessage (909x221); kalau lebih kecil, ia di-upscale
                // ke ukuran ini dan tampak blur. Ukuran ReadyButton biasa dikembalikan ke nilai awal.
                if (readyRect != null)
                {
                    Sprite sizeSource = waitingSprite != null ? waitingSprite : target;
                    readyRect.sizeDelta = (localReady && sizeSource != null)
                        ? sizeSource.rect.size * waitingScale
                        : readyOriginalSize;
                }
            }

            if (readyButtonLabel != null)
            {
                readyButtonLabel.text = "Siap";
                readyButtonLabel.gameObject.SetActive(!localReady);
            }
        }

        if (playButton != null)
        {
            // Play baru muncul saat bisa ditekan; sebelumnya tempatnya dipakai frame status.
            playButton.gameObject.SetActive(isHost && service.CanStart);
            playButton.interactable = service.CanStart;
        }
    }

    // Host menekan Play: semua device memuat scene game bersamaan (START -> SCENE_READY -> GO).
    private void OnPlayClicked()
    {
        if (DemoSession.Active)
        {
            if (DemoSession.Current.OwnsNetwork && MatchStarter.HostStart(gameSceneName, 1))
                playButton.interactable = false;
            return;
        }
        if (service == null || !service.CanStart) return;

        int day = SaveService.Active != null ? SaveService.Active.nextDay : 1;
        if (MatchStarter.HostStart(gameSceneName, day)) return;

        // Belum ada sesi jaringan (device sebelum transport Game Center terpasang): mulai sendiri seperti sebelumnya.
        if (GameNet.Instance == null) SceneLoader.Load(gameSceneName);
    }

    // Frame status host ("Perlu total ... pemain") dibuat seukuran pesan tunggu client (sprite waitingMessage x waitingScale),
    // supaya kedua alert sama besar. Jarak teks ke tepi frame ikut diskalakan dengan proporsi yang sama.
    private void SyncStatusFrameSize()
    {
        if (statusFrame == null || waitingSprite == null) return;

        var frameRect = statusFrame.transform as RectTransform;
        if (frameRect == null || frameRect.sizeDelta.x <= 0f) return;

        Vector2 target = waitingSprite.rect.size * waitingScale;
        float factor = target.x / frameRect.sizeDelta.x;
        frameRect.sizeDelta = target;

        if (statusText != null) statusText.rectTransform.sizeDelta *= factor;
    }

    private static string Shorten(string name, int maxLength = 14)
    {
        if (string.IsNullOrEmpty(name)) return "Pemain";
        return name.Length <= maxLength ? name : name.Substring(0, maxLength) + "…";
    }

    // Kalau referensi di Inspector masih kosong, cari objeknya berdasarkan NAMA di scene
    // (nama sesuai Hierarchy: PlayButton, ReadyButton, EditNameButton, RoomNameInput).
    // Tanpa ini, tombol yang referensinya kosong tidak pernah disembunyikan/ditampilkan oleh script,
    // sehingga ReadyButton tetap terlihat di host.
    private void AutoWireMissingReferences()
    {
        if (playButton == null) playButton = FindInScene<Button>("PlayButton");
        if (readyButton == null) readyButton = FindInScene<Button>("ReadyButton");
        if (editRoomNameButton == null) editRoomNameButton = FindInScene<Button>("EditNameButton");
        if (roomNameInput == null) roomNameInput = FindInScene<TMP_InputField>("RoomNameInput");
        if (statusFrame == null)
        {
            var frame = FindInScene<RectTransform>("StatusTextFrame");
            if (frame != null) statusFrame = frame.gameObject;
        }
        if (readyButtonLabel == null && readyButton != null)
            readyButtonLabel = readyButton.GetComponentInChildren<TMP_Text>(true);
    }

    private static T FindInScene<T>(string objectName) where T : Component
    {
        var all = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var c in all)
            if (c.gameObject.name == objectName) return c;
        return null;
    }

    private void CheckReferences()
    {
        var missing = new List<string>();
        if (roomNameText == null) missing.Add("Room Name Text");
        if (roomCodeText == null) missing.Add("Room Code Text");
        if (statusText == null) missing.Add("Status Text");
        if (leftSlot == null) missing.Add("Left Slot");
        if (hostSlot == null) missing.Add("Host Slot");
        if (rightSlot == null) missing.Add("Right Slot");
        if (playButton == null) missing.Add("Play Button (objek 'PlayButton' harus punya komponen Button)");
        if (readyButton == null) missing.Add("Ready Button (objek 'ReadyButton' harus punya komponen Button)");

        if (missing.Count > 0)
            Debug.LogError("[LobbyScreen] Referensi wajib yang kosong: " + string.Join(", ", missing), this);

        // PlayButton disembunyikan di client, jadi semua anaknya ikut hilang.
        if (readyButton != null && playButton != null && readyButton.transform.IsChildOf(playButton.transform))
            Debug.LogError("[LobbyScreen] ReadyButton berada di dalam PlayButton, jadi tidak akan terlihat di client. Pindahkan ReadyButton keluar dari PlayButton di Hierarchy.", this);

        // Sprite untuk pergantian gambar tombol Ready -> pesan tunggu.
        if (readySprite == null || waitingSprite == null || waitingHostSprite == null)
            Debug.LogWarning("[LobbyScreen] Ready Sprite / Waiting Sprite / Waiting Host Sprite belum lengkap di Inspector, gambar tombol Ready tidak akan berganti dengan benar.", this);

        // Opsional: tanpa ini fitur ganti nama room saja yang tidak aktif (ikon pensil disembunyikan).
        if (editRoomNameButton == null || roomNameInput == null)
            Debug.LogWarning("[LobbyScreen] Fitur edit nama room nonaktif: Edit Room Name Button / Room Name Input belum ada.", this);
    }

    // Judul tetap di tengah layar: saat pensil tampil, padding kiri sebesar (spacing + lebar pensil) mengimbangi pensil di kanan.
    // Tanpa pensil (client / mode edit) padding 0, supaya judul tidak bergeser.
    private void CenterRoomTitle(bool pencilVisible)
    {
        var group = editRoomNameButton.transform.parent != null
            ? editRoomNameButton.transform.parent.GetComponent<HorizontalLayoutGroup>()
            : null;
        if (group == null) return;

        int left = 0;
        if (pencilVisible)
        {
            var le = editRoomNameButton.GetComponent<LayoutElement>();
            float width = le != null && le.preferredWidth > 0f
                ? le.preferredWidth
                : ((RectTransform)editRoomNameButton.transform).rect.width;
            left = Mathf.RoundToInt(group.spacing + width);
        }

        if (group.padding.left == left) return;
        group.padding = new RectOffset(left, group.padding.right, group.padding.top, group.padding.bottom);
    }
}
