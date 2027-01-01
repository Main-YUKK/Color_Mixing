using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Simpan progres endless di device host: satu file JSON per room di persistentDataPath/Saves.
public static class SaveService
{
    public static string Dir => Path.Combine(Application.persistentDataPath, "Saves");
    private static string PathOf(string id) => Path.Combine(Dir, id + ".json");

    // Save yang sedang dimainkan (dipilih dari Saved Files). Null = game baru, file dibuat saat hari pertama selesai.
    public static SaveFile Active { get; private set; }

#if UNITY_EDITOR
    // id save palsu dari tombol tes di layar Saved Files (Editor saja). Save ini tidak pernah ditulis ke disk.
    public const string EditorDummyPrefix = "editor-dummy-";
#endif

    // Reload Domain dimatikan: static tidak reset sendiri saat Play berikutnya.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearOnPlay() => Active = null;

    private static bool InScope(SaveFile file) =>
        !DemoSession.Active && file != null && !string.IsNullOrEmpty(file.id) &&
        file.id == Path.GetFileName(file.id);

    public static void SetActive(SaveFile file)
    {
        if (file == null || InScope(file)) Active = file;
    }
    public static void ClearActive() => Active = null;

    // Semua save, yang terakhir diubah paling atas. File rusak dilewati.
    public static List<SaveFile> LoadAll()
    {
        var list = new List<SaveFile>();
        if (DemoSession.Active || !Directory.Exists(Dir)) return list;

        var files = new DirectoryInfo(Dir).GetFiles("*.json");
        Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));

        foreach (var f in files)
        {
            try
            {
                var save = JsonUtility.FromJson<SaveFile>(File.ReadAllText(f.FullName));
                if (save == null || save.id + ".json" != f.Name || save.nextDay < 1) continue;
                if (InScope(save)) list.Add(save);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] File rusak dilewati: {f.Name} ({e.Message})");
            }
        }
        return list;
    }

    // Dipanggil saat satu hari selesai: catat hari itu dan hari berikutnya.
    // Belum ada save aktif = game baru, jadi file dibuat dari room saat ini.
    public static void RecordDayCompleted(int day)
    {
        // Demo progress exists only in the running day cycle.
        if (DemoSession.Active) return;
        if (LobbyService.Instance != null && LobbyService.Instance.Mode == LobbyMode.Client) return;

        if (Active == null) Active = CreateFromLobby();
        if (!InScope(Active)) return;
        Active.completedDay = day;
        Active.nextDay = day + 1;
        Write(Active);
    }

    // Game over: sesi berikutnya mulai dari Day 1. File dan nama room tetap ada.
    public static void ResetActiveProgress()
    {
        if (!InScope(Active)) return;
        Active.completedDay = 0;
        Active.nextDay = 1;
        Write(Active);
    }

    public static void Rename(SaveFile file, string newName)
    {
        if (!InScope(file)) return;
        newName = (newName ?? "").Trim();
        if (newName.Length == 0) return;
        if (newName.Length > LobbyService.MaxRoomNameLength) newName = newName.Substring(0, LobbyService.MaxRoomNameLength);

        file.roomName = newName;
        Write(file);
    }

    public static void Delete(SaveFile file)
    {
        if (!InScope(file)) return;
        try { File.Delete(PathOf(file.id)); }
        catch (Exception e) { Debug.LogError("[Save] Gagal menghapus: " + e.Message); }

        if (Active != null && Active.id == file.id) Active = null;
    }

    private static SaveFile CreateFromLobby()
    {
        var lobby = LobbyService.Instance;
        var host = lobby != null ? lobby.Players.Find(p => p.isHost) : null;
        string hostName = host != null ? host.name : "Player";
        bool hasRoomName = lobby != null && !string.IsNullOrEmpty(lobby.RoomName);

        return new SaveFile
        {
            id = Guid.NewGuid().ToString("N"),
            roomName = hasRoomName ? lobby.RoomName : $"{hostName}'s Room",
            hostName = hostName,
        };
    }

    private static void Write(SaveFile file)
    {
#if UNITY_EDITOR
        // Rename / hari selesai pada save palsu cukup diubah di memori.
        if (file.id != null && file.id.StartsWith(EditorDummyPrefix)) return;
#endif
        try
        {
            Directory.CreateDirectory(Dir);
            string path = PathOf(file.id);
            string tmp = path + ".tmp";
            // tulis ke file sementara dulu supaya save lama tidak rusak kalau app tertutup di tengah.
            File.WriteAllText(tmp, JsonUtility.ToJson(file, true));
            File.Copy(tmp, path, true);
            File.Delete(tmp);
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Gagal menyimpan: " + e.Message);
        }
    }
}
