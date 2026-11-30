using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SoulBind.Core;
using UnityEditor;
using UnityEngine;

namespace SoulBind.EditorTools
{
    /// <summary>
    /// SoulBind > Simulate Special Tile Spawns (CSV): plays bot matches and records what the Match really
    /// places at every Phase start (it listens to SpecialTiles.Respawned). Writes one row per tile to Logs/
    /// so the spawn numbers can be tuned by looking at distances and who got targeted.
    /// Columns: phase, tileType, distanceToNearestApostle, targetSeat, targetVessel, targetCorruption.
    /// </summary>
    public static class SpecialTileSpawnSimMenu
    {
        // Phases to record in total, across as many matches as it takes.
        private const int PhasesToSimulate = 1000;
        private const int MaxActionsPerMatch = 6000;
        private const int Seed = 4242;

        [MenuItem("SoulBind/Simulate Special Tile Spawns (CSV)")]
        private static void Run()
        {
            var csv = new StringBuilder("phase,tileType,distanceToNearestApostle,targetSeat,targetVessel,targetCorruption\n");
            int recorded = 0;
            int matchNumber = 0;
            try
            {
                while (recorded < PhasesToSimulate && matchNumber < 2000)
                {
                    // Cycle the player count so every size is represented.
                    int players = 2 + matchNumber % 5;
                    recorded += PlayOne(players, Seed + matchNumber, PhasesToSimulate - recorded, csv);
                    matchNumber++;
                    if (matchNumber % 10 == 0 && EditorUtility.DisplayCancelableProgressBar(
                            "Special tile spawns", $"{recorded} / {PhasesToSimulate} Phases", (float)recorded / PhasesToSimulate))
                        break;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"special-tile-spawns-{DateTime.Now:yyyyMMdd-HHmm}.csv");
            File.WriteAllText(path, csv.ToString());
            Debug.Log($"[SpecialTiles] {recorded} Phases from {matchNumber} matches written to {path}");
        }

        // Plays one bot match and records each Phase-start spawn. Returns how many Phases were recorded.
        private static int PlayOne(int players, int seed, int phasesLeft, StringBuilder csv)
        {
            HexBoard board = StandardBoard.Create();
            Match match = Match.Create(players, board, SpawnPlanner.PickSpread(board, players), new System.Random(seed));
            var bot = new SimpleBot();
            int recorded = 0;

            // Fires inside BeginNextPhase, before the new Phase's first turn, so Apostle numbers are what
            // the spawner saw.
            match.Battlefield.Specials.Respawned += planned =>
            {
                recorded++;
                Record(match, match.Turns.Phase, planned, csv);
            };

            for (int i = 0; i < MaxActionsPerMatch && !match.IsOver && recorded < phasesLeft; i++)
            {
                BotAction action = bot.Decide(match);
                if (!SimpleBot.Apply(match, action))
                {
                    if (match.CurrentApostle == null)
                        break;
                    match.EndTurn();
                }
            }
            return recorded;
        }

        private static void Record(Match match, int phase, IReadOnlyList<SpawnedTile> planned, StringBuilder csv)
        {
            IReadOnlyList<ApostleState> apostles = match.Battlefield.Apostles;
            for (int n = 0; n < planned.Count; n++)
            {
                SpawnedTile t = planned[n];
                int nearest = 99;
                ApostleState target = null;
                for (int i = 0; i < apostles.Count; i++)
                {
                    ApostleState a = apostles[i];
                    if (!a.IsEliminated)
                        nearest = Math.Min(nearest, HexCoord.Distance(a.Position, t.Tile));
                    if (a.Id == t.TargetSeat)
                        target = a;
                }

                csv.Append(phase).Append(',').Append(t.Type).Append(',').Append(nearest).Append(',')
                   .Append(t.TargetSeat).Append(',')
                   .Append(target != null ? target.Vessel.ToString() : "").Append(',')
                   .Append(target != null ? target.Corruption.ToString() : "").Append('\n');
            }
        }
    }
}
