using NUnit.Framework;

// Lobby selama dan sesudah game: ready dikosongkan saat game selesai.
public class LobbyInGameTests
{
    private LobbyService lobby;
    private int changes;
    private void CountChange() => changes++;

    [SetUp]
    public void SetUp()
    {
        lobby = LobbyService.Instance;
        Assert.IsNotNull(lobby);
        lobby.LeaveRoom();
        lobby.CreateRoom("12345");
        Assert.AreEqual(LobbyMode.Host, lobby.Mode);
        lobby.Players.Add(new LobbyPlayer { name = "A", isReady = true });
        lobby.Players.Add(new LobbyPlayer { name = "B", isReady = true });
        changes = 0;
        lobby.OnPlayersChanged += CountChange;
    }

    [TearDown]
    public void TearDown()
    {
        lobby.OnPlayersChanged -= CountChange;
        lobby.LeaveRoom();
    }

    [Test]
    public void GameStart_KeepsReadyTicks()
    {
        lobby.SetInGame(true);

        Assert.IsTrue(lobby.InGame);
        Assert.IsTrue(lobby.Players.TrueForAll(p => p.isHost || p.isReady));
    }

    [Test]
    public void GameEnd_ClearsEveryReadyTick()
    {
        lobby.SetInGame(true);
        lobby.SetInGame(false);

        Assert.IsFalse(lobby.InGame);
        Assert.IsTrue(lobby.Players.TrueForAll(p => !p.isReady));
    }

    [Test]
    public void GameEnd_NotifiesTheLobbyScreen()
    {
        lobby.SetInGame(true);
        Assert.AreEqual(0, changes);

        lobby.SetInGame(false);

        Assert.AreEqual(1, changes);
    }

    [Test]
    public void EndGame_WhenNoGameWasRunning_ChangesNothing()
    {
        MatchStarter.EndGame();

        Assert.AreEqual(0, changes);
        Assert.IsTrue(lobby.Players.Exists(p => p.isReady), "tanpa game, centang ready tidak disentuh");
    }

    [Test]
    public void GameEnd_WithoutRoom_DoesNotNotify()
    {
        lobby.LeaveRoom();
        lobby.SetInGame(true);
        lobby.SetInGame(false);
        Assert.AreEqual(0, changes);
    }

    [Test]
    public void LeavingTheRoom_ResetsTheFlag()
    {
        lobby.SetInGame(true);

        lobby.LeaveRoom();

        Assert.IsFalse(lobby.InGame);
    }
}
