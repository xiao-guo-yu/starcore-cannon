using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StarCoreCannon
{
    public enum GamePhase
    {
        MainMenu,
        TowerMap,
        Battle,
        Paused,
        Victory,
        Defeat
    }

    internal sealed class AnimatedTokenFx
    {
        public RectTransform root;
        public Image baseImage;
        public Image overlayImage;
        public CanvasGroup group;
    }

    public sealed class StarCoreGame : MonoBehaviour
    {
        private enum BossSkillKind
        {
            Vines,
            Crates,
            Fog,
            SwapRegions,
            FreezeRegion,
            FlameColumn,
            WaterRow
        }

        private enum LineLockKind
        {
            None,
            FlameColumn,
            WaterRow
        }

        private enum LevelGoalRule
        {
            ScoreAtLeast,
            TurretAtLeast,
            CratesCleared,
            FogClearedByTime,
            IceClearedByTime,
            FirstWaveVines,
            RegionChainInTwoMoves,
            ObstaclesCleared,
            VinesAndFogCleared
        }

        private sealed class LevelDefinition
        {
            public int Number;
            public string Title;
            public string BossName;
            public string BossPortrait;
            public int BossColor;
            public string GoalShort;
            public float TimeSeconds;
            public int BossHp;
            public int InitialEnergy;
            public int[] Tools;
            public BossSkillKind[] Skills;
            public float SkillIntervalBonusSeconds;
            public LevelGoalRule Star2Rule;
            public int Star2Value;
            public LevelGoalRule Star3Rule;
            public int Star3Value;
            public int[] Vines = new int[0];
            public int[] Crates = new int[0];
            public int[] Fog = new int[0];
            public int[] Ice = new int[0];
            public int[] Specials = new int[0];
        }

        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;
        public const int BossStandardHp = 540;
        public const int BossMediumHp = 420;
        public const int BossHardHp = 630;
        public const int BossMaxHp = BossStandardHp;
        public const float EasyBattleSeconds = 110f;
        public const float NormalBattleSeconds = 90f;
        public const float HardBattleSeconds = 70f;
        public const float LevelBattleSeconds = 180f;
        public const int CannonMaxEnergy = 100;
        public const int CannonShotDamage = 30;
        public const float NormalAttackInterval = 6f;
        public const float EnragedAttackInterval = 4f;
        private const float CellPitch = 97f;
        private const float CellCenterOffset = 52f;
        private const float AnimatedTokenSize = 82f;
        private const float RocketVfxSpeed = 1.65f;
        private const float BombVfxSpeed = 1.60f;
        private const int TowerLevelCount = 11;
        private const int CrateCap = 7;
        private const int VineAreaSize = 3;
        private const int VineAreaCap = 3;
        private const int VineCellCap = VineAreaSize * VineAreaSize * VineAreaCap;
        private const int RegionSwapSize = 3;
        private const int RegionSwapAreaCount = 2;
        private const float LineLockSeconds = 7f;
        private const float RegionSwapWarningSeconds = 0.9f;
        private const float TowerContentHeight = 3200f;
        private const float TowerViewportHeight = 1744f;
        private const string TowerUnlockedKey = "StarCoreTower.UnlockedLevel";
        private const string TowerClearedKey = "StarCoreTower.ClearedLevel";
        private const string TowerStarsPrefix = "StarCoreTower.Stars.";

        private static readonly Color BoardInk = new Color32(19, 53, 64, 255);
        private static readonly string[] ToolNames = { "爆裂弹", "星核锤", "洗牌", "加时" };
        // Four 2x2 regions marked in the Boss composition screenshot.
        private static readonly int[,] BossRegionAnchors =
        {
            { 0, 2 },
            { 0, 7 },
            { 8, 2 },
            { 8, 7 }
        };

        private Canvas canvas;
        private RectTransform menuRoot;
        private RectTransform towerRoot;
        private RectTransform towerViewport;
        private RectTransform towerContent;
        private RectTransform battleRoot;
        private RectTransform overlayRoot;
        private RectTransform boardRect;
        private RectTransform boardFxRoot;
        private RectTransform pausePanel;
        private RectTransform resultPanel;
        private RectTransform toastRect;
        private CanvasGroup toastGroup;
        private RectTransform projectileRoot;
        private RectTransform turretShakeTarget;
        private Image bossFlash;
        private Image bossPortraitImage;
        private Image cannonGemImage;
        private Image cannonGemGlow;
        private Image lineLockEffectImage;
        private readonly Image[] regionSwapWarnings = new Image[RegionSwapAreaCount];
        private Material additiveMaterial;
        private Color cannonResonanceColor = Color.white;
        private LineLockKind activeLineLock = LineLockKind.None;
        private int activeLineLockIndex = -1;
        private float activeLineLockSeconds;
        private bool regionSwapWarningActive;
        private Coroutine regionSwapRoutine;

        private Text timerText;
        private Text levelHeaderText;
        private Text towerProgressText;
        private readonly Text[] goalTexts = new Text[3];
        private Text nextAttackText;
        private Text bossHpText;
        private Text energyText;
        private Text durabilityText;
        private Text resultTitleText;
        private Text resultStatsText;
        private Text toastText;
        private readonly Text[] countTexts = new Text[4];
        private readonly Image[] selectionGlows = new Image[4];
        private Image energyFill;
        private RectTransform energyFillRect;
        private ScrollRect towerScroll;
        private UiButton resultPrimaryButton;
        private UiButton resultSecondaryButton;

        private readonly Image[] cellFrames = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] tokenImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] specialImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] fogImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] vineImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] crateImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly Image[] iceImages = new Image[Match3Board.Size * Match3Board.Size];
        private readonly RectTransform[] cellRects = new RectTransform[Match3Board.Size * Match3Board.Size];
        private readonly Image[] towerNodeImages = new Image[TowerLevelCount];
        private readonly Image[] towerNodeGlows = new Image[TowerLevelCount];
        private readonly Text[] towerNodeLabels = new Text[TowerLevelCount];
        private readonly Text[] towerNodeStatusLabels = new Text[TowerLevelCount];
        private readonly int[] towerNodeStars = new int[TowerLevelCount];

        private Match3Board board;
        private GamePhase phase = GamePhase.MainMenu;
        private float timeRemaining;
        private float bossAttackTimer;
        private float fireAt;
        private int bossHp;
        private int currentBossMaxHp = BossMaxHp;
        private int energy;
        private int score;
        private int turretDurability;
        private bool inputLocked;
        private bool firing;
        private bool enraged;
        private int pendingShotDamage = CannonShotDamage;
        private int lastResolveCombo = 1;
        private int bossAttackCount;
        private int validMoves;
        private int shotsFired;
        private int bestCombo = 1;
        private int totalDamage;
        private int firstTap = -1;
        private int selectedTool = -1;
        private int bossSkillIndex;
        private int regionSwapCount;
        private int towerUnlockedLevel = 1;
        private int towerClearedLevel;
        private bool allLevelsUnlockedTest;
        private int selectedLevel = 1;
        private int earnedStars;
        private int firstWaveVinesCleared;
        private int obstacleLayersCleared;
        private int movesSinceRegionSwap = 999;
        private bool chainWithinTwoMovesAfterRegionSwap;
        private LevelDefinition[] levelDefinitions;
        private readonly int[] toolCounts = { 3, 3, 2, 1 };
        private readonly HashSet<int> fogCells = new HashSet<int>();
        private readonly HashSet<int> vineCells = new HashSet<int>();
        private readonly int[] crateLayers = new int[Match3Board.Size * Match3Board.Size];
        private readonly int[] iceLayers = new int[Match3Board.Size * Match3Board.Size];
        private Coroutine toastCoroutine;
        private float lastFogPulseTime;
        private bool smokeMode;
        private string captureDirectory;
        private bool hasExplicitResolutionArgument;
        private int fallAnimationCount;
        private int fallTokenAnimationTotal;
        private int fallMotionFrameTotal;
        private int lastFallMaxDistance;
        private float lastFallDuration;
        private int rocketVfxCount;
        private int bombVfxCount;
        private int prismVfxCount;
        private int crossRocketComboCount;
        private int tripleRocketComboCount;
        private int doubleBombComboCount;
        private int prismRocketComboCount;
        private int prismBombComboCount;
        private int doublePrismComboCount;
        private int specialVfxFrameTotal;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;
            ParseCommandLine();
            ConfigurePrototypeWindow();
            SetupCameraAndCanvas();
            Shader additiveShader = Resources.Load<Shader>("Shaders/UIAdditive");
            if (additiveShader != null)
            {
                additiveMaterial = new Material(additiveShader);
            }
            board = new Match3Board(Environment.TickCount);
            levelDefinitions = BuildLevelDefinitions();
            LoadTowerProgress();
            BuildMenu();
            BuildTowerMap();
            BuildBattle();
            BuildOverlays();
            BuildToast();
            overlayRoot.SetAsLastSibling();
            ShowMainMenu();
        }

        private void Start()
        {
            if (smokeMode)
            {
                StartCoroutine(SmokeTestRoutine());
            }
        }

        private void ParseCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--smoke-test" && i + 1 < args.Length)
                {
                    smokeMode = true;
                    captureDirectory = args[i + 1];
                }
                if (args[i] == "--capture-dir" && i + 1 < args.Length)
                {
                    captureDirectory = args[i + 1];
                }
                if ((args[i] == "-screen-width" || args[i] == "-screen-height") && i + 1 < args.Length)
                {
                    hasExplicitResolutionArgument = true;
                }
            }
            if (!string.IsNullOrEmpty(captureDirectory))
            {
                Directory.CreateDirectory(captureDirectory);
            }
        }

        private void ConfigurePrototypeWindow()
        {
            if (Application.isEditor ||
                Application.platform == RuntimePlatform.WebGLPlayer ||
                smokeMode ||
                hasExplicitResolutionArgument)
            {
                return;
            }
            int displayHeight = Mathf.Max(480, Screen.currentResolution.height);
            int targetHeight = Mathf.Min(960, Mathf.Max(480, displayHeight - 120));
            int targetWidth = Mathf.RoundToInt(targetHeight * 9f / 16f);
            Screen.SetResolution(targetWidth, targetHeight, FullScreenMode.Windowed);
        }

        private void SetupCameraAndCanvas()
        {
            GameObject cameraGo = GameObject.Find("Main Camera");
            if (cameraGo == null)
            {
                cameraGo = new GameObject("Main Camera");
            }
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.GetComponent<Camera>();
            if (cam == null) cam = cameraGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.025f, 0.035f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = 5f;

            if (FindObjectOfType<EventSystem>() == null)
            {
                GameObject eventGo = new GameObject("EventSystem");
                eventGo.AddComponent<EventSystem>();
                eventGo.AddComponent<StandaloneInputModule>();
            }

            GameObject canvasGo = new GameObject("StarCoreCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            scaler.referencePixelsPerUnit = 100f;

            overlayRoot = UiKit.Stretch(UiKit.Rect("Overlays", canvas.transform));
            overlayRoot.gameObject.SetActive(false);
        }

        private void BuildMenu()
        {
            menuRoot = UiKit.Stretch(UiKit.Rect("MainMenu", canvas.transform));
            Image background = AddCoverImage("MenuBackground", menuRoot, "menu_bg");
            background.raycastTarget = false;

            UiButton start = UiKit.Button("StartGameButton", menuRoot, "ui_button_green", "开始爬塔", 58,
                ShowTowerMap, null, new Color32(255, 248, 211, 255));
            UiKit.Place(start.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 247f), new Vector2(596f, 218f));

            Image halo = UiKit.Image("StartGlow", start.transform, "glow_cyan", new Color(0.34f, 0.94f, 1f, 0.14f));
            UiKit.Stretch(halo.rectTransform, -46f, -46f, -46f, -46f);
            halo.raycastTarget = false;
            halo.transform.SetAsFirstSibling();

            UiButton help = UiKit.Button("HelpButton", menuRoot, "ui_button_dark", "玩法说明", 23,
                ShowHowToPlay);
            UiKit.TopCenter(help.GetComponent<RectTransform>(), 0f, 16f, 190f, 60f);

            Text buildTag = UiKit.Text("BuildTag", menuRoot, "云端藤塔 · 30 层星核挑战", 24,
                new Color(1f, 0.96f, 0.84f, 0.86f), TextAnchor.LowerLeft, false, true);
            UiKit.BottomLeft(buildTag.rectTransform, 32f, 20f, 540f, 44f);
        }

        private void BuildTowerMap()
        {
            towerRoot = UiKit.Stretch(UiKit.Rect("TowerMap", canvas.transform));
            Image background = AddCoverImage("TowerBackground", towerRoot, "tower_bg");
            background.raycastTarget = false;

            towerViewport = UiKit.TopLeft(UiKit.Rect("TowerViewport", towerRoot),
                0f, 174f, ReferenceWidth, TowerViewportHeight);
            Image viewportHitArea = towerViewport.gameObject.AddComponent<Image>();
            viewportHitArea.color = new Color(0f, 0f, 0f, 0.002f);
            viewportHitArea.raycastTarget = true;
            towerViewport.gameObject.AddComponent<RectMask2D>();

            towerScroll = towerViewport.gameObject.AddComponent<ScrollRect>();
            towerScroll.horizontal = false;
            towerScroll.vertical = true;
            towerScroll.movementType = ScrollRect.MovementType.Elastic;
            towerScroll.elasticity = 0.08f;
            towerScroll.inertia = true;
            towerScroll.decelerationRate = 0.12f;
            towerScroll.scrollSensitivity = 72f;

            towerContent = UiKit.Rect("TowerContent", towerViewport);
            towerContent.anchorMin = new Vector2(0f, 1f);
            towerContent.anchorMax = new Vector2(0f, 1f);
            towerContent.pivot = new Vector2(0f, 1f);
            towerContent.anchoredPosition = Vector2.zero;
            towerContent.sizeDelta = new Vector2(ReferenceWidth, TowerContentHeight);
            towerScroll.content = towerContent;
            towerScroll.viewport = towerViewport;

            Image vineBackdrop = UiKit.Image("VineBackdrop", towerContent, "tower_vine_backdrop",
                new Color(1f, 1f, 1f, 0.96f));
            vineBackdrop.raycastTarget = false;
            vineBackdrop.rectTransform.anchorMin = new Vector2(0f, 1f);
            vineBackdrop.rectTransform.anchorMax = new Vector2(0f, 1f);
            vineBackdrop.rectTransform.pivot = new Vector2(0f, 1f);
            vineBackdrop.rectTransform.anchoredPosition = Vector2.zero;
            vineBackdrop.rectTransform.sizeDelta = new Vector2(ReferenceWidth, TowerContentHeight);

            for (int level = 1; level <= TowerLevelCount; level++)
            {
                Vector2 position = TowerNodePosition(level);
                Image glow = UiKit.Image("NodeGlow_" + level, towerContent, "glow_cyan",
                    new Color(0.26f, 0.93f, 1f, 0.42f));
                glow.raycastTarget = false;
                UiKit.Place(glow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(position.x, -position.y), new Vector2(330f, 236f));
                towerNodeGlows[level - 1] = glow;

                Image node = UiKit.Image("Level_" + level, towerContent, "tower_node_locked",
                    Color.white, true);
                node.preserveAspect = true;
                UiKit.Place(node.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(position.x, -position.y), new Vector2(238f, 161f));
                towerNodeImages[level - 1] = node;

                UiButton button = node.gameObject.AddComponent<UiButton>();
                button.targetGraphic = node;
                int capturedLevel = level;
                button.onClick = delegate { OnTowerLevelClicked(capturedLevel); };

                Text number = UiKit.Text("Number", node.transform, level.ToString("00"), 36,
                    new Color32(255, 250, 229, 255), TextAnchor.MiddleCenter, true, true);
                UiKit.Center(number.rectTransform, 0f, 13f, 150f, 72f);
                towerNodeLabels[level - 1] = number;

                bool milestone = level % 5 == 0;
                string initialStatus = milestone ? "宝箱层" :
                    level == TowerLevelCount ? "原测试 Boss" : "未解锁";
                Text status = UiKit.Text("Status", node.transform, initialStatus, 19,
                    new Color(1f, 0.96f, 0.82f, 0.9f), TextAnchor.MiddleCenter, true, true);
                UiKit.Center(status.rectTransform, 0f, -92f, 190f, 42f);
                towerNodeStatusLabels[level - 1] = status;
            }

            Image topShade = UiKit.Image("TowerTopShade", towerRoot, null,
                new Color(0.025f, 0.015f, 0.09f, 0.73f), true);
            UiKit.TopLeft(topShade.rectTransform, 0f, 0f, ReferenceWidth, 176f);

            UiButton back = UiKit.Button("TowerBackButton", towerRoot, "ui_button_dark", "返回", 28,
                ShowMainMenu);
            UiKit.TopLeft(back.GetComponent<RectTransform>(), 24f, 22f, 176f, 82f);

            Text title = UiKit.Text("TowerTitle", towerRoot, "云端藤塔", 48, UiKit.Gold,
                TextAnchor.MiddleCenter, true, true);
            UiKit.TopCenter(title.rectTransform, 0f, 12f, 480f, 76f);

            Image progressPanel = UiKit.Image("TowerProgressPanel", towerRoot, "ui_panel_dark");
            UiKit.TopCenter(progressPanel.rectTransform, 0f, 94f, 540f, 62f);
            towerProgressText = UiKit.Text("TowerProgressText", progressPanel.transform,
                "第 01 层 · 已通关 0 / 30", 26, UiKit.Cream, TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(towerProgressText.rectTransform, 12f, 1f, 12f, 3f);

            Image bottomBar = UiKit.Image("TowerBottomBar", towerRoot, null,
                new Color(0.025f, 0.015f, 0.09f, 0.82f));
            bottomBar.raycastTarget = false;
            UiKit.Place(bottomBar.rectTransform, Vector2.zero, Vector2.zero,
                Vector2.zero, new Vector2(ReferenceWidth, 72f));
            Text hint = UiKit.Text("TowerHint", bottomBar.transform,
                "上下滑动藤蔓 · 点击半圆平台挑战", 23, new Color(0.9f, 0.96f, 1f, 0.9f));
            UiKit.Stretch(hint.rectTransform, 12f, 2f, 12f, 4f);

            towerRoot.gameObject.SetActive(false);
        }

        private static Vector2 TowerNodePosition(int level)
        {
            float index = level - 1;
            return new Vector2(
                540f + 270f * Mathf.Sin(index * 0.92f),
                2820f - index * 220f);
        }

        private void BuildBattle()
        {
            battleRoot = UiKit.Stretch(UiKit.Rect("Battle", canvas.transform));
            Image background = AddCoverImage("BattleBackground", battleRoot, "battle_bg");
            background.raycastTarget = false;

            // The baked background supplies the framed recess. These live images swap with the level Boss.
            bossPortraitImage = UiKit.Image("BossPortrait", battleRoot, "boss_idle", Color.white);
            bossPortraitImage.preserveAspect = true;
            UiKit.TopCenter(bossPortraitImage.rectTransform, 0f, 24f, 222f, 222f);

            // The cannon crystal becomes the current Boss-color resonance gem.
            cannonGemGlow = UiKit.Image("CannonResonanceGlow", battleRoot, "glow_cyan",
                new Color(1f, 0.4f, 0.3f, 0.3f));
            UiKit.TopCenter(cannonGemGlow.rectTransform, 3f, 1642f, 144f, 144f);
            cannonGemGlow.raycastTarget = false;
            cannonGemImage = UiKit.Image("CannonResonanceGem", battleRoot, "gem_purple", Color.white);
            cannonGemImage.preserveAspect = true;
            UiKit.TopCenter(cannonGemImage.rectTransform, 3f, 1664f, 100f, 100f);
            cannonGemImage.raycastTarget = false;

            // Top-left goals card
            Image leftHeader = UiKit.Image("GoalHeader", battleRoot, "ui_panel_dark");
            UiKit.TopLeft(leftHeader.rectTransform, 74f, 30f, 252f, 58f);
            levelHeaderText = UiKit.Text("Text", leftHeader.transform, "第 01 层", 28, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(levelHeaderText.rectTransform, 4f, 2f, 4f, 4f);

            Image leftCard = UiKit.Image("GoalCard", battleRoot, "ui_cream");
            UiKit.TopLeft(leftCard.rectTransform, 24f, 88f, 388f, 120f);
            goalTexts[0] = AddGoalCell(leftCard.transform, 14f, 14f, 116f, "阿霸\n×1", BoardInk);
            goalTexts[1] = AddGoalCell(leftCard.transform, 136f, 14f, 116f, "目标\n待定", BoardInk);
            goalTexts[2] = AddGoalCell(leftCard.transform, 258f, 14f, 116f, "评价\n★★★",
                new Color32(141, 90, 23, 255));

            // Top-right timer card
            Image rightHeader = UiKit.Image("TimerHeader", battleRoot, "ui_panel_dark");
            UiKit.TopLeft(rightHeader.rectTransform, 754f, 30f, 252f, 58f);
            Text rightHeaderText = UiKit.Text("Text", rightHeader.transform, "剩余时间", 28, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(rightHeaderText.rectTransform, 4f, 2f, 4f, 4f);

            Image rightCard = UiKit.Image("TimerCard", battleRoot, "ui_cream");
            UiKit.TopLeft(rightCard.rectTransform, 682f, 88f, 376f, 120f);
            timerText = UiKit.Text("Timer", rightCard.transform, "03:00", 56, BoardInk,
                TextAnchor.MiddleCenter, true);
            UiKit.TopLeft(timerText.rectTransform, 18f, 2f, 230f, 84f);
            timerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            timerText.verticalOverflow = VerticalWrapMode.Overflow;
            nextAttackText = UiKit.Text("NextAttack", rightCard.transform, "下次攻击 00:05", 21, BoardInk,
                TextAnchor.MiddleCenter, true);
            UiKit.TopLeft(nextAttackText.rectTransform, 90f, 77f, 250f, 36f);

            UiButton pause = UiKit.Button("PauseButton", rightCard.transform, "ui_panel_dark", "Ⅱ", 28,
                PauseBattle, null, UiKit.Cream);
            UiKit.TopLeft(pause.GetComponent<RectTransform>(), 310f, 12f, 54f, 54f);

            // Boss name and HP
            Image bossBar = UiKit.Image("BossBar", battleRoot, "ui_purple_bar");
            UiKit.TopCenter(bossBar.rectTransform, 0f, 302f, 470f, 42f);
            bossHpText = UiKit.Text("BossHp", bossBar.transform,
                "吞吞兽·阿霸  " + BossMaxHp + " / " + BossMaxHp, 22, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(bossHpText.rectTransform, 6f, 0f, 6f, 2f);

            // Live board overlay
            Image boardUnderlay = UiKit.Image("LiveBoardUnderlay", battleRoot, null,
                new Color32(6, 27, 35, 255));
            UiKit.TopLeft(boardUnderlay.rectTransform, 18f, 338f, 1044f, 1068f);
            boardUnderlay.raycastTarget = false;

            Image boardPanel = UiKit.Image("LiveBoardPanel", battleRoot, "ui_panel_dark", Color.white, true);
            UiKit.TopLeft(boardPanel.rectTransform, 25f, 340f, 1030f, 1064f);
            boardRect = UiKit.TopLeft(UiKit.Rect("LiveBoard", boardPanel.transform), 27f, 43f, 977f, 977f);
            boardRect.pivot = new Vector2(0f, 1f);
            GridLayoutGroup grid = boardRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Match3Board.Size;
            grid.cellSize = new Vector2(88f, 88f);
            grid.spacing = new Vector2(9f, 9f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;

            for (int i = 0; i < Match3Board.Size * Match3Board.Size; i++)
            {
                Image cell = UiKit.Image("Cell_" + i, boardRect, "cell_bg", Color.white, false);
                RectTransform rt = cell.rectTransform;
                cellFrames[i] = cell;
                cellRects[i] = rt;

                Image token = UiKit.Image("Token", rt, null, Color.white, false);
                UiKit.Stretch(token.rectTransform, 3f, 3f, 3f, 3f);
                tokenImages[i] = token;

                Image special = UiKit.Image("Special", rt, null, Color.white, false);
                UiKit.Center(special.rectTransform, 0f, 2f, 62f, 62f);
                special.preserveAspect = true;
                specialImages[i] = special;

                Image ice = UiKit.Image("Ice", rt, null, Color.white, false);
                UiKit.Stretch(ice.rectTransform, 1f, 1f, 1f, 1f);
                ice.preserveAspect = true;
                iceImages[i] = ice;

                Image crate = UiKit.Image("Crate", rt, null, Color.white, false);
                UiKit.Stretch(crate.rectTransform, 1f, 1f, 1f, 1f);
                crate.preserveAspect = true;
                crateImages[i] = crate;

                Image vine = UiKit.Image("Vine", rt, "obstacle_vine", Color.white, false);
                UiKit.Stretch(vine.rectTransform, 0f, 0f, 0f, 0f);
                vine.preserveAspect = true;
                vineImages[i] = vine;

                Image fog = UiKit.Image("Fog", rt, "fog_cell", Color.white, false);
                UiKit.Stretch(fog.rectTransform, -2f, -2f, -2f, -2f);
                fogImages[i] = fog;
            }

            boardFxRoot = UiKit.Rect("BoardAnimationFx", boardPanel.transform);
            boardFxRoot.anchorMin = boardRect.anchorMin;
            boardFxRoot.anchorMax = boardRect.anchorMax;
            boardFxRoot.pivot = boardRect.pivot;
            boardFxRoot.anchoredPosition = boardRect.anchoredPosition;
            boardFxRoot.sizeDelta = boardRect.sizeDelta;
            boardFxRoot.gameObject.AddComponent<RectMask2D>();

            for (int i = 0; i < RegionSwapAreaCount; i++)
            {
                Image warning = UiKit.Image("RegionSwapHeart_" + i, boardFxRoot,
                    "boss_fx_heart_warning", Color.white, false);
                warning.preserveAspect = true;
                UiKit.Place(warning.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    CellCenterInFx(1, 1), new Vector2(CellPitch * RegionSwapSize - 6f,
                        CellPitch * RegionSwapSize - 6f));
                warning.enabled = false;
                regionSwapWarnings[i] = warning;
            }

            lineLockEffectImage = UiKit.Image("BossLineLockEffect", boardFxRoot, null, Color.white, false);
            lineLockEffectImage.preserveAspect = false;
            lineLockEffectImage.enabled = false;

            Image hitArea = UiKit.Image("BoardInput", boardPanel.transform, null, new Color(0f, 0f, 0f, 0.002f), true);
            RectTransform hitRect = hitArea.rectTransform;
            hitRect.anchorMin = boardRect.anchorMin;
            hitRect.anchorMax = boardRect.anchorMax;
            hitRect.pivot = boardRect.pivot;
            hitRect.anchoredPosition = boardRect.anchoredPosition;
            hitRect.sizeDelta = boardRect.sizeDelta;
            BoardInput input = hitArea.gameObject.AddComponent<BoardInput>();
            input.owner = this;
            input.boardRect = boardRect;

            // Energy gauge
            Image energyBack = UiKit.Image("EnergyBack", battleRoot, "ui_panel_dark");
            UiKit.TopLeft(energyBack.rectTransform, 336f, 1438f, 408f, 44f);
            energyFill = UiKit.Image("EnergyFill", energyBack.transform, "energy_fill", Color.white);
            energyFillRect = energyFill.rectTransform;
            energyFillRect.anchorMin = new Vector2(0f, 0f);
            energyFillRect.anchorMax = new Vector2(0f, 1f);
            energyFillRect.pivot = new Vector2(0f, 0.5f);
            energyFillRect.anchoredPosition = new Vector2(5f, 0f);
            energyFillRect.sizeDelta = new Vector2(0f, -10f);
            energyText = UiKit.Text("EnergyText", energyBack.transform, "星核能量 0% · 积分 0", 22, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(energyText.rectTransform, 4f, 1f, 4f, 3f);

            // Tool hit areas and quantity badges
            Image leftToolPair = UiKit.Image("ToolPairLeft", battleRoot, "tool_pair_left");
            UiKit.Place(leftToolPair.rectTransform, Vector2.zero, Vector2.zero,
                new Vector2(16f, 84f), new Vector2(394f, 238f));
            leftToolPair.raycastTarget = false;
            Image rightToolPair = UiKit.Image("ToolPairRight", battleRoot, "tool_pair_right");
            UiKit.Place(rightToolPair.rectTransform, Vector2.zero, Vector2.zero,
                new Vector2(692f, 84f), new Vector2(400f, 238f));
            rightToolPair.raycastTarget = false;

            float[] toolX = { 16f, 207f, 692f, 894f };
            float[] toolW = { 191f, 195f, 196f, 196f };
            float[] badgeX = { 185f, 359f, 853f, 1050f };
            float[] badgeY = { 282f, 282f, 283f, 283f };
            for (int i = 0; i < 4; i++)
            {
                int toolIndex = i;
                Image hit = UiKit.Image("ToolHit_" + ToolNames[i], battleRoot, null,
                    new Color(1f, 1f, 1f, 0.002f), true);
                UiKit.Place(hit.rectTransform, Vector2.zero, Vector2.zero, new Vector2(toolX[i], 82f),
                    new Vector2(toolW[i], 242f));
                UiButton toolButton = hit.gameObject.AddComponent<UiButton>();
                toolButton.targetGraphic = hit;
                toolButton.onClick = delegate { OnToolClicked(toolIndex); };

                Image selection = UiKit.Image("ToolSelected", battleRoot, "slot_select", Color.white);
                UiKit.Place(selection.rectTransform, Vector2.zero, Vector2.zero, new Vector2(toolX[i] - 4f, 76f),
                    new Vector2(toolW[i] + 8f, 254f));
                selection.raycastTarget = false;
                selectionGlows[i] = selection;

                Image badge = UiKit.Image("CountBadge", battleRoot, "ui_badge_red");
                UiKit.Place(badge.rectTransform, Vector2.zero, new Vector2(0.5f, 0.5f),
                    new Vector2(badgeX[i], badgeY[i]), new Vector2(64f, 64f));
                Text count = UiKit.Text("Count", badge.transform, "0", 28, UiKit.Cream,
                    TextAnchor.MiddleCenter, true, true);
                UiKit.Stretch(count.rectTransform, 0f, 1f, 0f, 0f);
                countTexts[i] = count;
            }

            // Boss hit flash and projectile layer
            bossFlash = UiKit.Image("BossHitFlash", battleRoot, "glow_red", new Color(1f, 0.3f, 0.2f, 0f));
            UiKit.TopCenter(bossFlash.rectTransform, 0f, 62f, 360f, 300f);
            bossFlash.raycastTarget = false;
            projectileRoot = UiKit.Stretch(UiKit.Rect("Projectiles", battleRoot));

            // Durability chip near turret
            Image durabilityBack = UiKit.Image("DurabilityBack", battleRoot, "ui_panel_dark");
            UiKit.Place(durabilityBack.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(28f, 328f), new Vector2(170f, 44f));
            durabilityText = UiKit.Text("DurabilityText", durabilityBack.transform, "炮台 100%", 20,
                UiKit.Cream, TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(durabilityText.rectTransform, 2f, 0f, 2f, 2f);
        }

        private Text AddGoalCell(Transform parent, float x, float y, float width, string value, Color color)
        {
            Image divider = UiKit.Image("Divider", parent, null, new Color(0.68f, 0.53f, 0.27f, 0.22f));
            UiKit.TopLeft(divider.rectTransform, x, y + 4f, 1.5f, 78f);
            Text text = UiKit.Text("Goal", parent, value, 25, color, TextAnchor.MiddleCenter, true);
            UiKit.TopLeft(text.rectTransform, x + 6f, y + 2f, width - 12f, 84f);
            text.lineSpacing = 0.88f;
            return text;
        }

        private void BuildOverlays()
        {
            overlayRoot.gameObject.SetActive(true);
            pausePanel = BuildModal("PauseModal", "游戏已暂停", "星核炮台正在等待你的指令", "继续战斗", ResumeBattle,
                "重新开始", StartBattle, "返回主页", ReturnToMenu, out Text pauseTitle, out Text pauseSubtitle);
            pauseTitle.color = UiKit.Cream;
            pauseSubtitle.color = new Color(0.82f, 0.93f, 0.95f, 1f);
            pausePanel.gameObject.SetActive(false);

            resultPanel = BuildModal("ResultModal", "胜利", "吞吞兽·阿霸已被轰回原型", "下一关", HandleResultPrimary,
                "关卡地图", ReturnToTowerMap, null, null, out Text resultTitle, out Text resultSubtitle);
            resultTitleText = resultTitle;
            resultStatsText = resultSubtitle;
            resultStatsText.fontSize = 25;
            resultStatsText.lineSpacing = 1.05f;
            resultPrimaryButton = resultPanel.Find("Panel/Primary").GetComponent<UiButton>();
            resultSecondaryButton = resultPanel.Find("Panel/Secondary").GetComponent<UiButton>();
            resultPanel.gameObject.SetActive(false);
        }

        private RectTransform BuildModal(string name, string title, string subtitle, string primaryLabel,
            Action primaryAction, string secondaryLabel, Action secondaryAction, string tertiaryLabel,
            Action tertiaryAction, out Text titleText, out Text subtitleText)
        {
            RectTransform root = UiKit.Stretch(UiKit.Rect(name, overlayRoot));
            Image shade = UiKit.Image("Shade", root, null, new Color(0.01f, 0.025f, 0.04f, 0.82f), true);
            UiKit.Stretch(shade.rectTransform);

            Image panel = UiKit.Image("Panel", root, "ui_panel_dark");
            UiKit.Center(panel.rectTransform, 0f, 20f, 820f, 760f);

            Image crest = UiKit.Image("Crest", panel.transform, "ui_ring_gold");
            UiKit.TopCenter(crest.rectTransform, 0f, 42f, 130f, 130f);
            Image crestCore = UiKit.Image("CrestCore", crest.transform, "gem_purple");
            UiKit.Center(crestCore.rectTransform, 0f, 0f, 88f, 88f);
            crestCore.preserveAspect = true;

            titleText = UiKit.Text("Title", panel.transform, title, 56, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.TopCenter(titleText.rectTransform, 0f, 172f, 680f, 90f);

            subtitleText = UiKit.Text("Subtitle", panel.transform, subtitle, 28, new Color(0.82f, 0.93f, 0.95f, 1f),
                TextAnchor.MiddleCenter, false, true);
            UiKit.TopCenter(subtitleText.rectTransform, 0f, 258f, 680f, 174f);
            subtitleText.lineSpacing = 1.22f;

            UiButton primary = UiKit.Button("Primary", panel.transform, "ui_button_green", primaryLabel, 38,
                primaryAction, null, UiKit.Cream);
            UiKit.TopCenter(primary.GetComponent<RectTransform>(), 0f, 438f, 500f, 112f);

            UiButton secondary = UiKit.Button("Secondary", panel.transform, "ui_button_dark", secondaryLabel, 32,
                secondaryAction);
            UiKit.TopCenter(secondary.GetComponent<RectTransform>(), tertiaryLabel == null ? 0f : -176f, 566f,
                tertiaryLabel == null ? 500f : 320f, 86f);

            if (tertiaryLabel != null)
            {
                UiButton tertiary = UiKit.Button("Tertiary", panel.transform, "ui_button_dark", tertiaryLabel, 32,
                    tertiaryAction);
                UiKit.TopCenter(tertiary.GetComponent<RectTransform>(), 176f, 566f, 320f, 86f);
            }
            return root;
        }

        private void BuildToast()
        {
            overlayRoot.gameObject.SetActive(true);
            Image panel = UiKit.Image("Toast", overlayRoot, "ui_panel_dark");
            panel.color = new Color(1f, 1f, 1f, 0.38f);
            toastRect = UiKit.TopCenter(panel.rectTransform, 0f, 730f, 720f, 78f);
            toastGroup = panel.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastText = UiKit.Text("ToastText", panel.transform, "", 29, UiKit.Cream,
                TextAnchor.MiddleCenter, true, true);
            UiKit.Stretch(toastText.rectTransform, 18f, 4f, 18f, 8f);
            overlayRoot.gameObject.SetActive(false);
        }

        private Image AddCoverImage(string name, Transform parent, string spriteName)
        {
            Image image = UiKit.Image(name, parent, spriteName);
            UiKit.Stretch(image.rectTransform);
            AspectRatioFitter fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            Sprite sprite = image.sprite;
            fitter.aspectRatio = sprite == null ? 9f / 16f : sprite.rect.width / sprite.rect.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return image;
        }

        private static int[] RectCells(int startRow, int rowCount, int startCol, int colCount)
        {
            int[] cells = new int[rowCount * colCount * 2];
            int write = 0;
            for (int r = startRow; r < startRow + rowCount; r++)
            for (int c = startCol; c < startCol + colCount; c++)
            {
                cells[write++] = r;
                cells[write++] = c;
            }
            return cells;
        }

        private static LevelDefinition[] BuildLevelDefinitions()
        {
            int[] standardTools = { 3, 3, 2, 1 };
            return new[]
            {
                new LevelDefinition
                {
                    Number = 1,
                    Title = "星核初醒",
                    BossName = "吞吞兽·阿霸",
                    BossPortrait = "boss_idle",
                    BossColor = 4,
                    GoalShort = "特殊\n教学",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 420,
                    InitialEnergy = 40,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Fog },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 7000,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 80,
                    Specials = new[]
                    {
                        4, 4, (int)PieceKind.RowRocket,
                        4, 5, (int)PieceKind.Bomb,
                        4, 6, (int)PieceKind.Rainbow
                    }
                },
                new LevelDefinition
                {
                    Number = 2,
                    Title = "木箱工坊",
                    BossName = "赤焰魔·炎角",
                    BossPortrait = "boss_fire",
                    BossColor = 0,
                    GoalShort = "火焰\n锁列",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 420,
                    InitialEnergy = 30,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.FlameColumn },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 8500,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 70,
                    Specials = new[] { 5, 5, (int)PieceKind.RowRocket }
                },
                new LevelDefinition
                {
                    Number = 3,
                    Title = "雾中航线",
                    BossName = "冰晶海兽·霜鳍",
                    BossPortrait = "boss_ice",
                    BossColor = 1,
                    GoalShort = "冰封\n×4",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 420,
                    InitialEnergy = 25,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.FreezeRegion },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 9000,
                    Star3Rule = LevelGoalRule.IceClearedByTime,
                    Star3Value = 45,
                    Specials = new[] { 4, 5, (int)PieceKind.Bomb }
                },
                new LevelDefinition
                {
                    Number = 4,
                    Title = "冰封回廊",
                    BossName = "苔藓精灵·芽灵",
                    BossPortrait = "boss_moss",
                    BossColor = 2,
                    GoalShort = "藤蔓\n×9",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 420,
                    InitialEnergy = 20,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Vines },
                    SkillIntervalBonusSeconds = 7f,
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 9500,
                    Star3Rule = LevelGoalRule.FirstWaveVines,
                    Star3Value = 9,
                    Specials = new[]
                    {
                        4, 4, (int)PieceKind.Rainbow,
                        5, 5, (int)PieceKind.RowRocket
                    }
                },
                new LevelDefinition
                {
                    Number = 5,
                    Title = "藤蔓哨塔",
                    BossName = "雷电兽·金雷",
                    BossPortrait = "boss_thunder",
                    BossColor = 3,
                    GoalShort = "木箱\n×7",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 540,
                    InitialEnergy = 20,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Crates },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 10000,
                    Star3Rule = LevelGoalRule.CratesCleared,
                    Star3Value = CrateCap,
                    Specials = new[]
                    {
                        5, 1, (int)PieceKind.Bomb,
                        5, 8, (int)PieceKind.RowRocket
                    }
                },
                new LevelDefinition
                {
                    Number = 6,
                    Title = "换位谜题",
                    BossName = "幽灵水母·碧影",
                    BossPortrait = "boss_jellyfish",
                    BossColor = 1,
                    GoalShort = "水柱\n锁行",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 420,
                    InitialEnergy = 35,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.WaterRow },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 10000,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 70,
                    Specials = new[]
                    {
                        3, 3, (int)PieceKind.Rainbow,
                        6, 6, (int)PieceKind.Bomb
                    }
                },
                new LevelDefinition
                {
                    Number = 7,
                    Title = "冰火双线",
                    BossName = "糖果妖精·糖糖",
                    BossPortrait = "boss_candy",
                    BossColor = 5,
                    GoalShort = "爱心\n调换",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 540,
                    InitialEnergy = 20,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.SwapRegions },
                    Star2Rule = LevelGoalRule.RegionChainInTwoMoves,
                    Star2Value = 1,
                    Star3Rule = LevelGoalRule.ScoreAtLeast,
                    Star3Value = 13000,
                    Specials = new[]
                    {
                        4, 5, (int)PieceKind.RowRocket,
                        5, 5, (int)PieceKind.Bomb
                    }
                },
                new LevelDefinition
                {
                    Number = 8,
                    Title = "藤雾迷宫",
                    BossName = "吞吞兽·阿霸",
                    BossPortrait = "boss_idle",
                    BossColor = 4,
                    GoalShort = "黑雾\n×6",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 540,
                    InitialEnergy = 20,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Fog },
                    Star2Rule = LevelGoalRule.FogClearedByTime,
                    Star2Value = 45,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 70,
                    Specials = new[]
                    {
                        6, 7, (int)PieceKind.Rainbow,
                        1, 4, (int)PieceKind.Bomb
                    }
                },
                new LevelDefinition
                {
                    Number = 9,
                    Title = "三重封锁",
                    BossName = "吞吞兽·阿霸",
                    BossPortrait = "boss_idle",
                    BossColor = 4,
                    GoalShort = "黑雾\n×6",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 630,
                    InitialEnergy = 45,
                    Tools = new[] { 4, 4, 3, 2 },
                    Skills = new[] { BossSkillKind.Fog },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 15000,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 60,
                    Specials = new[]
                    {
                        4, 2, (int)PieceKind.Rainbow,
                        4, 7, (int)PieceKind.Bomb,
                        8, 5, (int)PieceKind.RowRocket
                    }
                },
                new LevelDefinition
                {
                    Number = 10,
                    Title = "云端决斗",
                    BossName = "吞吞兽·阿霸",
                    BossPortrait = "boss_idle",
                    BossColor = 4,
                    GoalShort = "黑雾\n×6",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 630,
                    InitialEnergy = 30,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Fog },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 18000,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 70,
                    Specials = new[]
                    {
                        4, 4, (int)PieceKind.Rainbow,
                        4, 5, (int)PieceKind.Bomb,
                        5, 5, (int)PieceKind.RowRocket
                    }
                },
                new LevelDefinition
                {
                    Number = 11,
                    Title = "阿霸试炼",
                    BossName = "吞吞兽·阿霸",
                    BossPortrait = "boss_idle",
                    BossColor = 4,
                    GoalShort = "原测试\nBoss",
                    TimeSeconds = LevelBattleSeconds,
                    BossHp = 540,
                    InitialEnergy = 0,
                    Tools = standardTools,
                    Skills = new[] { BossSkillKind.Fog },
                    Star2Rule = LevelGoalRule.ScoreAtLeast,
                    Star2Value = 12000,
                    Star3Rule = LevelGoalRule.TurretAtLeast,
                    Star3Value = 70
                }
            };
        }

        private LevelDefinition CurrentLevel
        {
            get
            {
                int index = Mathf.Clamp(selectedLevel - 1, 0, levelDefinitions.Length - 1);
                return levelDefinitions[index];
            }
        }

        private bool ValidateLevelDefinitionsForSmoke()
        {
            if (levelDefinitions == null || levelDefinitions.Length != TowerLevelCount) return false;
            string[] expectedPortraits =
            {
                "boss_idle", "boss_fire", "boss_ice", "boss_moss", "boss_thunder",
                "boss_jellyfish", "boss_candy", "boss_idle", "boss_idle", "boss_idle", "boss_idle"
            };
            int[] expectedColors = { 4, 0, 1, 2, 3, 1, 5, 4, 4, 4, 4 };
            float[] expectedIntervalBonuses = { 0f, 0f, 0f, 7f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };
            BossSkillKind[] expectedSkills =
            {
                BossSkillKind.Fog,
                BossSkillKind.FlameColumn,
                BossSkillKind.FreezeRegion,
                BossSkillKind.Vines,
                BossSkillKind.Crates,
                BossSkillKind.WaterRow,
                BossSkillKind.SwapRegions,
                BossSkillKind.Fog,
                BossSkillKind.Fog,
                BossSkillKind.Fog,
                BossSkillKind.Fog
            };
            for (int i = 0; i < levelDefinitions.Length; i++)
            {
                LevelDefinition level = levelDefinitions[i];
                if (level.Number != i + 1 ||
                    string.IsNullOrEmpty(level.BossName) ||
                    level.BossPortrait != expectedPortraits[i] ||
                    level.BossColor != expectedColors[i] ||
                    !Mathf.Approximately(level.SkillIntervalBonusSeconds, expectedIntervalBonuses[i]) ||
                    !Mathf.Approximately(level.TimeSeconds, LevelBattleSeconds) ||
                    level.BossHp <= 0 ||
                    level.Tools == null || level.Tools.Length != 4 ||
                    level.Skills == null || level.Skills.Length != 1 ||
                    level.Skills[0] != expectedSkills[i] ||
                    level.Vines.Length != 0 ||
                    level.Crates.Length != 0 ||
                    level.Fog.Length != 0 ||
                    level.Ice.Length != 0)
                {
                    return false;
                }
            }

            LevelDefinition testBoss = levelDefinitions[TowerLevelCount - 1];
            int[] expectedTools = { 3, 3, 2, 1 };
            return testBoss.Number == 11 &&
                   testBoss.Title == "阿霸试炼" &&
                   Mathf.Approximately(testBoss.TimeSeconds, LevelBattleSeconds) &&
                   testBoss.BossHp == 540 &&
                   testBoss.InitialEnergy == 0 &&
                   testBoss.Tools.SequenceEqual(expectedTools) &&
                   testBoss.Skills.SequenceEqual(new[] { BossSkillKind.Fog }) &&
                   testBoss.Vines.Length == 0 &&
                   testBoss.Crates.Length == 0 &&
                   testBoss.Fog.Length == 0 &&
                   testBoss.Ice.Length == 0;
        }

        private void LoadTowerProgress()
        {
            allLevelsUnlockedTest = Application.platform == RuntimePlatform.WebGLPlayer;
            if (smokeMode)
            {
                towerUnlockedLevel = 1;
                towerClearedLevel = 0;
                selectedLevel = 1;
                Array.Clear(towerNodeStars, 0, towerNodeStars.Length);
                return;
            }
            towerUnlockedLevel = Mathf.Clamp(
                PlayerPrefs.GetInt(TowerUnlockedKey, 1), 1, TowerLevelCount);
            towerClearedLevel = Mathf.Clamp(
                PlayerPrefs.GetInt(TowerClearedKey, 0), 0, TowerLevelCount);
            if (towerClearedLevel >= towerUnlockedLevel && towerUnlockedLevel < TowerLevelCount)
            {
                towerUnlockedLevel = Mathf.Min(TowerLevelCount, towerClearedLevel + 1);
            }
            for (int level = 1; level <= TowerLevelCount; level++)
            {
                towerNodeStars[level - 1] = Mathf.Clamp(
                    PlayerPrefs.GetInt(TowerStarsPrefix + level, 0), 0, 3);
            }
            selectedLevel = towerUnlockedLevel;
        }

        private void ShowMainMenu()
        {
            phase = GamePhase.MainMenu;
            menuRoot.gameObject.SetActive(true);
            towerRoot.gameObject.SetActive(false);
            battleRoot.gameObject.SetActive(false);
            overlayRoot.gameObject.SetActive(false);
        }

        private void ShowTowerMap()
        {
            HideToast();
            if (pausePanel != null) pausePanel.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.gameObject.SetActive(false);
            phase = GamePhase.TowerMap;
            menuRoot.gameObject.SetActive(false);
            towerRoot.gameObject.SetActive(true);
            battleRoot.gameObject.SetActive(false);
            overlayRoot.gameObject.SetActive(false);
            RefreshTowerMap();
            Canvas.ForceUpdateCanvases();
            float nodeY = TowerNodePosition(towerUnlockedLevel).y;
            float travel = Mathf.Max(1f, TowerContentHeight - TowerViewportHeight);
            float offset = Mathf.Clamp(nodeY - TowerViewportHeight * 0.5f, 0f, travel);
            towerScroll.verticalNormalizedPosition = 1f - offset / travel;
        }

        private void RefreshTowerMap()
        {
            int clearedCount = towerClearedLevel;
            if (allLevelsUnlockedTest)
            {
                clearedCount = 0;
                for (int i = 0; i < towerNodeStars.Length; i++)
                {
                    if (towerNodeStars[i] > 0) clearedCount++;
                }
            }
            for (int level = 1; level <= TowerLevelCount; level++)
            {
                int index = level - 1;
                bool cleared = allLevelsUnlockedTest
                    ? towerNodeStars[index] > 0
                    : level <= towerClearedLevel;
                bool current = !cleared && (allLevelsUnlockedTest || level == towerUnlockedLevel);
                bool locked = !allLevelsUnlockedTest && level > towerUnlockedLevel;
                Image node = towerNodeImages[index];
                node.sprite = UiKit.Sprite(cleared ? "tower_node_cleared" :
                    current ? "tower_node_active" : "tower_node_locked");
                node.color = locked
                    ? new Color(0.76f, 0.82f, 1f, 0.9f)
                    : Color.white;
                towerNodeGlows[index].enabled = current;
                towerNodeGlows[index].color = new Color(0.26f, 0.93f, 1f, 0.42f);

                Text number = towerNodeLabels[index];
                number.color = locked
                    ? new Color(0.72f, 0.79f, 0.94f, 0.86f)
                    : new Color32(255, 250, 229, 255);

                bool milestone = level % 5 == 0;
                Text status = towerNodeStatusLabels[index];
                if (cleared)
                {
                    int stars = Mathf.Max(1, towerNodeStars[index]);
                    status.text = new string('★', stars) + new string('☆', 3 - stars);
                    status.color = new Color(1f, 0.86f, 0.35f, 0.96f);
                }
                else if (current)
                {
                    status.text = allLevelsUnlockedTest
                        ? (milestone ? "宝箱层" : "测试可玩")
                        : (milestone ? "宝箱层" : "当前挑战");
                    status.color = new Color(0.68f, 1f, 1f, 1f);
                }
                else
                {
                    status.text = level == TowerLevelCount ? "原测试 Boss" :
                        milestone ? "宝箱" : "未解锁";
                    status.color = new Color(0.68f, 0.74f, 0.9f, 0.78f);
                }
            }

            if (towerProgressText != null)
            {
                towerProgressText.text = allLevelsUnlockedTest
                    ? "全关卡测试 · 已通关 " + clearedCount + " / " + TowerLevelCount
                    : towerClearedLevel >= TowerLevelCount
                        ? "藤塔已登顶 · 已通关 " + towerClearedLevel + " / " + TowerLevelCount
                        : "第 " + towerUnlockedLevel.ToString("00", CultureInfo.InvariantCulture) +
                          " 层 · 已通关 " + towerClearedLevel + " / " + TowerLevelCount;
            }
        }

        private void OnTowerLevelClicked(int level)
        {
            if (phase != GamePhase.TowerMap) return;
            if (!allLevelsUnlockedTest && level > towerUnlockedLevel)
            {
                ShowToast("先通关第 " + towerUnlockedLevel + " 层，才能继续向上", UiKit.Gold, 1.6f);
                return;
            }
            selectedLevel = level;
            StartBattle();
        }

        private void StartBattle()
        {
            ResetBattleState();
            menuRoot.gameObject.SetActive(false);
            towerRoot.gameObject.SetActive(false);
            battleRoot.gameObject.SetActive(true);
            overlayRoot.gameObject.SetActive(false);
            phase = GamePhase.Battle;
            RefreshBoardVisuals();
            UpdateHud();
            LevelDefinition definition = CurrentLevel;
            ShowToast("第 " + selectedLevel.ToString("00", CultureInfo.InvariantCulture) +
                      " 层 · " + definition.BossName + " · 同色共鸣×2", UiKit.Cyan, 2.2f);
        }

        private void ResetBattleState()
        {
            LevelDefinition definition = CurrentLevel;
            int seed = smokeMode
                ? 20261220
                : unchecked(Environment.TickCount + selectedLevel * 7919);
            board = new Match3Board(seed);
            board.NewBoard();
            timeRemaining = definition.TimeSeconds;
            bossAttackTimer = 5f;
            fireAt = -1f;
            currentBossMaxHp = definition.BossHp;
            bossHp = currentBossMaxHp;
            energy = definition.InitialEnergy;
            score = 0;
            turretDurability = 100;
            inputLocked = false;
            firing = false;
            enraged = false;
            pendingShotDamage = CannonShotDamage;
            lastResolveCombo = 1;
            bossAttackCount = 0;
            validMoves = 0;
            shotsFired = 0;
            bestCombo = 1;
            totalDamage = 0;
            firstTap = -1;
            selectedTool = -1;
            bossSkillIndex = 0;
            regionSwapCount = 0;
            for (int i = 0; i < toolCounts.Length; i++)
            {
                toolCounts[i] = definition.Tools[i];
            }
            fogCells.Clear();
            vineCells.Clear();
            Array.Clear(crateLayers, 0, crateLayers.Length);
            Array.Clear(iceLayers, 0, iceLayers.Length);
            earnedStars = 0;
            firstWaveVinesCleared = 0;
            obstacleLayersCleared = 0;
            movesSinceRegionSwap = 999;
            chainWithinTwoMovesAfterRegionSwap = false;
            if (regionSwapRoutine != null)
            {
                StopCoroutine(regionSwapRoutine);
                regionSwapRoutine = null;
            }
            ClearBossSkillEffects();
            ApplyLevelLayout(definition);
            ApplyBossIdentity(definition);
            fallAnimationCount = 0;
            fallTokenAnimationTotal = 0;
            fallMotionFrameTotal = 0;
            lastFallMaxDistance = 0;
            lastFallDuration = 0f;
            rocketVfxCount = 0;
            bombVfxCount = 0;
            prismVfxCount = 0;
            crossRocketComboCount = 0;
            tripleRocketComboCount = 0;
            doubleBombComboCount = 0;
            prismRocketComboCount = 0;
            prismBombComboCount = 0;
            doublePrismComboCount = 0;
            specialVfxFrameTotal = 0;
            for (int i = 0; i < selectionGlows.Length; i++)
            {
                if (selectionGlows[i] != null) selectionGlows[i].enabled = false;
            }
            if (bossFlash != null) bossFlash.color = new Color(1f, 0.3f, 0.2f, 0f);
        }

        private void ApplyLevelLayout(LevelDefinition definition)
        {
            for (int i = 0; i + 1 < definition.Vines.Length; i += 2)
            {
                vineCells.Add(Match3Board.Index(definition.Vines[i], definition.Vines[i + 1]));
            }
            for (int i = 0; i + 1 < definition.Crates.Length; i += 2)
            {
                crateLayers[Match3Board.Index(definition.Crates[i], definition.Crates[i + 1])] = 2;
            }
            for (int i = 0; i + 1 < definition.Fog.Length; i += 2)
            {
                fogCells.Add(Match3Board.Index(definition.Fog[i], definition.Fog[i + 1]));
            }
            for (int i = 0; i + 1 < definition.Ice.Length; i += 2)
            {
                iceLayers[Match3Board.Index(definition.Ice[i], definition.Ice[i + 1])] = 2;
            }
            for (int i = 0; i + 2 < definition.Specials.Length; i += 3)
            {
                int row = definition.Specials[i];
                int col = definition.Specials[i + 1];
                PieceKind kind = (PieceKind)definition.Specials[i + 2];
                board.Set(row, col, new Piece((row * 2 + col) % Match3Board.ColorCount, kind));
            }
        }

        private void ApplyBossIdentity(LevelDefinition definition)
        {
            if (bossPortraitImage != null)
            {
                bossPortraitImage.sprite = UiKit.Sprite(definition.BossPortrait);
                bossPortraitImage.color = Color.white;
            }
            if (cannonGemImage != null)
            {
                cannonGemImage.sprite = UiKit.Sprite("gem_" + ColorName(definition.BossColor));
                cannonGemImage.color = Color.white;
            }
            cannonResonanceColor = ResonanceTint(definition.BossColor);
            if (cannonGemGlow != null)
            {
                cannonGemGlow.color = new Color(
                    cannonResonanceColor.r,
                    cannonResonanceColor.g,
                    cannonResonanceColor.b,
                    0.3f);
            }
        }

        private static Color ResonanceTint(int color)
        {
            switch (color)
            {
                case 0: return new Color(1f, 0.25f, 0.16f, 1f);
                case 1: return new Color(0.18f, 0.68f, 1f, 1f);
                case 2: return new Color(0.28f, 1f, 0.28f, 1f);
                case 3: return new Color(1f, 0.78f, 0.16f, 1f);
                case 4: return new Color(0.72f, 0.32f, 1f, 1f);
                case 5: return new Color(1f, 0.28f, 0.68f, 1f);
                default: return Color.white;
            }
        }

        private void Update()
        {
            if (phase == GamePhase.TowerMap)
            {
                UpdateTowerMapVisuals();
                return;
            }
            if (phase != GamePhase.Battle)
            {
                return;
            }
            float dt = Time.deltaTime;
            UpdateActiveLineLock(dt);
            timeRemaining -= dt;
            if (timeRemaining <= 0f)
            {
                timeRemaining = 0f;
                EndBattle(false, "时间耗尽，" + CurrentLevel.BossName + "抢走了星核能源");
                return;
            }

            if (!inputLocked)
            {
                bossAttackTimer -= dt;
                if (bossAttackTimer <= 0f)
                {
                    BossAttack();
                    if (phase != GamePhase.Battle) return;
                    ScheduleNextBossAttack();
                }
            }

            if (firing && !inputLocked && Time.time >= fireAt)
            {
                ExecuteShot();
            }
            UpdateHud();
            UpdateTimedVisuals();
        }

        private void ScheduleNextBossAttack()
        {
            float baseInterval = enraged ? EnragedAttackInterval : NormalAttackInterval;
            bossAttackTimer = baseInterval + CurrentLevel.SkillIntervalBonusSeconds;
        }

        private void UpdateTowerMapVisuals()
        {
            int index = Mathf.Clamp(towerUnlockedLevel - 1, 0, TowerLevelCount - 1);
            Image glow = towerNodeGlows[index];
            if (glow == null || !glow.enabled) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
            glow.color = new Color(0.26f, 0.93f, 1f, 0.26f + pulse * 0.34f);
            float scale = 0.94f + pulse * 0.10f;
            glow.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private void UpdateTimedVisuals()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            foreach (int index in fogCells)
            {
                if (index >= 0 && index < fogImages.Length)
                {
                    byte alpha = (byte)Mathf.RoundToInt(215f + pulse * 28f);
                    fogImages[index].color = new Color(1f, 1f, 1f, alpha / 255f);
                }
            }
            if (cannonGemGlow != null)
            {
                float glowScale = 0.94f + pulse * 0.12f;
                cannonGemGlow.rectTransform.localScale = new Vector3(glowScale, glowScale, 1f);
                cannonGemGlow.color = new Color(
                    cannonResonanceColor.r,
                    cannonResonanceColor.g,
                    cannonResonanceColor.b,
                    0.2f + pulse * 0.24f);
            }
            if (lineLockEffectImage != null && lineLockEffectImage.enabled)
            {
                float effectPulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                lineLockEffectImage.color = new Color(1f, 1f, 1f, 0.76f + effectPulse * 0.24f);
                float effectScaleX = activeLineLock == LineLockKind.FlameColumn
                    ? 0.96f + effectPulse * 0.08f
                    : 1f;
                float effectScaleY = activeLineLock == LineLockKind.WaterRow
                    ? 0.96f + effectPulse * 0.08f
                    : 1f;
                lineLockEffectImage.rectTransform.localScale = new Vector3(effectScaleX, effectScaleY, 1f);
            }
            if (regionSwapWarningActive)
            {
                float warningScale = 0.92f + pulse * 0.12f;
                for (int i = 0; i < regionSwapWarnings.Length; i++)
                {
                    Image warning = regionSwapWarnings[i];
                    if (warning == null || !warning.enabled) continue;
                    warning.color = new Color(1f, 1f, 1f, 0.72f + pulse * 0.28f);
                    warning.rectTransform.localScale = new Vector3(warningScale, warningScale, 1f);
                }
            }
        }

        private void UpdateHud()
        {
            if (levelHeaderText != null)
            {
                levelHeaderText.text = "第 " + selectedLevel.ToString("00", CultureInfo.InvariantCulture) + " 层";
            }
            if (goalTexts[1] != null && levelDefinitions != null && levelDefinitions.Length > 0)
            {
                goalTexts[0].text = ShortBossName(CurrentLevel.BossName) + "\n×1";
                goalTexts[1].text = CurrentLevel.GoalShort;
            }
            int seconds = Mathf.Max(0, Mathf.CeilToInt(timeRemaining));
            if (timerText != null)
            {
                timerText.text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds / 60, seconds % 60);
                timerText.color = seconds <= 20 ? new Color32(180, 45, 34, 255) : BoardInk;
            }
            if (nextAttackText != null)
            {
                int attackSeconds = Mathf.Max(0, Mathf.CeilToInt(bossAttackTimer));
                nextAttackText.text = (enraged ? "狂暴攻击 " : "下次攻击 ") +
                                      attackSeconds.ToString("00", CultureInfo.InvariantCulture);
                nextAttackText.color = enraged ? new Color32(180, 45, 34, 255) : BoardInk;
            }
            if (bossHpText != null)
            {
                bossHpText.text = CurrentLevel.BossName + "  " +
                                  Mathf.Max(0, bossHp) + " / " + currentBossMaxHp;
            }
            if (energyText != null)
            {
                energyText.text = (firing ? "星核聚能中… " : "星核能量 ") +
                                  Mathf.Clamp(energy, 0, CannonMaxEnergy) + "% · 积分 " +
                                  score.ToString(CultureInfo.InvariantCulture);
            }
            if (energyFillRect != null)
            {
                float fillWidth = 398f * Mathf.Clamp01(energy / (float)CannonMaxEnergy);
                energyFillRect.sizeDelta = new Vector2(fillWidth, -10f);
                energyFill.color = firing
                    ? Color.Lerp(new Color(0.55f, 0.95f, 1f, 1f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f))
                    : Color.white;
            }
            if (durabilityText != null)
            {
                durabilityText.text = "炮台 " + Mathf.Max(0, turretDurability) + "%";
                durabilityText.color = turretDurability <= 30 ? UiKit.Danger : UiKit.Cream;
            }
            for (int i = 0; i < countTexts.Length; i++)
            {
                if (countTexts[i] != null) countTexts[i].text = toolCounts[i].ToString(CultureInfo.InvariantCulture);
            }
        }

        private void RefreshBoardVisuals()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            for (int i = 0; i < Match3Board.Size * Match3Board.Size; i++)
            {
                Piece piece = board.Get(i);
                Image token = tokenImages[i];
                Image special = specialImages[i];
                Image fog = fogImages[i];
                Image vine = vineImages[i];
                Image crate = crateImages[i];
                Image ice = iceImages[i];
                Image cell = cellFrames[i];

                bool isFog = fogCells.Contains(i);
                bool isVine = vineCells.Contains(i);
                int crateLayer = crateLayers[i];
                int iceLayer = iceLayers[i];
                bool isSelected = firstTap == i || (selectedTool >= 0 && selectedTool <= 1 && firstTap == -2);

                cell.sprite = UiKit.Sprite(isSelected ? "cell_select" : "cell_bg");
                cell.color = isFog ? new Color(0.72f, 0.62f, 0.88f, 1f) : Color.white;

                bool isRainbow = piece.kind == PieceKind.Rainbow;
                bool isIndependentSpecial = piece.kind == PieceKind.Bomb ||
                                            piece.kind == PieceKind.RowRocket ||
                                            piece.kind == PieceKind.ColRocket;
                float tokenInset = isRainbow ? -4f : 3f;
                UiKit.Stretch(token.rectTransform, tokenInset, tokenInset, tokenInset, tokenInset);
                special.rectTransform.sizeDelta = new Vector2(96f, 96f);
                special.rectTransform.anchoredPosition = new Vector2(0f, 1f);
                special.rectTransform.localEulerAngles = Vector3.zero;
                special.color = Color.white;
                special.enabled = false;

                token.enabled = !piece.IsEmpty && !isIndependentSpecial;
                token.color = Color.white;
                if (!piece.IsEmpty)
                {
                    if (isRainbow)
                    {
                        token.sprite = UiKit.Sprite("special_prism");
                        token.color = isFog ? new Color(0.55f, 0.45f, 0.68f, 0.25f) : Color.white;
                    }
                    else if (isIndependentSpecial)
                    {
                        special.enabled = !isFog;
                        special.sprite = UiKit.Sprite(piece.kind == PieceKind.Bomb ? "special_bomb" : "special_rocket");
                        special.rectTransform.localEulerAngles = new Vector3(0f, 0f,
                            piece.kind == PieceKind.Bomb ? 0f :
                            piece.kind == PieceKind.RowRocket ? -25f : 65f);
                        special.color = Color.white;
                    }
                    else
                    {
                        token.sprite = UiKit.Sprite("gem_" + ColorName(piece.color));
                        token.color = isFog ? new Color(0.55f, 0.45f, 0.68f, 0.2f) : Color.white;
                    }
                }

                ice.enabled = iceLayer > 0;
                if (iceLayer > 0)
                {
                    ice.sprite = UiKit.Sprite(iceLayer >= 2 ? "obstacle_ice_full" : "obstacle_ice_broken");
                    ice.color = iceLayer >= 2
                        ? new Color(1f, 1f, 1f, 0.88f)
                        : new Color(1f, 1f, 1f, 0.78f);
                }

                crate.enabled = crateLayer > 0;
                if (crateLayer > 0)
                {
                    crate.sprite = UiKit.Sprite(crateLayer >= 2 ? "obstacle_crate_full" : "obstacle_crate_broken");
                    crate.color = Color.white;
                }

                vine.enabled = isVine;
                vine.color = new Color(1f, 1f, 1f, 0.94f);

                fog.enabled = isFog;
                fog.color = new Color(1f, 1f, 1f, 0.84f + pulse * 0.12f);
            }
        }

        private static string ColorName(int color)
        {
            switch (color)
            {
                case 0: return "red";
                case 1: return "blue";
                case 2: return "green";
                case 3: return "yellow";
                case 4: return "purple";
                case 5: return "pink";
                default: return "red";
            }
        }

        private static string ShortBossName(string name)
        {
            int divider = name.IndexOf('·');
            return divider > 0 ? name.Substring(0, divider) : name;
        }

        private HashSet<int> GetBlockedCells()
        {
            var blocked = new HashSet<int>(fogCells);
            foreach (int index in vineCells)
            {
                blocked.Add(index);
            }
            for (int i = 0; i < Match3Board.Size * Match3Board.Size; i++)
            {
                if (crateLayers[i] > 0 || iceLayers[i] > 0)
                {
                    blocked.Add(i);
                }
            }
            return blocked;
        }

        private bool IsHazardBlocked(int index)
        {
            return fogCells.Contains(index) ||
                   vineCells.Contains(index) ||
                   crateLayers[index] > 0 ||
                   iceLayers[index] > 0;
        }

        private void PauseBattle()
        {
            if (phase != GamePhase.Battle) return;
            HideToast();
            phase = GamePhase.Paused;
            overlayRoot.gameObject.SetActive(true);
            pausePanel.gameObject.SetActive(true);
            resultPanel.gameObject.SetActive(false);
        }

        private void ResumeBattle()
        {
            if (phase != GamePhase.Paused) return;
            pausePanel.gameObject.SetActive(false);
            overlayRoot.gameObject.SetActive(false);
            phase = GamePhase.Battle;
        }

        private void ReturnToMenu()
        {
            pausePanel.gameObject.SetActive(false);
            resultPanel.gameObject.SetActive(false);
            ShowMainMenu();
        }

        private void ReturnToTowerMap()
        {
            if (pausePanel != null) pausePanel.gameObject.SetActive(false);
            if (resultPanel != null) resultPanel.gameObject.SetActive(false);
            ShowTowerMap();
        }

        private void HandleResultPrimary()
        {
            if (phase == GamePhase.Victory &&
                selectedLevel < TowerLevelCount &&
                (allLevelsUnlockedTest || selectedLevel < towerUnlockedLevel))
            {
                selectedLevel++;
            }
            StartBattle();
        }

        private void CompleteTowerLevel()
        {
            if (allLevelsUnlockedTest)
            {
                towerNodeStars[selectedLevel - 1] = Mathf.Max(
                    towerNodeStars[selectedLevel - 1], earnedStars);
                PlayerPrefs.SetInt(
                    TowerStarsPrefix + selectedLevel, towerNodeStars[selectedLevel - 1]);
                PlayerPrefs.Save();
                return;
            }
            towerClearedLevel = Mathf.Max(towerClearedLevel, selectedLevel);
            if (selectedLevel >= towerUnlockedLevel && selectedLevel < TowerLevelCount)
            {
                towerUnlockedLevel = selectedLevel + 1;
            }
            else if (selectedLevel == TowerLevelCount)
            {
                towerUnlockedLevel = TowerLevelCount;
            }
            towerUnlockedLevel = Mathf.Clamp(towerUnlockedLevel, 1, TowerLevelCount);
            towerClearedLevel = Mathf.Clamp(towerClearedLevel, 0, TowerLevelCount);
            towerNodeStars[selectedLevel - 1] = Mathf.Max(
                towerNodeStars[selectedLevel - 1], earnedStars);
            PlayerPrefs.SetInt(TowerUnlockedKey, towerUnlockedLevel);
            PlayerPrefs.SetInt(TowerClearedKey, towerClearedLevel);
            PlayerPrefs.SetInt(TowerStarsPrefix + selectedLevel, towerNodeStars[selectedLevel - 1]);
            PlayerPrefs.Save();
        }

        private int CalculateLevelStars(LevelDefinition definition)
        {
            int stars = 1;
            if (IsRuleMet(definition.Star2Rule, definition.Star2Value))
            {
                stars = 2;
            }
            if (stars >= 2 && IsRuleMet(definition.Star3Rule, definition.Star3Value))
            {
                stars = 3;
            }
            return stars;
        }

        private bool IsRuleMet(LevelGoalRule rule, int value)
        {
            switch (rule)
            {
                case LevelGoalRule.ScoreAtLeast:
                    return score >= value;
                case LevelGoalRule.TurretAtLeast:
                    return turretDurability >= value;
                case LevelGoalRule.CratesCleared:
                    return CountCrateCells() == 0;
                case LevelGoalRule.FogClearedByTime:
                    return fogCells.Count == 0 && timeRemaining >= value;
                case LevelGoalRule.IceClearedByTime:
                    return CountIceCells() == 0 && timeRemaining >= value;
                case LevelGoalRule.FirstWaveVines:
                    return firstWaveVinesCleared >= value;
                case LevelGoalRule.RegionChainInTwoMoves:
                    return chainWithinTwoMovesAfterRegionSwap;
                case LevelGoalRule.ObstaclesCleared:
                    return obstacleLayersCleared >= value;
                case LevelGoalRule.VinesAndFogCleared:
                    return vineCells.Count == 0 && fogCells.Count == 0;
                default:
                    return false;
            }
        }

        private static void SetButtonLabel(UiButton button, string label)
        {
            if (button == null) return;
            Text text = button.GetComponentInChildren<Text>();
            if (text != null) text.text = label;
        }

        private void EndBattle(bool victory, string subtitle = null)
        {
            if (phase != GamePhase.Battle && phase != GamePhase.Paused) return;
            HideToast();
            if (victory)
            {
                earnedStars = CalculateLevelStars(CurrentLevel);
                CompleteTowerLevel();
            }
            phase = victory ? GamePhase.Victory : GamePhase.Defeat;
            inputLocked = true;
            firing = false;
            selectedTool = -1;
            overlayRoot.gameObject.SetActive(true);
            pausePanel.gameObject.SetActive(false);
            resultPanel.gameObject.SetActive(true);
            resultTitleText.color = victory ? UiKit.Gold : UiKit.Danger;
            if (subtitle == null)
            {
                subtitle = victory
                    ? CurrentLevel.BossName + "被击败，云上遗迹恢复安宁"
                    : "炮台耐久归零，调整策略再挑战一次";
            }
            bool hasNextLevel = victory &&
                                selectedLevel < TowerLevelCount &&
                                selectedLevel < towerUnlockedLevel;
            SetButtonLabel(resultPrimaryButton, victory
                ? hasNextLevel ? "下一关" : "再战本层"
                : "再试一次");
            SetButtonLabel(resultSecondaryButton, "关卡地图");
            int seconds = Mathf.Max(0, Mathf.CeilToInt(timeRemaining));
            string starLine = victory
                ? new string('★', earnedStars) + new string('☆', 3 - earnedStars)
                : "☆☆☆";
            resultTitleText.text = victory
                ? starLine + " 第 " + selectedLevel.ToString("00", CultureInfo.InvariantCulture) + " 层通关"
                : "第 " + selectedLevel.ToString("00", CultureInfo.InvariantCulture) + " 层失败";
            resultStatsText.text =
                subtitle + "\n\n" +
                "剩余时间  " + string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds / 60, seconds % 60) +
                "    最高连锁  ×" + bestCombo + "\n" +
                "本局积分  " + score + "    有效交换  " + validMoves + "\n" +
                "自动开炮  " + shotsFired + "    总伤害  " + totalDamage;
        }

        private void OnToolClicked(int index)
        {
            if (phase != GamePhase.Battle || inputLocked) return;
            if (toolCounts[index] <= 0)
            {
                ShowToast(ToolNames[index] + "已经用完", UiKit.Danger);
                return;
            }

            if (index == 3)
            {
                toolCounts[index]--;
                timeRemaining += 15f;
                ShowToast("星核钟表 +15 秒", UiKit.Success);
                UpdateHud();
                return;
            }
            if (index == 2)
            {
                if (activeLineLock != LineLockKind.None)
                {
                    ShowToast(LineLockName() + "期间棋盘被锁定，暂时无法洗牌", UiKit.Danger, 1.8f);
                    return;
                }
                toolCounts[index]--;
                selectedTool = -1;
                firstTap = -1;
                board.Shuffle(GetBlockedCells());
                ShowToast("棋盘已重新洗牌", UiKit.Cyan);
                UpdateToolHighlights();
                RefreshBoardVisuals();
                UpdateHud();
                return;
            }

            selectedTool = selectedTool == index ? -1 : index;
            firstTap = -1;
            UpdateToolHighlights();
            RefreshBoardVisuals();
            ShowToast(selectedTool >= 0 ? "已选择" + ToolNames[index] + "：点击棋盘目标格" : "已取消道具选择", UiKit.Cyan);
        }

        private void UpdateToolHighlights()
        {
            for (int i = 0; i < selectionGlows.Length; i++)
            {
                selectionGlows[i].enabled = selectedTool == i;
            }
        }

        public void OnBoardPointerDown(int index)
        {
            if (phase == GamePhase.Battle && selectedTool >= 0 && selectedTool <= 1)
            {
                firstTap = -2;
                RefreshBoardVisuals();
            }
        }

        public void OnBoardSwipe(int from, int to)
        {
            if (phase != GamePhase.Battle || inputLocked) return;
            if (selectedTool >= 0)
            {
                ShowToast("请先点击一个目标格使用" + ToolNames[selectedTool], UiKit.Cyan);
                firstTap = -1;
                RefreshBoardVisuals();
                return;
            }
            StartCoroutine(SwapRoutine(from, to));
        }

        public void OnBoardTap(int index)
        {
            if (phase != GamePhase.Battle || inputLocked)
            {
                firstTap = -1;
                RefreshBoardVisuals();
                return;
            }
            if (selectedTool >= 0)
            {
                if (selectedTool <= 1)
                {
                    UseTargetTool(index);
                }
                else
                {
                    selectedTool = -1;
                    firstTap = -1;
                    UpdateToolHighlights();
                    RefreshBoardVisuals();
                }
                return;
            }
            if (firstTap < 0)
            {
                firstTap = index;
                RefreshBoardVisuals();
                return;
            }
            if (firstTap == index)
            {
                firstTap = -1;
                RefreshBoardVisuals();
                return;
            }
            if (Match3Board.AreAdjacent(firstTap, index))
            {
                int from = firstTap;
                firstTap = -1;
                RefreshBoardVisuals();
                StartCoroutine(SwapRoutine(from, index));
            }
            else
            {
                firstTap = index;
                RefreshBoardVisuals();
            }
        }

        private IEnumerator SwapRoutine(int from, int to)
        {
            if (inputLocked) yield break;
            if (IsHazardBlocked(from) || IsHazardBlocked(to))
            {
                ShowToast("阻碍覆盖的星核不能交换，先消除相邻格解除", UiKit.Danger, 2.2f);
                StartCoroutine(ShakeCellsRoutine(from, to));
                yield break;
            }
            if (IsLineLockSwapBlocked(from, to))
            {
                ShowToast(LineLockName() + "：该线棋子不能与线外交换", UiKit.Danger, 2f);
                StartCoroutine(ShakeCellsRoutine(from, to));
                yield break;
            }

            inputLocked = true;
            firstTap = -1;
            Piece[,] original = board.CloneCells();
            ResolveOutcome outcome = board.ResolveAfterSwap(
                from, to, GetBlockedCells(), CurrentLevel.BossColor);
            if (outcome == null)
            {
                inputLocked = false;
                ShowToast("这一步不能形成消除", UiKit.Danger, 1.3f);
                StartCoroutine(ShakeCellsRoutine(from, to));
                yield break;
            }

            validMoves++;
            ReplaceBoard(original);
            RefreshBoardVisuals();
            yield return PlaySwapAnimation(from, to);
            yield return PlayResolutionAnimation(outcome);
            FinishPlayerAction(outcome, true);
            inputLocked = false;
            RefreshBoardVisuals();
            UpdateHud();
        }

        private void UseTargetTool(int index)
        {
            int tool = selectedTool;
            if (tool < 0 || tool > 1 || toolCounts[tool] <= 0)
            {
                selectedTool = -1;
                return;
            }
            toolCounts[tool]--;
            selectedTool = -1;
            firstTap = -1;
            UpdateToolHighlights();
            var affected = new HashSet<int>();
            if (tool == 0)
            {
                int r = Match3Board.Row(index), c = Match3Board.Col(index);
                for (int dr = -2; dr <= 2; dr++)
                for (int dc = -2; dc <= 2; dc++)
                {
                    if (Match3Board.IsBombRangeOffset(dr, dc) && Match3Board.InBounds(r + dr, c + dc))
                    {
                        affected.Add(Match3Board.Index(r + dr, c + dc));
                    }
                }
                ShowToast("爆裂弹引爆了菱形范围", UiKit.Gold);
            }
            else
            {
                affected.Add(index);
                ShowToast("星核锤击碎了目标星核", UiKit.Gold);
            }
            StartCoroutine(tool == 0
                ? ForcedClearRoutine(affected, PieceKind.Bomb, index)
                : ForcedClearRoutine(affected));
        }

        private IEnumerator ForcedClearRoutine(HashSet<int> affected, PieceKind? injectedKind = null,
            int effectCenter = -1)
        {
            if (inputLocked) yield break;
            inputLocked = true;
            Piece[,] original = board.CloneCells();
            ResolveOutcome outcome = board.ResolveForced(
                affected, GetBlockedCells(), -1, CurrentLevel.BossColor);
            if (injectedKind.HasValue && outcome.steps.Count > 0 && effectCenter >= 0)
            {
                int color = original[Match3Board.Row(effectCenter), Match3Board.Col(effectCenter)].color;
                outcome.steps[0].activations.Insert(0, new SpecialActivation
                {
                    index = effectCenter,
                    kind = injectedKind.Value,
                    color = Mathf.Max(0, color)
                });
            }
            ReplaceBoard(original);
            RefreshBoardVisuals();
            yield return PlayResolutionAnimation(outcome);
            FinishPlayerAction(outcome, true);
            inputLocked = false;
            RefreshBoardVisuals();
            UpdateHud();
        }

        private IEnumerator ShakeCellsRoutine(int a, int b)
        {
            RectTransform ra = cellRects[a];
            RectTransform rb = cellRects[b];
            Vector2 pa = ra.anchoredPosition;
            Vector2 pb = rb.anchoredPosition;
            float elapsed = 0f;
            while (elapsed < 0.22f)
            {
                elapsed += Time.unscaledDeltaTime;
                float offset = Mathf.Sin(elapsed * 95f) * 5f * (1f - elapsed / 0.22f);
                ra.anchoredPosition = pa + new Vector2(offset, 0f);
                rb.anchoredPosition = pb - new Vector2(offset, 0f);
                yield return null;
            }
            ra.anchoredPosition = pa;
            rb.anchoredPosition = pb;
        }

        private void ReplaceBoard(Piece[,] source)
        {
            if (source == null) return;
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                board.Set(r, c, source[r, c]);
            }
        }

        private IEnumerator PlayResolutionAnimation(ResolveOutcome outcome)
        {
            if (outcome == null) yield break;

            var hazardHitIndices = new HashSet<int>();
            for (int s = 0; s < outcome.steps.Count; s++)
            {
                ResolveStep step = outcome.steps[s];
                ReplaceBoard(step.beforeClear);
                RefreshBoardVisuals();
                yield return null;

                if (step.activations.Count > 0)
                {
                    yield return PlaySpecialEffectAnimation(step);
                }
                else
                {
                    yield return PlayClearAnimation(step);
                }

                ReplaceBoard(step.afterClear);
                if (step.chain == 0)
                {
                    AdvanceHazardsForStep(step.cleared, hazardHitIndices);
                }
                else
                {
                    RefreshBoardVisuals();
                }
                yield return PlayDropAnimation(step);

                ReplaceBoard(step.afterDrop);
                RefreshBoardVisuals();

                int combo = step.chain + 1;
                lastResolveCombo = combo;
                bestCombo = Mathf.Max(bestCombo, combo);
                if (step.energy > 0 || step.score > 0)
                {
                    string feedback = "";
                    if (step.energy > 0) feedback += "+" + step.energy + " 能量";
                    if (step.score > 0)
                    {
                        feedback += (feedback.Length > 0 ? "  ·  " : "") + "+" + step.score + " 分";
                    }
                    if (step.resonanceCleared > 0)
                    {
                        feedback += "  ·  共鸣×2";
                    }
                    FloatingText(540f, 1466f, feedback, UiKit.Cyan, 27, 520f);
                    if (step.energy > 0) AddEnergy(step.energy, combo);
                    if (step.score > 0) AddScore(step.score);
                    UpdateHud();
                }

                if (step.specials.Count > 0)
                {
                    foreach (SpecialSpawn spawn in step.specials)
                    {
                        string label = spawn.kind == PieceKind.Bomb ? "爆裂炸弹！" :
                            spawn.kind == PieceKind.Rainbow ? "彩虹棱镜！" :
                            spawn.kind == PieceKind.RowRocket ? "横向火箭！" : "纵向火箭！";
                        ShowToast(label, UiKit.Gold, 1.25f);
                    }
                }
                if (step.chain > 0)
                {
                    ShowToast("连锁 ×" + combo + "，星核能量继续上升！", UiKit.Success, 1.15f);
                }
                yield return new WaitForSeconds(0.055f);
            }

            ReplaceBoard(outcome.finalBoard);
            RefreshBoardVisuals();
            UpdateHud();
            yield return new WaitForSeconds(0.04f);
        }

        private IEnumerator PlaySwapAnimation(int from, int to)
        {
            Piece pieceFrom = board.Get(from);
            Piece pieceTo = board.Get(to);
            HideCellPiece(from);
            HideCellPiece(to);
            Vector2 fromCenter = CellCenterInFx(Match3Board.Row(from), Match3Board.Col(from));
            Vector2 toCenter = CellCenterInFx(Match3Board.Row(to), Match3Board.Col(to));
            AnimatedTokenFx movingFrom = CreateAnimatedToken(pieceFrom, fromCenter, AnimatedTokenSize);
            AnimatedTokenFx movingTo = CreateAnimatedToken(pieceTo, toCenter, AnimatedTokenSize);

            float elapsed = 0f;
            const float duration = 0.13f;
            while (elapsed < duration)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = t * t * (3f - 2f * t);
                movingFrom.root.anchoredPosition = Vector2.LerpUnclamped(fromCenter, toCenter, eased);
                movingTo.root.anchoredPosition = Vector2.LerpUnclamped(toCenter, fromCenter, eased);
                float lift = 1f + 0.045f * Mathf.Sin(t * Mathf.PI);
                movingFrom.root.localScale = new Vector3(lift, lift, 1f);
                movingTo.root.localScale = new Vector3(lift, lift, 1f);
                yield return null;
            }

            DestroyFx(movingFrom);
            DestroyFx(movingTo);
        }

        private IEnumerator PlaySpecialEffectAnimation(ResolveStep step)
        {
            int activationCount = step.activations.Count;
            var effectSets = new List<HashSet<int>>(activationCount);
            var owner = new Dictionary<int, int>();
            var handled = new HashSet<int>();
            for (int i = 0; i < activationCount; i++)
            {
                SpecialActivation activation = step.activations[i];
                if (activation.combo == SpecialCombo.CrossRocket) crossRocketComboCount++;
                else if (activation.combo == SpecialCombo.TripleRocket) tripleRocketComboCount++;
                else if (activation.combo == SpecialCombo.DoubleBomb) doubleBombComboCount++;
                else if (activation.combo == SpecialCombo.PrismRocket) prismRocketComboCount++;
                else if (activation.combo == SpecialCombo.PrismBomb) prismBombComboCount++;
                else if (activation.combo == SpecialCombo.DoublePrism) doublePrismComboCount++;
                HashSet<int> effectCells = BuildEffectCells(step, activation);
                effectSets.Add(effectCells);
                foreach (int index in effectCells)
                {
                    handled.Add(index);
                    owner[index] = i;
                }
            }

            // Each chained special keeps ownership of its own trigger cell so its VFX is always visible.
            for (int i = 0; i < activationCount; i++)
            {
                int origin = step.activations[i].index;
                int previousOwner;
                if (owner.TryGetValue(origin, out previousOwner) && previousOwner != i)
                {
                    effectSets[previousOwner].Remove(origin);
                }
                owner[origin] = i;
                effectSets[i].Add(origin);
            }

            // Launch every prop in the wave now; waiting on the handles afterwards keeps them concurrent.
            var running = new List<Coroutine>(activationCount);
            for (int i = 0; i < activationCount; i++)
            {
                running.Add(StartCoroutine(PlayActivationVfx(step, step.activations[i], effectSets[i])));
            }
            for (int i = 0; i < running.Count; i++)
            {
                yield return running[i];
            }

            var remainder = new List<int>();
            for (int i = 0; i < step.cleared.Count; i++)
            {
                if (!handled.Contains(step.cleared[i])) remainder.Add(step.cleared[i]);
            }
            if (remainder.Count > 0)
            {
                yield return PlayClearAnimation(step, remainder);
            }
        }

        private IEnumerator PlayActivationVfx(ResolveStep step, SpecialActivation activation,
            HashSet<int> effectCells)
        {
            if (activation.combo == SpecialCombo.PrismRocket)
            {
                yield return PlayPrismRocketVfx(step, activation, effectCells);
            }
            else if (activation.combo == SpecialCombo.PrismBomb)
            {
                yield return PlayPrismBombVfx(step, activation, effectCells);
            }
            else if (activation.combo == SpecialCombo.DoublePrism)
            {
                yield return PlayDoublePrismVfx(step, activation, effectCells);
            }
            else
            {
                switch (activation.kind)
                {
                    case PieceKind.RowRocket:
                    case PieceKind.ColRocket:
                        yield return PlayRocketVfx(step, activation, effectCells);
                        break;
                    case PieceKind.Bomb:
                        yield return PlayBombVfx(step, activation, effectCells,
                            activation.combo == SpecialCombo.DoubleBomb ? 3 : 2);
                        break;
                    case PieceKind.Rainbow:
                        yield return PlayPrismVfx(step, activation, effectCells);
                        break;
                }
            }
        }

        private HashSet<int> BuildEffectCells(ResolveStep step, SpecialActivation activation)
        {
            var cleared = new HashSet<int>(step.cleared);
            var handled = new HashSet<int>();
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            if (activation.combo != SpecialCombo.None)
            {
                switch (activation.combo)
                {
                    case SpecialCombo.CrossRocket:
                        for (int c = 0; c < Match3Board.Size; c++)
                        {
                            int index = Match3Board.Index(originRow, c);
                            if (cleared.Contains(index)) handled.Add(index);
                        }
                        for (int r = 0; r < Match3Board.Size; r++)
                        {
                            int index = Match3Board.Index(r, originCol);
                            if (cleared.Contains(index)) handled.Add(index);
                        }
                        break;
                    case SpecialCombo.TripleRocket:
                        if (activation.kind == PieceKind.RowRocket)
                        {
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                int r = originRow + dy;
                                if (!Match3Board.InBounds(r, 0)) continue;
                                for (int c = 0; c < Match3Board.Size; c++)
                                {
                                    int index = Match3Board.Index(r, c);
                                    if (cleared.Contains(index)) handled.Add(index);
                                }
                            }
                        }
                        else
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int c = originCol + dx;
                                if (!Match3Board.InBounds(0, c)) continue;
                                for (int r = 0; r < Match3Board.Size; r++)
                                {
                                    int index = Match3Board.Index(r, c);
                                    if (cleared.Contains(index)) handled.Add(index);
                                }
                            }
                        }
                        break;
                    case SpecialCombo.DoubleBomb:
                        for (int dr = -3; dr <= 3; dr++)
                        for (int dc = -3; dc <= 3; dc++)
                        {
                            if (!Match3Board.IsDoubleBombRangeOffset(dr, dc)) continue;
                            if (!Match3Board.InBounds(originRow + dr, originCol + dc)) continue;
                            int index = Match3Board.Index(originRow + dr, originCol + dc);
                            if (cleared.Contains(index)) handled.Add(index);
                        }
                        break;
                    case SpecialCombo.PrismRocket:
                        foreach (int index in cleared)
                        {
                            int r = Match3Board.Row(index);
                            int c = Match3Board.Col(index);
                            Piece piece = step.beforeClear[r, c];
                            if (piece.IsEmpty || piece.color != activation.color) continue;
                            handled.Add(index);
                            if (activation.kind == PieceKind.RowRocket)
                            {
                                for (int x = 0; x < Match3Board.Size; x++)
                                {
                                    int lineIndex = Match3Board.Index(r, x);
                                    if (cleared.Contains(lineIndex)) handled.Add(lineIndex);
                                }
                            }
                            else
                            {
                                for (int y = 0; y < Match3Board.Size; y++)
                                {
                                    int lineIndex = Match3Board.Index(y, c);
                                    if (cleared.Contains(lineIndex)) handled.Add(lineIndex);
                                }
                            }
                        }
                        handled.Add(activation.index);
                        break;
                    case SpecialCombo.PrismBomb:
                        foreach (int index in cleared)
                        {
                            int r = Match3Board.Row(index);
                            int c = Match3Board.Col(index);
                            Piece piece = step.beforeClear[r, c];
                            if (piece.IsEmpty || piece.color != activation.color) continue;
                            handled.Add(index);
                            for (int dr = -2; dr <= 2; dr++)
                            for (int dc = -2; dc <= 2; dc++)
                            {
                                if (!Match3Board.IsBombRangeOffset(dr, dc)) continue;
                                if (!Match3Board.InBounds(r + dr, c + dc)) continue;
                                int affected = Match3Board.Index(r + dr, c + dc);
                                if (cleared.Contains(affected)) handled.Add(affected);
                            }
                        }
                        handled.Add(activation.index);
                        break;
                    case SpecialCombo.DoublePrism:
                        handled.UnionWith(cleared);
                        break;
                }
                return handled;
            }
            switch (activation.kind)
            {
                case PieceKind.RowRocket:
                    for (int c = 0; c < Match3Board.Size; c++)
                    {
                        int index = Match3Board.Index(originRow, c);
                        if (cleared.Contains(index)) handled.Add(index);
                    }
                    break;
                case PieceKind.ColRocket:
                    for (int r = 0; r < Match3Board.Size; r++)
                    {
                        int index = Match3Board.Index(r, originCol);
                        if (cleared.Contains(index)) handled.Add(index);
                    }
                    break;
                case PieceKind.Bomb:
                    for (int dr = -2; dr <= 2; dr++)
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        if (!Match3Board.IsBombRangeOffset(dr, dc)) continue;
                        if (!Match3Board.InBounds(originRow + dr, originCol + dc)) continue;
                        int index = Match3Board.Index(originRow + dr, originCol + dc);
                        if (cleared.Contains(index)) handled.Add(index);
                    }
                    break;
                case PieceKind.Rainbow:
                    foreach (int index in cleared)
                    {
                        if (index == activation.index)
                        {
                            handled.Add(index);
                            continue;
                        }
                        Piece piece = step.beforeClear[Match3Board.Row(index), Match3Board.Col(index)];
                        if (!piece.IsEmpty && (activation.color == -2 || piece.color == activation.color))
                        {
                            handled.Add(index);
                        }
                    }
                    break;
            }
            return handled;
        }

        private struct RocketLane
        {
            public bool horizontal;
            public int lineIndex;
        }

        private IEnumerator PlayRocketVfx(ResolveStep step, SpecialActivation activation, HashSet<int> handled)
        {
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            var lanes = new List<RocketLane>();
            if (activation.combo == SpecialCombo.CrossRocket)
            {
                lanes.Add(new RocketLane { horizontal = true, lineIndex = originRow });
                lanes.Add(new RocketLane { horizontal = false, lineIndex = originCol });
            }
            else if (activation.combo == SpecialCombo.TripleRocket)
            {
                if (activation.kind == PieceKind.RowRocket)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int row = originRow + dy;
                        if (Match3Board.InBounds(row, 0)) lanes.Add(new RocketLane { horizontal = true, lineIndex = row });
                    }
                }
                else
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int col = originCol + dx;
                        if (Match3Board.InBounds(0, col)) lanes.Add(new RocketLane { horizontal = false, lineIndex = col });
                    }
                }
            }
            else
            {
                lanes.Add(new RocketLane
                {
                    horizontal = activation.kind == PieceKind.RowRocket,
                    lineIndex = activation.kind == PieceKind.RowRocket ? originRow : originCol
                });
            }
            yield return PlayRocketLanesVfx(step, activation, handled, lanes);
        }

        private IEnumerator PlayRocketLanesVfx(ResolveStep step, SpecialActivation activation,
            HashSet<int> handled, List<RocketLane> lanes)
        {
            rocketVfxCount++;
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            Vector2 origin = CellCenterInFx(originRow, originCol);
            Dictionary<int, AnimatedTokenFx> cellFx = PrepareEffectCells(step, handled, activation.index);
            HideCellPiece(activation.index);
            bool primaryHorizontal = lanes.Count > 0 ? lanes[0].horizontal : activation.kind == PieceKind.RowRocket;

            Image glow = CreateAdditiveImage("RocketChargeGlow", "vfx_glow_warm", Color.white);
            UiKit.Place(glow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(188f, 188f));
            Image chargeHero = UiKit.Image("RocketChargeHero", boardFxRoot, "special_rocket", Color.white, false);
            UiKit.Place(chargeHero.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(96f, 96f));
            chargeHero.rectTransform.localEulerAngles = new Vector3(0f, 0f, primaryHorizontal ? -22f : 68f);

            var beams = new List<Image>(lanes.Count);
            var flyingRockets = new List<Image>(lanes.Count);
            for (int laneIndex = 0; laneIndex < lanes.Count; laneIndex++)
            {
                RocketLane lane = lanes[laneIndex];
                Image beam = CreateAdditiveImage("RocketBeam", "vfx_rocket_beam", Color.white);
                beam.type = Image.Type.Filled;
                beam.fillMethod = Image.FillMethod.Horizontal;
                beam.fillOrigin = 0;
                beam.fillAmount = 0f;
                if (lane.horizontal)
                {
                    float y = -(CellCenterOffset + lane.lineIndex * CellPitch);
                    UiKit.Place(beam.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                        new Vector2(0f, y), new Vector2(977f, 112f));
                }
                else
                {
                    float x = CellCenterOffset + lane.lineIndex * CellPitch;
                    UiKit.Place(beam.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                        new Vector2(x, 0f), new Vector2(977f, 112f));
                    beam.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
                }
                beams.Add(beam);

                Image flyingRocket = UiKit.Image("RocketFlying", boardFxRoot, "special_rocket", Color.white, false);
                Vector2 rocketStart = lane.horizontal
                    ? new Vector2(49f, -(CellCenterOffset + lane.lineIndex * CellPitch))
                    : new Vector2(CellCenterOffset + lane.lineIndex * CellPitch, -49f);
                UiKit.Place(flyingRocket.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    rocketStart, new Vector2(116f, 116f));
                flyingRocket.rectTransform.localEulerAngles = new Vector3(0f, 0f, lane.horizontal ? -42f : -132f);
                flyingRocket.enabled = false;
                flyingRockets.Add(flyingRocket);
            }

            float elapsed = 0f;
            const float launch = 0.42f;
            const float flight = 0.80f;
            const float total = 1.50f;
            while (elapsed < total)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime * RocketVfxSpeed;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, total);

                float heroScale;
                float heroAlpha;
                if (t < launch)
                {
                    heroScale = 1f + 0.03f * Mathf.Sin(2f * Mathf.PI * t / 0.45f);
                    heroAlpha = 1f;
                }
                else
                {
                    float p = Mathf.Clamp01((t - launch) / 0.12f);
                    heroScale = 1f + 0.22f * p;
                    heroAlpha = 1f - p;
                }
                chargeHero.rectTransform.localScale = new Vector3(heroScale, heroScale, 1f);
                chargeHero.color = new Color(1f, 1f, 1f, heroAlpha);
                float chargeGlow = t < launch
                    ? 0.48f + 0.24f * Mathf.Sin(2f * Mathf.PI * t / 0.45f)
                    : heroAlpha * 0.6f;
                glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(chargeGlow));

                float flightProgress = Mathf.Clamp01((t - launch) / flight);
                float frontNormalized = Mathf.Lerp(68f / 1360f, 1480f / 1360f, flightProgress);
                float beamOpacity = t < launch
                    ? 0f
                    : SmoothStep01(launch, launch + 0.13f, t) *
                      (1f - SmoothStep01(launch + flight, launch + flight + 0.28f, t));
                bool flightVisible = t >= launch && t <= 1.26f;
                float rocketAlpha = Mathf.Clamp01((t - launch) / 0.08f);
                float pixel = Mathf.Clamp01(frontNormalized) * 977f;
                float rocketScale = Mathf.Lerp(0.88f, 1.08f, flightProgress);
                for (int laneIndex = 0; laneIndex < lanes.Count; laneIndex++)
                {
                    RocketLane lane = lanes[laneIndex];
                    Image beam = beams[laneIndex];
                    beam.fillAmount = Mathf.Clamp01(frontNormalized);
                    beam.color = new Color(1f, 1f, 1f, Mathf.Clamp01(beamOpacity));
                    beam.enabled = beamOpacity > 0.002f;

                    Image flyingRocket = flyingRockets[laneIndex];
                    flyingRocket.enabled = flightVisible;
                    if (flightVisible)
                    {
                        flyingRocket.rectTransform.anchoredPosition = lane.horizontal
                            ? new Vector2(pixel, -(CellCenterOffset + lane.lineIndex * CellPitch))
                            : new Vector2(CellCenterOffset + lane.lineIndex * CellPitch, -pixel);
                        flyingRocket.rectTransform.localScale = new Vector3(rocketScale, rocketScale, 1f);
                        flyingRocket.color = new Color(1f, 1f, 1f, rocketAlpha);
                    }
                }

                foreach (KeyValuePair<int, AnimatedTokenFx> pair in cellFx)
                {
                    int cellRow = Match3Board.Row(pair.Key);
                    int cellCol = Match3Board.Col(pair.Key);
                    Vector2 center = CellCenterInFx(cellRow, cellCol);
                    float clearStart = launch + flight;
                    for (int laneIndex = 0; laneIndex < lanes.Count; laneIndex++)
                    {
                        RocketLane lane = lanes[laneIndex];
                        bool onLane = lane.horizontal ? cellRow == lane.lineIndex : cellCol == lane.lineIndex;
                        if (!onLane) continue;
                        float alongPx = lane.horizontal ? center.x : -center.y;
                        float start = launch + flight * Mathf.Clamp01((alongPx - 48.8f) / 1014.8f);
                        clearStart = Mathf.Min(clearStart, start);
                    }
                    float p = Mathf.Clamp01((t - clearStart) / 0.13f);
                    UpdateCellFxPop(pair.Value, p);
                }
                yield return null;
            }

            Destroy(glow.gameObject);
            Destroy(chargeHero.gameObject);
            for (int i = 0; i < beams.Count; i++) Destroy(beams[i].gameObject);
            for (int i = 0; i < flyingRockets.Count; i++) Destroy(flyingRockets[i].gameObject);
            DestroyCellFx(cellFx);
        }

        private IEnumerator PlayBombVfx(ResolveStep step, SpecialActivation activation, HashSet<int> handled,
            int radius = 2)
        {
            bombVfxCount++;
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            Vector2 origin = CellCenterInFx(originRow, originCol);
            Dictionary<int, AnimatedTokenFx> cellFx = PrepareEffectCells(step, handled, activation.index);
            HideCellPiece(activation.index);

            Image chargeGlow = CreateAdditiveImage("BombChargeGlow", "vfx_glow_warm", Color.white);
            UiKit.Place(chargeGlow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(200f, 200f));
            Image hero = UiKit.Image("BombChargeHero", boardFxRoot, "special_bomb", Color.white, false);
            UiKit.Place(hero.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(96f, 96f));

            Image blast = CreateAdditiveImage("BombBlast", "vfx_bomb_blast", new Color(1f, 1f, 1f, 0f));
            UiKit.Place(blast.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(1f, 1f));
            blast.enabled = false;
            Image flash = CreateAdditiveImage("BombFlash", "vfx_glow_warm", new Color(1f, 1f, 1f, 0f));
            UiKit.Place(flash.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, radius >= 3 ? new Vector2(540f, 540f) : new Vector2(360f, 360f));
            flash.enabled = false;

            float elapsed = 0f;
            const float trigger = 0.40f;
            float total = radius >= 3 ? 1.38f : 1.30f;
            float blastBaseSize = radius >= 3 ? 880f : 680f;
            while (elapsed < total)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime * BombVfxSpeed;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, total);

                float heroScale;
                float heroAlpha;
                if (t < trigger)
                {
                    heroScale = 1f + 0.032f * Mathf.Sin(2f * Mathf.PI * t / 0.43f);
                    heroAlpha = 1f;
                }
                else
                {
                    float p = Mathf.Clamp01((t - trigger) / 0.18f);
                    heroScale = 1f + 0.28f * p;
                    heroAlpha = 1f - p;
                }
                hero.rectTransform.localScale = new Vector3(heroScale, heroScale, 1f);
                hero.color = new Color(1f, 1f, 1f, heroAlpha);
                float charge = t < trigger
                    ? 0.5f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / 0.43f)
                    : heroAlpha * 0.6f;
                chargeGlow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(charge));

                float tau = t - trigger;
                if (tau >= 0f && tau <= 0.85f)
                {
                    float blastScale = 0.45f + 0.65f * EaseOutCubic(Mathf.Clamp01(tau / 0.38f));
                    float size = blastBaseSize * blastScale;
                    blast.rectTransform.sizeDelta = new Vector2(size, size);
                    float opacity = SmoothStep01(0f, 0.07f, tau) * (1f - SmoothStep01(0.50f, 0.85f, tau));
                    blast.color = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
                    blast.enabled = opacity > 0.002f;
                }
                else
                {
                    blast.enabled = false;
                }

                bool flashVisible = tau >= 0f && tau < 0.18f;
                flash.enabled = flashVisible;
                if (flashVisible)
                {
                    flash.color = new Color(1f, 1f, 1f, (1f - tau / 0.18f) * 0.75f);
                }

                float clearP = Mathf.Clamp01((t - trigger) / 0.14f);
                foreach (KeyValuePair<int, AnimatedTokenFx> pair in cellFx)
                {
                    UpdateCellFxPop(pair.Value, clearP);
                }
                yield return null;
            }

            Destroy(chargeGlow.gameObject);
            Destroy(hero.gameObject);
            Destroy(blast.gameObject);
            Destroy(flash.gameObject);
            DestroyCellFx(cellFx);
        }

        private IEnumerator PlayPrismVfx(ResolveStep step, SpecialActivation activation, HashSet<int> handled)
        {
            prismVfxCount++;
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            Vector2 origin = CellCenterInFx(originRow, originCol);
            Dictionary<int, AnimatedTokenFx> cellFx = PrepareEffectCells(step, handled, activation.index);
            HideCellPiece(activation.index);

            var targets = new List<Vector2>();
            foreach (int index in handled)
            {
                if (index == activation.index) continue;
                targets.Add(CellCenterInFx(Match3Board.Row(index), Match3Board.Col(index)));
            }
            targets.Sort(delegate(Vector2 a, Vector2 b)
            {
                return Vector2.SqrMagnitude(a - origin).CompareTo(Vector2.SqrMagnitude(b - origin));
            });

            Image glow = CreateAdditiveImage("PrismGlow", "vfx_glow_prism", Color.white);
            UiKit.Place(glow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(292f, 292f));
            Image hero = UiKit.Image("PrismHero", boardFxRoot, "special_prism", Color.white, false);
            UiKit.Place(hero.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(96f, 96f));

            Image rays = CreateAdditiveImage("PrismRays", "vfx_prism_rays", new Color(1f, 1f, 1f, 0f));
            UiKit.Place(rays.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(488.5f, -488.5f), new Vector2(977f, 977f));
            rays.enabled = false;

            var beamTargets = new List<Vector2>();
            int visualBeamCount = Mathf.Min(targets.Count, 28);
            for (int i = 0; i < visualBeamCount; i++)
            {
                int pick = visualBeamCount == targets.Count ? i : Mathf.RoundToInt(i * (targets.Count - 1f) / Mathf.Max(1, visualBeamCount - 1));
                beamTargets.Add(targets[pick]);
            }

            var beamGlow = new List<Image>(visualBeamCount);
            var beamCore = new List<Image>(visualBeamCount);
            for (int i = 0; i < visualBeamCount; i++)
            {
                Image wide = CreateAdditiveImage("PrismBeamGlow", null, new Color(1f, 0.20f, 0.86f, 0f));
                UiKit.Place(wide.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    origin, new Vector2(0f, 14f));
                Image core = CreateAdditiveImage("PrismBeamCore", null, new Color(1f, 0.95f, 1f, 0f));
                UiKit.Place(core.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    origin, new Vector2(0f, 3.2f));
                beamGlow.Add(wide);
                beamCore.Add(core);
            }

            var targetFx = new List<AnimatedTokenFx>();
            var targetPositions = new List<Vector2>();
            var targetArrivals = new List<float>();
            var targetSparks = new List<Image>();
            foreach (Vector2 target in targets)
            {
                targetPositions.Add(target);
                targetArrivals.Add(0f);
                targetFx.Add(null);
                Image spark = CreateAdditiveImage("PrismSpark", "spark", new Color(1f, 0.94f, 1f, 0f));
                UiKit.Place(spark.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    target, new Vector2(1f, 1f));
                spark.enabled = false;
                targetSparks.Add(spark);
            }

            var targetToPosition = new Dictionary<int, int>();
            int targetCursor = 0;
            foreach (int index in handled)
            {
                if (index == activation.index) continue;
                targetToPosition[index] = targetCursor;
                if (cellFx.TryGetValue(index, out AnimatedTokenFx fx))
                {
                    targetFx[targetCursor] = fx;
                }
                targetCursor++;
            }

            const float trigger = 0.33f;
            const float beamStart = trigger + 0.04f;
            const float speed = 2500f / 1360f * 977f;
            const float total = 1.60f;
            for (int i = 0; i < targets.Count; i++)
            {
                targetArrivals[i] = beamStart + Vector2.Distance(origin, targetPositions[i]) / speed;
            }

            float elapsed = 0f;
            while (elapsed < total)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, total);

                float heroAlpha;
                float heroScale;
                if (t < trigger)
                {
                    heroScale = 1f + 0.03f * Mathf.Sin(2f * Mathf.PI * t / 0.42f);
                    heroAlpha = 1f;
                }
                else
                {
                    heroScale = 1f + 0.06f * Mathf.Sin(Mathf.Min(1f, (t - trigger) / 0.45f) * Mathf.PI);
                    float consume = Mathf.Clamp01((t - (trigger + 0.53f)) / 0.20f);
                    heroAlpha = 1f - consume;
                }
                hero.rectTransform.localScale = new Vector3(heroScale, heroScale, 1f);
                hero.color = new Color(1f, 1f, 1f, heroAlpha);
                glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(heroAlpha * (0.55f + 0.20f * Mathf.Sin(t * 9f))));

                float tau = t - trigger;
                float raysOpacity = 0f;
                if (tau >= 0f)
                {
                    raysOpacity = SmoothStep01(0f, 0.12f, tau) * (1f - SmoothStep01(0.55f, 0.88f, tau)) * 0.80f;
                }
                rays.enabled = raysOpacity > 0.002f;
                rays.color = new Color(1f, 1f, 1f, Mathf.Clamp01(raysOpacity));

                float beamOpacity = t < beamStart
                    ? 0f
                    : 1f - SmoothStep01(trigger + 0.55f, trigger + 0.85f, t);
                for (int i = 0; i < beamTargets.Count; i++)
                {
                    Vector2 delta = beamTargets[i] - origin;
                    float dist = delta.magnitude;
                    float frac = Mathf.Clamp01((t - beamStart) * speed / Mathf.Max(1f, dist));
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    bool visible = frac > 0f && beamOpacity > 0.002f;
                    beamGlow[i].enabled = visible;
                    beamCore[i].enabled = visible;
                    if (visible)
                    {
                        float width = dist * frac;
                        beamGlow[i].rectTransform.sizeDelta = new Vector2(width, 14f);
                        beamCore[i].rectTransform.sizeDelta = new Vector2(width, 3.2f);
                        beamGlow[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamCore[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamGlow[i].color = new Color(1f, 0.20f, 0.86f, beamOpacity * 0.72f);
                        beamCore[i].color = new Color(1f, 0.95f, 1f, beamOpacity * 0.92f);
                    }
                }

                for (int i = 0; i < targets.Count; i++)
                {
                    float p = Mathf.Clamp01((t - targetArrivals[i]) / 0.14f);
                    if (targetFx[i] != null) UpdateCellFxPop(targetFx[i], p);

                    float sparkProgress = Mathf.Clamp01((t - targetArrivals[i]) / 0.16f);
                    float fade = t > targetArrivals[i] + 0.24f
                        ? 1f - Mathf.Clamp01((t - (targetArrivals[i] + 0.24f)) / 0.35f)
                        : 1f;
                    bool sparkVisible = sparkProgress > 0f && fade > 0f;
                    targetSparks[i].enabled = sparkVisible;
                    if (sparkVisible)
                    {
                        float size = 44f * sparkProgress;
                        targetSparks[i].rectTransform.sizeDelta = new Vector2(size, size);
                        targetSparks[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, 30f + t * 110f);
                        targetSparks[i].color = new Color(1f, 0.94f, 1f, Mathf.Clamp01(sparkProgress * fade));
                    }
                }
                yield return null;
            }

            Destroy(glow.gameObject);
            Destroy(hero.gameObject);
            Destroy(rays.gameObject);
            foreach (Image image in beamGlow) Destroy(image.gameObject);
            foreach (Image image in beamCore) Destroy(image.gameObject);
            foreach (Image image in targetSparks) Destroy(image.gameObject);
            DestroyCellFx(cellFx);
        }

        private List<int> GetComboColorTargets(ResolveStep step, SpecialActivation activation)
        {
            var targets = new List<int>();
            var cleared = new HashSet<int>(step.cleared);
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                int index = Match3Board.Index(r, c);
                if (index == activation.index || !cleared.Contains(index)) continue;
                Piece piece = step.beforeClear[r, c];
                if (!piece.IsEmpty && piece.color == activation.color) targets.Add(index);
            }
            Vector2 origin = CellCenterInFx(Match3Board.Row(activation.index), Match3Board.Col(activation.index));
            targets.Sort(delegate(int a, int b)
            {
                Vector2 pa = CellCenterInFx(Match3Board.Row(a), Match3Board.Col(a));
                Vector2 pb = CellCenterInFx(Match3Board.Row(b), Match3Board.Col(b));
                return Vector2.SqrMagnitude(pa - origin).CompareTo(Vector2.SqrMagnitude(pb - origin));
            });
            return targets;
        }

        private IEnumerator PlayPrismTargetingBeams(ResolveStep step, SpecialActivation activation,
            List<int> targets, float duration)
        {
            int originRow = Match3Board.Row(activation.index);
            int originCol = Match3Board.Col(activation.index);
            Vector2 origin = CellCenterInFx(originRow, originCol);
            HideCellPiece(activation.index);

            Image glow = CreateAdditiveImage("PrismComboGlow", "vfx_glow_prism", Color.white);
            UiKit.Place(glow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(290f, 290f));
            Image hero = UiKit.Image("PrismComboHero", boardFxRoot, "special_prism", Color.white, false);
            UiKit.Place(hero.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                origin, new Vector2(100f, 100f));
            Image rays = CreateAdditiveImage("PrismComboRays", "vfx_prism_rays", new Color(1f, 1f, 1f, 0f));
            UiKit.Place(rays.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(488.5f, -488.5f), new Vector2(977f, 977f));
            rays.enabled = false;

            var beamGlow = new List<Image>();
            var beamCore = new List<Image>();
            var sparks = new List<Image>();
            var distances = new List<float>();
            float maxDistance = 1f;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 target = CellCenterInFx(Match3Board.Row(targets[i]), Match3Board.Col(targets[i]));
                Vector2 delta = target - origin;
                float dist = delta.magnitude;
                distances.Add(dist);
                maxDistance = Mathf.Max(maxDistance, dist);
                Image wide = CreateAdditiveImage("PrismComboBeamGlow", null, new Color(1f, 0.20f, 0.86f, 0f));
                UiKit.Place(wide.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    origin, new Vector2(0f, 14f));
                Image core = CreateAdditiveImage("PrismComboBeamCore", null, new Color(1f, 0.95f, 1f, 0f));
                UiKit.Place(core.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    origin, new Vector2(0f, 3.2f));
                beamGlow.Add(wide);
                beamCore.Add(core);

                Image spark = CreateAdditiveImage("PrismComboSpark", "spark", new Color(1f, 0.94f, 1f, 0f));
                UiKit.Place(spark.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    target, new Vector2(1f, 1f));
                spark.enabled = false;
                sparks.Add(spark);
            }

            float beamStart = duration * 0.08f;
            float travelDuration = duration * 0.66f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, duration);
                float charge = 1f + 0.04f * Mathf.Sin(Mathf.Clamp01(t / 0.42f) * Mathf.PI);
                hero.rectTransform.localScale = new Vector3(charge, charge, 1f);
                float raysOpacity = SmoothStep01(0f, 0.12f, t) *
                                    (1f - SmoothStep01(duration * 0.62f, duration, t)) * 0.72f;
                rays.enabled = raysOpacity > 0.002f;
                rays.color = new Color(1f, 1f, 1f, Mathf.Clamp01(raysOpacity));
                glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.50f + 0.22f * Mathf.Sin(t * 10f)));
                float beamOpacity = SmoothStep01(beamStart, beamStart + 0.10f, t) *
                                    (1f - SmoothStep01(duration * 0.78f, duration, t));

                for (int i = 0; i < targets.Count; i++)
                {
                    Vector2 target = CellCenterInFx(Match3Board.Row(targets[i]), Match3Board.Col(targets[i]));
                    Vector2 delta = target - origin;
                    float travel = travelDuration * (0.58f + 0.42f * distances[i] / maxDistance);
                    float frac = Mathf.Clamp01((t - beamStart) / Mathf.Max(0.05f, travel));
                    bool visible = frac > 0f && beamOpacity > 0.002f;
                    beamGlow[i].enabled = visible;
                    beamCore[i].enabled = visible;
                    if (visible)
                    {
                        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                        float width = distances[i] * frac;
                        beamGlow[i].rectTransform.sizeDelta = new Vector2(width, 14f);
                        beamCore[i].rectTransform.sizeDelta = new Vector2(width, 3.2f);
                        beamGlow[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamCore[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamGlow[i].color = new Color(1f, 0.20f, 0.86f, beamOpacity * 0.72f);
                        beamCore[i].color = new Color(1f, 0.95f, 1f, beamOpacity * 0.92f);
                    }
                    float arrival = beamStart + travel;
                    float sparkProgress = Mathf.Clamp01((t - arrival) / 0.14f);
                    float fade = t > arrival + 0.14f
                        ? 1f - Mathf.Clamp01((t - arrival - 0.14f) / 0.22f)
                        : 1f;
                    bool sparkVisible = sparkProgress > 0f && fade > 0f;
                    sparks[i].enabled = sparkVisible;
                    if (sparkVisible)
                    {
                        float size = 42f * sparkProgress;
                        sparks[i].rectTransform.sizeDelta = new Vector2(size, size);
                        sparks[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, 35f + t * 130f);
                        sparks[i].color = new Color(1f, 0.94f, 1f, Mathf.Clamp01(sparkProgress * fade));
                    }
                }
                yield return null;
            }

            Destroy(glow.gameObject);
            Destroy(hero.gameObject);
            Destroy(rays.gameObject);
            foreach (Image image in beamGlow) Destroy(image.gameObject);
            foreach (Image image in beamCore) Destroy(image.gameObject);
            foreach (Image image in sparks) Destroy(image.gameObject);
        }

        private IEnumerator PlayPrismRocketVfx(ResolveStep step, SpecialActivation activation,
            HashSet<int> handled)
        {
            List<int> targets = GetComboColorTargets(step, activation);
            yield return PlayPrismTargetingBeams(step, activation, targets, 0.62f);
            RefreshBoardVisuals();

            var usedLines = new HashSet<int>();
            var lanes = new List<RocketLane>();
            for (int i = 0; i < targets.Count; i++)
            {
                int line = activation.kind == PieceKind.RowRocket
                    ? Match3Board.Row(targets[i])
                    : Match3Board.Col(targets[i]);
                if (!usedLines.Add(line)) continue;
                lanes.Add(new RocketLane
                {
                    horizontal = activation.kind == PieceKind.RowRocket,
                    lineIndex = line
                });
            }
            if (lanes.Count == 0)
            {
                lanes.Add(new RocketLane
                {
                    horizontal = activation.kind == PieceKind.RowRocket,
                    lineIndex = activation.kind == PieceKind.RowRocket
                        ? Match3Board.Row(activation.index)
                        : Match3Board.Col(activation.index)
                });
            }
            var rocketActivation = new SpecialActivation
            {
                index = targets.Count > 0 ? targets[0] : activation.index,
                color = activation.color,
                kind = activation.kind,
                combo = SpecialCombo.None
            };
            yield return PlayRocketLanesVfx(step, rocketActivation, handled, lanes);
        }

        private IEnumerator PlayPrismBombVfx(ResolveStep step, SpecialActivation activation,
            HashSet<int> handled)
        {
            List<int> targets = GetComboColorTargets(step, activation);
            yield return PlayPrismTargetingBeams(step, activation, targets, 0.62f);
            RefreshBoardVisuals();
            if (targets.Count == 0)
            {
                yield return PlayBombVfx(step, activation, handled, 2);
                yield break;
            }

            Dictionary<int, AnimatedTokenFx> cellFx = PrepareEffectCells(step, handled, -1);
            var blasts = new List<Image>();
            var flashes = new List<Image>();
            var startTimes = new List<float>();
            float waveStep = Mathf.Min(0.055f, 0.42f / Mathf.Max(1, targets.Count - 1));
            float lastStart = 0f;
            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 center = CellCenterInFx(Match3Board.Row(targets[i]), Match3Board.Col(targets[i]));
                Image blast = CreateAdditiveImage("PrismBombBlast", "vfx_bomb_blast", new Color(1f, 0.72f, 1f, 0f));
                UiKit.Place(blast.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    center, new Vector2(1f, 1f));
                blast.enabled = false;
                blasts.Add(blast);
                Image flash = CreateAdditiveImage("PrismBombFlash", "vfx_glow_prism", new Color(1f, 1f, 1f, 0f));
                UiKit.Place(flash.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    center, new Vector2(280f, 280f));
                flash.enabled = false;
                flashes.Add(flash);
                float start = 0.02f + i * waveStep;
                startTimes.Add(start);
                lastStart = start;
            }

            var cellStarts = new Dictionary<int, float>();
            foreach (int cell in cellFx.Keys) cellStarts[cell] = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                int targetRow = Match3Board.Row(targets[i]);
                int targetCol = Match3Board.Col(targets[i]);
                foreach (int cell in cellFx.Keys)
                {
                    int dr = Mathf.Abs(Match3Board.Row(cell) - targetRow);
                    int dc = Mathf.Abs(Match3Board.Col(cell) - targetCol);
                    if (dr + dc <= 2)
                    {
                        float existing;
                        if (!cellStarts.TryGetValue(cell, out existing) || startTimes[i] < existing)
                        {
                            cellStarts[cell] = startTimes[i];
                        }
                    }
                }
            }
            var unaffectedCells = new List<int>();
            foreach (KeyValuePair<int, float> pair in cellStarts)
            {
                if (pair.Value >= float.MaxValue - 1f) unaffectedCells.Add(pair.Key);
            }
            foreach (int cell in unaffectedCells) cellStarts[cell] = 0.02f;

            float total = lastStart + 0.74f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime * BombVfxSpeed;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, total);
                for (int i = 0; i < targets.Count; i++)
                {
                    float tau = t - startTimes[i];
                    bool active = tau >= 0f && tau <= 0.70f;
                    blasts[i].enabled = active;
                    if (active)
                    {
                        float scale = 0.38f + 0.72f * EaseOutCubic(Mathf.Clamp01(tau / 0.30f));
                        float size = 420f * scale;
                        blasts[i].rectTransform.sizeDelta = new Vector2(size, size);
                        float opacity = SmoothStep01(0f, 0.06f, tau) *
                                        (1f - SmoothStep01(0.42f, 0.70f, tau));
                        blasts[i].color = new Color(1f, 0.72f, 1f, Mathf.Clamp01(opacity));
                    }
                    bool flashActive = tau >= 0f && tau < 0.15f;
                    flashes[i].enabled = flashActive;
                    if (flashActive)
                    {
                        flashes[i].color = new Color(1f, 1f, 1f, (1f - tau / 0.15f) * 0.72f);
                    }
                }
                foreach (KeyValuePair<int, AnimatedTokenFx> pair in cellFx)
                {
                    float start = cellStarts[pair.Key];
                    float p = Mathf.Clamp01((t - start) / 0.22f);
                    UpdateCellFxPop(pair.Value, p);
                }
                yield return null;
            }

            foreach (Image image in blasts) Destroy(image.gameObject);
            foreach (Image image in flashes) Destroy(image.gameObject);
            DestroyCellFx(cellFx);
        }

        private IEnumerator PlayDoublePrismVfx(ResolveStep step, SpecialActivation activation,
            HashSet<int> handled)
        {
            var origins = new List<int>();
            for (int r = 0; r < Match3Board.Size && origins.Count < 2; r++)
            for (int c = 0; c < Match3Board.Size && origins.Count < 2; c++)
            {
                if (step.beforeClear[r, c].kind == PieceKind.Rainbow)
                {
                    origins.Add(Match3Board.Index(r, c));
                }
            }
            if (origins.Count == 0) origins.Add(activation.index);
            if (origins.Count == 1)
            {
                int c = Match3Board.Col(origins[0]);
                int neighborCol = c + 1 < Match3Board.Size ? c + 1 : c - 1;
                origins.Add(Match3Board.Index(Match3Board.Row(origins[0]), neighborCol));
            }

            Dictionary<int, AnimatedTokenFx> cellFx = PrepareEffectCells(step, handled, -1);
            Image boardRays = CreateAdditiveImage("DoublePrismRays", "vfx_prism_rays", new Color(1f, 1f, 1f, 0f));
            UiKit.Place(boardRays.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(488.5f, -488.5f), new Vector2(977f, 977f));
            boardRays.enabled = false;

            var heroes = new List<Image>();
            var glows = new List<Image>();
            for (int i = 0; i < origins.Count; i++)
            {
                Vector2 pos = CellCenterInFx(Match3Board.Row(origins[i]), Match3Board.Col(origins[i]));
                Image glow = CreateAdditiveImage("DoublePrismGlow", "vfx_glow_prism", Color.white);
                UiKit.Place(glow.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    pos, new Vector2(300f, 300f));
                glows.Add(glow);
                Image hero = UiKit.Image("DoublePrismHero", boardFxRoot, "special_prism", Color.white, false);
                UiKit.Place(hero.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    pos, new Vector2(106f, 106f));
                heroes.Add(hero);
            }

            var beamTargets = new List<int>();
            int stride = Mathf.Max(1, step.cleared.Count / 28);
            for (int i = 0; i < step.cleared.Count && beamTargets.Count < 28; i += stride)
            {
                beamTargets.Add(step.cleared[i]);
            }
            var beamOwner = new List<int>();
            var beamGlow = new List<Image>();
            var beamCore = new List<Image>();
            for (int i = 0; i < beamTargets.Count; i++)
            {
                int owner = origins[i % origins.Count];
                Vector2 from = CellCenterInFx(Match3Board.Row(owner), Match3Board.Col(owner));
                Image wide = CreateAdditiveImage("DoublePrismBeamGlow", null, new Color(1f, 0.20f, 0.86f, 0f));
                UiKit.Place(wide.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    from, new Vector2(0f, 14f));
                Image core = CreateAdditiveImage("DoublePrismBeamCore", null, new Color(1f, 0.95f, 1f, 0f));
                UiKit.Place(core.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    from, new Vector2(0f, 3.2f));
                beamOwner.Add(owner);
                beamGlow.Add(wide);
                beamCore.Add(core);
            }

            var orderedCells = new List<int>(cellFx.Keys);
            orderedCells.Sort(delegate(int a, int b)
            {
                Vector2 pa = CellCenterInFx(Match3Board.Row(a), Match3Board.Col(a));
                Vector2 pb = CellCenterInFx(Match3Board.Row(b), Match3Board.Col(b));
                float da = float.MaxValue, db = float.MaxValue;
                for (int i = 0; i < origins.Count; i++)
                {
                    Vector2 origin = CellCenterInFx(Match3Board.Row(origins[i]), Match3Board.Col(origins[i]));
                    da = Mathf.Min(da, Vector2.SqrMagnitude(pa - origin));
                    db = Mathf.Min(db, Vector2.SqrMagnitude(pb - origin));
                }
                return da.CompareTo(db);
            });
            var cellDelay = new Dictionary<int, float>();
            for (int i = 0; i < orderedCells.Count; i++)
            {
                cellDelay[orderedCells[i]] = orderedCells.Count <= 1 ? 0f : 0.40f * i / (orderedCells.Count - 1);
            }

            const float burst = 0.28f;
            const float total = 1.45f;
            float elapsed = 0f;
            while (elapsed < total)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                specialVfxFrameTotal++;
                float t = Mathf.Min(elapsed, total);
                float burstProgress = Mathf.Clamp01((t - burst) / 0.20f);
                float heroAlpha = 1f - Mathf.Clamp01((t - burst - 0.10f) / 0.18f);
                float heroScale = t < burst
                    ? 1f + 0.05f * Mathf.Sin(t / burst * Mathf.PI)
                    : Mathf.Lerp(1.06f, 1.28f, burstProgress);
                for (int i = 0; i < heroes.Count; i++)
                {
                    heroes[i].rectTransform.localScale = new Vector3(heroScale, heroScale, 1f);
                    heroes[i].color = new Color(1f, 1f, 1f, heroAlpha);
                    glows[i].color = new Color(1f, 1f, 1f,
                        Mathf.Clamp01(heroAlpha * (0.52f + 0.25f * Mathf.Sin(t * 11f))));
                }
                float raysOpacity = SmoothStep01(burst - 0.04f, burst + 0.10f, t) *
                                    (1f - SmoothStep01(1.02f, 1.36f, t)) * 0.95f;
                boardRays.enabled = raysOpacity > 0.002f;
                boardRays.color = new Color(1f, 1f, 1f, Mathf.Clamp01(raysOpacity));

                float beamOpacity = SmoothStep01(burst, burst + 0.08f, t) *
                                    (1f - SmoothStep01(0.68f, 0.96f, t));
                for (int i = 0; i < beamTargets.Count; i++)
                {
                    Vector2 from = CellCenterInFx(Match3Board.Row(beamOwner[i]), Match3Board.Col(beamOwner[i]));
                    Vector2 to = CellCenterInFx(Match3Board.Row(beamTargets[i]), Match3Board.Col(beamTargets[i]));
                    Vector2 delta = to - from;
                    float frac = Mathf.Clamp01((t - burst) / 0.20f);
                    bool visible = frac > 0f && beamOpacity > 0.002f;
                    beamGlow[i].enabled = visible;
                    beamCore[i].enabled = visible;
                    if (visible)
                    {
                        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                        float width = delta.magnitude * frac;
                        beamGlow[i].rectTransform.sizeDelta = new Vector2(width, 14f);
                        beamCore[i].rectTransform.sizeDelta = new Vector2(width, 3.2f);
                        beamGlow[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamCore[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                        beamGlow[i].color = new Color(1f, 0.20f, 0.86f, beamOpacity * 0.72f);
                        beamCore[i].color = new Color(1f, 0.95f, 1f, beamOpacity * 0.92f);
                    }
                }
                foreach (KeyValuePair<int, AnimatedTokenFx> pair in cellFx)
                {
                    float start = burst + 0.08f + cellDelay[pair.Key];
                    float p = Mathf.Clamp01((t - start) / 0.20f);
                    UpdateCellFxPop(pair.Value, p);
                }
                yield return null;
            }

            Destroy(boardRays.gameObject);
            foreach (Image image in heroes) Destroy(image.gameObject);
            foreach (Image image in glows) Destroy(image.gameObject);
            foreach (Image image in beamGlow) Destroy(image.gameObject);
            foreach (Image image in beamCore) Destroy(image.gameObject);
            DestroyCellFx(cellFx);
        }

        private Dictionary<int, AnimatedTokenFx> PrepareEffectCells(ResolveStep step, HashSet<int> handled,
            int excludedOrigin)
        {
            var result = new Dictionary<int, AnimatedTokenFx>();
            foreach (int index in handled)
            {
                if (index == excludedOrigin) continue;
                int row = Match3Board.Row(index);
                int col = Match3Board.Col(index);
                Piece piece = step.beforeClear[row, col];
                if (piece.IsEmpty) continue;
                HideCellPiece(index);
                result[index] = CreateAnimatedToken(piece, CellCenterInFx(row, col), AnimatedTokenSize);
            }
            return result;
        }

        private static void UpdateCellFxPop(AnimatedTokenFx fx, float progress)
        {
            if (fx == null || fx.root == null) return;
            float p = Mathf.Clamp01(progress);
            float scale = 1f + 0.16f * p;
            fx.root.localScale = new Vector3(scale, scale, 1f);
            fx.group.alpha = 1f - p;
            fx.root.gameObject.SetActive(p < 0.999f);
        }

        private static void DestroyCellFx(Dictionary<int, AnimatedTokenFx> cellFx)
        {
            foreach (KeyValuePair<int, AnimatedTokenFx> pair in cellFx)
            {
                DestroyFx(pair.Value);
            }
        }

        private Image CreateAdditiveImage(string name, string spriteName, Color color)
        {
            Image image = UiKit.Image(name, boardFxRoot, spriteName, color, false);
            if (additiveMaterial != null) image.material = additiveMaterial;
            return image;
        }

        private static float SmoothStep01(float from, float to, float value)
        {
            if (Mathf.Approximately(from, to)) return value < from ? 0f : 1f;
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutCubic(float value)
        {
            float inv = 1f - Mathf.Clamp01(value);
            return 1f - inv * inv * inv;
        }

        private IEnumerator PlayClearAnimation(ResolveStep step, List<int> indices = null)
        {
            List<int> clearList = indices ?? step.cleared;
            int count = clearList.Count;
            if (count == 0) yield break;

            var tokenFx = new List<AnimatedTokenFx>(count);
            var sparks = new List<Image>(count);
            var starts = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                int index = clearList[i];
                int row = Match3Board.Row(index);
                int col = Match3Board.Col(index);
                Piece piece = step.beforeClear[row, col];
                Vector2 center = CellCenterInFx(row, col);
                HideCellPiece(index);

                AnimatedTokenFx fx = CreateAnimatedToken(piece, center, AnimatedTokenSize);
                tokenFx.Add(fx);
                starts.Add(center);

                Image spark = UiKit.Image("ClearSpark", boardFxRoot, "spark", Color.white, false);
                UiKit.Place(spark.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    center, new Vector2(76f, 76f));
                spark.rectTransform.localEulerAngles = new Vector3(0f, 0f, (i % 2 == 0 ? -1f : 1f) * 16f);
                sparks.Add(spark);

                if (i == 0 && step.chain > 0)
                {
                    FloatingText(104f + col * CellPitch, 435f + row * CellPitch,
                        "连锁 ×" + (step.chain + 1), UiKit.Cyan, 27);
                }
            }

            float elapsed = 0f;
            const float duration = 0.17f;
            while (elapsed < duration)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale;
                if (t < 0.28f)
                {
                    scale = Mathf.Lerp(0.94f, 1.14f, t / 0.28f);
                }
                else
                {
                    float shrink = Mathf.Clamp01((t - 0.28f) / 0.72f);
                    scale = Mathf.Lerp(1.14f, 0.08f, shrink * shrink);
                }
                float alpha = 1f - Mathf.Clamp01((t - 0.42f) / 0.58f);
                float sparkScale = Mathf.Lerp(0.42f, 1.18f, t);
                float sparkAlpha = (1f - t) * 0.95f;

                for (int i = 0; i < tokenFx.Count; i++)
                {
                    tokenFx[i].root.localScale = new Vector3(scale, scale, 1f);
                    tokenFx[i].root.anchoredPosition = starts[i] + new Vector2(0f, 12f * t);
                    tokenFx[i].group.alpha = alpha;
                    sparks[i].rectTransform.localScale = new Vector3(sparkScale, sparkScale, 1f);
                    sparks[i].color = new Color(1f, 1f, 1f, sparkAlpha);
                }
                yield return null;
            }

            for (int i = 0; i < tokenFx.Count; i++)
            {
                DestroyFx(tokenFx[i]);
                Destroy(sparks[i].gameObject);
            }
        }

        private IEnumerator PlayDropAnimation(ResolveStep step)
        {
            var moves = new List<FallMove>();
            int maxDistance = 0;
            float maxDelay = 0f;

            for (int col = 0; col < Match3Board.Size; col++)
            {
                var sourceIndices = new List<int>(Match3Board.Size);
                for (int row = Match3Board.Size - 1; row >= 0; row--)
                {
                    if (!step.afterClear[row, col].IsEmpty)
                    {
                        sourceIndices.Add(Match3Board.Index(row, col));
                    }
                }

                int existingCount = sourceIndices.Count;
                for (int j = 0; j < existingCount; j++)
                {
                    int sourceIndex = sourceIndices[j];
                    int sourceRow = Match3Board.Row(sourceIndex);
                    int destRow = Match3Board.Size - 1 - j;
                    if (destRow == sourceRow) continue;

                    HideCellPiece(sourceIndex);
                    Piece piece = step.afterClear[sourceRow, col];
                    moves.Add(new FallMove
                    {
                        start = CellCenterInFx(sourceRow, col),
                        dest = CellCenterInFx(destRow, col),
                        delay = col * 0.005f,
                        piece = piece
                    });
                    maxDistance = Mathf.Max(maxDistance, destRow - sourceRow);
                    maxDelay = Mathf.Max(maxDelay, col * 0.005f);
                }

                int newCount = Match3Board.Size - existingCount;
                for (int destRow = 0; destRow < newCount; destRow++)
                {
                    Piece piece = step.afterDrop[destRow, col];
                    if (piece.IsEmpty) continue;
                    int startRow = destRow - newCount;
                    moves.Add(new FallMove
                    {
                        start = CellCenterInFx(startRow, col),
                        dest = CellCenterInFx(destRow, col),
                        delay = col * 0.005f,
                        piece = piece
                    });
                    maxDistance = Mathf.Max(maxDistance, destRow - startRow);
                    maxDelay = Mathf.Max(maxDelay, col * 0.005f);
                }
            }

            if (moves.Count == 0) yield break;

            var visuals = new List<AnimatedTokenFx>(moves.Count);
            for (int i = 0; i < moves.Count; i++)
            {
                FallMove move = moves[i];
                AnimatedTokenFx fx = CreateAnimatedToken(move.piece, move.start, AnimatedTokenSize);
                visuals.Add(fx);
            }

            float duration = Mathf.Clamp(0.15f + maxDistance * 0.045f, 0.22f, 0.60f);
            fallAnimationCount++;
            fallTokenAnimationTotal += moves.Count;
            lastFallMaxDistance = maxDistance;
            lastFallDuration = duration;
            float elapsed = 0f;
            float totalTime = duration + maxDelay + 0.015f;
            while (elapsed < totalTime)
            {
                if (phase == GamePhase.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.deltaTime;
                fallMotionFrameTotal++;
                for (int i = 0; i < moves.Count; i++)
                {
                    FallMove move = moves[i];
                    AnimatedTokenFx fx = visuals[i];
                    float localT = Mathf.Clamp01((elapsed - move.delay) / duration);
                    float y;
                    Vector3 scale;
                    if (localT < 0.78f)
                    {
                        float q = localT / 0.78f;
                        float fall = q * q;
                        y = Mathf.LerpUnclamped(move.start.y, move.dest.y, fall);
                        float stretch = Mathf.Sin(q * Mathf.PI * 0.5f);
                        scale = new Vector3(1f - 0.025f * stretch, 1f + 0.055f * stretch, 1f);
                    }
                    else
                    {
                        float settle = Mathf.Sin(Mathf.Clamp01((localT - 0.78f) / 0.22f) * Mathf.PI);
                        y = move.dest.y - 5.5f * settle;
                        scale = new Vector3(1f + 0.035f * settle, 1f - 0.06f * settle, 1f);
                    }

                    fx.root.anchoredPosition = new Vector2(move.dest.x, y);
                    fx.root.localScale = scale;
                }
                yield return null;
            }

            for (int i = 0; i < visuals.Count; i++)
            {
                DestroyFx(visuals[i]);
            }
        }

        private struct FallMove
        {
            public Vector2 start;
            public Vector2 dest;
            public float delay;
            public Piece piece;
        }

        private static Vector2 CellCenterInFx(int row, int col)
        {
            return new Vector2(CellCenterOffset + col * CellPitch, -(CellCenterOffset + row * CellPitch));
        }

        private AnimatedTokenFx CreateAnimatedToken(Piece piece, Vector2 position, float size)
        {
            AnimatedTokenFx fx = new AnimatedTokenFx();
            float rootSize = size;
            if (piece.IsSpecial)
            {
                rootSize = size + 10f;
            }
            fx.root = UiKit.Rect("FallingToken", boardFxRoot);
            UiKit.Place(fx.root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), position, new Vector2(rootSize, rootSize));
            fx.group = fx.root.gameObject.AddComponent<CanvasGroup>();
            fx.group.blocksRaycasts = false;
            fx.group.interactable = false;

            fx.baseImage = UiKit.Image("Base", fx.root, null, Color.white, false);
            UiKit.Stretch(fx.baseImage.rectTransform);
            if (piece.kind == PieceKind.Rainbow)
            {
                fx.baseImage.sprite = UiKit.Sprite("special_prism");
            }
            else if (piece.kind == PieceKind.Bomb)
            {
                fx.baseImage.sprite = UiKit.Sprite("special_bomb");
            }
            else if (piece.kind == PieceKind.RowRocket || piece.kind == PieceKind.ColRocket)
            {
                fx.baseImage.sprite = UiKit.Sprite("special_rocket");
                fx.baseImage.rectTransform.localEulerAngles = new Vector3(0f, 0f,
                    piece.kind == PieceKind.RowRocket ? -25f : 65f);
            }
            else
            {
                fx.baseImage.sprite = UiKit.Sprite("gem_" + ColorName(piece.color));
            }
            return fx;
        }

        private void HideCellPiece(int index)
        {
            tokenImages[index].enabled = false;
            specialImages[index].enabled = false;
        }

        private static void DestroyFx(AnimatedTokenFx fx)
        {
            if (fx != null && fx.root != null)
            {
                Destroy(fx.root.gameObject);
            }
        }

        private void FinishPlayerAction(ResolveOutcome outcome, bool energyAlreadyApplied = false)
        {
            int gained = energyAlreadyApplied ? 0 : outcome.totalEnergy;
            if (gained > 0)
            {
                FloatingText(540f, 1466f, "+" + gained + " 能量", UiKit.Cyan, 31);
                AddEnergy(gained, outcome.maxChain);
            }
            if (!energyAlreadyApplied && outcome.totalScore > 0)
            {
                AddScore(outcome.totalScore);
            }
            if (!energyAlreadyApplied && outcome.maxChain > 1)
            {
                ShowToast("连锁 ×" + outcome.maxChain + "，额外获得能量！", UiKit.Success, 1.5f);
            }
            if (outcome != null && outcome.maxChain > 1 && movesSinceRegionSwap < 2)
            {
                chainWithinTwoMovesAfterRegionSwap = true;
            }
            if (movesSinceRegionSwap < 1000)
            {
                movesSinceRegionSwap++;
            }
        }

        private void AddEnergy(int amount, int combo)
        {
            if (amount <= 0) return;
            lastResolveCombo = Mathf.Max(1, combo);
            energy = Mathf.Clamp(energy + amount, 0, CannonMaxEnergy);
            if (energy >= CannonMaxEnergy && !firing)
            {
                firing = true;
                fireAt = Time.time + 0.8f;
                pendingShotDamage = CannonShotDamage;
                ShowToast("星核满能！自动炮击造成 " + CannonShotDamage + " 点伤害", UiKit.Cyan, 1.25f);
            }
        }

        private void AddScore(int amount)
        {
            if (amount <= 0) return;
            score += amount;
            UpdateHud();
        }

        private void ExecuteShot()
        {
            if (phase != GamePhase.Battle || !firing) return;
            if (energy < CannonMaxEnergy)
            {
                firing = false;
                fireAt = -1f;
                return;
            }
            firing = false;
            fireAt = -1f;
            energy -= CannonMaxEnergy;
            shotsFired++;
            int damage = pendingShotDamage;
            pendingShotDamage = CannonShotDamage;
            StartCoroutine(ProjectileRoutine(damage));
            UpdateHud();
        }

        private IEnumerator ProjectileRoutine(int damage)
        {
            Image projectile = UiKit.Image("StarCoreProjectile", projectileRoot, "bullet", Color.white);
            UiKit.Place(projectile.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 360f), new Vector2(118f, 118f));
            Vector2 start = new Vector2(0f, 360f);
            Vector2 end = new Vector2(0f, -670f);
            float elapsed = 0f;
            const float duration = 0.26f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = t * t * (3f - 2f * t);
                projectile.rectTransform.anchoredPosition = Vector2.Lerp(start, end, t);
                float size = Mathf.Lerp(116f, 170f, t);
                projectile.rectTransform.sizeDelta = new Vector2(size, size);
                yield return null;
            }
            Destroy(projectile.gameObject);
            ApplyBossDamage(damage);
            ShowToast("星核炮命中  -" + damage, UiKit.Gold, 1.15f);
            FloatingText(540f, 255f, "-" + damage, UiKit.Danger, 48);
            yield return FlashBossRoutine();
        }

        private void ApplyBossDamage(int damage)
        {
            bossHp = Mathf.Max(0, bossHp - damage);
            totalDamage += damage;
            if (!enraged && bossHp > 0 && bossHp <= Mathf.RoundToInt(currentBossMaxHp * 0.3f))
            {
                enraged = true;
                bossAttackTimer = Mathf.Min(bossAttackTimer, 1.8f);
                ShowToast(CurrentLevel.BossName + "进入狂暴！攻击间隔缩短", UiKit.Danger, 2.2f);
            }
            UpdateHud();
            if (bossHp <= 0)
            {
                StartCoroutine(DelayedVictoryRoutine());
            }
        }

        private IEnumerator DelayedVictoryRoutine()
        {
            inputLocked = true;
            yield return new WaitForSeconds(0.45f);
            EndBattle(true);
        }

        private IEnumerator FlashBossRoutine()
        {
            float elapsed = 0f;
            while (elapsed < 0.32f)
            {
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Sin(Mathf.Clamp01(elapsed / 0.32f) * Mathf.PI);
                bossFlash.color = new Color(1f, 0.3f, 0.2f, a * 0.75f);
                yield return null;
            }
            bossFlash.color = new Color(1f, 0.3f, 0.2f, 0f);
        }

        private void BossAttack()
        {
            bossAttackCount++;
            BossSkillKind[] skills = CurrentLevel.Skills;
            if (skills == null || skills.Length == 0) return;
            BossSkillKind skill = skills[bossSkillIndex % skills.Length];
            bossSkillIndex++;
            switch (skill)
            {
                case BossSkillKind.Vines:
                    SpawnVines();
                    break;
                case BossSkillKind.Crates:
                    SpawnCrates();
                    break;
                case BossSkillKind.Fog:
                    SpawnFog();
                    break;
                case BossSkillKind.SwapRegions:
                    SwapBossRegions();
                    break;
                case BossSkillKind.FreezeRegion:
                    FreezeBossRegion();
                    break;
                case BossSkillKind.FlameColumn:
                    ApplyLineLock(LineLockKind.FlameColumn);
                    break;
                case BossSkillKind.WaterRow:
                    ApplyLineLock(LineLockKind.WaterRow);
                    break;
            }
        }

        private void SpawnVines()
        {
            if (vineCells.Count + VineAreaSize * VineAreaSize > VineCellCap)
            {
                ShowToast("藤蔓已达到 " + VineAreaCap + " 个 3×3 区域上限", new Color(0.74f, 0.92f, 0.36f, 1f), 1.7f);
                return;
            }
            var candidates = new List<int>();
            for (int r = 0; r <= Match3Board.Size - VineAreaSize; r++)
            {
                for (int c = 0; c <= Match3Board.Size - VineAreaSize; c++)
                {
                    bool clear = true;
                    for (int dr = 0; dr < VineAreaSize && clear; dr++)
                    for (int dc = 0; dc < VineAreaSize; dc++)
                    {
                        if (IsHazardBlocked(Match3Board.Index(r + dr, c + dc)))
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (clear)
                    {
                        candidates.Add(Match3Board.Index(r, c));
                    }
                }
            }
            if (candidates.Count == 0)
            {
                ShowToast("藤蔓没有足够的生长空间", new Color(0.74f, 0.92f, 0.36f, 1f), 1.6f);
                return;
            }

            int anchor = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            int baseRow = Match3Board.Row(anchor);
            int baseCol = Match3Board.Col(anchor);
            for (int dr = 0; dr < VineAreaSize; dr++)
            for (int dc = 0; dc < VineAreaSize; dc++)
            {
                vineCells.Add(Match3Board.Index(baseRow + dr, baseCol + dc));
            }
            RefreshBoardVisuals();
            ShowToast("藤蔓封锁 3×3 区域（" + vineCells.Count + " / " + VineCellCap +
                      " 格）：消除邻格斩断", new Color(0.74f, 0.92f, 0.36f, 1f), 2.2f);
        }

        private void SpawnCrates()
        {
            int existing = CountCrateCells();
            int missing = Mathf.Max(0, CrateCap - existing);
            if (missing == 0)
            {
                ShowToast("木箱已达到上限 " + CrateCap + " 个", UiKit.Gold, 1.6f);
                return;
            }
            List<int> candidates = GetFreeCells();
            int spawnCount = Mathf.Min(missing, candidates.Count);
            if (spawnCount <= 0)
            {
                ShowToast("棋盘上没有足够的空间投放木箱", UiKit.Gold, 1.6f);
                return;
            }

            for (int i = 0; i < spawnCount; i++)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                int index = candidates[pick];
                candidates.RemoveAt(pick);
                crateLayers[index] = 2;
            }
            RefreshBoardVisuals();
            int current = CountCrateCells();
            ShowToast(existing > 0
                    ? "已补齐 " + spawnCount + " 个木箱，当前 " + current + " / " + CrateCap
                    : "投放 " + current + " 个木箱（上限 " + CrateCap + "）",
                UiKit.Gold, 2.3f);
        }

        private void SpawnFog()
        {
            List<int> candidates = GetFreeCells();
            if (candidates.Count < 6)
            {
                ShowToast("黑雾没有足够的空间凝聚", new Color(0.82f, 0.63f, 1f, 1f), 1.6f);
                return;
            }

            for (int i = 0; i < 6; i++)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                fogCells.Add(candidates[pick]);
                candidates.RemoveAt(pick);
            }
            RefreshBoardVisuals();
            ShowToast("黑雾遮挡 6 格星核：消除邻格驱散", new Color(0.82f, 0.63f, 1f, 1f), 2.3f);
        }

        private void ApplyLineLock(LineLockKind kind)
        {
            if (lineLockEffectImage == null) return;
            LineLockKind previousKind = activeLineLock;
            int line = UnityEngine.Random.Range(0, Match3Board.Size);
            if (previousKind == kind && line == activeLineLockIndex)
            {
                line = (line + UnityEngine.Random.Range(1, Match3Board.Size)) % Match3Board.Size;
            }

            activeLineLock = kind;
            activeLineLockIndex = line;
            activeLineLockSeconds = LineLockSeconds;
            RectTransform effectRect = lineLockEffectImage.rectTransform;
            if (kind == LineLockKind.FlameColumn)
            {
                float centerX = CellCenterInFx(0, line).x;
                UiKit.Place(effectRect, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(centerX, -488.5f), new Vector2(150f, 1010f));
                lineLockEffectImage.sprite = UiKit.Sprite("boss_fx_flame_column");
                ShowToast(CurrentLevel.BossName + "灼烧第 " + (line + 1) +
                          " 列：7 秒内不可与列外交换", new Color(1f, 0.48f, 0.18f, 1f), 2.3f);
            }
            else
            {
                float centerY = -CellCenterInFx(line, 0).y;
                UiKit.Place(effectRect, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(488.5f, -centerY), new Vector2(1010f, 150f));
                lineLockEffectImage.sprite = UiKit.Sprite("boss_fx_water_row");
                ShowToast(CurrentLevel.BossName + "封锁第 " + (line + 1) +
                          " 行：7 秒内不可与行外交换", new Color(0.35f, 0.88f, 1f, 1f), 2.3f);
            }
            lineLockEffectImage.color = new Color(1f, 1f, 1f, 0.92f);
            lineLockEffectImage.enabled = true;
            lineLockEffectImage.transform.SetAsLastSibling();
            RefreshBoardVisuals();
        }

        private void UpdateActiveLineLock(float deltaTime)
        {
            if (activeLineLock == LineLockKind.None) return;
            activeLineLockSeconds -= deltaTime;
            if (activeLineLockSeconds > 0f) return;

            LineLockKind expired = activeLineLock;
            ClearLineLock();
            if (phase == GamePhase.Battle)
            {
                ShowToast((expired == LineLockKind.FlameColumn ? "火焰灼烧" : "水流封锁") + "已解除",
                    UiKit.Success, 1.4f);
            }
        }

        private void ClearLineLock()
        {
            activeLineLock = LineLockKind.None;
            activeLineLockIndex = -1;
            activeLineLockSeconds = 0f;
            if (lineLockEffectImage != null)
            {
                lineLockEffectImage.enabled = false;
                lineLockEffectImage.rectTransform.localScale = Vector3.one;
            }
        }

        private bool IsLineLockSwapBlocked(int from, int to)
        {
            if (activeLineLock == LineLockKind.None || activeLineLockSeconds <= 0f) return false;
            if (activeLineLock == LineLockKind.FlameColumn)
            {
                return (Match3Board.Col(from) == activeLineLockIndex) !=
                       (Match3Board.Col(to) == activeLineLockIndex);
            }
            return (Match3Board.Row(from) == activeLineLockIndex) !=
                   (Match3Board.Row(to) == activeLineLockIndex);
        }

        private string LineLockName()
        {
            return activeLineLock == LineLockKind.FlameColumn ? "火焰灼烧" : "水流封锁";
        }

        private void ClearBossSkillEffects()
        {
            regionSwapWarningActive = false;
            for (int i = 0; i < regionSwapWarnings.Length; i++)
            {
                if (regionSwapWarnings[i] == null) continue;
                regionSwapWarnings[i].enabled = false;
                regionSwapWarnings[i].rectTransform.localScale = Vector3.one;
            }
            ClearLineLock();
        }

        private void SwapBossRegions()
        {
            if (regionSwapRoutine != null || regionSwapWarningActive) return;
            regionSwapRoutine = StartCoroutine(SwapBossRegionsRoutine());
        }

        private IEnumerator SwapBossRegionsRoutine()
        {
            inputLocked = true;
            firstTap = -1;
            selectedTool = -1;
            UpdateToolHighlights();
            RefreshBoardVisuals();

            if (!TryChooseRegionSwapPair(
                    out int firstRow, out int firstCol, out int secondRow, out int secondCol))
            {
                inputLocked = false;
                regionSwapRoutine = null;
                ShowToast("暂时找不到可互换的两个 3×3 区域", UiKit.Gold, 1.7f);
                yield break;
            }

            PlaceRegionSwapWarning(0, firstRow, firstCol);
            PlaceRegionSwapWarning(1, secondRow, secondCol);
            regionSwapWarningActive = true;
            ShowToast(CurrentLevel.BossName + "在两个随机 3×3 区域留下爱心遮挡！",
                new Color(1f, 0.42f, 0.76f, 1f), RegionSwapWarningSeconds + 0.35f);
            yield return new WaitForSeconds(RegionSwapWarningSeconds);

            if (phase != GamePhase.Battle)
            {
                regionSwapWarningActive = false;
                HideRegionSwapWarnings();
                regionSwapRoutine = null;
                inputLocked = false;
                yield break;
            }

            SwapRegionArea(firstRow, firstCol, secondRow, secondCol);
            regionSwapCount++;
            movesSinceRegionSwap = 0;
            RefreshBoardVisuals();
            regionSwapWarningActive = false;
            HideRegionSwapWarnings();
            regionSwapRoutine = null;
            inputLocked = false;
            UpdateHud();
            ShowToast(CurrentLevel.BossName + "互换了两个 3×3 区域的棋子！",
                UiKit.Danger, 1.9f);
        }

        private void PlaceRegionSwapWarning(int warningIndex, int baseRow, int baseCol)
        {
            Image warning = regionSwapWarnings[warningIndex];
            if (warning == null) return;
            Vector2 center = CellCenterInFx(
                baseRow + RegionSwapSize / 2,
                baseCol + RegionSwapSize / 2);
            UiKit.Place(warning.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                center, new Vector2(CellPitch * RegionSwapSize - 6f,
                    CellPitch * RegionSwapSize - 6f));
            warning.color = Color.white;
            warning.rectTransform.localScale = Vector3.one;
            warning.enabled = true;
        }

        private void HideRegionSwapWarnings()
        {
            for (int i = 0; i < regionSwapWarnings.Length; i++)
            {
                if (regionSwapWarnings[i] != null) regionSwapWarnings[i].enabled = false;
            }
        }

        private bool TryChooseRegionSwapPair(out int firstRow, out int firstCol,
            out int secondRow, out int secondCol)
        {
            firstRow = -1;
            firstCol = -1;
            secondRow = -1;
            secondCol = -1;
            int anchorLimit = Match3Board.Size - RegionSwapSize + 1;
            HashSet<int> blocked = GetBlockedCells();
            for (int attempt = 0; attempt < 128; attempt++)
            {
                int ar = UnityEngine.Random.Range(0, anchorLimit);
                int ac = UnityEngine.Random.Range(0, anchorLimit);
                int br = UnityEngine.Random.Range(0, anchorLimit);
                int bc = UnityEngine.Random.Range(0, anchorLimit);
                if (!AreRegionSwapAreasValid(ar, ac, br, bc, blocked)) continue;
                firstRow = ar;
                firstCol = ac;
                secondRow = br;
                secondCol = bc;
                return true;
            }
            for (int ar = 0; ar < anchorLimit; ar++)
            for (int ac = 0; ac < anchorLimit; ac++)
            for (int br = 0; br < anchorLimit; br++)
            for (int bc = 0; bc < anchorLimit; bc++)
            {
                if (!AreRegionSwapAreasValid(ar, ac, br, bc, blocked)) continue;
                firstRow = ar;
                firstCol = ac;
                secondRow = br;
                secondCol = bc;
                return true;
            }
            return false;
        }

        private bool AreRegionSwapAreasValid(int firstRow, int firstCol,
            int secondRow, int secondCol, HashSet<int> blocked)
        {
            if (Math.Abs(firstRow - secondRow) < RegionSwapSize &&
                Math.Abs(firstCol - secondCol) < RegionSwapSize)
            {
                return false;
            }
            if (RegionContainsBlockedCell(firstRow, firstCol, blocked) ||
                RegionContainsBlockedCell(secondRow, secondCol, blocked))
            {
                return false;
            }

            var beforeFirst = new Piece[RegionSwapSize, RegionSwapSize];
            var beforeSecond = new Piece[RegionSwapSize, RegionSwapSize];
            for (int dr = 0; dr < RegionSwapSize; dr++)
            for (int dc = 0; dc < RegionSwapSize; dc++)
            {
                beforeFirst[dr, dc] = board.Get(firstRow + dr, firstCol + dc);
                beforeSecond[dr, dc] = board.Get(secondRow + dr, secondCol + dc);
            }
            SwapRegionArea(firstRow, firstCol, secondRow, secondCol);
            bool changed = false;
            for (int dr = 0; dr < RegionSwapSize && !changed; dr++)
            for (int dc = 0; dc < RegionSwapSize; dc++)
            {
                Piece nowFirst = board.Get(firstRow + dr, firstCol + dc);
                Piece nowSecond = board.Get(secondRow + dr, secondCol + dc);
                if (nowFirst.color != beforeFirst[dr, dc].color ||
                    nowFirst.kind != beforeFirst[dr, dc].kind ||
                    nowSecond.color != beforeSecond[dr, dc].color ||
                    nowSecond.kind != beforeSecond[dr, dc].kind)
                {
                    changed = true;
                    break;
                }
            }
            bool valid = changed &&
                         board.FindMatches().Count == 0 &&
                         board.HasPossibleMove(blocked);
            SwapRegionArea(firstRow, firstCol, secondRow, secondCol);
            return valid;
        }

        private bool RegionContainsBlockedCell(int baseRow, int baseCol, HashSet<int> blocked)
        {
            if (blocked == null) return false;
            for (int dr = 0; dr < RegionSwapSize; dr++)
            for (int dc = 0; dc < RegionSwapSize; dc++)
            {
                if (blocked.Contains(Match3Board.Index(baseRow + dr, baseCol + dc)))
                {
                    return true;
                }
            }
            return false;
        }

        private void SwapRegionArea(int firstRow, int firstCol, int secondRow, int secondCol)
        {
            var first = new Piece[RegionSwapSize, RegionSwapSize];
            var second = new Piece[RegionSwapSize, RegionSwapSize];
            for (int dr = 0; dr < RegionSwapSize; dr++)
            for (int dc = 0; dc < RegionSwapSize; dc++)
            {
                first[dr, dc] = board.Get(firstRow + dr, firstCol + dc);
                second[dr, dc] = board.Get(secondRow + dr, secondCol + dc);
            }
            for (int dr = 0; dr < RegionSwapSize; dr++)
            for (int dc = 0; dc < RegionSwapSize; dc++)
            {
                board.Set(firstRow + dr, firstCol + dc, second[dr, dc]);
                board.Set(secondRow + dr, secondCol + dc, first[dr, dc]);
            }
        }

        private void FreezeBossRegion()
        {
            var bestRegions = new List<int>();
            int minimumHazards = int.MaxValue;
            for (int region = 0; region < BossRegionAnchors.GetLength(0); region++)
            {
                int hazards = CountHazardsInBossRegion(region);
                if (hazards < minimumHazards)
                {
                    minimumHazards = hazards;
                    bestRegions.Clear();
                    bestRegions.Add(region);
                }
                else if (hazards == minimumHazards)
                {
                    bestRegions.Add(region);
                }
            }

            int selected = bestRegions[UnityEngine.Random.Range(0, bestRegions.Count)];
            int baseRow = BossRegionAnchors[selected, 0];
            int baseCol = BossRegionAnchors[selected, 1];
            for (int dr = 0; dr < 2; dr++)
            for (int dc = 0; dc < 2; dc++)
            {
                iceLayers[Match3Board.Index(baseRow + dr, baseCol + dc)] = 2;
            }
            RefreshBoardVisuals();
            ShowToast("一整片 2×2 区域被冰封：击破两次才能清除", UiKit.Cyan, 2.3f);
        }

        private int CountHazardsInBossRegion(int region)
        {
            int count = 0;
            int baseRow = BossRegionAnchors[region, 0];
            int baseCol = BossRegionAnchors[region, 1];
            for (int dr = 0; dr < 2; dr++)
            for (int dc = 0; dc < 2; dc++)
            {
                if (IsHazardBlocked(Match3Board.Index(baseRow + dr, baseCol + dc)))
                {
                    count++;
                }
            }
            return count;
        }

        private List<int> GetFreeCells()
        {
            var candidates = new List<int>();
            for (int i = 0; i < Match3Board.Size * Match3Board.Size; i++)
            {
                if (!IsHazardBlocked(i))
                {
                    candidates.Add(i);
                }
            }
            return candidates;
        }

        private void AdvanceHazardsAfterPlayerAction(ResolveOutcome outcome)
        {
            if (outcome == null) return;
            var hazardHitIndices = new HashSet<int>();
            foreach (ResolveStep step in outcome.steps)
            {
                if (step.chain == 0)
                {
                    AdvanceHazardsForStep(step.cleared, hazardHitIndices);
                }
            }
        }

        private void AdvanceHazardsForStep(IEnumerable<int> cleared, HashSet<int> hazardHitIndices)
        {
            var affected = new HashSet<int>();
            foreach (int index in cleared)
            {
                if (index < 0 || index >= Match3Board.Size * Match3Board.Size) continue;
                affected.Add(index);
                int r = Match3Board.Row(index);
                int c = Match3Board.Col(index);
                if (r > 0) affected.Add(Match3Board.Index(r - 1, c));
                if (r + 1 < Match3Board.Size) affected.Add(Match3Board.Index(r + 1, c));
                if (c > 0) affected.Add(Match3Board.Index(r, c - 1));
                if (c + 1 < Match3Board.Size) affected.Add(Match3Board.Index(r, c + 1));
            }

            int fogRemoved = 0;
            int vinesRemoved = 0;
            int cratesDamaged = 0;
            int cratesBroken = 0;
            int iceDamaged = 0;
            int iceBroken = 0;
            int obstacleScore = 0;
            foreach (int index in affected)
            {
                if (!hazardHitIndices.Add(index)) continue;
                if (fogCells.Remove(index))
                {
                    fogRemoved++;
                    obstacleScore += 70;
                    obstacleLayersCleared++;
                }
                if (vineCells.Remove(index))
                {
                    vinesRemoved++;
                    obstacleScore += 80;
                    firstWaveVinesCleared++;
                    obstacleLayersCleared++;
                }
                if (crateLayers[index] > 0)
                {
                    crateLayers[index]--;
                    obstacleLayersCleared++;
                    if (crateLayers[index] > 0)
                    {
                        cratesDamaged++;
                        obstacleScore += 40;
                    }
                    else
                    {
                        cratesBroken++;
                        obstacleScore += 60;
                    }
                }
                if (iceLayers[index] > 0)
                {
                    iceLayers[index]--;
                    obstacleLayersCleared++;
                    if (iceLayers[index] > 0)
                    {
                        iceDamaged++;
                        obstacleScore += 40;
                    }
                    else
                    {
                        iceBroken++;
                        obstacleScore += 60;
                    }
                }
            }

            var messages = new List<string>();
            if (cratesBroken > 0) messages.Add("击碎 " + cratesBroken + " 个木箱");
            if (cratesDamaged > 0) messages.Add(cratesDamaged + " 个木箱出现裂痕");
            if (iceBroken > 0) messages.Add("击碎 " + iceBroken + " 格冰块");
            if (iceDamaged > 0) messages.Add(iceDamaged + " 格冰块出现裂痕");
            if (fogRemoved > 0) messages.Add("驱散 " + fogRemoved + " 格黑雾");
            if (vinesRemoved > 0) messages.Add("斩断 " + vinesRemoved + " 格藤蔓");
            if (messages.Count > 0)
            {
                ShowToast(string.Join("，", messages.ToArray()), UiKit.Success, 1.65f);
            }
            if (obstacleScore > 0)
            {
                AddScore(obstacleScore);
                FloatingText(540f, 1535f, "+" + obstacleScore + " 障碍积分", UiKit.Gold, 31, 360f);
            }
            // Remove overlays in the same frame as the wave that reached them, before pieces drop.
            RefreshBoardVisuals();
        }

        private int CountCrateCells()
        {
            int count = 0;
            for (int i = 0; i < crateLayers.Length; i++)
            {
                if (crateLayers[i] > 0) count++;
            }
            return count;
        }

        private int CountIceCells()
        {
            int count = 0;
            for (int i = 0; i < iceLayers.Length; i++)
            {
                if (iceLayers[i] > 0) count++;
            }
            return count;
        }

        private static int FindHazardCell(int[] layers, int minimumLayer)
        {
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] >= minimumLayer) return i;
            }
            return -1;
        }

        private void AdvanceHazardHitForSmoke(int index)
        {
            var outcome = new ResolveOutcome();
            var step = new ResolveStep { chain = 0 };
            step.cleared.Add(index);
            outcome.steps.Add(step);
            AdvanceHazardsAfterPlayerAction(outcome);
        }

        private void DamageTurret(int amount)
        {
            turretDurability = Mathf.Max(0, turretDurability - amount);
            UpdateHud();
            if (turretDurability <= 0 && phase == GamePhase.Battle)
            {
                EndBattle(false, "炮台耐久归零，调整策略再挑战一次");
            }
        }

        private void SubtractEnergy(int amount)
        {
            energy = Mathf.Clamp(energy - amount, 0, CannonMaxEnergy);
            if (energy < CannonMaxEnergy && firing)
            {
                firing = false;
                fireAt = -1f;
                pendingShotDamage = CannonShotDamage;
            }
            UpdateHud();
        }

        private void FloatingText(float topX, float topY, string value, Color color, int size, float width = 260f)
        {
            Text text = UiKit.Text("FloatText", battleRoot, value, size, color, TextAnchor.MiddleCenter, true, true);
            RectTransform rt = text.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(topX, -topY);
            rt.sizeDelta = new Vector2(width, 64f);
            CanvasGroup group = text.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            StartCoroutine(FloatTextRoutine(rt, group));
        }

        private IEnumerator FloatTextRoutine(RectTransform rt, CanvasGroup group)
        {
            Vector2 start = rt.anchoredPosition;
            float elapsed = 0f;
            const float duration = 0.85f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                rt.anchoredPosition = start + new Vector2(0f, 72f * t);
                float scale = t < 0.18f ? Mathf.Lerp(0.7f, 1.12f, t / 0.18f) : Mathf.Lerp(1.12f, 1f, (t - 0.18f) / 0.82f);
                rt.localScale = new Vector3(scale, scale, 1f);
                group.alpha = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
                yield return null;
            }
            Destroy(rt.gameObject);
        }

        private void ShowToast(string message, Color? color = null, float duration = 1.8f)
        {
            if (toastText == null) return;
            toastText.text = message;
            toastText.color = color ?? UiKit.Cream;
            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastCoroutine = StartCoroutine(ToastRoutine(duration));
        }

        private void HideToast()
        {
            if (toastCoroutine != null)
            {
                StopCoroutine(toastCoroutine);
                toastCoroutine = null;
            }
            if (toastGroup != null) toastGroup.alpha = 0f;
            if (toastRect != null) toastRect.anchoredPosition = new Vector2(0f, -730f);
        }

        private IEnumerator ToastRoutine(float duration)
        {
            if (!overlayRoot.gameObject.activeSelf) overlayRoot.gameObject.SetActive(true);
            float elapsed = 0f;
            float fadeIn = 0.16f;
            float fadeOut = 0.25f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = elapsed < fadeIn ? elapsed / fadeIn :
                    elapsed > duration - fadeOut ? (duration - elapsed) / fadeOut : 1f;
                toastGroup.alpha = Mathf.Clamp01(alpha);
                toastRect.anchoredPosition = new Vector2(0f, -730f + Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI) * -8f);
                yield return null;
            }
            toastGroup.alpha = 0f;
            toastRect.anchoredPosition = new Vector2(0f, -730f);
            toastCoroutine = null;
            if (phase == GamePhase.MainMenu || phase == GamePhase.TowerMap || phase == GamePhase.Battle)
            {
                // Pause/result modals own this root when active.
                if ((pausePanel == null || !pausePanel.gameObject.activeSelf) &&
                    (resultPanel == null || !resultPanel.gameObject.activeSelf))
                {
                    overlayRoot.gameObject.SetActive(false);
                }
            }
        }

        private void ShowHowToPlay()
        {
            HideToast();
            overlayRoot.gameObject.SetActive(true);
            if (pausePanel == null)
            {
                // Only called after UI construction in normal startup; this guard keeps editor calls safe.
                overlayRoot.gameObject.SetActive(false);
                return;
            }
            pausePanel.gameObject.SetActive(true);
            resultPanel.gameObject.SetActive(false);
            Transform panel = pausePanel.Find("Panel");
            Text title = panel.Find("Title").GetComponent<Text>();
            Text subtitle = panel.Find("Subtitle").GetComponent<Text>();
            title.text = "玩法说明";
            subtitle.text =
                "拖动或点击相邻星核交换，3 个同色即可消除。\n" +
                "3消 +6能量/25分 · 4消 +14/60 · 5消 +24/110。\n" +
                "T/L +20能量/95分；四消出飞机，五消出棱镜。\n" +
                "满100能量自动开炮，单炮30伤害；连锁能量额外+15%。\n" +
                "Boss每6秒释放颜色专属技能；红火锁列、青水锁行，持续7秒。\n" +
                "紫雾、蓝冰、绿藤、黄箱与粉色3×3爱心遮挡互换均为Boss专属技能。";
            subtitle.fontSize = 21;
            subtitle.lineSpacing = 1.02f;
            UiButton primary = panel.Find("Primary").GetComponent<UiButton>();
            primary.onClick = CloseHowToPlay;
            ((Text)primary.GetComponentsInChildren<Text>()[0]).text = "知道了";
            UiButton secondary = panel.Find("Secondary").GetComponent<UiButton>();
            secondary.gameObject.SetActive(false);
            if (panel.childCount > 0)
            {
                Transform tertiary = panel.Find("Tertiary");
                if (tertiary != null) tertiary.gameObject.SetActive(false);
            }
        }

        private void CloseHowToPlay()
        {
            Transform panel = pausePanel.Find("Panel");
            UiButton primary = panel.Find("Primary").GetComponent<UiButton>();
            primary.onClick = ResumeBattle;
            ((Text)primary.GetComponentsInChildren<Text>()[0]).text = "继续战斗";
            UiButton secondary = panel.Find("Secondary").GetComponent<UiButton>();
            secondary.gameObject.SetActive(true);
            Transform tertiary = panel.Find("Tertiary");
            if (tertiary != null) tertiary.gameObject.SetActive(true);
            Text title = panel.Find("Title").GetComponent<Text>();
            Text subtitle = panel.Find("Subtitle").GetComponent<Text>();
            title.text = "游戏已暂停";
            subtitle.text = "星核炮台正在等待你的指令";
            subtitle.fontSize = 28;
            subtitle.lineSpacing = 1.22f;
            pausePanel.gameObject.SetActive(false);
            overlayRoot.gameObject.SetActive(false);
        }

        private IEnumerator SmokeTestRoutine()
        {
            bool levelConfigurationsPass = ValidateLevelDefinitionsForSmoke();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return CaptureRoutine("01_menu.png");
            ShowTowerMap();
            yield return new WaitForSecondsRealtime(0.45f);
            yield return CaptureRoutine("01a_tower_map.png");
            ShowMainMenu();
            yield return new WaitForSecondsRealtime(0.2f);
            ShowHowToPlay();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return CaptureRoutine("01b_how_to_play.png");
            CloseHowToPlay();
            yield return new WaitForSecondsRealtime(0.2f);

            StartBattle();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return CaptureRoutine("02_battle_start.png");
            bool noStartingHazards = vineCells.Count == 0 &&
                                      fogCells.Count == 0 &&
                                      CountCrateCells() == 0 &&
                                      CountIceCells() == 0;
            int originalPreviewLevel = selectedLevel;
            for (int previewLevel = 2; previewLevel <= 7; previewLevel++)
            {
                selectedLevel = previewLevel;
                ResetBattleState();
                RefreshBoardVisuals();
                UpdateHud();
                yield return new WaitForSecondsRealtime(0.12f);
                yield return CaptureRoutine(
                    "02_boss_level_" + previewLevel.ToString("00", CultureInfo.InvariantCulture) + ".png",
                    0.02f);
            }
            selectedLevel = originalPreviewLevel;
            ResetBattleState();
            RefreshBoardVisuals();
            UpdateHud();
            yield return new WaitForSecondsRealtime(0.12f);
            Piece[,] specialPreviewBoard = board.CloneCells();
            board.Set(2, 2, new Piece(3, PieceKind.RowRocket));
            board.Set(2, 3, new Piece(0, PieceKind.Bomb));
            board.Set(2, 4, new Piece(1, PieceKind.Rainbow));
            RefreshBoardVisuals();
            yield return CaptureRoutine("02a_special_icons.png");
            ReplaceBoard(specialPreviewBoard);
            RefreshBoardVisuals();
            PauseBattle();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return CaptureRoutine("02b_pause.png");
            ResumeBattle();
            yield return new WaitForSecondsRealtime(0.2f);

            // Inject a valid swap so the automated build check always exercises the real resolve path.
            int initialFiveOpportunities = board.CountFiveMatchOpportunities();
            int prismCountAtMoveStart = prismVfxCount;
            bool fiveMoveFound = TryFindFiveMatchMove(out int from, out int to);
            if (!fiveMoveFound) TryFindValidMove(out from, out to);
            if (from >= 0)
            {
                OnBoardSwipe(from, to);
                yield return new WaitForSecondsRealtime(0.19f);
                yield return CaptureRoutine("03a_clear_flash.png", 0.02f);
                yield return new WaitForSecondsRealtime(0.16f);
                yield return CaptureRoutine("03b_fall_in_motion.png", 0.02f);
                float idleWait = 0f;
                bool autoPrismCaptured = false;
                while (inputLocked && idleWait < 10f)
                {
                    if (!autoPrismCaptured && prismVfxCount > prismCountAtMoveStart)
                    {
                        autoPrismCaptured = true;
                        yield return new WaitForSecondsRealtime(0.46f);
                        yield return CaptureRoutine("03e_vfx_prism.png", 0.02f);
                    }
                    idleWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.12f);
            }
            bool autoPrismTriggered = prismVfxCount > prismCountAtMoveStart;
            yield return CaptureRoutine("03_battle_after_move.png");
            bool rainbowCreated = FindRainbowSwap(out int rainbowIndex, out int rainbowNeighbor);
            if (!autoPrismTriggered && rainbowCreated)
            {
                OnBoardSwipe(rainbowIndex, rainbowNeighbor);
                yield return new WaitForSecondsRealtime(0.62f);
                yield return CaptureRoutine("03e_vfx_prism.png", 0.02f);
                yield return WaitForBoardIdle(10f);
                yield return new WaitForSecondsRealtime(0.12f);
            }
            bool actualPrismTriggered = prismVfxCount > prismCountAtMoveStart;
            bool prismPreviewFallback = false;
            if (!actualPrismTriggered)
            {
                prismPreviewFallback = true;
                yield return SpecialVfxPreviewRoutine(PieceKind.Rainbow, 4, 4, 4,
                    "03e_vfx_prism.png", 0.56f, 1.66f);
            }
            yield return SpecialVfxPreviewRoutine(PieceKind.RowRocket, 4, 1, 2, "03c_vfx_rocket.png", 0.78f, 1.56f);
            yield return SpecialVfxPreviewRoutine(PieceKind.Bomb, 4, 4, 2, "03d_vfx_bomb.png", 0.56f, 1.36f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.CrossRocket, PieceKind.RowRocket, 4, 5,
                "03f_combo_cross_rocket.png", 0.78f, 1.56f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.TripleRocket, PieceKind.RowRocket, 4, 5,
                "03g_combo_triple_rocket.png", 0.78f, 1.56f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.DoubleBomb, PieceKind.Bomb, 4, 5,
                "03h_combo_double_bomb.png", 0.56f, 1.44f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.PrismRocket, PieceKind.RowRocket, 4, 5,
                "03i_combo_prism_rocket.png", 1.40f, 2.22f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.PrismBomb, PieceKind.Bomb, 4, 5,
                "03j_combo_prism_bomb.png", 1.08f, 2.05f);
            yield return ComboVfxPreviewRoutine(SpecialCombo.DoublePrism, PieceKind.Rainbow, 4, 5,
                "03k_combo_double_prism.png", 0.60f, 1.52f);

            // Exercise tool selection, energy fire, boss damage and victory presentation.
            OnToolClicked(3);
            yield return new WaitForSecondsRealtime(0.2f);
            energy = 100;
            AddEnergy(0, lastResolveCombo);
            firing = true;
            fireAt = Time.time + 0.05f;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return CaptureRoutine("04_battle_after_shot.png");

            // Exercise each color-exclusive Boss skill and capture the new lock/warning effects.
            int preservedSmokeLevel = selectedLevel;
            bossAttackCount = 0;
            bossAttackTimer = NormalAttackInterval;
            vineCells.Clear();
            fogCells.Clear();
            Array.Clear(crateLayers, 0, crateLayers.Length);
            Array.Clear(iceLayers, 0, iceLayers.Length);
            ClearBossSkillEffects();
            int regionSwapsBeforeBoss = regionSwapCount;

            selectedLevel = 2;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();
            bool flameLockStarted = activeLineLock == LineLockKind.FlameColumn &&
                                    activeLineLockSeconds >= LineLockSeconds - 0.05f;
            int flameColumn = activeLineLockIndex;
            int flameNeighborColumn = flameColumn < Match3Board.Size - 1 ? flameColumn + 1 : flameColumn - 1;
            bool flameLockRules = IsLineLockSwapBlocked(
                                       Match3Board.Index(4, flameColumn),
                                       Match3Board.Index(4, flameNeighborColumn)) &&
                                   !IsLineLockSwapBlocked(
                                       Match3Board.Index(4, flameColumn),
                                       Match3Board.Index(5, flameColumn));
            yield return new WaitForSecondsRealtime(0.18f);
            yield return CaptureRoutine("04b_boss_flame_lock.png", 0.02f);
            UpdateActiveLineLock(activeLineLockSeconds - 0.1f);
            bool flameLockStillActive = activeLineLock == LineLockKind.FlameColumn;
            UpdateActiveLineLock(0.2f);
            bool flameLockExpired = flameLockStillActive && activeLineLock == LineLockKind.None;
            ClearLineLock();

            selectedLevel = 6;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();
            bool waterLockStarted = activeLineLock == LineLockKind.WaterRow &&
                                    activeLineLockSeconds >= LineLockSeconds - 0.05f;
            int waterRow = activeLineLockIndex;
            int waterNeighborRow = waterRow < Match3Board.Size - 1 ? waterRow + 1 : waterRow - 1;
            bool waterLockRules = IsLineLockSwapBlocked(
                                      Match3Board.Index(waterRow, 4),
                                      Match3Board.Index(waterNeighborRow, 4)) &&
                                  !IsLineLockSwapBlocked(
                                      Match3Board.Index(waterRow, 4),
                                      Match3Board.Index(waterRow, 5));
            yield return new WaitForSecondsRealtime(0.18f);
            yield return CaptureRoutine("04b_boss_water_lock.png", 0.02f);
            ClearLineLock();

            selectedLevel = 4;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();
            bool vinesStarted = vineCells.Count == 9;
            ScheduleNextBossAttack();
            bool vinesIntervalExtended = Mathf.Approximately(
                bossAttackTimer, NormalAttackInterval + 7f);
            enraged = true;
            ScheduleNextBossAttack();
            bool vinesEnragedIntervalExtended = Mathf.Approximately(
                bossAttackTimer, EnragedAttackInterval + 7f);
            enraged = false;
            BossAttack();
            BossAttack();
            bool vinesCapReached = vineCells.Count == VineCellCap;
            BossAttack();
            bool vinesCapHeld = vineCells.Count == VineCellCap;
            vineCells.Clear();
            RefreshBoardVisuals();
            selectedLevel = 5;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();
            selectedLevel = 3;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();
            selectedLevel = 1;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            BossAttack();

            selectedLevel = 7;
            ApplyBossIdentity(CurrentLevel);
            bossSkillIndex = 0;
            Piece[,] beforeRegionSwap = board.CloneCells();
            BossAttack();
            yield return new WaitForSecondsRealtime(0.32f);
            bool twoRegionWarningsShown = regionSwapWarningActive &&
                                          regionSwapWarnings[0].enabled &&
                                          regionSwapWarnings[1].enabled;
            yield return CaptureRoutine("04g_region_swap_warning.png", 0.02f);
            float regionWait = 0f;
            while ((regionSwapRoutine != null || inputLocked) && regionWait < 2.5f)
            {
                regionWait += Time.unscaledDeltaTime;
                yield return null;
            }
            int regionSwapChangedCells = 0;
            for (int r = 0; r < Match3Board.Size; r++)
            for (int c = 0; c < Match3Board.Size; c++)
            {
                Piece beforePiece = beforeRegionSwap[r, c];
                Piece afterPiece = board.Get(r, c);
                if (beforePiece.color != afterPiece.color || beforePiece.kind != afterPiece.kind)
                {
                    regionSwapChangedCells++;
                }
            }
            bool regionsReordered = regionSwapCount > regionSwapsBeforeBoss &&
                                    regionSwapChangedCells > 0 &&
                                    regionSwapChangedCells <= RegionSwapSize * RegionSwapSize * 2;
            selectedLevel = preservedSmokeLevel;
            ApplyBossIdentity(CurrentLevel);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return CaptureRoutine("04b_boss_hazards.png");
            bool cratesStarted = CountCrateCells() == CrateCap;
            bool fogStarted = fogCells.Count == 6;
            bool iceStarted = CountIceCells() == 4;
            selectedLevel = 5;
            bossSkillIndex = 0;
            BossAttack();
            bool crateCapHeld = CountCrateCells() == CrateCap;
            selectedLevel = preservedSmokeLevel;

            int crateProbe = FindHazardCell(crateLayers, 2);
            bool crateBrokenStage = false;
            bool crateDestroyed = false;
            if (crateProbe >= 0)
            {
                AdvanceHazardHitForSmoke(crateProbe);
                crateBrokenStage = crateLayers[crateProbe] == 1;
                yield return new WaitForSecondsRealtime(0.12f);
                yield return CaptureRoutine("04c_crate_broken.png", 0.02f);
                AdvanceHazardHitForSmoke(crateProbe);
                crateDestroyed = crateLayers[crateProbe] == 0;
            }
            bool cratesToppedUp = false;
            if (crateDestroyed)
            {
                selectedLevel = 5;
                bossSkillIndex = 0;
                BossAttack();
                cratesToppedUp = CountCrateCells() == CrateCap;
                selectedLevel = preservedSmokeLevel;
            }

            int iceProbe = FindHazardCell(iceLayers, 2);
            bool iceBrokenStage = false;
            bool iceDestroyed = false;
            if (iceProbe >= 0)
            {
                AdvanceHazardHitForSmoke(iceProbe);
                iceBrokenStage = iceLayers[iceProbe] == 1;
                yield return new WaitForSecondsRealtime(0.12f);
                yield return CaptureRoutine("04d_ice_broken.png", 0.02f);
                AdvanceHazardHitForSmoke(iceProbe);
                iceDestroyed = iceLayers[iceProbe] == 0;
            }

            int fogBeforeTool = fogCells.Count;
            var fogSnapshot = new List<int>(fogCells);
            if (fogSnapshot.Count > 0)
            {
                selectedTool = 0;
                firstTap = -1;
                UpdateToolHighlights();
                int bombCountBeforeTool = bombVfxCount;
                UseTargetTool(fogSnapshot[0]);
                float toolWait = 0f;
                bool toolBombCaptured = false;
                while (inputLocked && toolWait < 8f)
                {
                    if (!toolBombCaptured && bombVfxCount > bombCountBeforeTool)
                    {
                        toolBombCaptured = true;
                        yield return new WaitForSecondsRealtime(0.56f);
                        yield return CaptureRoutine("04e_bomb_tool_vfx.png", 0.02f);
                    }
                    toolWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.12f);
            }
            bool fogDispersed = fogBeforeTool > 0 && fogCells.Count < fogBeforeTool;
            yield return CaptureRoutine("04f_hazard_response.png");
            bool crateTwoStage = crateBrokenStage && crateDestroyed;
            bool iceTwoStage = iceBrokenStage && iceDestroyed;
            bool hazardsPass = noStartingHazards &&
                               flameLockStarted && flameLockExpired && flameLockRules &&
                               waterLockStarted && waterLockRules &&
                               vinesStarted && vinesIntervalExtended && vinesEnragedIntervalExtended &&
                               vinesCapReached && vinesCapHeld &&
                               cratesStarted && crateCapHeld && cratesToppedUp &&
                               fogStarted &&
                               twoRegionWarningsShown && regionsReordered &&
                               iceStarted && crateTwoStage && iceTwoStage && fogDispersed &&
                               levelConfigurationsPass;

            bossHp = CannonShotDamage;
            energy = 100;
            firing = true;
            fireAt = Time.time + 0.05f;
            yield return new WaitForSecondsRealtime(1.7f);
            yield return CaptureRoutine("05_victory.png");
            ReturnToTowerMap();
            yield return new WaitForSecondsRealtime(0.55f);
            yield return CaptureRoutine("06_tower_unlocked.png");

            string summary =
                "status=" + (hazardsPass ? "PASS" : "FAIL") + "\n" +
                "phase=" + phase + "\n" +
                "validMoves=" + validMoves + "\n" +
                "shotsFired=" + shotsFired + "\n" +
                "bossHp=" + bossHp + "\n" +
                "score=" + score + "\n" +
                "tower=cleared:" + towerClearedLevel + ",unlocked:" + towerUnlockedLevel +
                ",stars:" + earnedStars + "\n" +
                "toolCounts=" + string.Join(",", toolCounts) + "\n" +
                "fallAnimation=count:" + fallAnimationCount + ",tokenMoves:" + fallTokenAnimationTotal +
                ",motionFrames:" + fallMotionFrameTotal +
                ",lastDistance:" + lastFallMaxDistance +
                ",lastDuration:" + lastFallDuration.ToString("0.000", CultureInfo.InvariantCulture) + "\n" +
                "specialVfx=rocket:" + rocketVfxCount + ",bomb:" + bombVfxCount +
                ",prism:" + prismVfxCount + ",frameSamples:" + specialVfxFrameTotal + "\n" +
                "combos=crossRocket:" + crossRocketComboCount + ",tripleRocket:" + tripleRocketComboCount +
                ",doubleBomb:" + doubleBombComboCount + ",prismRocket:" + prismRocketComboCount +
                ",prismBomb:" + prismBombComboCount + ",doublePrism:" + doublePrismComboCount + "\n" +
                "fiveMatch=opportunitiesAtStart:" + initialFiveOpportunities +
                ",fiveMoveFound:" + fiveMoveFound + ",rainbowCreated:" + rainbowCreated +
                ",prismAutoTriggered:" + autoPrismTriggered +
                ",rainbowTriggered:" + actualPrismTriggered +
                ",prismPreviewFallback:" + prismPreviewFallback + "\n" +
                "hazards=noStartingHazards:" + noStartingHazards +
                ",flameLockStarted:" + flameLockStarted +
                ",flameLockExpired:" + flameLockExpired +
                ",flameLockRules:" + flameLockRules +
                ",waterLockStarted:" + waterLockStarted +
                ",waterLockRules:" + waterLockRules +
                ",vinesStarted:" + vinesStarted +
                ",vinesIntervalExtended:" + vinesIntervalExtended +
                ",vinesEnragedIntervalExtended:" + vinesEnragedIntervalExtended +
                ",vinesCapReached:" + vinesCapReached + ",vinesCapHeld:" + vinesCapHeld +
                ",cratesStarted:" + cratesStarted +
                ",crateCapHeld:" + crateCapHeld + ",cratesToppedUp:" + cratesToppedUp +
                ",fogStarted:" + fogStarted + ",regionsReordered:" + regionsReordered +
                ",twoRegionWarningsShown:" + twoRegionWarningsShown +
                ",regionSwapChangedCells:" + regionSwapChangedCells +
                ",iceStarted:" + iceStarted + ",crateTwoStage:" + crateTwoStage +
                ",iceTwoStage:" + iceTwoStage +
                ",fogDispersed:" + fogDispersed +
                ",levelConfigurations:" + levelConfigurationsPass + "\n" +
                "captures=" + captureDirectory + "\n";
            File.WriteAllText(Path.Combine(captureDirectory, "smoke_result.txt"), summary);
            Application.Quit(hazardsPass ? 0 : 2);
        }

        private IEnumerator ComboVfxPreviewRoutine(SpecialCombo combo, PieceKind kind, int row, int col,
            string captureName, float captureDelay, float totalDuration)
        {
            inputLocked = true;
            ResolveStep step = CreateComboVfxPreviewStep(combo, kind, row, col);
            Coroutine effect = StartCoroutine(PlaySpecialEffectAnimation(step));
            yield return new WaitForSecondsRealtime(captureDelay);
            yield return CaptureRoutine(captureName, 0.02f);
            float remaining = totalDuration - captureDelay;
            if (remaining > 0f) yield return new WaitForSecondsRealtime(remaining);
            yield return effect;
            RefreshBoardVisuals();
            inputLocked = false;
            yield return new WaitForSecondsRealtime(0.08f);
        }

        private ResolveStep CreateComboVfxPreviewStep(SpecialCombo combo, PieceKind kind, int row, int col)
        {
            Piece[,] snapshot = board.CloneCells();
            int origin = Match3Board.Index(row, col);
            var cleared = new HashSet<int>();
            int activationColor = 0;
            switch (combo)
            {
                case SpecialCombo.CrossRocket:
                    for (int c = 0; c < Match3Board.Size; c++) cleared.Add(Match3Board.Index(row, c));
                    for (int r = 0; r < Match3Board.Size; r++) cleared.Add(Match3Board.Index(r, col));
                    break;
                case SpecialCombo.TripleRocket:
                    if (kind == PieceKind.RowRocket)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int r = row + dy;
                            if (!Match3Board.InBounds(r, 0)) continue;
                            for (int c = 0; c < Match3Board.Size; c++) cleared.Add(Match3Board.Index(r, c));
                        }
                    }
                    else
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int c = col + dx;
                            if (!Match3Board.InBounds(0, c)) continue;
                            for (int r = 0; r < Match3Board.Size; r++) cleared.Add(Match3Board.Index(r, c));
                        }
                    }
                    break;
                case SpecialCombo.DoubleBomb:
                    for (int dr = -3; dr <= 3; dr++)
                    for (int dc = -3; dc <= 3; dc++)
                    {
                        if (Match3Board.IsDoubleBombRangeOffset(dr, dc) &&
                            Match3Board.InBounds(row + dr, col + dc))
                        {
                            cleared.Add(Match3Board.Index(row + dr, col + dc));
                        }
                    }
                    break;
                case SpecialCombo.PrismRocket:
                case SpecialCombo.PrismBomb:
                    snapshot[row, col] = new Piece(0, PieceKind.Rainbow);
                    int[] colorCounts = new int[Match3Board.ColorCount];
                    for (int r = 0; r < Match3Board.Size; r++)
                    for (int c = 0; c < Match3Board.Size; c++)
                    {
                        Piece piece = snapshot[r, c];
                        if (!piece.IsEmpty && piece.color >= 0 && piece.color < Match3Board.ColorCount)
                        {
                            colorCounts[piece.color]++;
                        }
                    }
                    activationColor = 0;
                    for (int color = 1; color < Match3Board.ColorCount; color++)
                    {
                        if (colorCounts[color] > colorCounts[activationColor]) activationColor = color;
                    }
                    for (int r = 0; r < Match3Board.Size; r++)
                    for (int c = 0; c < Match3Board.Size; c++)
                    {
                        int index = Match3Board.Index(r, c);
                        Piece piece = snapshot[r, c];
                        if (index == origin || piece.IsEmpty || piece.color != activationColor) continue;
                        cleared.Add(index);
                        if (combo == SpecialCombo.PrismRocket)
                        {
                            if (kind == PieceKind.RowRocket)
                            {
                                for (int x = 0; x < Match3Board.Size; x++) cleared.Add(Match3Board.Index(r, x));
                            }
                            else
                            {
                                for (int y = 0; y < Match3Board.Size; y++) cleared.Add(Match3Board.Index(y, c));
                            }
                        }
                        else
                        {
                            for (int dr = -2; dr <= 2; dr++)
                            for (int dc = -2; dc <= 2; dc++)
                            {
                                if (Match3Board.IsBombRangeOffset(dr, dc) &&
                                    Match3Board.InBounds(r + dr, c + dc))
                                {
                                    cleared.Add(Match3Board.Index(r + dr, c + dc));
                                }
                            }
                        }
                    }
                    cleared.Add(origin);
                    break;
                case SpecialCombo.DoublePrism:
                    snapshot[row, col] = new Piece(0, PieceKind.Rainbow);
                    int neighborCol = col - 1 >= 0 ? col - 1 : col + 1;
                    snapshot[row, neighborCol] = new Piece(0, PieceKind.Rainbow);
                    for (int r = 0; r < Match3Board.Size; r++)
                    for (int c = 0; c < Match3Board.Size; c++)
                    {
                        cleared.Add(Match3Board.Index(r, c));
                    }
                    activationColor = -2;
                    break;
            }
            var step = new ResolveStep
            {
                chain = 0,
                beforeClear = snapshot
            };
            step.cleared.AddRange(cleared);
            step.cleared.Sort();
            step.activations.Add(new SpecialActivation
            {
                index = origin,
                kind = kind,
                color = activationColor,
                combo = combo
            });
            return step;
        }

        private IEnumerator SpecialVfxPreviewRoutine(PieceKind kind, int row, int col, int color,
            string captureName, float captureDelay, float totalDuration)
        {
            inputLocked = true;
            ResolveStep step = CreateSpecialVfxPreviewStep(kind, row, col, color);
            Coroutine effect = StartCoroutine(PlaySpecialEffectAnimation(step));
            yield return new WaitForSecondsRealtime(captureDelay);
            yield return CaptureRoutine(captureName, 0.02f);
            float remaining = totalDuration - captureDelay;
            if (remaining > 0f) yield return new WaitForSecondsRealtime(remaining);
            yield return effect;
            RefreshBoardVisuals();
            inputLocked = false;
            yield return new WaitForSecondsRealtime(0.08f);
        }

        private ResolveStep CreateSpecialVfxPreviewStep(PieceKind kind, int row, int col, int color)
        {
            Piece[,] snapshot = board.CloneCells();
            snapshot[row, col] = new Piece(color, kind);
            int origin = Match3Board.Index(row, col);
            var cleared = new HashSet<int>();
            int activationColor = color;
            switch (kind)
            {
                case PieceKind.RowRocket:
                    for (int c = 0; c < Match3Board.Size; c++) cleared.Add(Match3Board.Index(row, c));
                    break;
                case PieceKind.ColRocket:
                    for (int r = 0; r < Match3Board.Size; r++) cleared.Add(Match3Board.Index(r, col));
                    break;
                case PieceKind.Bomb:
                    for (int dr = -2; dr <= 2; dr++)
                    for (int dc = -2; dc <= 2; dc++)
                    {
                        if (Match3Board.IsBombRangeOffset(dr, dc) && Match3Board.InBounds(row + dr, col + dc))
                        {
                            cleared.Add(Match3Board.Index(row + dr, col + dc));
                        }
                    }
                    break;
                case PieceKind.Rainbow:
                    cleared.Add(origin);
                    for (int r = 0; r < Match3Board.Size; r++)
                    for (int c = 0; c < Match3Board.Size; c++)
                    {
                        if (r == row && c == col) continue;
                        if (!snapshot[r, c].IsEmpty && snapshot[r, c].color == activationColor)
                        {
                            cleared.Add(Match3Board.Index(r, c));
                        }
                    }
                    break;
            }

            var step = new ResolveStep
            {
                chain = 0,
                beforeClear = snapshot
            };
            step.cleared.AddRange(cleared);
            step.cleared.Sort();
            step.activations.Add(new SpecialActivation
            {
                index = origin,
                kind = kind,
                color = activationColor
            });
            return step;
        }

        private bool TryFindFiveMatchMove(out int from, out int to)
        {
            Match3Board probe = new Match3Board(1);
            HashSet<int> blocked = GetBlockedCells();
            for (int r = 0; r < Match3Board.Size; r++)
            {
                for (int c = 0; c < Match3Board.Size; c++)
                {
                    int a = Match3Board.Index(r, c);
                    if (c + 1 < Match3Board.Size)
                    {
                        int b = Match3Board.Index(r, c + 1);
                        probe.CopyFrom(board);
                        ResolveOutcome outcome = probe.ResolveAfterSwap(a, b, blocked);
                        if (outcome != null && outcome.steps.Count > 0 &&
                            outcome.steps[0].specials.Exists(s => s.kind == PieceKind.Rainbow))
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
                        ResolveOutcome outcome = probe.ResolveAfterSwap(a, b, blocked);
                        if (outcome != null && outcome.steps.Count > 0 &&
                            outcome.steps[0].specials.Exists(s => s.kind == PieceKind.Rainbow))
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

        private bool FindRainbowSwap(out int rainbowIndex, out int neighborIndex)
        {
            int[] dr = { -1, 1, 0, 0 };
            int[] dc = { 0, 0, -1, 1 };
            for (int i = 0; i < Match3Board.Size * Match3Board.Size; i++)
            {
                if (board.Get(i).kind != PieceKind.Rainbow) continue;
                int r = Match3Board.Row(i);
                int c = Match3Board.Col(i);
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + dr[d];
                    int nc = c + dc[d];
                    if (!Match3Board.InBounds(nr, nc)) continue;
                    int neighbor = Match3Board.Index(nr, nc);
                    if (IsHazardBlocked(i) || IsHazardBlocked(neighbor)) continue;
                    rainbowIndex = i;
                    neighborIndex = neighbor;
                    return true;
                }
            }
            rainbowIndex = -1;
            neighborIndex = -1;
            return false;
        }

        private bool TryFindValidMove(out int from, out int to)
        {
            Match3Board probe = new Match3Board(1);
            probe.CopyFrom(board);
            HashSet<int> blocked = GetBlockedCells();
            for (int r = 0; r < Match3Board.Size; r++)
            {
                for (int c = 0; c < Match3Board.Size; c++)
                {
                    int a = Match3Board.Index(r, c);
                    if (c + 1 < Match3Board.Size)
                    {
                        int b = Match3Board.Index(r, c + 1);
                        probe.CopyFrom(board);
                        if (probe.ResolveAfterSwap(a, b, blocked) != null)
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
                        if (probe.ResolveAfterSwap(a, b, blocked) != null)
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

        private IEnumerator CaptureRoutine(string filename, float settleSeconds = 0.35f)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(captureDirectory, filename);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(settleSeconds);
        }

        private IEnumerator WaitForBoardIdle(float timeoutSeconds)
        {
            float elapsed = 0f;
            while (inputLocked && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }

    internal static class PieceVisualExtensions
    {
        public static bool IsFogSafeEmpty(this Piece piece)
        {
            return piece.IsEmpty;
        }
    }
}
