using System;
using System.Collections.Generic;
using System.IO;
using StarCoreCannon;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StarCoreCannon.EditorTools
{
    public static class StarCoreBuild
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string BuildPath = "Build/Windows/StarCoreCannon.exe";
        private const string ResultPath = "logs/build_result.json";
        private const string WebBuildPath = "Build/WebGL";
        private const string WebResultPath = "logs/webgl_build_result.json";

        [MenuItem("Star Core Cannon/Build Playable")]
        public static void BuildPlayable()
        {
            try
            {
                RunModelTestsCore();
                ConfigureProject();
                ConfigureArtImporters();
                CreateScene();
                BuildWindowsPlayer();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                string failure = "{\"status\":\"FAIL\",\"message\":\"" + Escape(exception.Message) + "\"}";
                WriteResult(failure);
                Debug.Log("AGENT_RESULT " + failure);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Star Core Cannon/Build WebGL Mobile")]
        public static void BuildWebGL()
        {
            try
            {
                RunModelTestsCore();
                ConfigureProject();
                ConfigureWebGL();
                ConfigureArtImporters();
                CreateScene();
                BuildWebGLPlayer();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                string failure = "{\"status\":\"FAIL\",\"message\":\"" + Escape(exception.Message) + "\"}";
                WriteResult(WebResultPath, failure);
                Debug.Log("AGENT_RESULT " + failure);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Star Core Cannon/Run Model Tests")]
        public static void RunModelTests()
        {
            try
            {
                RunModelTestsCore();
                Debug.Log("MODEL_TESTS PASS");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.Log("MODEL_TESTS FAIL " + exception.Message);
                EditorApplication.Exit(1);
            }
        }

        private static void RunModelTestsCore()
        {
            if (Match3Board.ColorCount != 6)
            {
                throw new InvalidOperationException("The board must contain six gem colors including pink.");
            }
            if (Match3Board.EnergyForMatch(3) != 6 ||
                Match3Board.EnergyForMatch(4) != 14 ||
                Match3Board.EnergyForMatch(5) != 24)
            {
                throw new InvalidOperationException("Energy curve test failed.");
            }
            if (Match3Board.ScoreForMatch(3) != 25 ||
                Match3Board.ScoreForMatch(4) != 60 ||
                Match3Board.ScoreForMatch(5) != 110)
            {
                throw new InvalidOperationException("Match score curve test failed.");
            }
            int bombRangeCount = 0;
            for (int dr = -2; dr <= 2; dr++)
            for (int dc = -2; dc <= 2; dc++)
            {
                if (Match3Board.IsBombRangeOffset(dr, dc)) bombRangeCount++;
            }
            Assert(bombRangeCount == 13, "Bomb range must be the 13-cell radius-2 diamond.");

            Match3Board board = new Match3Board(20261220);
            board.NewBoard();
            Assert(board.FindMatches().Count == 0, "Fresh board contains a match.");
            Assert(board.HasPossibleMove(null), "Fresh board has no valid move.");
            int naturalFiveCount = board.CountFiveMatchOpportunities();

            bool foundMove = false;
            for (int r = 0; r < Match3Board.Size && !foundMove; r++)
            {
                for (int c = 0; c < Match3Board.Size && !foundMove; c++)
                {
                    int a = Match3Board.Index(r, c);
                    if (c + 1 < Match3Board.Size)
                    {
                        Match3Board probe = new Match3Board(1);
                        probe.CopyFrom(board);
                        int b = Match3Board.Index(r, c + 1);
                        ResolveOutcome outcome = probe.ResolveAfterSwap(a, b, null);
                        if (outcome != null)
                        {
                            Assert(outcome.totalEnergy > 0, "Valid move awarded no energy.");
                            Assert(outcome.totalCleared >= 3, "Valid move cleared fewer than three pieces.");
                            Assert(outcome.steps.Count > 0, "Valid move produced no resolve step.");
                            Assert(probe.FindMatches().Count == 0, "Resolved board still has pending matches.");
                            Assert(probe.HasPossibleMove(null), "Resolved board has no valid move.");
                            AssertAllCellsFilled(probe);
                            Assert(outcome.finalBoard != null, "Resolved outcome is missing its final snapshot.");
                            AssertAllCellsFilled(outcome.finalBoard, "final snapshot");
                            foreach (ResolveStep capturedStep in outcome.steps)
                            {
                                Assert(capturedStep.beforeClear != null, "Step is missing beforeClear snapshot.");
                                Assert(capturedStep.afterClear != null, "Step is missing afterClear snapshot.");
                                Assert(capturedStep.afterDrop != null, "Step is missing afterDrop snapshot.");
                                AssertAllCellsFilled(capturedStep.beforeClear, "beforeClear snapshot");
                                Assert(CountEmpty(capturedStep.afterClear) > 0, "afterClear snapshot has no holes to fall into.");
                                AssertAllCellsFilled(capturedStep.afterDrop, "afterDrop snapshot");
                            }
                            foundMove = true;
                        }
                    }
                }
            }
            Assert(foundMove, "Could not find a valid swap on the deterministic board.");

            HashSet<int> blocked = new HashSet<int> { Match3Board.Index(0, 0) };
            Match3Board blockedBoard = new Match3Board(8);
            blockedBoard.NewBoard();
            Piece a0 = blockedBoard.Get(0, 0);
            Piece b0 = blockedBoard.Get(0, 1);
            Assert(!blockedBoard.TrySwap(Match3Board.Index(0, 0), Match3Board.Index(0, 1), blocked) ||
                   a0.IsSpecial || b0.IsSpecial || blockedBoard.FindMatches().Count == 0,
                "Blocked cell accepted a swap.");

            Match3Board specialBoard = new Match3Board(7);
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                specialBoard.Set(r, c, new Piece((r * 2 + c) % Match3Board.ColorCount));
            }
            int[] rowZero = { 0, 0, 1, 0, 2, 3, 4, 1, 2, 3 };
            for (int c = 0; c < Match3Board.Size; c++)
            {
                specialBoard.Set(0, c, new Piece(rowZero[c]));
            }
            specialBoard.Set(1, 2, new Piece(0));
            ResolveOutcome four = specialBoard.ResolveAfterSwap(
                Match3Board.Index(0, 2), Match3Board.Index(1, 2), null);
            Assert(four != null && four.steps.Count > 0 && four.steps[0].specials.Count > 0,
                "Four-in-a-row did not create a special piece.");
            Assert(four.steps[0].specials.Exists(s => s.kind == PieceKind.RowRocket),
                "Horizontal four-in-a-row did not create a row rocket.");
            Assert(four.steps[0].energy == 14 && four.steps[0].score == 60,
                "Four-in-a-row did not award 14 energy and 60 score.");

            Match3Board resonanceBoard = new Match3Board(10);
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                resonanceBoard.Set(r, c, new Piece((r * 2 + c) % Match3Board.ColorCount));
            }
            for (int c = 0; c < Match3Board.Size; c++)
            {
                resonanceBoard.Set(0, c, new Piece(rowZero[c]));
            }
            resonanceBoard.Set(1, 2, new Piece(0));
            ResolveOutcome resonanceOutcome = resonanceBoard.ResolveAfterSwap(
                Match3Board.Index(0, 2), Match3Board.Index(1, 2), null, 0);
            Assert(resonanceOutcome != null && resonanceOutcome.steps.Count > 0,
                "Boss-color resonance swap did not resolve.");
            ResolveStep resonanceStep = resonanceOutcome.steps[0];
            Assert(resonanceStep.resonanceCleared == 4 &&
                   resonanceStep.resonanceBonusEnergy == 8 &&
                   resonanceStep.resonanceBonusScore == 32 &&
                   resonanceStep.energy == 22 &&
                   resonanceStep.score == 92,
                "Boss-color resonance did not double the matching cannon contribution.");

            Match3Board compoundBoard = new Match3Board(9);
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                compoundBoard.Set(r, c, new Piece((r * 2 + c) % Match3Board.ColorCount));
            }
            int compoundTarget = Match3Board.Index(5, 5);
            int compoundSource = Match3Board.Index(4, 5);
            compoundBoard.Set(5, 5, new Piece(1));
            compoundBoard.Set(4, 5, new Piece(0));
            compoundBoard.Set(5, 4, new Piece(0));
            compoundBoard.Set(5, 6, new Piece(0));
            compoundBoard.Set(6, 5, new Piece(0));
            compoundBoard.Set(7, 5, new Piece(0));
            ResolveOutcome compoundOutcome = compoundBoard.ResolveAfterSwap(
                compoundTarget, compoundSource, null);
            Assert(compoundOutcome != null && compoundOutcome.steps.Count > 0 &&
                   compoundOutcome.steps[0].specials.Exists(
                       s => s.kind == PieceKind.Bomb && s.index == compoundTarget),
                "T-shaped match did not create a bomb at the intersection.");
            Assert(compoundOutcome.steps[0].energy == 20 && compoundOutcome.steps[0].score == 95,
                "T/L match did not award 20 energy and 95 score.");

            Match3Board activationBoard = new Match3Board(27);
            FillLatinBoard(activationBoard);
            activationBoard.Set(0, 0, new Piece(0, PieceKind.RowRocket));
            activationBoard.Set(0, 1, new Piece(0));
            activationBoard.Set(0, 2, new Piece(0));
            ResolveOutcome activationOutcome = activationBoard.ResolveForced(
                new[] { Match3Board.Index(0, 0) }, null);
            Assert(activationOutcome.steps.Count > 0 &&
                   activationOutcome.steps[0].activations.Exists(a => a.kind == PieceKind.RowRocket &&
                                                                     a.index == Match3Board.Index(0, 0)),
                "A special hit by a tool was not released in the same prop wave.");

            Match3Board adjacentIgnoredBoard = new Match3Board(28);
            FillLatinBoard(adjacentIgnoredBoard);
            int adjacentIgnoredOrigin = Match3Board.Index(4, 4);
            int adjacentIgnoredRocket = Match3Board.Index(4, 5);
            adjacentIgnoredBoard.Set(4, 5, new Piece(2, PieceKind.RowRocket));
            ResolveOutcome adjacentIgnoredOutcome = adjacentIgnoredBoard.ResolveForced(
                new[] { adjacentIgnoredOrigin }, null);
            Assert(adjacentIgnoredOutcome.steps.Count > 0 &&
                   !adjacentIgnoredOutcome.steps[0].activations.Exists(
                       a => a.index == adjacentIgnoredRocket),
                "A special adjacent to a clear but outside its range activated unexpectedly.");

            Match3Board dormantNaturalBoard = new Match3Board(29);
            FillLatinBoard(dormantNaturalBoard);
            dormantNaturalBoard.Set(2, 3, new Piece(0));
            dormantNaturalBoard.Set(2, 4, new Piece(0, PieceKind.RowRocket));
            dormantNaturalBoard.Set(2, 5, new Piece(0));
            Assert(dormantNaturalBoard.FindMatches().Count == 0,
                "A special piece was consumed by a normal color match instead of staying dormant.");
            ResolveOutcome dormantNaturalOutcome = dormantNaturalBoard.ResolveForced(
                new[] { Match3Board.Index(2, 3) }, null);
            Assert(dormantNaturalOutcome.steps.Count > 0 &&
                   !dormantNaturalOutcome.steps[0].activations.Exists(
                       a => a.index == Match3Board.Index(2, 4)),
                "A synthesized-style special released without a swap or direct special hit.");

            Match3Board bombSwapBoard = new Match3Board(41);
            FillLatinBoard(bombSwapBoard);
            int bombOrigin = Match3Board.Index(4, 4);
            int bombTarget = Match3Board.Index(4, 5);
            bombSwapBoard.Set(4, 4, new Piece(0, PieceKind.Bomb));
            bombSwapBoard.Set(4, 5, new Piece(1));
            ResolveOutcome bombSwapOutcome = bombSwapBoard.ResolveAfterSwap(bombOrigin, bombTarget, null);
            Assert(bombSwapOutcome != null && bombSwapOutcome.steps.Count > 0,
                "Swapping a bomb with a normal piece did not trigger.");
            Assert(bombSwapOutcome.steps[0].activations.Exists(a => a.kind == PieceKind.Bomb &&
                                                                  a.index == bombTarget),
                "Bomb swap did not record its immediate activation.");
            Assert(bombSwapOutcome.steps[0].cleared.Count >= 13,
                "Bomb swap failed to clear the full 13-cell diamond area.");
            Assert(bombSwapOutcome.steps[0].energy == 36 && bombSwapOutcome.steps[0].score == 170,
                "Single bomb activation did not award 36 energy and 170 score.");

            Match3Board rocketSwapBoard = new Match3Board(43);
            FillLatinBoard(rocketSwapBoard);
            int rocketOrigin = Match3Board.Index(4, 4);
            int rocketTarget = Match3Board.Index(4, 5);
            rocketSwapBoard.Set(4, 4, new Piece(2, PieceKind.RowRocket));
            rocketSwapBoard.Set(4, 5, new Piece(3));
            ResolveOutcome rocketSwapOutcome = rocketSwapBoard.ResolveAfterSwap(
                rocketOrigin, rocketTarget, null);
            Assert(rocketSwapOutcome != null && rocketSwapOutcome.steps.Count > 0,
                "Swapping a rocket with a normal piece did not trigger.");
            Assert(rocketSwapOutcome.steps[0].activations.Exists(a => a.kind == PieceKind.RowRocket &&
                                                                     a.index == rocketTarget),
                "Rocket swap did not record its immediate activation.");
            Assert(rocketSwapOutcome.steps[0].cleared.Count >= 10,
                "Rocket swap failed to clear the full row.");
            Assert(rocketSwapOutcome.steps[0].energy == 30 && rocketSwapOutcome.steps[0].score == 140,
                "Single plane activation did not award 30 energy and 140 score.");

            Match3Board chainActivationBoard = new Match3Board(47);
            FillLatinBoard(chainActivationBoard);
            chainActivationBoard.Set(4, 4, new Piece(2, PieceKind.RowRocket));
            chainActivationBoard.Set(4, 5, new Piece(0, PieceKind.Bomb));
            ResolveOutcome chainActivationOutcome = chainActivationBoard.ResolveForced(
                new[] { Match3Board.Index(4, 5) }, null);
            Assert(chainActivationOutcome.steps.Count > 0 &&
                   chainActivationOutcome.steps[0].activations.Exists(a => a.kind == PieceKind.Bomb) &&
                   chainActivationOutcome.steps[0].activations.Exists(a => a.kind == PieceKind.RowRocket &&
                                                                          a.index == Match3Board.Index(4, 4)),
                "A bomb-triggered rocket was not included in the same simultaneous prop wave.");

            Match3Board cascadeAfterWaveBoard = new Match3Board(49);
            cascadeAfterWaveBoard.NewBoard();
            cascadeAfterWaveBoard.Set(5, 5, new Piece(1, PieceKind.Bomb));
            cascadeAfterWaveBoard.Set(5, 0, new Piece(1));
            cascadeAfterWaveBoard.Set(4, 0, new Piece(0));
            cascadeAfterWaveBoard.Set(5, 1, new Piece(0));
            cascadeAfterWaveBoard.Set(5, 2, new Piece(0));
            cascadeAfterWaveBoard.Set(4, 1, new Piece(1));
            cascadeAfterWaveBoard.Set(4, 2, new Piece(1));
            ResolveOutcome cascadeAfterWaveOutcome = cascadeAfterWaveBoard.ResolveForced(
                new[] { Match3Board.Index(5, 5), Match3Board.Index(5, 0) }, null);
            Assert(cascadeAfterWaveOutcome.steps.Count > 1 &&
                   cascadeAfterWaveOutcome.steps[0].activations.Exists(
                       a => a.kind == PieceKind.Bomb && a.index == Match3Board.Index(5, 5)) &&
                   cascadeAfterWaveOutcome.steps[1].activations.Count == 0 &&
                   cascadeAfterWaveOutcome.steps[1].cleared.Contains(Match3Board.Index(5, 0)) &&
                   cascadeAfterWaveOutcome.steps[1].cleared.Contains(Match3Board.Index(5, 1)) &&
                   cascadeAfterWaveOutcome.steps[1].cleared.Contains(Match3Board.Index(5, 2)),
                "The prop wave did not finish before the natural match caused by its drop was settled.");
            Assert(cascadeAfterWaveOutcome.steps[1].comboBonus > 0 &&
                   cascadeAfterWaveOutcome.steps[1].energyBeforeCombo > 0 &&
                   cascadeAfterWaveOutcome.steps[1].energy ==
                       cascadeAfterWaveOutcome.steps[1].energyBeforeCombo +
                       cascadeAfterWaveOutcome.steps[1].comboBonus &&
                   cascadeAfterWaveOutcome.steps[1].score >= 25,
                "Cascade did not add the 15% energy bonus or preserve match score.");

            Match3Board tripleMixBoard = new Match3Board(48);
            FillLatinBoard(tripleMixBoard);
            tripleMixBoard.Set(4, 4, new Piece(0, PieceKind.Bomb));
            tripleMixBoard.Set(4, 5, new Piece(1, PieceKind.RowRocket));
            tripleMixBoard.Set(4, 6, new Piece(2, PieceKind.Rainbow));
            ResolveOutcome tripleMixOutcome = tripleMixBoard.ResolveForced(
                new[] { Match3Board.Index(4, 4) }, null);
            Assert(tripleMixOutcome.steps.Count > 0 &&
                   tripleMixOutcome.steps[0].energy == 100 &&
                   tripleMixOutcome.steps[0].score == 530,
                "Plane + bomb + prism triple combination did not award 100 energy and 530 score.");

            Match3Board crossRocketBoard = new Match3Board(51);
            FillLatinBoard(crossRocketBoard);
            crossRocketBoard.Set(4, 4, new Piece(0, PieceKind.RowRocket));
            crossRocketBoard.Set(4, 5, new Piece(1, PieceKind.ColRocket));
            ResolveOutcome crossRocketOutcome = crossRocketBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(crossRocketOutcome.steps[0].activations.Exists(a => a.combo == SpecialCombo.CrossRocket),
                "Two swapped rockets did not create the cross-rocket combo.");
            Assert(crossRocketOutcome.steps[0].cleared.Count >= 19,
                "Cross-rocket combo failed to clear its full row and column.");
            Assert(crossRocketOutcome.steps[0].energy == 60 && crossRocketOutcome.steps[0].score == 280,
                "Two-plane combo did not award two individual plane values.");

            Match3Board tripleRocketBoard = new Match3Board(53);
            FillLatinBoard(tripleRocketBoard);
            tripleRocketBoard.Set(4, 4, new Piece(2, PieceKind.RowRocket));
            tripleRocketBoard.Set(4, 5, new Piece(0, PieceKind.Bomb));
            ResolveOutcome tripleRocketOutcome = tripleRocketBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(tripleRocketOutcome.steps[0].activations.Exists(a =>
                       a.combo == SpecialCombo.TripleRocket && a.kind == PieceKind.RowRocket),
                "Rocket + bomb did not create the three-row rocket combo.");
            Assert(tripleRocketOutcome.steps[0].cleared.Count >= 30,
                "Horizontal rocket + bomb failed to clear three rows.");
            Assert(tripleRocketOutcome.steps[0].energy == 60 && tripleRocketOutcome.steps[0].score == 310,
                "Plane + bomb combo did not award 60 energy and 310 score.");

            Match3Board tripleColumnBoard = new Match3Board(55);
            FillLatinBoard(tripleColumnBoard);
            tripleColumnBoard.Set(4, 4, new Piece(2, PieceKind.ColRocket));
            tripleColumnBoard.Set(4, 5, new Piece(0, PieceKind.Bomb));
            ResolveOutcome tripleColumnOutcome = tripleColumnBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(tripleColumnOutcome.steps[0].activations.Exists(a =>
                       a.combo == SpecialCombo.TripleRocket && a.kind == PieceKind.ColRocket),
                "Vertical rocket + bomb did not create the three-column rocket combo.");
            Assert(tripleColumnOutcome.steps[0].cleared.Count >= 30,
                "Vertical rocket + bomb failed to clear three columns.");
            Assert(tripleColumnOutcome.steps[0].energy == 60 && tripleColumnOutcome.steps[0].score == 310,
                "Vertical plane + bomb combo did not award 60 energy and 310 score.");

            Match3Board doubleBombBoard = new Match3Board(57);
            FillLatinBoard(doubleBombBoard);
            doubleBombBoard.Set(4, 4, new Piece(0, PieceKind.Bomb));
            doubleBombBoard.Set(4, 5, new Piece(1, PieceKind.Bomb));
            ResolveOutcome doubleBombOutcome = doubleBombBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(doubleBombOutcome.steps[0].activations.Exists(a => a.combo == SpecialCombo.DoubleBomb),
                "Two swapped bombs did not create the double-bomb combo.");
            Assert(doubleBombOutcome.steps[0].cleared.Count >= 25,
                "Double-bomb combo failed to clear the full radius-3 diamond.");
            Assert(doubleBombOutcome.steps[0].energy == 72 && doubleBombOutcome.steps[0].score == 340,
                "Double-bomb combo did not award two individual bomb values.");

            Match3Board prismRocketBoard = new Match3Board(59);
            FillLatinBoard(prismRocketBoard);
            int prismRocketTarget = -1;
            for (int r = 0; r < Match3Board.Size && prismRocketTarget < 0; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                int index = Match3Board.Index(r, c);
                if (index != Match3Board.Index(4, 4) && index != Match3Board.Index(4, 5) &&
                    prismRocketBoard.Get(r, c).kind == PieceKind.Normal &&
                    prismRocketBoard.Get(r, c).color == 0)
                {
                    prismRocketTarget = index;
                    break;
                }
            }
            prismRocketBoard.Set(4, 4, new Piece(2, PieceKind.Rainbow));
            prismRocketBoard.Set(4, 5, new Piece(0, PieceKind.RowRocket));
            ResolveOutcome prismRocketOutcome = prismRocketBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(prismRocketOutcome.steps[0].activations.Exists(a => a.combo == SpecialCombo.PrismRocket),
                "Prism + rocket did not create the prism-rocket combo.");
            Assert(prismRocketTarget >= 0, "Prism-rocket test board had no target-color piece.");
            HashSet<int> prismRocketCleared = new HashSet<int>(prismRocketOutcome.steps[0].cleared);
            for (int c = 0; c < Match3Board.Size; c++)
            {
                Assert(prismRocketCleared.Contains(Match3Board.Index(Match3Board.Row(prismRocketTarget), c)),
                    "Prism + horizontal rocket did not clear a target-color piece's full row.");
            }
            Assert(prismRocketOutcome.steps[0].energy == 70 && prismRocketOutcome.steps[0].score == 360,
                "Plane + prism combo did not award 70 energy and 360 score.");

            Match3Board prismBombBoard = new Match3Board(61);
            FillLatinBoard(prismBombBoard);
            int prismBombTarget = -1;
            for (int r = 0; r < Match3Board.Size && prismBombTarget < 0; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                int index = Match3Board.Index(r, c);
                if (index != Match3Board.Index(4, 4) && index != Match3Board.Index(4, 5) &&
                    prismBombBoard.Get(r, c).kind == PieceKind.Normal &&
                    prismBombBoard.Get(r, c).color == 1)
                {
                    prismBombTarget = index;
                    break;
                }
            }
            prismBombBoard.Set(4, 4, new Piece(3, PieceKind.Rainbow));
            prismBombBoard.Set(4, 5, new Piece(1, PieceKind.Bomb));
            ResolveOutcome prismBombOutcome = prismBombBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(prismBombOutcome.steps[0].activations.Exists(a => a.combo == SpecialCombo.PrismBomb),
                "Prism + bomb did not create the prism-bomb combo.");
            Assert(prismBombTarget >= 0, "Prism-bomb test board had no target-color piece.");
            HashSet<int> prismBombCleared = new HashSet<int>(prismBombOutcome.steps[0].cleared);
            int bombTargetRow = Match3Board.Row(prismBombTarget);
            int bombTargetCol = Match3Board.Col(prismBombTarget);
            for (int dr = -2; dr <= 2; dr++)
            for (int dc = -2; dc <= 2; dc++)
            {
                if (Match3Board.IsBombRangeOffset(dr, dc) &&
                    Match3Board.InBounds(bombTargetRow + dr, bombTargetCol + dc))
                {
                    Assert(prismBombCleared.Contains(Match3Board.Index(bombTargetRow + dr, bombTargetCol + dc)),
                        "Prism + bomb did not explode every target-color piece's radius-2 diamond.");
                }
            }
            Assert(prismBombOutcome.steps[0].energy == 75 && prismBombOutcome.steps[0].score == 390,
                "Bomb + prism combo did not award 75 energy and 390 score.");

            Match3Board doublePrismBoard = new Match3Board(63);
            FillLatinBoard(doublePrismBoard);
            doublePrismBoard.Set(4, 4, new Piece(0, PieceKind.Rainbow));
            doublePrismBoard.Set(4, 5, new Piece(1, PieceKind.Rainbow));
            ResolveOutcome doublePrismOutcome = doublePrismBoard.ResolveAfterSwap(
                Match3Board.Index(4, 4), Match3Board.Index(4, 5), null);
            Assert(doublePrismOutcome.steps[0].activations.Exists(a => a.combo == SpecialCombo.DoublePrism),
                "Two swapped prisms did not create the double-prism combo.");
            Assert(doublePrismOutcome.steps[0].cleared.Count == Match3Board.Size * Match3Board.Size,
                "Double-prism combo did not clear all 100 board cells.");
            Assert(doublePrismOutcome.steps[0].energy == 96 && doublePrismOutcome.steps[0].score == 440,
                "Double-prism combo did not award two individual prism values.");

            Match3Board shuffleBoard = new Match3Board(19);
            shuffleBoard.NewBoard();
            Assert(shuffleBoard.Shuffle(null), "Shuffle failed.");
            Assert(shuffleBoard.FindMatches().Count == 0, "Shuffle left an immediate match.");
            Assert(shuffleBoard.HasPossibleMove(null), "Shuffle left no valid move.");
            AssertAllCellsFilled(shuffleBoard);

            const int refillTrials = 200;
            int refillRainbowTrials = 0;
            var fullTopRow = new HashSet<int>();
            for (int c = 0; c < Match3Board.Size; c++) fullTopRow.Add(c);
            for (int trial = 0; trial < refillTrials; trial++)
            {
                Match3Board refillBoard = new Match3Board(1000 + trial);
                refillBoard.NewBoard();
                ResolveOutcome refillOutcome = refillBoard.ResolveForced(fullTopRow, null);
                bool createdRainbow = false;
                foreach (ResolveStep step in refillOutcome.steps)
                {
                    if (step.specials.Exists(s => s.kind == PieceKind.Rainbow))
                    {
                        createdRainbow = true;
                        break;
                    }
                }
                if (createdRainbow) refillRainbowTrials++;
            }
            double refillRainbowRate = refillRainbowTrials / (double)refillTrials;
            Assert(refillRainbowRate >= 0.03 && refillRainbowRate <= 0.08,
                "Weighted refill fell outside the 3%-8% prism frequency band: " +
                refillRainbowTrials + "/" + refillTrials + " (" +
                refillRainbowRate.ToString("0.0%", System.Globalization.CultureInfo.InvariantCulture) + ").");

            Match3Board simBoard = new Match3Board(20261220);
            simBoard.NewBoard();
            int simulatedEnergy = 0;
            int simulatedShots = 0;
            int simulatedSpecialActivations = 0;
            int simulatedRainbows = 0;
            const int simulatedMoves = 80;
            for (int move = 0; move < simulatedMoves; move++)
            {
                if (!FindFirstMove(simBoard, out int simFrom, out int simTo))
                {
                    simBoard.EnsurePlayable(null);
                    Assert(FindFirstMove(simBoard, out simFrom, out simTo), "Simulation could not find a move.");
                }
                ResolveOutcome simOutcome = simBoard.ResolveAfterSwap(simFrom, simTo, null);
                Assert(simOutcome != null, "Simulation swap was rejected.");
                simulatedEnergy += simOutcome.totalEnergy;
                foreach (ResolveStep step in simOutcome.steps)
                {
                    simulatedSpecialActivations += step.activatedSpecials;
                    simulatedRainbows += step.specials.FindAll(s => s.kind == PieceKind.Rainbow).Count;
                }
                if (move == 19 || move == 39 || move == 59)
                {
                    var toolCells = new HashSet<int>();
                    int centerRow = 3 + (move / 20);
                    int centerCol = 3 + (move / 20);
                    for (int dr = -2; dr <= 2; dr++)
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        if (Match3Board.IsBombRangeOffset(dr, dc))
                        {
                            toolCells.Add(Match3Board.Index(centerRow + dr, centerCol + dc));
                        }
                    }
                    ResolveOutcome toolOutcome = simBoard.ResolveForced(toolCells, null);
                    simulatedEnergy += toolOutcome.totalEnergy;
                    foreach (ResolveStep step in toolOutcome.steps)
                    {
                        simulatedSpecialActivations += step.activatedSpecials;
                    }
                }
            }
            for (int hammer = 0; hammer < 3; hammer++)
            {
                ResolveOutcome toolOutcome = simBoard.ResolveForced(
                    new[] { Match3Board.Index(8, 1 + hammer * 3) }, null);
                simulatedEnergy += toolOutcome.totalEnergy;
            }
            simulatedShots = simulatedEnergy / 100;
            Debug.Log("MODEL_TESTS_CORE ok fresh=filled noInitialMatch validMove=true energyCurve=6/14/24 " +
                      "scoreCurve=25/60/110 compound=20/95 special=30/36/48 combo=60/70/75/100 " +
                      "fourCreatesRocket=true naturalFiveAtStart=" + naturalFiveCount +
                      " bombDiamond=13 bombImmediateSwap=true rocketImmediateSwap=true simultaneousChain=true" +
                      " directOnlyWave=true naturalSpecialBlocked=true dropAfterWaveCascade=true" +
                      " crossRocket=19 tripleRocket=30 doubleBomb=25" +
                      " prismRocket=true prismBomb=true doublePrism=100" +
                      " shuffle=true refillRainbow=" + refillRainbowTrials + "/" + refillTrials +
                      " refillRainbowRate=" + refillRainbowRate.ToString("0.0%", System.Globalization.CultureInfo.InvariantCulture) +
                      " simRainbows=" + simulatedRainbows + " simMoves=" + simulatedMoves +
                      " simEnergy=" + simulatedEnergy + " simAvgEnergy=" +
                      (simulatedEnergy / (float)simulatedMoves).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                      " simShots=" + simulatedShots + " simSpecialActivations=" + simulatedSpecialActivations);
        }

        private static bool FindFirstMove(Match3Board board, out int from, out int to)
        {
            Match3Board probe = new Match3Board(1);
            for (int r = 0; r < Match3Board.Size; r++)
            {
                for (int c = 0; c < Match3Board.Size; c++)
                {
                    int a = Match3Board.Index(r, c);
                    if (c + 1 < Match3Board.Size)
                    {
                        int b = Match3Board.Index(r, c + 1);
                        probe.CopyFrom(board);
                        if (probe.ResolveAfterSwap(a, b, null) != null)
                        {
                            from = a;
                            to = b;
                            return true;
                        }
                    }
                    if (r + 1 < Match3Board.Size)
                    {
                        int b = Match3Board.Index(r + 1, c);
                        probe.CopyFrom(board);
                        if (probe.ResolveAfterSwap(a, b, null) != null)
                        {
                            from = a;
                            to = b;
                            return true;
                        }
                    }
                }
            }
            from = -1;
            to = -1;
            return false;
        }

        private static void FillLatinBoard(Match3Board board)
        {
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                board.Set(r, c, new Piece((r * 2 + c) % Match3Board.ColorCount));
            }
        }

        private static void AssertAllCellsFilled(Match3Board board)
        {
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                Piece piece = board.Get(r, c);
                Assert(!piece.IsEmpty && piece.color >= 0 && piece.color < Match3Board.ColorCount,
                    "Board has an empty or invalid cell at " + r + "," + c);
            }
        }

        private static void AssertAllCellsFilled(Piece[,] grid, string label)
        {
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                Piece piece = grid[r, c];
                Assert(!piece.IsEmpty && piece.color >= 0 && piece.color < Match3Board.ColorCount,
                    label + " has an empty or invalid cell at " + r + "," + c);
            }
        }

        private static int CountEmpty(Piece[,] grid)
        {
            int count = 0;
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                if (grid[r, c].IsEmpty) count++;
            }
            return count;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void ConfigureProject()
        {
            PlayerSettings.companyName = "DSH";
            PlayerSettings.productName = "星核消消炮";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.dsh.starcorecannon");
            EditorSettings.serializationMode = SerializationMode.ForceText;
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureWebGL()
        {
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.WebGL, "com.dsh.starcorecannon");
            PlayerSettings.WebGL.template = "PROJECT:MobileTest";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.stripEngineCode = false;
            AssetDatabase.SaveAssets();
            Debug.Log("WEBGL_CONFIG_OK template=MobileTest compression=Disabled");
        }

        private static void ConfigureArtImporters()
        {
            string root = "Assets/Resources/Art";
            string[] files = Directory.GetFiles(root, "*.png", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string assetPath = files[i].Replace('\\', '/');
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                    importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                }
                if (importer == null)
                {
                    throw new InvalidOperationException("Could not load TextureImporter for " + assetPath);
                }
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.isReadable = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("ART_IMPORT_OK count=" + files.Length);
        }

        private static void CreateScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("StarCoreGame");
            root.AddComponent<StarCoreGame>();
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved) throw new InvalidOperationException("Failed to save scene " + ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("SCENE_SAVED " + ScenePath);
        }

        private static void BuildWindowsPlayer()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            string status = summary.result == BuildResult.Succeeded ? "PASS" : "FAIL";
            string json = "{\"status\":\"" + status + "\",\"result\":\"" + summary.result +
                          "\",\"errors\":" + summary.totalErrors +
                          ",\"warnings\":" + summary.totalWarnings +
                          ",\"seconds\":" + summary.totalTime.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                          ",\"bytes\":" + summary.totalSize +
                          ",\"output\":\"" + Escape(Path.GetFullPath(BuildPath)) + "\"}";
            WriteResult(json);
            Debug.Log("AGENT_RESULT " + json);
            if (summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        private static void BuildWebGLPlayer()
        {
            Directory.CreateDirectory(WebBuildPath);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WebBuildPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                PatchWebGLStaticFrameworkLoader();
            }
            string status = summary.result == BuildResult.Succeeded ? "PASS" : "FAIL";
            string json = "{\"status\":\"" + status + "\",\"result\":\"" + summary.result +
                          "\",\"errors\":" + summary.totalErrors +
                          ",\"warnings\":" + summary.totalWarnings +
                          ",\"seconds\":" + summary.totalTime.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) +
                          ",\"bytes\":" + summary.totalSize +
                          ",\"output\":\"" + Escape(Path.GetFullPath(WebBuildPath)) + "\"}";
            WriteResult(WebResultPath, json);
            Debug.Log("AGENT_RESULT " + json);
            if (summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        private static void PatchWebGLStaticFrameworkLoader()
        {
            string[] loaders = Directory.GetFiles(Path.Combine(WebBuildPath, "Build"), "*.loader.js");
            if (loaders.Length != 1)
            {
                throw new InvalidOperationException("Expected exactly one WebGL loader file.");
            }

            string path = loaders[0];
            string source = File.ReadAllText(path);
            const string original =
                "function T(){new Promise(function(a,e){var i=document.createElement(\"script\");i.src=l.frameworkUrl";
            const string replacement =
                "function T(){new Promise(function(a,e){if(\"undefined\"!=typeof unityFramework&&unityFramework){var o=unityFramework;unityFramework=null;a(o);return}var i=document.createElement(\"script\");i.src=l.frameworkUrl";
            if (source.Contains(replacement))
            {
                Debug.Log("WEBGL_STATIC_FRAMEWORK_OK already-patched " + path);
                return;
            }
            if (!source.Contains(original))
            {
                throw new InvalidOperationException("WebGL loader layout changed; static framework patch was not applied.");
            }

            File.WriteAllText(path, source.Replace(original, replacement));
            Debug.Log("WEBGL_STATIC_FRAMEWORK_OK " + path);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        private static void WriteResult(string json)
        {
            WriteResult(ResultPath, json);
        }

        private static void WriteResult(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, json);
        }
    }
}
