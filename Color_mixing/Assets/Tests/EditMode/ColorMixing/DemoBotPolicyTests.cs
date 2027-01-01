using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class DemoBotPolicyTests
{
    private PigmentPalette palette;

    [SetUp]
    public void SetUp() =>
        palette = AssetDatabase.LoadAssetAtPath<PigmentPalette>("Assets/Data/PigmentPalette.asset");

    [Test]
    public void EmptyBowl_WaitsEvenWhenABotHasTheTarget()
    {
        Assert.AreEqual(-1, DemoBotPolicy.Choose(palette, Color.blue, new int[5],
            new[] { 2, 4, 3, 1 }, new[] { 2, 2 }, 0));
    }

    [Test]
    public void ExactMatch_WaitsAndDoesNotChangeTheBowl()
    {
        int[] bowl = { 0, 0, 2, 1, 0 };
        var target = ColorMixer.Blend(palette, bowl);
        Assert.AreEqual(-1, DemoBotPolicy.Choose(palette, target, bowl,
            new[] { 2, 4, 3, 1 }, new[] { 2, 2 }, 0));
        CollectionAssert.AreEqual(new[] { 0, 0, 2, 1, 0 }, bowl);
    }

    [Test]
    public void RotationAndBudget_UseOnlyTheCurrentLegalSlots()
    {
        int[] bowl = { 1, 0, 0, 0, 0 };
        var purple = ColorMixer.Blend(palette, new[] { 1, 0, 1, 0, 0 });
        int[] deal = { 2, 0, 3, 4 };
        int[] rotated = { 1, 3, 2, 4 };
        Assert.AreEqual(0, DemoBotPolicy.Choose(palette, purple, bowl, deal, new[] { 2, 2 }, 0));
        Assert.AreEqual(2, DemoBotPolicy.Choose(palette, purple, bowl, rotated, new[] { 2, 2 }, 0));
        Assert.Less(DemoBotPolicy.Choose(palette, purple, bowl, rotated, new[] { 2, 0 }, 0), 2);
        Assert.AreEqual(-1, DemoBotPolicy.Choose(palette, purple, bowl, deal, new[] { 0, 0 }, 0));
    }

    [Test]
    public void EveryRequest_ProducesDeterministicLegalContributions()
    {
        var db = AssetDatabase.LoadAssetAtPath<ClientRequestDatabase>("Assets/Data/ClientRequestDatabase.asset");
        int count = 0;
        foreach (RequestDifficulty level in System.Enum.GetValues(typeof(RequestDifficulty)))
        foreach (var request in db.GetByDifficulty(level))
        {
            int[] slots = { count % 5, (count + 1) % 5, (count + 2) % 5, (count + 3) % 5 };
            int[] budget = { 2, 2 };
            var bowl = new int[5];
            for (int turn = 0; turn < 6; turn++)
            {
                bowl[(count + 4 + turn % 2) % 5]++;
                double Score() => ScoreCalculator.MatchPercentage(ColorMixer.Blend(palette, bowl), request.targetColor);
                double before = Score();
                int Pick() => DemoBotPolicy.Choose(palette, request.targetColor, bowl, slots, budget, turn % 2);
                int action = Pick();
                Assert.AreEqual(action, Pick(), request.requestId);
                if (action < 0) continue;
                Assert.Less(action, slots.Length);
                Assert.Greater(budget[action / 2]--, 0);
                bowl[slots[action]]++;
                Assert.Greater(Score(), before, request.requestId);
            }
            count++;
        }
        Assert.Greater(count, 0);
    }
}
