using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class DemoEntryTests
{
    private static void CheckPopup(string instruction)
    {
        var popup = Object.FindAnyObjectByType<DemoModePopup>();
        Assert.IsNotNull(popup);
        Canvas.ForceUpdateCanvases();
        var labels = popup.GetComponentsInChildren<TMP_Text>();
        StringAssert.Contains(instruction, labels.Single(t => t.name == "Description").text);
        foreach (var label in labels)
        {
            label.ForceMeshUpdate();
            Assert.IsFalse(label.isTextOverflowing, label.text);
        }
    }

    private static string PauseDescription() =>
        PauseMenu.Instance.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "DescriptionText").text;

    private static void Tap(string name)
    {
        var button = GameObject.Find(name)?.GetComponent<Button>();
        Assert.IsNotNull(button, name);
        Assert.IsTrue(button.IsInteractable(), name);
        // A wired listener is insufficient if a loading canvas or another panel eats the tap.
        Canvas.ForceUpdateCanvases();
        var events = EventSystem.current;
        var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var pointer = new PointerEventData(events)
        {
            position = RectTransformUtility.WorldToScreenPoint(camera, button.transform.position)
        };
        var hits = new List<RaycastResult>();
        events.RaycastAll(pointer, hits);
        Assert.IsNotEmpty(hits, name);
        Assert.AreEqual(button, hits[0].gameObject.GetComponentInParent<Button>(),
            name + " blocked by " + hits[0].gameObject.name);
        button.onClick.Invoke();
    }

    private static IEnumerator Arrive(string scene)
    {
        float deadline = Time.realtimeSinceStartup + 15;
        while (SceneLoader.IsLoading || SceneManager.GetActiveScene().name != scene)
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, "Timed out entering " + scene);
            yield return null;
        }
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        var scene = SceneManager.GetActiveScene();
        // A skipped test never left the runner's own scene.
        if (scene.name.StartsWith("InitTestScene")) yield break;
        Time.timeScale = previousScale;
        if (testSavePath != null) System.IO.File.Delete(testSavePath);
        testSavePath = null;
        DemoSession.End();
        DemoSession.ConsumeRecovery();
        LobbyService.Instance.LeaveRoom();
        GameNet.BeginOffline();
        SceneManager.SetActiveScene(SceneManager.CreateScene("AfterDemoTests" + Time.frameCount));
        // The single-scene transitions replaced Unity Test Runner's default scene.
        yield return SceneManager.UnloadSceneAsync(scene);
        new GameObject("TestAudioListener", typeof(AudioListener));
    }

    [UnityTest]
    public IEnumerator Availability_ControlsMenuAndGameCenterRecovery()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return Arrive("MainMenu");
        Assert.AreEqual(DemoSession.Enabled, GameObject.Find("DemoModeButton") != null);
        var menu = Object.FindAnyObjectByType<MainMenuSession>();
        var prefab = (DemoModePopup)typeof(MainMenuSession).GetField("demoPopup",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(menu);
        if (!DemoSession.Enabled)
        {
            Assert.IsNull(DemoModePopup.Open(prefab));
            Assert.IsFalse(DemoSession.OpenLobby(false));
            Assert.IsFalse(DemoSession.OpenLobby(true));
            Assert.IsFalse(DemoSession.Active);
            Assert.IsFalse(SceneLoader.IsLoading);
            Tap("SavedFilesButton");
            yield return Arrive("SaveFiles");
            Tap("BackButton");
            yield return Arrive("MainMenu");
        }

        // The Editor authenticates automatically, so supply a retry callback.
        int attempts = 0;
        var popup = DemoModePopup.Open(prefab, () => attempts++);
        yield return null;
        CheckPopup("Game Center");
        var buttons = popup.GetComponentsInChildren<Button>();
        Assert.AreEqual(DemoSession.Enabled ? 2 : 1, buttons.Length);
        var message = popup.GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Description");
        Assert.AreEqual(DemoSession.Enabled, message.text.Contains("Demo Mode"));
        if (!DemoSession.Enabled)
            Assert.AreEqual(0f, ((RectTransform)buttons.Single().transform).anchoredPosition.x);
        Tap("ReconnectButton");
        Assert.AreEqual(1, attempts);
    }

    [UnityTest]
    public IEnumerator MenuToLobby_StartsWithOneDeviceAndThreeSlots()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return Arrive("MainMenu");
        Tap("DemoModeButton");
        yield return null;
        CheckPopup("Tuang warna dulu");
        Tap("CloseButton");
        yield return null;
        Assert.IsFalse(DemoSession.Active);
        Tap("DemoModeButton");
        yield return null;
        Tap("NewGameButton");
        yield return Arrive("Lobby");

        Assert.IsTrue(DemoSession.Current.OwnsNetwork);
        Assert.AreEqual(1, GameNet.Instance.PlayerCount);
        Assert.AreEqual(0, GameNet.Instance.LocalPlayerIndex);
        Assert.AreEqual(3, DemoSession.Current.Players.Count);
        Assert.AreEqual(2, Object.FindObjectsByType<Image>()
            .Count(i => i.name == "ReadyIcon"));
        Assert.IsNull(GameObject.Find("KickButton"));
        Assert.IsNull(LobbyService.Instance.CreateRoom());
        Assert.IsFalse(LobbyService.Instance.JoinRoom("12345"));
        Assert.AreEqual(LobbyMode.None, LobbyService.Instance.Mode);

        Tap("HelpButton");
        yield return Arrive("Tutorial");
        Tap("ExitButton");
        yield return Arrive("Lobby");
        Tap("PlayButton");
        yield return Arrive("ClientArrival");
        Assert.IsTrue(MatchStarter.InGame);
        Assert.IsFalse(MatchStarter.WaitingForGo);
        Assert.IsTrue(DayCycleManager.Instance.IsRunning);
        Assert.IsNotNull(GameSession.CurrentRequest);
        Assert.IsFalse(LobbyService.Instance.InGame);
        MatchSession.Leave();
        yield return Arrive("MainMenu");
        Assert.IsFalse(DemoSession.Active);
        Tap("HostRoomButton");
        yield return Arrive("Lobby");
        Assert.AreEqual(LobbyMode.Host, LobbyService.Instance.Mode);
        Tap("BackButton");
        yield return Arrive("MainMenu");
        Tap("DemoModeButton");
        yield return null;
        Tap("NewGameButton");
        yield return Arrive("Lobby");
        Assert.AreEqual(LobbyMode.None, LobbyService.Instance.Mode);
        Assert.IsTrue(DemoSession.Current.OwnsNetwork);
        Assert.IsNull(SaveService.Active);
        Assert.IsFalse(MatchStarter.InGame);
        Tap("BackButton");
        yield return Arrive("MainMenu");
    }

    [UnityTest]
    public IEnumerator Recovery_DemoBackReturnsToRetry()
    {
        Assert.IsTrue(DemoSession.OpenLobby(true));
        yield return Arrive("Lobby");
        Tap("BackButton");
        yield return Arrive("Init");
        Assert.IsFalse(DemoSession.Active);
        CheckPopup("Game Center");
        Tap("DemoModeButton");
        yield return null;
        Assert.IsNull(GameObject.Find("DemoProgressButton"));
        CheckPopup("Progres tidak disimpan");
        Tap("CloseButton");
        yield return null;
        Tap("DemoModeButton");
        yield return null;
        Tap("NewGameButton");
        yield return Arrive("Lobby");
        Tap("BackButton");
        yield return Arrive("Init");
        Tap("ReconnectButton");
        yield return Arrive("MainMenu");
        Assert.IsFalse(DemoSession.Active);
    }

    private string testSavePath;
    private float previousScale;

    [SetUp]
    public void SetUp()
    {
        previousScale = Time.timeScale;
        if (!DemoSession.Enabled && TestContext.CurrentContext.Test.MethodName != nameof(Availability_ControlsMenuAndGameCenterRecovery))
            Assert.Ignore("Demo gameplay is disabled in this build.");
    }

    private static IEnumerator Until(System.Func<bool> condition, string action, float timeout = 15)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition())
        {
            Assert.Less(Time.realtimeSinceStartup, deadline, action);
            yield return null;
        }
    }

    private static IEnumerator TapMix()
    {
        var button = GameObject.Find("MixButton").GetComponent<Button>();
        yield return Until(button.IsInteractable, "Pigment rotation alert closed");
        Tap("MixButton");
    }

    private static IEnumerator OpenMixing()
    {
        yield return Until(() => Object.FindAnyObjectByType<ClientRequestCardView>() != null, "Arrival");
        var card = Object.FindAnyObjectByType<ClientRequestCardView>();
        // Simulate the continuation tap without requiring a physical touch device.
        var callback = typeof(ClientRequestCardView).GetField("ContinueRequested",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        ((System.Action)callback.GetValue(card)).Invoke();
        yield return Until(() => ColorMixingController.Current != null, "Mixing");
        yield return null;
        Assert.IsTrue(Object.FindAnyObjectByType<DemoBotController>().enabled);
        Assert.IsTrue(ColorMixingController.Current.MixingBowl.IsEmpty);
    }

    [UnityTest]
    public IEnumerator Bots_ConfirmCancelRedoApply_ThenTimeoutAndRestart()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("Run without -nographics. Unity crashes in BatchRenderer when loading ColorMixing with the null graphics device.");
        Assert.IsTrue(DemoSession.OpenLobby(false));
        yield return Arrive("Lobby");
        Tap("PlayButton");
        yield return Arrive("ClientArrival");
        Time.timeScale = 3;
        var day = DayCycleManager.Instance;
        yield return OpenMixing();
        var mix = ColorMixingController.Current;
        var vote = ApplyRedoVoteController.Current;
        // Give the human red and a teammate blue. Several blue units would
        // improve this target, but one human pour permits only one response.
        var state = MixNet.Instance.HostState();
        state.RotationLeft = 30;
        Assert.IsTrue(state.SetSlots(new[] { 0, 1, 2, 3, 4, 1 }));
        mix.OnHostRotated();
        GameSession.CurrentRequest = new ClientRequest
        {
            targetColor = ColorMixer.Blend(mix.Palette, new[] { 1, 0, 3, 0, 0 })
        };
        yield return new WaitForSeconds(2.5f);
        Assert.IsTrue(mix.MixingBowl.IsEmpty, "Bots must wait for the human");
        mix.AddPigment(0, 0);
        var teammate = Object.FindAnyObjectByType<DemoBotController>();
        teammate.SendMessage("OnApplicationPause", true);
        yield return new WaitForSeconds(2f);
        Assert.AreEqual(1, mix.MixingBowl.TotalUnits);
        teammate.SendMessage("OnApplicationPause", false);
        yield return Until(() => mix.MixingBowl.TotalUnits == 2, "Bot response");
        Assert.AreEqual(1, mix.MixingBowl.PigmentUnits[2]);
        yield return new WaitForSeconds(2f);
        Assert.AreEqual(2, mix.MixingBowl.TotalUnits, "Bot pour triggered another pour");
        mix.AddPigment(0, 0);
        yield return Until(() => mix.MixingBowl.TotalUnits == 4, "Second response");
        mix.AddPigment(0, 0);
        yield return new WaitForSeconds(2f);
        Assert.AreEqual(2, mix.MixingBowl.PigmentUnits[2], "Bot exceeded its budget");
        state.RotationLeft = 0;
        yield return new WaitForSeconds(2.5f);
        Assert.AreEqual(5, mix.MixingBowl.TotalUnits, "Rotation triggered another pour");
        yield return TapMix();
        yield return Until(() => mix.ReadyCount == 2, "First teammate");
        yield return TapMix();
        yield return Until(() => mix.ReadyCount == 0, "Cancel");
        yield return TapMix();
        yield return Until(() => vote.IsVoting && GameObject.Find("RedoButton") != null, "Vote");
        Assert.AreEqual(Vote.None, vote.GetVote(1));
        Assert.AreEqual(Vote.None, vote.GetVote(2));
        var before = ClientTimer.Current.SecondsLeft;
        Tap("RedoButton");
        yield return Until(() => !vote.IsVoting, "Redo");
        Assert.IsTrue(mix.MixingBowl.IsEmpty);
        Assert.AreEqual(0, mix.ReadyCount);
        Assert.LessOrEqual(ClientTimer.Current.SecondsLeft, before);
        yield return new WaitForSeconds(2f);
        Assert.IsTrue(mix.MixingBowl.IsEmpty, "Redo must wait for a new human pour");

        // A controlled target exercises the real result calculation without editing the database.
        for (int i = 0; i < GameRules.YesToWinDay; i++)
        {
            if (i > 0) yield return OpenMixing();
            mix = ColorMixingController.Current;
            mix.AddPigment(0, 0);
            yield return TapMix();
            yield return Until(() => GameObject.Find("ApplyButton") != null, "Apply available");
            GameSession.CurrentRequest = new ClientRequest
            {
                targetColor = ColorMixer.Blend(mix.Palette, mix.MixingBowl.PigmentUnits)
            };
            Tap("ApplyButton");
            yield return Until(() => day.YesCount == i + 1, "Result feedback");
        }
        Assert.IsTrue(day.AwaitingNextDay);
        Assert.IsNull(SaveService.Active);
        yield return Until(() =>
        {
            Assert.IsNull(GameObject.Find("SavedProgressText"), "Demo displayed a save confirmation");
            return day.CurrentDay == 2 && !day.AwaitingNextDay;
        }, "Report");
        yield return OpenMixing();
        mix = ColorMixingController.Current;
        mix.AddPigment(0, 0);
        yield return TapMix();
        yield return Until(() => GameObject.Find("ApplyButton") != null, "Timeout during voting");
        var timer = ClientTimer.Current;
        yield return Until(() => timer.IsRunning && !timer.InIntro, "Timer countdown");
        PlayTestHelpers.SetField(timer, "remaining", 0.01f);
        yield return Until(() => day.TimeoutCount == 1, "Timeout penalty");
        Assert.AreEqual(2, day.Lives);
        Assert.IsTrue(ColorMixingController.Current == null);
        yield return OpenMixing();
        mix = ColorMixingController.Current;
        mix.AddPigment(0, 0);
        yield return TapMix();
        yield return Until(() => GameObject.Find("ApplyButton") != null, "Poor match");
        var applied = ColorMixer.Blend(mix.Palette, mix.MixingBowl.PigmentUnits);
        GameSession.CurrentRequest = new ClientRequest
        {
            targetColor = ScoreCalculator.MatchPercentage(applied, Color.black) < 50 ? Color.black : Color.white
        };
        Tap("ApplyButton");
        yield return Until(() => day.NoCount == 1, "Unhappy customer");
        Assert.AreEqual(1, day.Lives);
        day.OnClientTimeout();
        Assert.AreEqual(DayState.GameOver, day.State);
        Assert.IsNull(SaveService.Active);
        yield return null;
        Tap("BacktoLobbyButton");
        yield return Arrive("Lobby");
        Tap("PlayButton");
        yield return Arrive("ClientArrival");
        Assert.AreEqual(1, DayCycleManager.Instance.CurrentDay);
        Assert.AreEqual(3, DayCycleManager.Instance.Lives);
        yield return OpenMixing();
        ColorMixingController.Current.AddPigment(0, 0);
        yield return TapMix();
        PauseMenu.Open();
        StringAssert.Contains("Waktu tetap berjalan", PauseDescription());
        PauseMenu.Exit();
        yield return Arrive("MainMenu");
        Assert.IsFalse(DemoSession.Active);
        Assert.IsNull(Object.FindAnyObjectByType<DemoBotController>());
        Assert.IsNull(SaveService.Active);
        PauseMenu.Open();
        StringAssert.Contains("Ketika 1 player keluar", PauseDescription());
        PauseMenu.Close();
    }

    [UnityTest]
    public IEnumerator Demo_DoesNotSaveOrChangeMultiplayerProgress()
    {
        var online = new SaveFile { id = System.Guid.NewGuid().ToString("N"), roomName = "Online" };
        testSavePath = System.IO.Path.Combine(SaveService.Dir, online.id + ".json");
        SaveService.SetActive(online);
        SaveService.RecordDayCompleted(3);
        var before = System.IO.File.ReadAllText(testSavePath);

        Assert.IsTrue(DemoSession.OpenLobby(false));
        yield return Arrive("Lobby");
        Assert.IsNull(SaveService.Active);
        Assert.IsEmpty(SaveService.LoadAll());
        SaveService.SetActive(online);
        SaveService.RecordDayCompleted(1);
        SaveService.ResetActiveProgress();
        SaveService.Rename(online, "Demo");
        SaveService.Delete(online);
        Assert.IsNull(SaveService.Active);
        Assert.AreEqual(before, System.IO.File.ReadAllText(testSavePath));

        Tap("BackButton");
        yield return Arrive("MainMenu");
        Assert.AreEqual(4, SaveService.LoadAll().Single(s => s.id == online.id).nextDay);
        Tap("DemoModeButton");
        yield return null;
        Assert.IsNull(GameObject.Find("DemoProgressButton"));
        Tap("NewGameButton");
        yield return Arrive("Lobby");
        Tap("PlayButton");
        yield return Arrive("ClientArrival");
        Assert.AreEqual(1, DayCycleManager.Instance.CurrentDay);
        MatchSession.Leave();
        yield return Arrive("MainMenu");
    }
}
