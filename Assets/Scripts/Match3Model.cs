using System;
using System.Collections.Generic;

namespace StarCoreCannon
{
    public enum PieceKind
    {
        Normal = 0,
        RowRocket = 1,
        ColRocket = 2,
        Bomb = 3,
        Rainbow = 4
    }

    [Serializable]
    public struct Piece
    {
        public int color;
        public PieceKind kind;

        public Piece(int color, PieceKind kind = PieceKind.Normal)
        {
            this.color = color;
            this.kind = kind;
        }

        public bool IsEmpty { get { return color < 0; } }
        public bool IsSpecial { get { return kind != PieceKind.Normal; } }
        public static Piece Empty { get { return new Piece(-1, PieceKind.Normal); } }
    }

    public sealed class MatchGroup
    {
        public int color;
        public bool horizontal;
        public readonly List<int> cells = new List<int>();
        public int Length { get { return cells.Count; } }
    }

    public sealed class SpecialSpawn
    {
        public int index;
        public int color;
        public PieceKind kind;
    }

    public sealed class SpecialActivation
    {
        public int index;
        public int color;
        public PieceKind kind;
        public SpecialCombo combo;
    }

    public enum SpecialCombo
    {
        None = 0,
        CrossRocket = 1,
        TripleRocket = 2,
        DoubleBomb = 3,
        PrismRocket = 4,
        PrismBomb = 5,
        DoublePrism = 6
    }

    public sealed class ResolveStep
    {
        public int chain;
        public int energy;
        public int energyBeforeCombo;
        public int score;
        public int comboBonus;
        public readonly List<int> cleared = new List<int>();
        public readonly List<SpecialSpawn> specials = new List<SpecialSpawn>();
        public readonly List<SpecialActivation> activations = new List<SpecialActivation>();
        public int activatedSpecials;
        public int resonanceColor = -1;
        public int resonanceCleared;
        public int resonanceBonusEnergy;
        public int resonanceBonusScore;
        public Piece[,] beforeClear;
        public Piece[,] afterClear;
        public Piece[,] afterDrop;
    }

    public sealed class ResolveOutcome
    {
        public int totalEnergy;
        public int totalScore;
        public int totalCleared;
        public int maxChain;
        public readonly List<ResolveStep> steps = new List<ResolveStep>();
        public Piece[,] finalBoard;
    }

    /// <summary>
    /// Deterministic, UI-independent 10x10 match-3 rules for the first playable.
    /// Grid indices are row * Size + column.
    /// </summary>
    public sealed class Match3Board
    {
        public const int Size = 10;
        public const int ColorCount = 6;
        public const int ResonanceEnergyPerPiece = 2;
        public const int ResonanceScorePerPiece = 8;
        private const double RefillPairWeight = 1.05;
        private const double RefillTripleWeight = 0.9;
        private const double RefillFourWeight = 2.2;
        private const double RefillFiveWeight = 60.0;

        private readonly Random random;
        private readonly Piece[,] cells = new Piece[Size, Size];

        public Match3Board(int seed)
        {
            random = new Random(seed);
        }

        public Piece[,] Cells { get { return cells; } }

        public Piece[,] CloneCells()
        {
            return (Piece[,])cells.Clone();
        }

        public static int Index(int row, int col)
        {
            return row * Size + col;
        }

        public static int Row(int index)
        {
            return index / Size;
        }

        public static int Col(int index)
        {
            return index % Size;
        }

        public static bool InBounds(int row, int col)
        {
            return row >= 0 && row < Size && col >= 0 && col < Size;
        }

        public static bool AreAdjacent(int a, int b)
        {
            int dr = Math.Abs(Row(a) - Row(b));
            int dc = Math.Abs(Col(a) - Col(b));
            return dr + dc == 1;
        }

        public static bool IsBombRangeOffset(int dr, int dc)
        {
            return Math.Abs(dr) + Math.Abs(dc) <= 2;
        }

