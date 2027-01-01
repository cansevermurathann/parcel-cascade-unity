using System;
using System.Collections.Generic;
using System.Linq;
using ParcelCascade.Core;

namespace ParcelCascade.Specifications
{
    public static class CoreSpecifications
    {
        public static KeyValuePair<string, Action>[] Cases => new[]
        {
            Case("four-way connectivity excludes diagonals and row wrapping", Connectivity),
            Case("singleton and out-of-bounds taps are free", InvalidTaps),
            Case("gravity preserves survivor order in each column", Gravity),
            Case("valid moves collect parcels and award group squared score", ScoreAndCollection),
            Case("goal completion wins on the last move", LastMoveWin),
            Case("exhausted moves lose and terminal input is ignored", TerminalLoss),
            Case("same seed and commands reproduce every board and score", Replay),
            Case("illegal and oversized replay logs are rejected", InvalidReplay),
            Case("level and board snapshots cannot mutate model state", Isolation),
            Case("dead board repair preserves inventory and moves", DeadBoard),
            Case("hint does not consume a move", Hint),
            Case("invalid level bounds and colors are rejected", InvalidRules),
            Case("200 seeded simulations retain invariants and terminate", SeededSimulation),
            Case("undo restores board, deliveries, moves and score", UndoRestoresState),
            Case("undo restores random state and replay journal", UndoRestoresRandom),
            Case("undo can reopen won and lost sessions", UndoTerminal),
            Case("empty and invalid moves cannot create undo state", UndoBoundaries),
            Case("restored sessions support multiple undo steps", UndoAfterReplay),
            Case("hint prefers outstanding deliveries over a larger completed color", GoalHint),
            Case("hint caps useful delivery contribution and breaks ties deterministically", HintTies),
            Case("terminal sessions offer no hint", TerminalHint),
            Case("move preview caps useful deliveries and predicts immediate score", PreviewValues),
            Case("invalid and terminal move previews are empty", PreviewBoundaries),
            Case("100 seeds preserve state and random sequence after preview queries", PreviewIsolation),
            Case("maximum-size route snapshots restore before presentation and retain 200 undo steps", MaximumRouteCheckpoint),
            Case("replay errors identify the first invalid command after a valid prefix", ReplayErrorLocation),
            Case("replay errors distinguish terminal input and null rules", ReplayTerminalError),
            Case("1200 rectangular boards agree with independent union-find connectivity", ConnectivityOracle),
            Case("preview distinguishes last-move wins, losses and continuing routes", PreviewOutcomeEdges),
            Case("invalid and terminal previews preserve current outcome and move budget", PreviewOutcomeNoOp)
        }.Concat(PersistenceSpecifications.Cases).ToArray();

        private static KeyValuePair<string, Action> Case(string name, Action test) => new KeyValuePair<string, Action>(name, test);
        private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        private static LevelRules Rules(int moves = 10, int seed = 42) => new LevelRules(3, 3, moves, seed, 100, 100, 100);
        private static void Equal(int[] first, int[] second) => Check(first.SequenceEqual(second), "arrays differ");
        private static void Throws(Action action)
        {
            try { action(); } catch (ArgumentException) { return; }
            throw new Exception("expected argument rejection");
        }

