// KIP-DEBUG: -portGame Name[:iterations][@k] picks the Game (GameManager.m_Games entry by name, e.g. Guesstimate, Linking,
// Sorting, "Debug Trivia"; or by its object's name, e.g. "Final Round") for the k-th game of the run (0-based, default 0); :iterations limits its first round.
// Guesstimate is cut content: no RoundFlow is registered for it in GameFlow, the scenes have no Guesstimate scene or challenge door
// (only the debug game "Guesstimate" and the host/phone message code exist), so -portGame Guesstimate fails with KeyNotFoundException.
using System;
using System.Collections.Generic;
using KnowledgeIsPower;

namespace KipPort
{
    public static class PortGame
    {
        static int s_count;

        public static int Pick(List<Game> games, int selected)
        {
            int index = s_count++;
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
            {
                if (!string.Equals(a[i], "-portGame", StringComparison.OrdinalIgnoreCase)) continue;
                string spec = a[i + 1];
                int k = 0;
                int at = spec.LastIndexOf('@');
                if (at > 0) { int.TryParse(spec.Substring(at + 1), out k); spec = spec.Substring(0, at); }
                if (k != index) continue;
                int iters = 0;
                int colon = spec.LastIndexOf(':');
                if (colon > 0) { int.TryParse(spec.Substring(colon + 1), out iters); spec = spec.Substring(0, colon); }
                for (int g = 0; g < games.Count; g++)
                {
                    if (!string.Equals(games[g].Name, spec, StringComparison.OrdinalIgnoreCase) && !string.Equals(games[g].name, spec, StringComparison.OrdinalIgnoreCase)) continue;
                    if (iters > 0 && games[g].Rounds.Count > 0) games[g].Rounds[0].m_NumberOfIterations = iters;
                    UnityEngine.Debug.Log("[KipPort] -portGame: game " + index + " = " + games[g].Name + (iters > 0 ? " x" + iters : ""));
                    return g;
                }
            }
            return selected;
        }
    }
}
