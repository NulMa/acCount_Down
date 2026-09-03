using System.Collections.Generic;
using System.Text;
using AccountDown.Core;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Records how each account ended and prints a run summary when it finishes.
    ///
    /// The project had no logging at all — not one Debug.Log — which meant the only
    /// answer to "is the back half too hard now?" was how the last run felt. That is a
    /// bad way to tune a difficulty curve, and T-03 just moved it: the tier cap went
    /// from 5 to 10, so accounts 11-15 climb where they used to sit flat.
    ///
    /// Deliberately not a file or an analytics endpoint. A line in the console is enough
    /// to answer the question, costs nothing, ships nowhere, and works the same in the
    /// editor and in a browser build.
    /// </summary>
    public static class RunTelemetry
    {
        private readonly struct Entry
        {
            public readonly int Account;
            public readonly int Balance;
            public readonly int Turns;
            public readonly int TurnsLeft;
            public readonly GameStatus Outcome;

            public Entry(int account, int balance, int turns, int turnsLeft, GameStatus outcome)
            {
                Account = account; Balance = balance; Turns = turns;
                TurnsLeft = turnsLeft; Outcome = outcome;
            }
        }

        private static readonly List<Entry> Log = new List<Entry>();

        /// <summary>Forget everything. Called when a run starts or restarts.</summary>
        public static void BeginRun()
        {
            Log.Clear();
        }

        /// <summary>
        /// Note how an account ended. <paramref name="startingTurns"/> is what the
        /// account was dealt, so the gap to TurnsLeft says how much slack was left —
        /// clearing with four turns to spare and clearing on the last one are very
        /// different accounts wearing the same "won".
        /// </summary>
        public static void AccountEnded(int accountNumber, GameSession session, int startingTurns)
        {
            if (session == null) return;
            Log.Add(new Entry(accountNumber, session.Balance, startingTurns,
                              session.TurnsLeft, session.Status));

            if (session.Status != GameStatus.Won)
                Debug.Log($"[run] account {accountNumber} lost: {Describe(session.Status)}  " +
                          $"balance {session.Balance}  turns {session.TurnsLeft}/{startingTurns}");
        }

        /// <summary>Print the run. Called when the run ends, cleared or lost.</summary>
        public static void EndRun(bool cleared)
        {
            if (Log.Count == 0) return;

            var sb = new StringBuilder();
            sb.Append("[run] ").Append(cleared ? "CLEARED" : "ENDED")
              .Append(" after ").Append(Log.Count).Append(" account(s)\n");
            sb.Append("      #   result        balance   turns\n");

            foreach (Entry e in Log)
                sb.Append("      ").Append(e.Account.ToString().PadLeft(2))
                  .Append("  ").Append(Describe(e.Outcome).PadRight(12))
                  .Append("  ").Append(e.Balance.ToString().PadLeft(6))
                  .Append("  ").Append(e.TurnsLeft).Append('/').Append(e.Turns)
                  .Append('\n');

            Debug.Log(sb.ToString());
            Log.Clear();
        }

        private static string Describe(GameStatus s)
        {
            switch (s)
            {
                case GameStatus.Won: return "won";
                case GameStatus.LostOvershoot: return "overshot";
                case GameStatus.LostTurns: return "out of turns";
                default: return "unfinished";
            }
        }
    }
}
