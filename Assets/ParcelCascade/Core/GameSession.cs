using System;
using System.Collections.Generic;

namespace ParcelCascade.Core
{
    public enum SessionStatus { Playing, Won, Lost }

    public sealed class LevelRules
    {
        private readonly int[] targets;
        public int Width { get; }
        public int Height { get; }
        public int MoveLimit { get; }
        public int Seed { get; }
        public int ColorCount => targets.Length;
        public int Target(int color) => targets[color];

        public LevelRules(int width, int height, int moveLimit, int seed, params int[] targets)
        {
            if (width < 3 || width > 12 || height < 3 || height > 12)
                throw new ArgumentOutOfRangeException(nameof(width), "Board dimensions must be 3..12.");
            if (moveLimit < 1 || moveLimit > 200) throw new ArgumentOutOfRangeException(nameof(moveLimit));
            if (targets == null || targets.Length < 2 || targets.Length > 5)
                throw new ArgumentException("Use 2..5 parcel colors.", nameof(targets));
            bool any = false;
            foreach (int target in targets)
            {
                if (target < 0 || target > 1000) throw new ArgumentOutOfRangeException(nameof(targets));
                any |= target > 0;
            }
            if (!any) throw new ArgumentException("At least one delivery target is required.");
            Width = width; Height = height; MoveLimit = moveLimit; Seed = seed;
            this.targets = (int[])targets.Clone();
        }
    }

    public sealed class MoveResult
    {
        public bool Accepted { get; }
        public int Color { get; }
        public int[] Cleared { get; }
        public bool Shuffled { get; }
        public MoveResult(bool accepted, int color, int[] cleared, bool shuffled)
        { Accepted = accepted; Color = color; Cleared = cleared; Shuffled = shuffled; }
    }

    public enum ReplayFailureReason { OutOfBounds, Singleton, SessionFinished }

    public sealed class ReplayMoveException : ArgumentException
    {
        public int CommandIndex { get; }
        public int CellIndex { get; }
        public ReplayFailureReason Reason { get; }
        public ReplayMoveException(int commandIndex, int cellIndex, ReplayFailureReason reason)
            : base("Replay contains an illegal move at command " + commandIndex + ".", "taps")
        { CommandIndex = commandIndex; CellIndex = cellIndex; Reason = reason; }
    }

    public sealed class MovePreview
    {
        public bool IsLegal { get; }
        public int Color { get; }
        public int ParcelCount { get; }
        public int ScoreGain { get; }
        public int UsefulDeliveries { get; }
        public int MovesLeftAfter { get; }
        public SessionStatus StatusAfter { get; }
        internal MovePreview(bool legal, int color, int count, int score, int deliveries, int movesLeft, SessionStatus status)
        { IsLegal = legal; Color = color; ParcelCount = count; ScoreGain = score; UsefulDeliveries = deliveries;
            MovesLeftAfter = movesLeft; StatusAfter = status; }
    }

    // Engine-free model. Row zero is the bottom. UI animation never owns rules.
    public sealed class GameSession
    {
        private readonly int[] cells;
        private readonly int[] collected;
        private readonly List<int> history = new List<int>();
        private readonly Stack<MoveSnapshot> undo = new Stack<MoveSnapshot>();
        private uint random;
        public LevelRules Rules { get; }
        public int MovesLeft { get; private set; }
        public int Score { get; private set; }
        public bool CanUndo => undo.Count > 0;
        public SessionStatus Status { get; private set; }
        public int Cell(int index) => cells[index];
        public int Collected(int color) => collected[color];
        public int Remaining(int color) => Math.Max(0, Rules.Target(color) - collected[color]);
        public int[] CopyBoard() => (int[])cells.Clone();
        public int[] CopyHistory() => history.ToArray();

        public GameSession(LevelRules rules, int[] initialBoard = null)
        {
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            random = unchecked((uint)rules.Seed);
            if (random == 0) random = 0x9e3779b9u;
            MovesLeft = rules.MoveLimit;
            collected = new int[rules.ColorCount];
            cells = new int[rules.Width * rules.Height];
            if (initialBoard != null && initialBoard.Length != cells.Length)
                throw new ArgumentException("Board length differs from level dimensions.");
            for (int i = 0; i < cells.Length; i++)
            {
                int color = initialBoard == null ? Next(rules.ColorCount) : initialBoard[i];
                if (color < 0 || color >= rules.ColorCount) throw new ArgumentException("Invalid parcel color.");
                cells[i] = color;
            }
            EnsurePlayable();
        }

        private int Next(int limit)
        {
            // Specified PRNG, independent of System.Random/Unity version.
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            return (int)(random % (uint)limit);
        }

        public int[] GroupAt(int index)
        {
            if (index < 0 || index >= cells.Length) return Array.Empty<int>();
            var visited = new bool[cells.Length];
            var result = new List<int>();
            var queue = new Queue<int>();
            queue.Enqueue(index); visited[index] = true;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue(); result.Add(current);
                int x = current % Rules.Width, y = current / Rules.Width;
                if (x > 0) Visit(current - 1);
                if (x + 1 < Rules.Width) Visit(current + 1);
                if (y > 0) Visit(current - Rules.Width);
                if (y + 1 < Rules.Height) Visit(current + Rules.Width);
            }
            return result.ToArray();

            void Visit(int next)
            {
                if (!visited[next] && cells[next] == cells[index])
                { visited[next] = true; queue.Enqueue(next); }
            }
        }

