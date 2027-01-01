using System.Collections.Generic;
using UnityEngine;

// A session owns one offline device. Only the lobby and gameplay use three player indices.
public sealed class DemoSession
{
    // Set to false before building to disable Demo Mode for everyone.
    public static bool Enabled => true;

    public static DemoSession Current { get; private set; }
    public static bool Active => Current != null;
    public static bool ReturnToRecovery { get; private set; }

    public IReadOnlyList<LobbyPlayer> Players { get; } = new[]
    {
        new LobbyPlayer { name = "Kamu", isHost = true, isLocal = true },
        new LobbyPlayer { name = "Bot 1", isReady = true },
        new LobbyPlayer { name = "Bot 2", isReady = true }
    };

    // Alternate the decisive teammate across attempts, including successive customers.
    public int FirstBot { get; private set; }
    public void AdvanceBot() => FirstBot = 1 - FirstBot;

    private readonly GameNet network;
    private readonly bool fromRecovery;
    public bool OwnsNetwork => GameNet.Instance == network && network.IsOffline;

    private DemoSession(bool fromRecovery)
    {
        this.fromRecovery = fromRecovery;
        network = GameNet.Instance;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Current = null;
        ReturnToRecovery = false;
    }

    public static bool OpenLobby(bool fromRecovery)
    {
        if (!Enabled || Active || SceneLoader.IsLoading || MatchStarter.WaitingForGo || MatchStarter.InGame)
            return false;

        // SceneLoader starts with a fade, so the session is installed before Lobby awakens.
        if (!SceneLoader.Load("Lobby")) return false;
        LobbyService.Instance?.LeaveRoom();
        SaveService.ClearActive();
        GameSession.StartRun(1);
        GameNet.BeginOffline();
        Current = new DemoSession(fromRecovery);
        return true;
    }

    public static string ExitDestination(string defaultScene)
    {
        if (!Active || defaultScene != "MainMenu") return defaultScene;
        return Current.fromRecovery || !GameCenterLogin.IsAuthenticated ? "Init" : defaultScene;
    }

    public static void End(bool returnToRecovery = false)
    {
        if (!Active) return;
        MatchStarter.EndGame();
        if (Current.OwnsNetwork) GameNet.End();
        SaveService.ClearActive();
        GameSession.StartRun(1);
        Current = null;
        ReturnToRecovery = returnToRecovery;
    }

    public static bool ConsumeRecovery()
    {
        bool pending = ReturnToRecovery;
        ReturnToRecovery = false;
        return pending;
    }
}
