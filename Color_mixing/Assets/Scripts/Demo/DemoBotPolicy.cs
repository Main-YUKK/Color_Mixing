using System.Collections.Generic;
using UnityEngine;

// Choose one immediately helpful unit from P2 left/right or P3 left/right.
public static class DemoBotPolicy
{
    public static int Choose(PigmentPalette palette, Color target, IReadOnlyList<int> bowl,
        int[] pigments, int[] remaining, int preferredBot)
    {
        if (remaining[0] + remaining[1] == 0) return -1;

        var units = new int[bowl.Count];
        bool empty = true;
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = bowl[i];
            if (units[i] > 0) empty = false;
        }

        if (empty) return -1;
        double Score() => ScoreCalculator.MatchPercentage(ColorMixer.Blend(palette, units), target);
        double best = Score() + 0.1;
        int choice = -1;
        for (int i = 0; i < pigments.Length; i++)
        {
            int action = (i + preferredBot * 2) % pigments.Length;
            int bot = action / 2;
            if (remaining[bot] <= 0) continue;

            units[pigments[action]]++;
            double quality = Score();
            units[pigments[action]]--;

            if (quality > best)
            {
                best = quality;
                choice = action;
            }
        }
        return choice;
    }
}