        public static bool IsDoubleBombRangeOffset(int dr, int dc)
        {
            return Math.Abs(dr) + Math.Abs(dc) <= 3;
        }

        public static bool IsRocketKind(PieceKind kind)
        {
            return kind == PieceKind.RowRocket || kind == PieceKind.ColRocket;
        }

        public Piece Get(int row, int col)
        {
            return cells[row, col];
        }

        public Piece Get(int index)
        {
            return cells[Row(index), Col(index)];
        }

        public void Set(int row, int col, Piece piece)
        {
            cells[row, col] = piece;
        }

        public void NewBoard()
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                FillFreshBoard();
                if (FindMatches().Count == 0 && HasPossibleMove(null))
                {
                    return;
                }
            }

            FillFallbackLatinBoard();
        }

        public void CopyFrom(Match3Board other)
        {
            if (other == null) throw new ArgumentNullException("other");
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    cells[r, c] = other.cells[r, c];
                }
            }
        }

        private void FillFreshBoard()
        {
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    var choices = new List<int> { 0, 1, 2, 3, 4 };
                    if (c >= 2 && cells[r, c - 1].color == cells[r, c - 2].color)
                    {
                        choices.Remove(cells[r, c - 1].color);
                    }
                    if (r >= 2 && cells[r - 1, c].color == cells[r - 2, c].color)
                    {
                        choices.Remove(cells[r - 1, c].color);
                    }
                    cells[r, c] = new Piece(choices[random.Next(choices.Count)]);
                }
            }
        }

        private void FillFallbackLatinBoard()
        {
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    cells[r, c] = new Piece((r * 2 + c) % ColorCount);
                }
            }
        }

        public List<MatchGroup> FindMatches()
        {
            var groups = new List<MatchGroup>();

            for (int r = 0; r < Size; r++)
            {
                int c = 0;
                while (c < Size)
                {
                    int color = cells[r, c].color;
                    if (color < 0 || cells[r, c].IsSpecial)
                    {
                        c++;
                        continue;
                    }
                    int end = c + 1;
                    while (end < Size && !cells[r, end].IsSpecial && cells[r, end].color == color)
                    {
                        end++;
                    }
                    if (end - c >= 3)
                    {
                        var group = new MatchGroup { color = color, horizontal = true };
                        for (int x = c; x < end; x++)
                        {
                            group.cells.Add(Index(r, x));
                        }
                        groups.Add(group);
                    }
                    c = end;
                }
            }

            for (int c = 0; c < Size; c++)
            {
                int r = 0;
                while (r < Size)
                {
                    int color = cells[r, c].color;
                    if (color < 0 || cells[r, c].IsSpecial)
                    {
                        r++;
                        continue;
                    }
                    int end = r + 1;
                    while (end < Size && !cells[end, c].IsSpecial && cells[end, c].color == color)
                    {
                        end++;
                    }
                    if (end - r >= 3)
                    {
                        var group = new MatchGroup { color = color, horizontal = false };
                        for (int y = r; y < end; y++)
                        {
                            group.cells.Add(Index(y, c));
                        }
                        groups.Add(group);
                    }
                    r = end;
                }
            }

            return groups;
        }

        /// <summary>
        /// Counts adjacent swaps that would create a straight run of at least five.
        /// Used by tests and balance diagnostics; it restores the board before returning.
        /// </summary>
        public int CountFiveMatchOpportunities()
        {
            int count = 0;
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    int a = Index(r, c);
                    if (c + 1 < Size && SwapCreatesRunOfAtLeastFive(a, Index(r, c + 1)))
                    {
                        count++;
                    }
                    if (r + 1 < Size && SwapCreatesRunOfAtLeastFive(a, Index(r + 1, c)))
                    {
                        count++;
                    }
                }
            }
            return count;
        }

        private bool SwapCreatesRunOfAtLeastFive(int a, int b)
        {
            Piece pa = Get(a);
            Piece pb = Get(b);
            if (pa.IsEmpty || pb.IsEmpty)
            {
                return false;
            }
            SwapRaw(a, b);
            bool createsFive = false;
            List<MatchGroup> after = FindMatches();
            for (int i = 0; i < after.Count; i++)
            {
                if (after[i].Length >= 5)
                {
                    createsFive = true;
                    break;
                }
            }
            SwapRaw(a, b);
            return createsFive;
        }

        public bool TrySwap(int a, int b, HashSet<int> blocked)
        {
            if (!AreAdjacent(a, b) || IsBlocked(a, blocked) || IsBlocked(b, blocked))
            {
                return false;
            }

            Piece pa = Get(a);
            Piece pb = Get(b);
            if (pa.IsEmpty || pb.IsEmpty)
            {
                return false;
            }

            SwapRaw(a, b);
            bool specialCombo = pa.IsSpecial || pb.IsSpecial;
            if (specialCombo)
            {
                return true;
            }

            if (FindMatches().Count > 0)
            {
                return true;
            }

            SwapRaw(a, b);
            return false;
        }

        private void SwapRaw(int a, int b)
        {
            int ar = Row(a), ac = Col(a), br = Row(b), bc = Col(b);
            Piece temp = cells[ar, ac];
            cells[ar, ac] = cells[br, bc];
            cells[br, bc] = temp;
        }

        public ResolveOutcome ResolveAfterSwap(int a, int b, HashSet<int> blocked, int resonanceColor = -1)
        {
            Piece beforeA = Get(a);
            Piece beforeB = Get(b);
            if (!TrySwap(a, b, blocked))
            {
                return null;
            }

            HashSet<int> forced = null;
            int forcedColor = -1;
            SpecialActivation comboActivation = null;
            HashSet<int> suppressedSpecials = null;
            if (beforeA.kind == PieceKind.Rainbow || beforeB.kind == PieceKind.Rainbow)
            {
                forced = new HashSet<int> { a, b };
                bool rainbowWasA = beforeA.kind == PieceKind.Rainbow;
                Piece other = rainbowWasA ? beforeB : beforeA;
                int rainbowFinalIndex = rainbowWasA ? b : a;
                if (other.kind == PieceKind.Rainbow)
                {
                    forcedColor = -2;
                    suppressedSpecials = new HashSet<int> { a, b };
                    comboActivation = new SpecialActivation
                    {
                        index = rainbowFinalIndex,
                        color = -2,
                        kind = PieceKind.Rainbow,
                        combo = SpecialCombo.DoublePrism
                    };
                }
                else if (IsRocketKind(other.kind))
                {
                    suppressedSpecials = new HashSet<int> { a, b };
                    comboActivation = new SpecialActivation
                    {
                        index = rainbowFinalIndex,
                        color = other.color,
                        kind = other.kind,
                        combo = SpecialCombo.PrismRocket
                    };
                }
                else if (other.kind == PieceKind.Bomb)
                {
                    suppressedSpecials = new HashSet<int> { a, b };
                    comboActivation = new SpecialActivation
                    {
                        index = rainbowFinalIndex,
                        color = other.color,
                        kind = PieceKind.Bomb,
                        combo = SpecialCombo.PrismBomb
                    };
                }
                else
                {
                    forcedColor = other.color;
                }
            }
            else if (IsRocketKind(beforeA.kind) && IsRocketKind(beforeB.kind))
            {
                forced = new HashSet<int> { a, b };
                suppressedSpecials = new HashSet<int> { a, b };
                comboActivation = new SpecialActivation
                {
                    index = b,
                    color = beforeB.color,
                    kind = PieceKind.RowRocket,
                    combo = SpecialCombo.CrossRocket
                };
            }
            else if ((IsRocketKind(beforeA.kind) && beforeB.kind == PieceKind.Bomb) ||
                     (beforeA.kind == PieceKind.Bomb && IsRocketKind(beforeB.kind)))
            {
                forced = new HashSet<int> { a, b };
                suppressedSpecials = new HashSet<int> { a, b };
                bool rocketWasA = IsRocketKind(beforeA.kind);
                Piece rocket = rocketWasA ? beforeA : beforeB;
                comboActivation = new SpecialActivation
                {
                    index = rocketWasA ? b : a,
                    color = rocket.color,
                    kind = rocket.kind,
                    combo = SpecialCombo.TripleRocket
                };
            }
            else if (beforeA.kind == PieceKind.Bomb && beforeB.kind == PieceKind.Bomb)
            {
                forced = new HashSet<int> { a, b };
                suppressedSpecials = new HashSet<int> { a, b };
                comboActivation = new SpecialActivation
                {
                    index = b,
                    color = beforeB.color,
                    kind = PieceKind.Bomb,
                    combo = SpecialCombo.DoubleBomb
                };
            }
            else if (beforeA.IsSpecial || beforeB.IsSpecial)
            {
                forced = new HashSet<int> { a, b };
            }

            return ResolveCascades(forced, a, b, blocked, forcedColor, comboActivation, suppressedSpecials, true,
                resonanceColor);
        }

        public ResolveOutcome ResolveForced(IEnumerable<int> initial, HashSet<int> blocked, int forcedColor = -1,
            int resonanceColor = -1)
        {
            return ResolveCascades(new HashSet<int>(initial), -1, -1, blocked, forcedColor, null, null, false,
                resonanceColor);
        }

        private ResolveOutcome ResolveCascades(HashSet<int> initialClear, int preferredA, int preferredB,
            HashSet<int> blocked, int forcedColor, SpecialActivation initialCombo,
            HashSet<int> suppressedSpecials, bool baseSpecialsAreRoots, int resonanceColor)
        {
            var outcome = new ResolveOutcome();
            bool first = true;

            for (int chain = 0; chain < 24; chain++)
            {
                List<MatchGroup> groups = FindMatches();
                bool useInitial = first && initialClear != null && initialClear.Count > 0;
                if (groups.Count == 0 && !useInitial)
                {
                    break;
                }

                var step = new ResolveStep { chain = chain };
                step.beforeClear = CloneCells();
                var clear = new HashSet<int>();
                var spawnMap = new Dictionary<int, List<MatchGroup>>();

                foreach (MatchGroup group in groups)
                {
                    int target = ChooseSpecialTarget(group, preferredA, preferredB);
                    List<MatchGroup> list;
                    if (!spawnMap.TryGetValue(target, out list))
                    {
                        list = new List<MatchGroup>();
                        spawnMap[target] = list;
                    }
                    list.Add(group);
                    foreach (int index in group.cells)
                    {
                        clear.Add(index);
                    }
                }

                if (useInitial)
                {
                    foreach (int index in initialClear)
                    {
                        if (index >= 0 && index < Size * Size)
                        {
                            clear.Add(index);
                        }
                    }
                }

                var spawns = new List<SpecialSpawn>();
                foreach (KeyValuePair<int, List<MatchGroup>> pair in spawnMap)
                {
                    List<MatchGroup> list = pair.Value;
                    MatchGroup firstGroup = list[0];
                    PieceKind kind;
                    if (list.Count >= 2)
                    {
                        step.energy += 20;
                        step.score += 95;
                        kind = PieceKind.Bomb;
                    }
                    else
                    {
                        step.energy += EnergyForMatch(firstGroup.Length);
                        step.score += ScoreForMatch(firstGroup.Length);
                        if (firstGroup.Length >= 5)
                        {
                            kind = PieceKind.Rainbow;
                        }
                        else if (firstGroup.Length == 4)
                        {
                            kind = firstGroup.horizontal ? PieceKind.RowRocket : PieceKind.ColRocket;
                        }
                        else
                        {
                            continue;
                        }
                    }
                    spawns.Add(new SpecialSpawn { index = pair.Key, color = firstGroup.color, kind = kind });
                }

                var rootActivations = new List<SpecialActivation>();
                var rootIndices = new HashSet<int>();
                if (baseSpecialsAreRoots)
                {
                    var baseClear = new List<int>(clear);
                    foreach (int index in baseClear)
                    {
                        if (rootIndices.Contains(index)) continue;
                        if (suppressedSpecials != null && suppressedSpecials.Contains(index)) continue;
                        Piece piece = Get(index);
                        if (!piece.IsSpecial) continue;
                        SpecialActivation root = CreateActivation(index, piece, forcedColor);
                        rootActivations.Add(root);
                        rootIndices.Add(index);
                    }
                }

                if (first && initialCombo != null)
                {
                    AddComboRange(clear, initialCombo);
                    step.activations.Add(initialCombo);
                    rootIndices.Add(initialCombo.index);
                }
                foreach (SpecialActivation root in rootActivations)
                {
                    AddActivationRange(clear, root);
                    step.activations.Add(root);
                }

                // Only direct hits from the cleared set release a special. A newly synthesized
                // special is placed after this wave and is excluded from normal color matches.
                var activatedIndices = new HashSet<int>(rootIndices);
                foreach (SpecialActivation root in rootActivations) activatedIndices.Add(root.index);
                bool expanded;
                do
                {
                    expanded = false;
                    var currentClear = new List<int>(clear);
                    foreach (int index in currentClear)
                    {
                        if (activatedIndices.Contains(index)) continue;
                        if (suppressedSpecials != null && suppressedSpecials.Contains(index)) continue;
                        Piece hitPiece = Get(index);
                        if (!hitPiece.IsSpecial) continue;
                        SpecialActivation chained = CreateActivation(index, hitPiece, -1);
                        activatedIndices.Add(index);
                        step.activations.Add(chained);
                        AddActivationRange(clear, chained);
                        expanded = true;
                    }
                } while (expanded);

                int planes;
                int bombs;
                int prisms;
                CountActivatedSpecials(step.activations, out planes, out bombs, out prisms);
                int activated = planes + bombs + prisms;
                step.activatedSpecials = activated;
                if (activated > 0)
                {
                    step.energy += CombinedSpecialEnergy(planes, bombs, prisms);
                    step.score += planes * 140 + bombs * 170 + prisms * 220;
                }
                if (chain > 0 && groups.Count > 0)
                {
                    step.energyBeforeCombo = step.energy;
                    step.comboBonus = (int)Math.Ceiling(step.energy * 0.15);
                    step.energy += step.comboBonus;
                }

                if (resonanceColor >= 0 && resonanceColor < ColorCount)
                {
                    step.resonanceColor = resonanceColor;
                    foreach (int index in clear)
                    {
                        Piece resonancePiece = Get(index);
                        if (!resonancePiece.IsEmpty && !resonancePiece.IsSpecial &&
                            resonancePiece.color == resonanceColor)
                        {
                            step.resonanceCleared++;
                        }
                    }
                    step.resonanceBonusEnergy = step.resonanceCleared * ResonanceEnergyPerPiece;
                    step.resonanceBonusScore = step.resonanceCleared * ResonanceScorePerPiece;
                    step.energy += step.resonanceBonusEnergy;
                    step.score += step.resonanceBonusScore;
                }

                foreach (int index in clear)
                {
                    cells[Row(index), Col(index)] = Piece.Empty;
                    step.cleared.Add(index);
                }

                foreach (SpecialSpawn spawn in spawns)
                {
                    if (spawn.index >= 0 && spawn.index < Size * Size)
                    {
                        cells[Row(spawn.index), Col(spawn.index)] = new Piece(spawn.color, spawn.kind);
                        step.specials.Add(spawn);
                    }
                }

                step.afterClear = CloneCells();
                DropAndRefill(chain == 0);
                step.afterDrop = CloneCells();
                outcome.steps.Add(step);
                outcome.totalEnergy += step.energy;
                outcome.totalScore += step.score;
                outcome.totalCleared += step.cleared.Count;
                outcome.maxChain = Math.Max(outcome.maxChain, chain + 1);
                first = false;
                initialClear = null;
            }

            if (blocked == null)
            {
                EnsurePlayable(null);
            }
            else
            {
                EnsurePlayable(blocked);
            }
            outcome.finalBoard = CloneCells();
            return outcome;
        }

        public static int EnergyForMatch(int length)
        {
            if (length >= 5) return 24;
            if (length == 4) return 14;
            return 6;
        }

        public static int ScoreForMatch(int length)
        {
            if (length >= 5) return 110;
            if (length == 4) return 60;
            return 25;
        }

        private static void CountActivatedSpecials(IEnumerable<SpecialActivation> activations,
            out int planes, out int bombs, out int prisms)
        {
            planes = 0;
            bombs = 0;
            prisms = 0;
            foreach (SpecialActivation activation in activations)
            {
                switch (activation.combo)
                {
                    case SpecialCombo.CrossRocket:
                        planes += 2;
                        break;
                    case SpecialCombo.TripleRocket:
                        planes++;
                        bombs++;
                        break;
                    case SpecialCombo.DoubleBomb:
                        bombs += 2;
                        break;
                    case SpecialCombo.PrismRocket:
                        planes++;
                        prisms++;
                        break;
                    case SpecialCombo.PrismBomb:
                        bombs++;
                        prisms++;
                        break;
                    case SpecialCombo.DoublePrism:
                        prisms += 2;
                        break;
                    default:
                        if (IsRocketKind(activation.kind)) planes++;
                        else if (activation.kind == PieceKind.Bomb) bombs++;
                        else if (activation.kind == PieceKind.Rainbow) prisms++;
                        break;
                }
            }
        }

        private static int CombinedSpecialEnergy(int planes, int bombs, int prisms)
        {
            if (planes > 0 && bombs > 0 && prisms > 0)
            {
                return 100 +
                       (planes - 1) * 30 +
                       (bombs - 1) * 36 +
                       (prisms - 1) * 48;
            }

            if (planes > 0 && bombs > 0)
            {
                int pairs = Math.Min(planes, bombs);
                return pairs * 60 + (planes - pairs) * 30 + (bombs - pairs) * 36;
            }

            if (planes > 0 && prisms > 0)
            {
                int pairs = Math.Min(planes, prisms);
                return pairs * 70 + (planes - pairs) * 30 + (prisms - pairs) * 48;
            }

            if (bombs > 0 && prisms > 0)
            {
                int pairs = Math.Min(bombs, prisms);
                return pairs * 75 + (bombs - pairs) * 36 + (prisms - pairs) * 48;
            }

            return planes * 30 + bombs * 36 + prisms * 48;
        }

        private static int ChooseSpecialTarget(MatchGroup group, int preferredA, int preferredB)
        {
            if (group.cells.Contains(preferredA)) return preferredA;
            if (group.cells.Contains(preferredB)) return preferredB;
            return group.cells[group.cells.Count / 2];
        }

        private void AddComboRange(HashSet<int> clear, SpecialActivation activation)
        {
            int r = Row(activation.index);
            int c = Col(activation.index);
            switch (activation.combo)
            {
                case SpecialCombo.CrossRocket:
                    for (int x = 0; x < Size; x++) clear.Add(Index(r, x));
                    for (int y = 0; y < Size; y++) clear.Add(Index(y, c));
                    break;
                case SpecialCombo.TripleRocket:
                    if (activation.kind == PieceKind.RowRocket)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int targetRow = r + dy;
                            if (!InBounds(targetRow, 0)) continue;
                            for (int x = 0; x < Size; x++) clear.Add(Index(targetRow, x));
                        }
                    }
                    else
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int targetCol = c + dx;
                            if (!InBounds(0, targetCol)) continue;
                            for (int y = 0; y < Size; y++) clear.Add(Index(y, targetCol));
                        }
                    }
                    break;
                case SpecialCombo.DoubleBomb:
                    for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        if (IsDoubleBombRangeOffset(dy, dx) && InBounds(r + dy, c + dx))
                        {
                            clear.Add(Index(r + dy, c + dx));
                        }
                    }
                    break;
                case SpecialCombo.PrismRocket:
                    for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        Piece target = cells[y, x];
                        if (target.IsEmpty || target.color != activation.color) continue;
                        int targetIndex = Index(y, x);
                        if (targetIndex == activation.index) continue;
                        clear.Add(targetIndex);
                        if (activation.kind == PieceKind.RowRocket)
                        {
                            for (int col = 0; col < Size; col++) clear.Add(Index(y, col));
                        }
                        else
                        {
                            for (int row = 0; row < Size; row++) clear.Add(Index(row, x));
                        }
                    }
                    break;
                case SpecialCombo.PrismBomb:
                    for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        Piece target = cells[y, x];
                        if (target.IsEmpty || target.color != activation.color) continue;
                        if (Index(y, x) == activation.index) continue;
                        clear.Add(Index(y, x));
                        for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            if (IsBombRangeOffset(dy, dx) && InBounds(y + dy, x + dx))
                            {
                                clear.Add(Index(y + dy, x + dx));
                            }
                        }
                    }
                    break;
                case SpecialCombo.DoublePrism:
                    for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        if (!cells[y, x].IsEmpty) clear.Add(Index(y, x));
                    }
                    break;
            }
        }

        private SpecialActivation CreateActivation(int index, Piece piece, int forcedColor)
        {
            int activationColor = piece.color;
            if (piece.kind == PieceKind.Rainbow)
            {
                if (forcedColor == -2) activationColor = -2;
                else if (forcedColor >= 0 && forcedColor < ColorCount) activationColor = forcedColor;
                else activationColor = MostCommonColor();
            }
            return new SpecialActivation
            {
                index = index,
                color = activationColor,
                kind = piece.kind,
                combo = SpecialCombo.None
            };
        }

        private void AddActivationRange(HashSet<int> clear, SpecialActivation activation)
        {
            int r = Row(activation.index), c = Col(activation.index);
            switch (activation.kind)
            {
                case PieceKind.RowRocket:
                    for (int x = 0; x < Size; x++) clear.Add(Index(r, x));
                    break;
                case PieceKind.ColRocket:
                    for (int y = 0; y < Size; y++) clear.Add(Index(y, c));
                    break;
                case PieceKind.Bomb:
                    for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        if (IsBombRangeOffset(dy, dx) && InBounds(r + dy, c + dx))
                        {
                            clear.Add(Index(r + dy, c + dx));
                        }
                    }
                    break;
                case PieceKind.Rainbow:
                    if (activation.color == -2)
                    {
                        for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                        {
                            if (!cells[y, x].IsEmpty) clear.Add(Index(y, x));
                        }
                    }
                    else
                    {
                        for (int y = 0; y < Size; y++)
                        for (int x = 0; x < Size; x++)
                        {
                            if (cells[y, x].color == activation.color) clear.Add(Index(y, x));
                        }
                    }
                    break;
            }
        }

        private int MostCommonColor()
        {
            int[] counts = new int[ColorCount];
            for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
            {
                int color = cells[r, c].color;
                if (color >= 0 && color < ColorCount) counts[color]++;
            }

            int best = 0;
            for (int i = 1; i < ColorCount; i++)
            {
                if (counts[i] > counts[best]) best = i;
            }
            return best;
        }

        private void DropAndRefill(bool useFiveBias)
        {
            for (int c = 0; c < Size; c++)
            {
                int writeRow = Size - 1;
                for (int r = Size - 1; r >= 0; r--)
                {
                    if (!cells[r, c].IsEmpty)
                    {
                        if (r != writeRow)
                        {
                            cells[writeRow, c] = cells[r, c];
                            cells[r, c] = Piece.Empty;
                        }
                        writeRow--;
                    }
                }
                for (int r = 0; r <= writeRow; r++)
                {
                    cells[r, c] = new Piece(useFiveBias ? PickBiasedRefillColor(r, c) : random.Next(ColorCount));
                }
            }
        }

        private int PickBiasedRefillColor(int row, int col)
        {
            double[] weights = new double[ColorCount];
            double total = 0.0;
            for (int color = 0; color < ColorCount; color++)
            {
                int run = LongestRunThroughIfPlaced(row, col, color);
                double weight = 1.0;
                if (run >= 5) weight = RefillFiveWeight;
                else if (run == 4) weight = RefillFourWeight;
                else if (run == 3) weight = RefillTripleWeight;
                else if (run == 2) weight = RefillPairWeight;
                weights[color] = weight;
                total += weight;
            }

            double pick = random.NextDouble() * total;
            for (int color = 0; color < ColorCount; color++)
            {
                pick -= weights[color];
                if (pick <= 0.0) return color;
            }
            return ColorCount - 1;
        }

        private int LongestRunThroughIfPlaced(int row, int col, int color)
        {
            int horizontal = 1 +
                             CountSameColor(row, col - 1, 0, -1, color) +
                             CountSameColor(row, col + 1, 0, 1, color);
            int vertical = 1 +
                           CountSameColor(row - 1, col, -1, 0, color) +
                           CountSameColor(row + 1, col, 1, 0, color);
            return Math.Max(horizontal, vertical);
        }

        private int CountSameColor(int row, int col, int dr, int dc, int color)
        {
            int count = 0;
            while (InBounds(row, col) && cells[row, col].color == color)
            {
                count++;
                row += dr;
                col += dc;
            }
            return count;
        }

        public bool HasPossibleMove(HashSet<int> blocked)
        {
            for (int r = 0; r < Size; r++)
            {
                for (int c = 0; c < Size; c++)
                {
                    int a = Index(r, c);
                    if (IsBlocked(a, blocked) || Get(a).IsEmpty)
                    {
                        continue;
                    }
                    if (c + 1 < Size)
                    {
                        int b = Index(r, c + 1);
                        if (SwapWouldWork(a, b, blocked)) return true;
                    }
                    if (r + 1 < Size)
                    {
                        int b = Index(r + 1, c);
                        if (SwapWouldWork(a, b, blocked)) return true;
                    }
                }
            }
            return false;
        }

        private bool SwapWouldWork(int a, int b, HashSet<int> blocked)
        {
            if (IsBlocked(b, blocked) || Get(b).IsEmpty)
            {
                return false;
            }
            Piece pa = Get(a);
            Piece pb = Get(b);
            if (pa.IsSpecial || pb.IsSpecial)
            {
                return true;
            }
            SwapRaw(a, b);
            bool works = FindMatches().Count > 0;
            SwapRaw(a, b);
            return works;
        }

        public bool Shuffle(HashSet<int> blocked)
        {
            int[] original = new int[Size * Size];
            for (int i = 0; i < original.Length; i++)
            {
                original[i] = cells[Row(i), Col(i)].color;
            }

            for (int attempt = 0; attempt < 80; attempt++)
            {
                var movable = new List<int>();
                var colors = new List<int>();
                for (int i = 0; i < original.Length; i++)
                {
                    if (!IsBlocked(i, blocked) && original[i] >= 0)
                    {
                        movable.Add(i);
                        colors.Add(original[i]);
                    }
                }
                for (int i = colors.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int tmp = colors[i];
                    colors[i] = colors[j];
                    colors[j] = tmp;
                }
                for (int i = 0; i < movable.Count; i++)
                {
                    cells[Row(movable[i]), Col(movable[i])] = new Piece(colors[i]);
                }
                if (FindMatches().Count == 0 && HasPossibleMove(blocked))
                {
                    return true;
                }
            }

            FillFreshBoard();
            return true;
        }

        public void EnsurePlayable(HashSet<int> blocked)
        {
            if (!HasPossibleMove(blocked))
            {
                Shuffle(blocked);
            }
        }

        private static bool IsBlocked(int index, HashSet<int> blocked)
        {
            return blocked != null && blocked.Contains(index);
        }
    }
}