        private static void Connectivity()
        {
            var game = new GameSession(Rules(), new[] { 2, 0, 1, 1, 2, 2, 0, 0, 1 });
            Equal(game.GroupAt(2), new[] { 2 });
            Equal(game.GroupAt(6).OrderBy(i => i).ToArray(), new[] { 6, 7 });
        }
        private static void InvalidTaps()
        {
            var game = new GameSession(Rules(), new[] { 0, 1, 1, 2, 2, 0, 0, 1, 2 });
            int[] before = game.CopyBoard();
            foreach (int index in new[] { -1, 0, 9, int.MaxValue }) Check(!game.Tap(index).Accepted, "illegal tap accepted");
            Equal(before, game.CopyBoard());
            Check(game.MovesLeft == 10 && game.Score == 0 && game.CopyHistory().Length == 0, "invalid tap mutated state");
        }
        private static void Gravity()
        {
            var game = new GameSession(Rules(), new[] { 0, 0, 1, 1, 1, 2, 2, 2, 0 });
            var move = game.Tap(0);
            Check(move.Accepted && !move.Shuffled, "unexpected shuffle");
            Check(game.Cell(0) == 1 && game.Cell(3) == 2 && game.Cell(1) == 1 && game.Cell(4) == 2, "gravity changed survivor order");
            Check(game.Cell(2) == 1 && game.Cell(5) == 2 && game.Cell(8) == 0, "untouched column changed");
        }
        private static void ScoreAndCollection()
        {
            var game = new GameSession(Rules(), Enumerable.Repeat(0, 9).ToArray());
            var move = game.Tap(4);
            Check(move.Cleared.Length == 9 && game.Score == 810 && game.Collected(0) == 9 && game.MovesLeft == 9, "incorrect score or quota");
        }
        private static void LastMoveWin()
        {
            var game = new GameSession(new LevelRules(3, 3, 1, 42, 1, 0), new int[9]);
            game.Tap(0);
            Check(game.Status == SessionStatus.Won && game.MovesLeft == 0, "last-move win became loss");
            Check(!game.Tap(0).Accepted, "won game accepted input");
        }
        private static void TerminalLoss()
        {
            var game = new GameSession(new LevelRules(3, 3, 1, 42, 0, 100), new int[9]);
            game.Tap(0);
            int[] board = game.CopyBoard();
            Check(game.Status == SessionStatus.Lost && !game.Tap(0).Accepted, "loss is not terminal");
            Equal(board, game.CopyBoard());
        }
        private static void Replay()
        {
            var game = new GameSession(Rules(30));
            while (game.Status == SessionStatus.Playing) game.Tap(game.Hint()[0]);
            var restored = GameSession.Replay(Rules(30), game.CopyHistory());
            Equal(game.CopyBoard(), restored.CopyBoard());
            Check(game.Score == restored.Score && game.Status == restored.Status && game.MovesLeft == restored.MovesLeft, "replay differs");
            for (int c = 0; c < 3; c++) Check(game.Collected(c) == restored.Collected(c), "replay delivery differs");
        }
        private static void InvalidReplay()
        {
            Throws(() => GameSession.Replay(Rules(), null));
            Throws(() => GameSession.Replay(Rules(), new[] { -1 }));
            Throws(() => GameSession.Replay(Rules(1), new[] { 0, 0 }));
        }
        private static void Isolation()
        {
            int[] targets = { 20, 20 };
            var rules = new LevelRules(3, 3, 10, 42, targets);
            targets[0] = 0;
            var game = new GameSession(rules);
            int original = game.Cell(0);
            int[] board = game.CopyBoard(); board[0] = -99;
            Check(rules.Target(0) == 20 && game.Cell(0) == original, "caller mutated model");
        }
        private static void DeadBoard()
        {
            int[] dead = { 0, 1, 0, 1, 0, 1, 0, 1, 0 };
            var game = new GameSession(new LevelRules(3, 3, 10, 0, 20, 20), dead);
            Check(game.Hint().Length >= 2 && game.MovesLeft == 10, "dead board not repaired for free");
            Equal(dead.OrderBy(i => i).ToArray(), game.CopyBoard().OrderBy(i => i).ToArray());
            Equal(dead, new[] { 0, 1, 0, 1, 0, 1, 0, 1, 0 });
        }
        private static void Hint()
        {
            var game = new GameSession(Rules(), new int[9]);
            Equal(game.Hint().OrderBy(i => i).ToArray(), Enumerable.Range(0, 9).ToArray());
            Check(game.MovesLeft == 10, "hint spent a move");
        }
        private static void GoalHint()
        {
            var game = new GameSession(new LevelRules(3, 3, 10, 42, 0, 20),
                new[] { 0, 0, 0, 0, 0, 0, 1, 1, 0 });
            int[] board = game.CopyBoard();
            Equal(game.Hint(), new[] { 6, 7 });
            Equal(board, game.CopyBoard());
            Check(game.Score == 0 && game.MovesLeft == 10 && !game.CanUndo && game.CopyHistory().Length == 0,
                "hint changed session state");
        }
        private static void HintTies()
        {
            int[] board = { 0, 0, 0, 0, 0, 1, 1, 1, 1 };
            var capped = new GameSession(new LevelRules(3, 3, 10, 42, 1, 4), board);
            Check(capped.Cell(capped.Hint()[0]) == 1, "surplus parcels outweighed useful deliveries");
            var sizeTie = new GameSession(new LevelRules(3, 3, 10, 42, 1, 1), board);
            Check(sizeTie.Cell(sizeTie.Hint()[0]) == 0, "equal contribution did not prefer score");
            var equal = new GameSession(new LevelRules(3, 3, 10, 42, 10, 10, 0),
                new[] { 0, 0, 2, 2, 2, 2, 1, 1, 2 });
            Equal(equal.Hint(), new[] { 0, 1 });
            Equal(equal.Hint(), equal.Hint());
        }
        private static void TerminalHint()
        {
            var lost = new GameSession(new LevelRules(3, 3, 1, 42, 0, 100), new int[9]);
            lost.Tap(0); Check(lost.Hint().Length == 0, "lost session offered hint");
            var won = new GameSession(new LevelRules(3, 3, 1, 42, 1, 0), new int[9]);
            won.Tap(0); Check(won.Hint().Length == 0, "won session offered hint");
        }
        private static void PreviewValues()
        {
            var game = new GameSession(new LevelRules(3, 3, 10, 42, 2, 0), new int[9]);
            var p = game.Preview(4);
            Check(p.IsLegal && p.Color == 0 && p.ParcelCount == 9 && p.ScoreGain == 810 && p.UsefulDeliveries == 2,
                "preview calculation differs");
            game.Tap(4); Check(game.Score == p.ScoreGain && game.Remaining(0) == 0, "executed move differs");
            var surplus = new GameSession(new LevelRules(3, 3, 10, 42, 0, 10), new int[9]).Preview(0);
            Check(surplus.IsLegal && surplus.UsefulDeliveries == 0 && surplus.ScoreGain == 810, "completed goal gained useful deliveries");
        }
        private static void PreviewBoundaries()
        {
            var game = new GameSession(Rules(), new[] { 0, 1, 1, 2, 2, 0, 0, 1, 2 });
            foreach (int index in new[] { -1, 0, 9, int.MaxValue }) Empty(game.Preview(index));
            foreach (bool win in new[] { false, true })
            {
                var terminal = new GameSession(new LevelRules(3, 3, 1, 42, win ? 1 : 0, win ? 0 : 100), new int[9]);
                terminal.Tap(0); Empty(terminal.Preview(0));
            }
            void Empty(MovePreview p) => Check(!p.IsLegal && p.Color == -1 && p.ParcelCount == 0 &&
                p.ScoreGain == 0 && p.UsefulDeliveries == 0, "invalid preview contains effects");
        }
        private static void PreviewIsolation()
        {
            for (int seed = 1; seed <= 100; seed++)
            {
                var rules = Rules(10, seed); var game = new GameSession(rules); var control = new GameSession(rules);
                for (int move = 0; move < 5; move++)
                {
                    int[] board = game.CopyBoard(); int score = game.Score, moves = game.MovesLeft;
                    for (int i = -1; i <= board.Length; i++) game.Preview(i);
                    Equal(board, game.CopyBoard());
                    Check(game.Score == score && game.MovesLeft == moves && game.CopyHistory().Length == move,
                        "query mutated session");
                    int tap = game.Hint()[0]; var p = game.Preview(tap); int remaining = game.Remaining(p.Color);
                    game.Tap(tap); control.Tap(tap);
                    Check(game.Score - score == p.ScoreGain && remaining - game.Remaining(p.Color) == p.UsefulDeliveries,
                        "predicted effects differ");
                    Equal(game.CopyBoard(), control.CopyBoard());
                    Check(game.Status == p.StatusAfter && game.MovesLeft == p.MovesLeftAfter, "seeded preview outcome differs");
                }
            }
        }
        private static void MaximumRouteCheckpoint()
        {
            var rules = new LevelRules(12, 12, 200, 2026, 1000, 1000, 1000, 1000, 1000);
            var game = new GameSession(rules);
            var initial = game.CopyBoard();
            while (game.Status == SessionStatus.Playing)
            {
                Check(game.Tap(game.Hint()[0]).Accepted, "route has no legal move");
                // Capture immediately after acceptance: no presentation callback is needed.
                var resumed = ReplayCheckpoint.Capture(0, game).Restore(rules);
                Equal(game.CopyBoard(), resumed.CopyBoard());
                Equal(game.CopyHistory(), resumed.CopyHistory());
                Check(game.Score == resumed.Score && game.MovesLeft == resumed.MovesLeft && game.Status == resumed.Status,
                    "checkpoint lost accepted state");
                for (int c = 0; c < 5; c++) Check(game.Collected(c) == resumed.Collected(c), "delivery count differs");
            }
            Check(game.CopyHistory().Length == 200, "fixture did not exercise maximum journal");
            var restored = ReplayCheckpoint.Capture(0, game).Restore(rules);
            for (int i = 0; i < 200; i++) Check(restored.TryUndo(), "restored undo stack truncated");
            Equal(initial, restored.CopyBoard());
            Check(!restored.CanUndo && restored.Score == 0 && restored.MovesLeft == 200, "initial state not restored");
        }
        private static void ReplayErrorLocation()
        {
            var rules = Rules(); var game = new GameSession(rules);
            int first = game.Hint()[0]; game.Tap(first);
            foreach (int cell in new[] { -1, 9, int.MaxValue })
                Error(rules, new[] { first, cell, 0 }, 1, cell, ReplayFailureReason.OutOfBounds);
            int singleton = -1;
            for (int i = 0; i < 9; i++) if (game.GroupAt(i).Length == 1) { singleton = i; break; }
            Check(singleton >= 0, "fixture has no singleton");
            Error(rules, new[] { first, singleton }, 1, singleton, ReplayFailureReason.Singleton);
            Check(game.CopyHistory().Length == 1, "diagnostic changed source session");
        }
        private static void ReplayTerminalError()
        {
            Throws(() => GameSession.Replay(null, new int[0]));
            var rules = new LevelRules(3, 3, 20, 42, 1, 1);
            var game = new GameSession(rules);
            while (game.Status == SessionStatus.Playing) game.Tap(game.Hint()[0]);
            int[] prefix = game.CopyHistory();
            Check(prefix.Length < rules.MoveLimit, "fixture did not finish early");
            Error(rules, prefix.Concat(new[] { 0 }).ToArray(), prefix.Length, 0, ReplayFailureReason.SessionFinished);
        }
        private static void Error(LevelRules rules, int[] journal, int command, int cell, ReplayFailureReason reason)
        {
            int[] before = (int[])journal.Clone();
            try { GameSession.Replay(rules, journal); }
            catch (ReplayMoveException failure)
            {
                Check(failure.CommandIndex == command && failure.CellIndex == cell && failure.Reason == reason,
                    "wrong replay error details");
                Equal(before, journal); return;
            }
            throw new Exception("expected indexed replay failure");
        }
        private static void ConnectivityOracle()
        {
            for (int width = 3; width <= 12; width++)
            for (int height = 3; height <= 12; height++)
            for (int colors = 2; colors <= 5; colors++)
            for (int seed = 1; seed <= 3; seed++)
            {
                var random = new Random(seed * 10000 + width * 100 + height * 10 + colors);
                int[] input = Enumerable.Range(0, width * height).Select(_ => random.Next(colors)).ToArray();
                var rules = new LevelRules(width, height, 10, seed, Enumerable.Repeat(1000, colors).ToArray());
                var game = new GameSession(rules, input);
                int[] board = game.CopyBoard(); // Constructor may repair a board without legal pairs.
                int[] parents = Enumerable.Range(0, board.Length).ToArray();
                int Root(int i) { while (parents[i] != i) i = parents[i]; return i; }
                void Join(int a, int b) { if (board[a] == board[b]) parents[Root(b)] = Root(a); }
                // Independent oracle: merge only right/up edges, no flood-fill queue.
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (x + 1 < width) Join(i, y * width + x + 1);
                    if (y + 1 < height) Join(i, (y + 1) * width + x);
                }
                int[] best = new int[0];
                for (int i = 0; i < board.Length; i++)
                {
                    int root = Root(i);
                    int[] expected = Enumerable.Range(0, board.Length).Where(j => Root(j) == root).ToArray();
                    int[] actual = game.GroupAt(i).OrderBy(j => j).ToArray();
                    Check(expected.SequenceEqual(actual), "connectivity differs: " + width + "x" + height +
                        ", colors " + colors + ", seed " + seed + ", cell " + i);
                    if (expected.Length >= 2 && expected.Length > best.Length) best = expected;
                }
                Equal(best, game.Hint().OrderBy(i => i).ToArray());
                Equal(board, game.CopyBoard());
                Check(game.Score == 0 && game.MovesLeft == 10 && !game.CanUndo && game.CopyHistory().Length == 0,
                    "connectivity query mutated state");
            }
        }
        private static void PreviewOutcomeEdges()
        {
            var rules = new[] {
                new LevelRules(3, 3, 1, 42, 2, 0),
                new LevelRules(3, 3, 1, 42, 2, 1),
                new LevelRules(3, 3, 2, 42, 10, 0),
                new LevelRules(3, 3, 2, 42, 0, 1) };
            var outcomes = new[] { SessionStatus.Won, SessionStatus.Lost, SessionStatus.Playing, SessionStatus.Playing };
            for (int i = 0; i < rules.Length; i++)
            {
                var game = new GameSession(rules[i], new int[9]);
                var preview = game.Preview(0);
                Check(preview.StatusAfter == outcomes[i] && preview.MovesLeftAfter == rules[i].MoveLimit - 1,
                    "wrong predicted outcome");
                Check(game.Status == SessionStatus.Playing && game.MovesLeft == rules[i].MoveLimit, "preview consumed state");
                game.Tap(0);
                Check(game.Status == preview.StatusAfter && game.MovesLeft == preview.MovesLeftAfter,
                    "executed outcome differs");
            }
        }
        private static void PreviewOutcomeNoOp()
        {
            foreach (bool win in new[] { false, true })
            {
                var game = new GameSession(new LevelRules(3, 3, 1, 42, win ? 1 : 0, win ? 0 : 100), new int[9]);
                var invalid = game.Preview(-1);
                Check(!invalid.IsLegal && invalid.StatusAfter == game.Status && invalid.MovesLeftAfter == game.MovesLeft,
                    "invalid query predicts state consumption");
                game.Tap(0); var terminal = game.Preview(0);
                Check(!terminal.IsLegal && terminal.StatusAfter == game.Status && terminal.MovesLeftAfter == 0,
                    "terminal query changed outcome");
            }
        }
        private static void InvalidRules()
        {
            Throws(() => new LevelRules(2, 3, 10, 1, 5, 5));
            Throws(() => new LevelRules(3, 3, 0, 1, 5, 5));
            Throws(() => new LevelRules(3, 3, 10, 1, 0, 0));
            Throws(() => new GameSession(Rules(), new int[8]));
            Throws(() => new GameSession(Rules(), Enumerable.Repeat(-1, 9).ToArray()));
        }
        private static void SeededSimulation()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var rules = new LevelRules(7, 8, 30, seed, 20, 20, 20, 20);
                var game = new GameSession(rules);
                while (game.Status == SessionStatus.Playing)
                {
                    int[] hint = game.Hint(); Check(hint.Length >= 2, "live game has no legal move");
                    int moves = game.MovesLeft; game.Tap(hint[0]);
                    Check(game.MovesLeft == moves - 1, "move budget did not decrease");
                    Check(game.CopyBoard().All(c => c >= 0 && c < 4), "board contains empty or invalid parcel");
                }
                var replay = GameSession.Replay(rules, game.CopyHistory());
                Equal(game.CopyBoard(), replay.CopyBoard());
            }
        }

        private static void UndoRestoresState()
        {
            var game = new GameSession(Rules(), new int[9]);
            int[] original = game.CopyBoard();
            game.Tap(0);
            Check(game.CanUndo && game.TryUndo(), "accepted move cannot be undone");
            Equal(original, game.CopyBoard());
            Check(game.MovesLeft == 10 && game.Score == 0 && game.Collected(0) == 0 && game.CopyHistory().Length == 0,
                "undo lost counters or history");
        }
        private static void UndoRestoresRandom()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var rules = new LevelRules(7, 8, 30, seed, 20, 20, 20, 20);
                var game = new GameSession(rules);
                int tap = game.Hint()[0];
                var first = game.Tap(tap); int[] firstBoard = game.CopyBoard(); int firstScore = game.Score;
                Check(game.TryUndo(), "undo failed");
                var second = game.Tap(tap);
                Equal(firstBoard, game.CopyBoard());
                Equal(first.Cleared, second.Cleared);
                Check(first.Shuffled == second.Shuffled && game.Score == firstScore, "undo rerolled randomness or scoring");
                Equal(game.CopyBoard(), GameSession.Replay(rules, game.CopyHistory()).CopyBoard());
            }
        }
        private static void UndoTerminal()
        {
            foreach (bool win in new[] { false, true })
            {
                var rules = win ? new LevelRules(3, 3, 1, 42, 1, 0) : new LevelRules(3, 3, 1, 42, 0, 100);
                var game = new GameSession(rules, new int[9]);
                game.Tap(0);
                Check(game.Status != SessionStatus.Playing && game.TryUndo(), "terminal session cannot be reopened");
                Check(game.Status == SessionStatus.Playing && game.MovesLeft == 1, "terminal undo state incorrect");
                Check(game.Tap(0).Accepted, "reopened session rejected input");
            }
        }
        private static void UndoBoundaries()
        {
            var game = new GameSession(Rules());
            Check(!game.CanUndo && !game.TryUndo(), "empty undo accepted");
            game.Tap(-1);
            Check(!game.CanUndo, "invalid tap created snapshot");
            game.Tap(game.Hint()[0]); game.TryUndo();
            Check(!game.TryUndo() && game.MovesLeft == 10, "undo went before initial state");
        }
        private static void UndoAfterReplay()
        {
            var rules = Rules(20);
            var game = new GameSession(rules);
            for (int i = 0; i < 5; i++) game.Tap(game.Hint()[0]);
            var restored = GameSession.Replay(rules, game.CopyHistory());
            for (int i = 0; i < 5; i++) Check(restored.TryUndo(), "restored undo stack incomplete");
            Equal(restored.CopyBoard(), new GameSession(rules).CopyBoard());
            Check(restored.Score == 0 && restored.MovesLeft == 20 && !restored.CanUndo, "restored undo counters incorrect");
        }
    }
}