        public int[] Hint()
        {
            if (Status != SessionStatus.Playing) return Array.Empty<int>();
            var seen = new bool[cells.Length];
            int[] best = Array.Empty<int>();
            int bestContribution = -1;
            for (int i = 0; i < cells.Length; i++)
            {
                if (seen[i]) continue;
                int[] group = GroupAt(i);
                foreach (int cell in group) seen[cell] = true;
                if (group.Length < 2) continue;
                int contribution = Math.Min(group.Length, Remaining(cells[i]));
                if (contribution > bestContribution ||
                    (contribution == bestContribution && group.Length > best.Length))
                {
                    best = group;
                    bestContribution = contribution;
                }
            }
            return best;
        }

        // Predict only immediate clearing effects; no refill simulation or random consumption.
        public MovePreview Preview(int index)
        {
            int[] group = Status == SessionStatus.Playing ? GroupAt(index) : Array.Empty<int>();
            if (group.Length < 2) return new MovePreview(false, -1, 0, 0, 0, MovesLeft, Status);
            int color = cells[index];
            bool complete = true;
            for (int c = 0; c < Rules.ColorCount; c++)
                if (Remaining(c) > (c == color ? group.Length : 0)) complete = false;
            int movesAfter = MovesLeft - 1;
            var statusAfter = complete ? SessionStatus.Won : movesAfter == 0 ? SessionStatus.Lost : SessionStatus.Playing;
            return new MovePreview(true, color, group.Length, GroupScore(group.Length),
                Math.Min(group.Length, Remaining(color)), movesAfter, statusAfter);
        }

        private static int GroupScore(int count) => count * count * 10;

        public MoveResult Tap(int index)
        {
            int[] group = Status == SessionStatus.Playing ? GroupAt(index) : Array.Empty<int>();
            if (group.Length < 2) return new MoveResult(false, -1, Array.Empty<int>(), false);
            // At most MoveLimit snapshots; invalid taps do not create history.
            undo.Push(new MoveSnapshot(cells, collected, random, MovesLeft, Score));
            int color = cells[index];
            foreach (int cell in group) cells[cell] = -1;
            collected[color] += group.Length;
            Score += GroupScore(group.Length);
            MovesLeft--; history.Add(index);
            CollapseAndRefill();
            bool complete = true;
            for (int c = 0; c < Rules.ColorCount; c++) complete &= Remaining(c) == 0;
            Status = complete ? SessionStatus.Won : MovesLeft == 0 ? SessionStatus.Lost : SessionStatus.Playing;
            bool shuffled = Status == SessionStatus.Playing && EnsurePlayable();
            return new MoveResult(true, color, group, shuffled);
        }

        public bool TryUndo()
        {
            if (!CanUndo) return false;
            MoveSnapshot previous = undo.Pop();
            Array.Copy(previous.Board, cells, cells.Length);
            Array.Copy(previous.Delivered, collected, collected.Length);
            random = previous.Random;
            MovesLeft = previous.MovesLeft;
            Score = previous.Score;
            Status = SessionStatus.Playing;
            history.RemoveAt(history.Count - 1);
            return true;
        }

        private sealed class MoveSnapshot
        {
            public readonly int[] Board, Delivered;
            public readonly uint Random;
            public readonly int MovesLeft, Score;
            public MoveSnapshot(int[] board, int[] delivered, uint random, int movesLeft, int score)
            {
                Board = (int[])board.Clone(); Delivered = (int[])delivered.Clone();
                Random = random; MovesLeft = movesLeft; Score = score;
            }
        }

        private void CollapseAndRefill()
        {
            for (int x = 0; x < Rules.Width; x++)
            {
                int write = 0;
                for (int y = 0; y < Rules.Height; y++)
                {
                    int value = cells[y * Rules.Width + x];
                    if (value >= 0) cells[write++ * Rules.Width + x] = value;
                }
                while (write < Rules.Height) cells[write++ * Rules.Width + x] = Next(Rules.ColorCount);
            }
        }

        private bool HasPair()
        {
            for (int i = 0; i < cells.Length; i++)
                if ((i % Rules.Width + 1 < Rules.Width && cells[i] == cells[i + 1]) ||
                    (i + Rules.Width < cells.Length && cells[i] == cells[i + Rules.Width])) return true;
            return false;
        }

        private bool EnsurePlayable()
        {
            if (HasPair()) return false;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                for (int i = cells.Length - 1; i > 0; i--) Swap(i, Next(i + 1));
                if (HasPair()) return true;
            }
            // >=9 cells and <=5 colors guarantee a duplicate. Bounded fallback
            // preserves the inventory rather than replacing tiles for free.
            for (int a = 0; a < cells.Length; a++)
                for (int b = a + 1; b < cells.Length; b++)
                    if (cells[a] == cells[b])
                    {
                        Swap(0, a);
                        Swap(1, b); // b > a, so moving a to zero cannot move b.
                        return true;
                    }
            throw new InvalidOperationException("Unreachable: no duplicate parcel.");
        }

        private void Swap(int a, int b) { int value = cells[a]; cells[a] = cells[b]; cells[b] = value; }

        public static GameSession Replay(LevelRules rules, int[] taps)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (taps == null || taps.Length > rules.MoveLimit) throw new ArgumentException("Invalid move history.");
            var session = new GameSession(rules);
            for (int command = 0; command < taps.Length; command++)
            {
                int tap = taps[command];
                if (session.Status != SessionStatus.Playing)
                    throw new ReplayMoveException(command, tap, ReplayFailureReason.SessionFinished);
                if (tap < 0 || tap >= session.cells.Length)
                    throw new ReplayMoveException(command, tap, ReplayFailureReason.OutOfBounds);
                if (!session.Tap(tap).Accepted)
                    throw new ReplayMoveException(command, tap, ReplayFailureReason.Singleton);
            }
            return session;
        }
    }
}
