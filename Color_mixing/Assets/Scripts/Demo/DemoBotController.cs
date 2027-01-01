using UnityEngine;

// One component per additive mixing scene. A single countdown avoids queued
// actions surviving a rotation, cancellation, timeout or scene change.
[RequireComponent(typeof(ColorMixingController), typeof(ApplyRedoVoteController))]
public sealed class DemoBotController : MonoBehaviour
{
    [SerializeField, Min(1)] private int unitsPerBot = 2;
    [SerializeField, Min(0)] private float firstPourDelay = 1.2f;
    [SerializeField, Min(0.1f)] private float pourInterval = 0.85f;
    [SerializeField, Min(0)] private float rotationDelay = 1.5f;
    [SerializeField, Min(0)] private float confirmDelay = 0.4f;
    [SerializeField, Min(0)] private float voteDelay = 0.45f;

    private enum Phase { Pour, Confirm, Vote }
    private Phase phase;
    private float delay;
    private readonly int[] remaining = new int[2];
    private readonly int[] pigments = new int[4];
    private int preferredBot;
    private DemoSession owner;
    private ColorMixingController mixing;
    private ApplyRedoVoteController voting;
    private DayCycleManager day;
    private ClientTimer timer;
    private bool suspended;
    private bool responsePending;

    private void Start()
    {
        owner = DemoSession.Current;
        if (owner == null || !owner.OwnsNetwork)
        {
            enabled = false;
            return;
        }

        mixing = GetComponent<ColorMixingController>();
        voting = GetComponent<ApplyRedoVoteController>();
        day = DayCycleManager.Instance;
        timer = ClientTimer.Current;
        if (day == null || timer == null)
        {
            enabled = false;
            return;
        }

        mixing.Poured += OnPoured;
        mixing.Rotated += OnRotated;
        timer.Stopped += Stop;
        timer.TimedOut += Stop;
        day.OnClientRequested += Stop;
        StartAttempt();
    }

    // Slots 0 and 1 belong to the human. Rapid taps share one response,
    // so holding a bottle cannot queue up a sequence of automatic pours.
    private void OnPoured(int pigment, int slot)
    {
        if (slot < 0 || slot > 1 || remaining[0] + remaining[1] == 0) return;
        responsePending = true;
        bool first = remaining[0] == unitsPerBot && remaining[1] == unitsPerBot;
        delay = Mathf.Max(delay, first ? firstPourDelay : pourInterval);
    }

    // Allow the bottle swap to finish before using the newly dealt colors.
    private void OnRotated()
    {
        if (phase == Phase.Pour) delay = Mathf.Max(delay, rotationDelay);
    }

    private void Stop() => enabled = false;

    private void OnDisable()
    {
        if (mixing != null)
        {
            mixing.Poured -= OnPoured;
            mixing.Rotated -= OnRotated;
        }
        if (timer != null)
        {
            timer.Stopped -= Stop;
            timer.TimedOut -= Stop;
        }
        if (day != null) day.OnClientRequested -= Stop;
    }

    private void OnApplicationPause(bool paused) => suspended = paused;

    private void StartAttempt()
    {
        phase = Phase.Pour;
        responsePending = false;
        delay = 0;
        remaining[0] = remaining[1] = unitsPerBot;
        preferredBot = owner.FirstBot;
    }

    private void LateUpdate()
    {
        if (suspended || Time.deltaTime <= 0 || SceneLoader.IsLoading) return;
        if (owner != DemoSession.Current || !owner.OwnsNetwork || !MatchStarter.InGame ||
            day == null || !day.IsRunning || day.State != DayState.Mixing ||
            mixing != ColorMixingController.Current || voting != ApplyRedoVoteController.Current)
            return;

        // Resolve at most one action per frame, even on resume.
        delay -= Mathf.Min(Time.deltaTime, 0.1f);
        bool urgent = timer.IsRunning && timer.SecondsLeft <= 3f;
        if (voting.IsVoting)
        {
            Vote vote = voting.GetVote(0);
            if (vote == Vote.None) return;
            if (phase != Phase.Vote)
            {
                phase = Phase.Vote;
                delay = voteDelay;
            }
            if (delay > 0 && !urgent) return;

            // The first matching vote closes the normal two-of-three majority.
            int player = owner.FirstBot + 1;
            owner.AdvanceBot();
            voting.CastVote(player, vote);
            if (vote == Vote.Redo && !voting.IsVoting) StartAttempt();
            return;
        }

        if (mixing.IsMixConfirmed || voting.IsApplied) return;
        if (mixing.IsReady(0))
        {
            responsePending = false;
            if (phase != Phase.Confirm)
            {
                phase = Phase.Confirm;
                delay = confirmDelay;
            }
            if (delay > 0 && !urgent) return;
            int first = owner.FirstBot + 1;
            mixing.SetReady(mixing.IsReady(first) ? 3 - first : first, true);
            delay = confirmDelay;
            return;
        }

        if (phase == Phase.Confirm)
        {
            // Human cancelled before the last teammate confirmed.
            for (int p = 1; p <= 2; p++)
                if (mixing.IsReady(p)) mixing.SetReady(p, false);
            phase = Phase.Pour;
            delay = pourInterval;
        }
        if (!responsePending || delay > 0 || GameSession.CurrentRequest == null) return;
        // Spend this response even if no pigment helps. Rotation alone never triggers another.
        responsePending = false;
        for (int i = 0; i < pigments.Length; i++)
            pigments[i] = mixing.GetPigment(1 + i / 2, i % 2);

        int action = DemoBotPolicy.Choose(mixing.Palette, GameSession.CurrentRequest.targetColor,
            mixing.MixingBowl.PigmentUnits, pigments, remaining, preferredBot);
        if (action < 0) return;
        int bot = action / 2;
        mixing.AddPigment(bot + 1, action % 2);
        remaining[bot]--;
        preferredBot = 1 - bot;
    }
}
