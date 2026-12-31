// Copyright (c) 2026 omotimo. Source-Available Portfolio License (see LICENSE).
using System;
using Prismalia.Combat;
using Prismalia.Core.Numerics;
using Prismalia.Core.Simulation;
using Prismalia.Outpost;
using Prismalia.Rendering;
using Prismalia.Rendering.Audio;
using Prismalia.Traversal;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Prismalia.UI
{
    public enum PrismaliaShellState
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        VictoryMilestone = 3
    }

    /// <summary>
    /// Unified Game Shell (Title / Playing / Paused / VictoryMilestone) + ScreenSpaceCamera HUD.
    /// Uses palette-disciplined colors (zero default gray/white panels) and zero-GC char[]
    /// SetCharArray updates for pooled floating damage popups.
    /// </summary>
    public sealed class PrismaliaShellAndHud : MonoBehaviour
    {
        private struct FloatingDamagePopup
        {
            public RectTransform Rect;
            public TextMeshProUGUI Label;
            public Vector3 WorldAnchor;
            public float Elapsed;
            public float Duration;
            public bool Active;
            public char[] CharBuffer;
        }

        private const int MaxDamagePopups = 24;

        [SerializeField] private Camera targetCamera;
        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private ModularOutpostManager outpostManager;
        [SerializeField] private PrismCombatDirector combatDirector;
        [SerializeField] private PrismaliaAudioDirector audioDirector;

        private Canvas _canvas;
        private GameObject _titlePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private Image _flashOverlay;

        private TextMeshProUGUI _titlePromptText;
        private TextMeshProUGUI _goalAndTierText;
        private TextMeshProUGUI _economyStatsText;
        private TextMeshProUGUI _beastTitleText;
        private TextMeshProUGUI _hotbarStatusText;
        private TextMeshProUGUI _milestoneBannerText;
        private RectTransform _milestoneBannerRect;
        private RectTransform _beastHpFillRect;
        private RectTransform _staminaFillRect;

        private readonly FloatingDamagePopup[] _damagePopups = new FloatingDamagePopup[MaxDamagePopups];
        private TMP_FontAsset _runtimeFont;
        private float _displayedBeastHp = 1.0f;
        private float _displayedStamina = 1.0f;
        private float _hudRefreshTimer;
        private float _milestoneTimer;
        private float _flashTimer;
        private EscalationTier _lastRecordedTier = EscalationTier.Awakening;
        private string _cachedRegionName = "Confluence Valley";
        private int _cachedChunkCount;
        private string _cachedMoodName = "MorningGold";

        public PrismaliaShellState ShellState { get; private set; } = PrismaliaShellState.Title;

        public void Initialize(
            Camera cam,
            AerialTravelerController playerTraveler,
            ModularOutpostManager outpost,
            PrismCombatDirector combat,
            PrismaliaAudioDirector audioDir,
            bool startInPlayingState = false)
        {
            targetCamera = cam != null ? cam : Camera.main;
            traveler = playerTraveler;
            outpostManager = outpost;
            combatDirector = combat;
            audioDirector = audioDir;

            BuildCanvasHierarchy();

            if (combatDirector != null)
            {
                combatDirector.DamageDealt -= HandleDamageDealt;
                combatDirector.MilestoneBannerTriggered -= TriggerMilestoneBanner;
                combatDirector.DamageDealt += HandleDamageDealt;
                combatDirector.MilestoneBannerTriggered += TriggerMilestoneBanner;
            }

            SetShellState(startInPlayingState ? PrismaliaShellState.Playing : PrismaliaShellState.Title);
            RefreshHudTelemetry();
        }

        public void StartGameFromTitle()
        {
            if (ShellState != PrismaliaShellState.Title) return;
            if (audioDirector != null) audioDirector.PlayMilestoneSting();
            SetShellState(PrismaliaShellState.Playing);
            TriggerMilestoneBanner("CONFLUENCE AWAKENED — SOAR & PURIFY THE LEVIATHAN");
        }

        public void TogglePause()
        {
            if (ShellState == PrismaliaShellState.Playing || ShellState == PrismaliaShellState.VictoryMilestone)
            {
                if (audioDirector != null) audioDirector.PlayUiClick();
                SetShellState(PrismaliaShellState.Paused);
            }
            else if (ShellState == PrismaliaShellState.Paused)
            {
                if (audioDirector != null) audioDirector.PlayUiClick();
                SetShellState(PrismaliaShellState.Playing);
            }
        }

        public void RestartCleanRun()
        {
            Time.timeScale = 1.0f;
            Scene active = SceneManager.GetActiveScene();
            if (!string.IsNullOrEmpty(active.path))
            {
                SceneManager.LoadScene(active.name);
            }
        }

        private void SetShellState(PrismaliaShellState next)
        {
            ShellState = next;
            Time.timeScale = next == PrismaliaShellState.Paused ? 0.0f : 1.0f;

            if (_titlePanel != null) _titlePanel.SetActive(next == PrismaliaShellState.Title);
            if (_hudPanel != null) _hudPanel.SetActive(next == PrismaliaShellState.Playing || next == PrismaliaShellState.VictoryMilestone);
            if (_pausePanel != null) _pausePanel.SetActive(next == PrismaliaShellState.Paused);

            if (traveler != null)
            {
                traveler.enabled = (next == PrismaliaShellState.Playing || next == PrismaliaShellState.VictoryMilestone);
            }
        }

        private void Update()
        {
            float unscaledDt = Time.unscaledDeltaTime;
            Keyboard kb = Keyboard.current;

            if (ShellState == PrismaliaShellState.Title)
            {
                if (_titlePromptText != null)
                {
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.8f);
                    Color c = PrismaliaPalette.AlabasterIvory;
                    c.a = pulse;
                    _titlePromptText.color = c;
                }

                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    StartGameFromTitle();
                }
                return;
            }

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                TogglePause();
                return;
            }

            if (ShellState == PrismaliaShellState.Paused)
            {
                if (kb != null && kb.rKey.wasPressedThisFrame)
                {
                    RestartCleanRun();
                }
                return;
            }

            // Frontier & Incremental Upgrade Hotkeys (1..5)
            if (kb != null && outpostManager != null && outpostManager.Economy != null)
            {
                Vector3 buildRef = traveler != null ? traveler.transform.position : Vector3.zero;
                if (kb.digit1Key.wasPressedThisFrame && outpostManager.Economy.TryUpgradeWeapon())
                {
                    OnActionSucceeded("BLADE RESONANCE UPGRADED");
                }
                else if (kb.digit2Key.wasPressedThisFrame && outpostManager.TryConstructNearPosition(OutpostStructureKind.AetherForge, buildRef, out _))
                {
                    OnActionSucceeded("CONSTRUCTED: MODULAR AETHER FORGE");
                }
                else if (kb.digit3Key.wasPressedThisFrame && outpostManager.TryConstructNearPosition(OutpostStructureKind.UpdraftSpire, buildRef, out _))
                {
                    OnActionSucceeded("CONSTRUCTED: CELESTIAL UPDRAFT SPIRE");
                }
                else if (kb.digit4Key.wasPressedThisFrame && outpostManager.TryConstructNearPosition(OutpostStructureKind.ResonanceAltar, buildRef, out _))
                {
                    OnActionSucceeded("CONSTRUCTED: TRI-REALM RESONANCE ALTAR");
                }
                else if (kb.digit5Key.wasPressedThisFrame && outpostManager.TryConstructNearPosition(OutpostStructureKind.DefenseTurret, buildRef, out _))
                {
                    OnActionSucceeded("CONSTRUCTED: PRISM DEFENSE TURRET");
                }
            }

            // Phase 2 Atmosphere & Persistence Hotkeys ([T] Mood, [F5] Save, [F9] Load)
            if (kb != null)
            {
                if (kb.tKey.wasPressedThisFrame)
                {
                    SendMessage("CycleAtmosphereMood", SendMessageOptions.DontRequireReceiver);
                    BroadcastMoodAction(isCycleMood: true, isSave: false, isLoad: false);
                }
                else if (kb.f5Key.wasPressedThisFrame)
                {
                    BroadcastMoodAction(isCycleMood: false, isSave: true, isLoad: false);
                }
                else if (kb.f9Key.wasPressedThisFrame)
                {
                    BroadcastMoodAction(isCycleMood: false, isSave: false, isLoad: true);
                }
            }

            UpdateAnimatedBarsAndMilestones(unscaledDt);
            UpdateDamagePopups(unscaledDt);

            _hudRefreshTimer -= unscaledDt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.10f;
                RefreshHudTelemetry();
            }
        }

        private void OnActionSucceeded(string message)
        {
            if (audioDirector != null) audioDirector.PlayUiClick();
            CheckTierBreakthrough();
            RefreshHudTelemetry();
            TriggerMilestoneBanner(message);
        }

        private void CheckTierBreakthrough()
        {
            if (outpostManager == null || outpostManager.Economy == null) return;
            EscalationTier current = outpostManager.Economy.CurrentTier;
            if (current > _lastRecordedTier)
            {
                _lastRecordedTier = current;
                if (audioDirector != null) audioDirector.PlayMilestoneSting();
                _flashTimer = 0.22f;
                TriggerMilestoneBanner($"TIER {(int)current} BREAKTHROUGH: {current.ToString().ToUpperInvariant()} UNLOCKED!");
            }
        }

        public void TriggerMilestoneBanner(string bannerText)
        {
            if (_milestoneBannerText == null || _milestoneBannerRect == null) return;
            _milestoneBannerText.text = bannerText;
            _milestoneBannerRect.gameObject.SetActive(true);
            _milestoneTimer = 1.85f;
            _flashTimer = Mathf.Max(_flashTimer, 0.12f);

            if (combatDirector != null && combatDirector.TotalBeastsSlain > 0 && ShellState == PrismaliaShellState.Playing)
            {
                ShellState = PrismaliaShellState.VictoryMilestone;
            }
        }

        private void UpdateAnimatedBarsAndMilestones(float unscaledDt)
        {
            // Smooth OutCubic bar tweening (never snap!)
            float targetHp = (combatDirector != null && combatDirector.ActiveBeast != null)
                ? combatDirector.ActiveBeast.GetNormalizedHp()
                : 1.0f;
            _displayedBeastHp = Mathf.Lerp(_displayedBeastHp, targetHp, 1.0f - Mathf.Exp(-10.0f * unscaledDt));
            if (_beastHpFillRect != null)
            {
                _beastHpFillRect.anchorMax = new Vector2(Mathf.Clamp01(_displayedBeastHp), 1.0f);
            }

            float targetStamina = traveler != null ? (traveler.CurrentStamina / Mathf.Max(1f, traveler.MaxStamina)) : 1.0f;
            _displayedStamina = Mathf.Lerp(_displayedStamina, targetStamina, 1.0f - Mathf.Exp(-12.0f * unscaledDt));
            if (_staminaFillRect != null)
            {
                _staminaFillRect.anchorMax = new Vector2(Mathf.Clamp01(_displayedStamina), 1.0f);
            }

            if (_flashOverlay != null)
            {
                if (_flashTimer > 0f)
                {
                    _flashTimer = Mathf.Max(0f, _flashTimer - unscaledDt);
                    Color fc = PrismaliaPalette.PrismCyan;
                    fc.a = (_flashTimer / 0.22f) * 0.32f;
                    _flashOverlay.color = fc;
                    _flashOverlay.gameObject.SetActive(true);
                }
                else if (_flashOverlay.gameObject.activeSelf)
                {
                    _flashOverlay.gameObject.SetActive(false);
                }
            }

            if (_milestoneBannerRect != null && _milestoneBannerRect.gameObject.activeSelf)
            {
                _milestoneTimer -= unscaledDt;
                if (_milestoneTimer <= 0f)
                {
                    _milestoneBannerRect.gameObject.SetActive(false);
                }
                else
                {
                    // Classic OutBack overshoot on entry
                    float elapsed = 1.85f - _milestoneTimer;
                    float scale = elapsed < 0.28f
                        ? EaseOutBack(Mathf.Clamp01(elapsed / 0.28f))
                        : (_milestoneTimer < 0.22f ? Mathf.Clamp01(_milestoneTimer / 0.22f) : 1.0f);
                    _milestoneBannerRect.localScale = new Vector3(scale, scale, 1.0f);
                }
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1.0f;
            float tm1 = t - 1.0f;
            return 1.0f + c3 * tm1 * tm1 * tm1 + c1 * tm1 * tm1;
        }

        private void RefreshHudTelemetry()
        {
            if (outpostManager == null || outpostManager.Economy == null) return;
            FrontierEconomySimulation eco = outpostManager.Economy;
            CheckTierBreakthrough();

            int slain = combatDirector != null ? combatDirector.TotalBeastsSlain : 0;
            int broken = combatDirector != null ? combatDirector.TotalWeakPointsShattered : 0;
            string stateTag = traveler != null ? traveler.State.ToString().ToUpperInvariant() : "READY";

            if (_goalAndTierText != null)
            {
                _goalAndTierText.text =
                    $"REGION: {_cachedRegionName} (Chunks:{_cachedChunkCount})  |  {_cachedMoodName}\n" +
                    $"TIER {(int)eco.CurrentTier}: {eco.CurrentTier.ToString().ToUpperInvariant()}  |  CORES: {broken}  |  {stateTag}";
            }

            if (_economyStatsText != null)
            {
                _economyStatsText.text =
                    $"AETHER: {eco.AetherCrystals.ToCompactString()}  (+{eco.GetAetherPerSecond().ToCompactString()}/s)   |   " +
                    $"PRISM CORES: {eco.PrismCores.ToCompactString()}   |   BLADE LV.{eco.WeaponLevel}";
            }

            if (_beastTitleText != null && combatDirector != null && combatDirector.ActiveBeast != null)
            {
                ColossalPrismBeast b = combatDirector.ActiveBeast;
                string staggerNote = b.IsStaggered ? " [STAGGERED — 1.65x DMG!]" : "";
                _beastTitleText.text =
                    $"COLOSSAL BOSS: Viridian Prism Leviathan  [Rank {b.AscensionRank}]{staggerNote}   " +
                    $"{b.CurrentHp.ToCompactString()} / {b.MaxHp.ToCompactString()}";
            }

            if (_hotbarStatusText != null)
            {
                _hotbarStatusText.text =
                    $"[1] Blade ({eco.GetNextWeaponUpgradeCost().ToCompactString()})  " +
                    $"[2] Forge x{eco.AetherForgeCount} ({eco.GetNextStructureCost(eco.AetherForgeCount, 30).ToCompactString()})  " +
                    $"[3] Spire x{eco.UpdraftSpireCount} ({eco.GetNextStructureCost(eco.UpdraftSpireCount, 45).ToCompactString()})  " +
                    $"[4] Altar x{eco.ResonanceAltarCount} ({eco.GetNextStructureCost(eco.ResonanceAltarCount, 80).ToCompactString()})  " +
                    $"[5] Turret x{eco.DefenseTurretCount} ({eco.GetNextStructureCost(eco.DefenseTurretCount, 110).ToCompactString()})  " +
                    "[T] Time  [F5] Save  [F9] Load";
            }
        }

        public void SetWorldTelemetry(string regionName, int loadedChunkCount, string moodName)
        {
            _cachedRegionName = regionName;
            _cachedChunkCount = loadedChunkCount;
            _cachedMoodName = moodName;
        }

        public event Action CycleMoodRequested;
        public event Action QuickSaveRequested;
        public event Action QuickLoadRequested;

        private void BroadcastMoodAction(bool isCycleMood, bool isSave, bool isLoad)
        {
            if (isCycleMood) CycleMoodRequested?.Invoke();
            if (isSave) QuickSaveRequested?.Invoke();
            if (isLoad) QuickLoadRequested?.Invoke();
        }

        private void HandleDamageDealt(DamageFeedbackEvent ev)
        {
            if (audioDirector != null)
            {
                audioDirector.PlayStrikeBlip();
            }

            if (_canvas == null) return;

            for (int i = 0; i < MaxDamagePopups; i++)
            {
                if (_damagePopups[i].Active) continue;

                ref FloatingDamagePopup popup = ref _damagePopups[i];
                popup.WorldAnchor = ev.WorldPosition + new Vector3(
                    UnityEngine.Random.Range(-0.85f, 0.85f),
                    UnityEngine.Random.Range(0.2f, 1.1f),
                    UnityEngine.Random.Range(-0.85f, 0.85f));
                popup.Elapsed = 0f;
                popup.Duration = ev.IsCriticalShatter ? 0.95f : 0.68f;
                popup.Active = true;

                // Zero-GC Span<char> format directly into pre-allocated char[] for TMP SetCharArray!
                if (ev.Amount.TryFormatCompact(popup.CharBuffer.AsSpan(), out int len))
                {
                    if (ev.IsCriticalShatter && len + 1 < popup.CharBuffer.Length)
                    {
                        popup.CharBuffer[len] = '!';
                        len++;
                    }
                    popup.Label.SetCharArray(popup.CharBuffer, 0, len);
                }

                popup.Label.color = ev.IsCriticalShatter ? PrismaliaPalette.AuroraRose :
                                    ev.Tier == EscalationTier.Transcendence ? PrismaliaPalette.PrismCyan :
                                    ev.Tier == EscalationTier.Resonance ? PrismaliaPalette.CelestialBrass :
                                    PrismaliaPalette.AlabasterIvory;
                popup.Label.fontSize = ev.IsCriticalShatter ? 34f : (ev.Tier == EscalationTier.Transcendence ? 28f : 22f);
                popup.Rect.gameObject.SetActive(true);
                PositionPopupOnCanvas(ref popup);
                return;
            }
        }

        private void UpdateDamagePopups(float unscaledDt)
        {
            for (int i = 0; i < MaxDamagePopups; i++)
            {
                if (!_damagePopups[i].Active) continue;
                ref FloatingDamagePopup popup = ref _damagePopups[i];

                popup.Elapsed += unscaledDt;
                if (popup.Elapsed >= popup.Duration)
                {
                    popup.Active = false;
                    popup.Rect.gameObject.SetActive(false);
                    continue;
                }

                popup.WorldAnchor += Vector3.up * (1.85f * unscaledDt);
                PositionPopupOnCanvas(ref popup);

                float alpha = 1.0f - Mathf.Pow(popup.Elapsed / popup.Duration, 2.0f);
                Color c = popup.Label.color;
                c.a = alpha;
                popup.Label.color = c;
            }
        }

        private void PositionPopupOnCanvas(ref FloatingDamagePopup popup)
        {
            Camera cam = targetCamera != null ? targetCamera : Camera.main;
            if (cam == null) return;

            Vector3 vp = cam.WorldToViewportPoint(popup.WorldAnchor);
            if (vp.z <= 0f)
            {
                popup.Rect.anchoredPosition = new Vector2(-9999f, -9999f);
                return;
            }

            RectTransform canvasRect = (RectTransform)_canvas.transform;
            Vector2 size = canvasRect.sizeDelta;
            popup.Rect.anchoredPosition = new Vector2((vp.x - 0.5f) * size.x, (vp.y - 0.5f) * size.y);
        }

        private void BuildCanvasHierarchy()
        {
            if (_canvas != null) return;

            EnsureFontAsset();

            var canvasObj = new GameObject("PrismaliaScreenCameraCanvas");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();

            // ScreenSpaceCamera guarantees HUD renders in every game_view capture path (visual-scorecard.md)
            if (targetCamera != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = targetCamera;
                _canvas.planeDistance = 0.65f;
            }
            else
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            Color panelIndigo = new Color(
                PrismaliaPalette.TwilightIndigo.r,
                PrismaliaPalette.TwilightIndigo.g,
                PrismaliaPalette.TwilightIndigo.b,
                0.82f);

            // Fullscreen Milestone Flash Overlay (palette-tinted, never white)
            _flashOverlay = CreatePanel("MilestoneFlash", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.PrismCyan.r, PrismaliaPalette.PrismCyan.g, PrismaliaPalette.PrismCyan.b, 0f));
            _flashOverlay.raycastTarget = false;
            _flashOverlay.gameObject.SetActive(false);

            // 1. TITLE PANEL (Live scene backdrop, zero default gray)
            _titlePanel = CreatePanel("TitleScreen", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.28f)).gameObject;

            Image titleBannerBack = CreatePanel("TitleEmblemPlate", _titlePanel.transform,
                new Vector2(0.22f, 0.48f), new Vector2(0.78f, 0.74f), Vector2.zero, Vector2.zero, panelIndigo);
            CreatePanel("TitleGoldAccentLine", titleBannerBack.transform,
                new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.09f), Vector2.zero, Vector2.zero, PrismaliaPalette.CelestialBrass);

            CreateLabel("TitleLogo", titleBannerBack.transform, "PRISMALIA", 64f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0f, 0.34f), new Vector2(1f, 0.94f));
            CreateLabel("TitleSubtitle", titleBannerBack.transform, "翠晶の交界録  —  CONFLUENCE OF THREE REALMS", 22f, PrismaliaPalette.AlabasterIvory,
                TextAlignmentOptions.Center, new Vector2(0f, 0.12f), new Vector2(1f, 0.38f));

            Image promptPlate = CreatePanel("TitlePromptPlate", _titlePanel.transform,
                new Vector2(0.32f, 0.20f), new Vector2(0.68f, 0.28f), Vector2.zero, Vector2.zero, panelIndigo);
            _titlePromptText = CreateLabel("TitlePrompt", promptPlate.transform, "PRESS SPACE OR ENTER TO SOAR", 22f,
                PrismaliaPalette.AlabasterIvory, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);

            // 2. GAMEPLAY HUD PANEL
            _hudPanel = new GameObject("GameplayHud", typeof(RectTransform));
            _hudPanel.transform.SetParent(canvasObj.transform, false);
            StretchFull((RectTransform)_hudPanel.transform);

            // Top-Center Colossal Boss Bar (cleanly separated from Top-Left Goal Card)
            Image bossFrame = CreatePanel("BossHpFrame", _hudPanel.transform,
                new Vector2(0.32f, 0.905f), new Vector2(0.84f, 0.978f), Vector2.zero, Vector2.zero, panelIndigo);
            Image bossTrack = CreatePanel("BossHpTrack", bossFrame.transform,
                new Vector2(0.03f, 0.14f), new Vector2(0.97f, 0.38f), Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.17f, 0.30f, 0.95f));
            Image bossFill = CreatePanel("BossHpFill", bossTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, PrismaliaPalette.ToriiCinnabar);
            _beastHpFillRect = bossFill.rectTransform;
            _beastTitleText = CreateLabel("BossTitle", bossFrame.transform,
                "COLOSSAL BOSS: Viridian Prism Leviathan [Rank 1]", 19f, PrismaliaPalette.AlabasterIvory,
                TextAlignmentOptions.Center, new Vector2(0.03f, 0.42f), new Vector2(0.97f, 0.94f));

            // Top-Left Goal, Escalation Tier & Stamina Card (zero overlap with center banners)
            Image statusCard = CreatePanel("GoalAndEconomyCard", _hudPanel.transform,
                new Vector2(0.015f, 0.825f), new Vector2(0.305f, 0.978f), Vector2.zero, Vector2.zero, panelIndigo);
            _goalAndTierText = CreateLabel("GoalTierLabel", statusCard.transform, "", 17f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.TopLeft, new Vector2(0.04f, 0.46f), new Vector2(0.96f, 0.93f));
            _economyStatsText = CreateLabel("EconomyStatsLabel", statusCard.transform, "", 16f, PrismaliaPalette.CelestialBrass,
                TextAlignmentOptions.BottomLeft, new Vector2(0.04f, 0.18f), new Vector2(0.96f, 0.48f));

            Image stamTrack = CreatePanel("StaminaTrack", statusCard.transform,
                new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.14f), Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.17f, 0.30f, 0.95f));
            Image stamFill = CreatePanel("StaminaFill", stamTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, PrismaliaPalette.TranslucentJade);
            _staminaFillRect = stamFill.rectTransform;

            // Bottom-Center Modular Frontier Action Bar
            Image hotbarPlate = CreatePanel("FrontierActionHotbar", _hudPanel.transform,
                new Vector2(0.10f, 0.025f), new Vector2(0.90f, 0.095f), Vector2.zero, Vector2.zero, panelIndigo);
            CreatePanel("HotbarTopTrim", hotbarPlate.transform,
                new Vector2(0.01f, 0.92f), new Vector2(0.99f, 0.98f), Vector2.zero, Vector2.zero, PrismaliaPalette.TranslucentJade);
            _hotbarStatusText = CreateLabel("HotbarLabels", hotbarPlate.transform, "", 16.5f, PrismaliaPalette.AlabasterIvory,
                TextAlignmentOptions.Center, new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.88f));

            // Center-Top Milestone Banner (cleanly docked below Boss Bar, zero overlap)
            Image milestonePlate = CreatePanel("MilestoneBanner", _hudPanel.transform,
                new Vector2(0.32f, 0.825f), new Vector2(0.84f, 0.892f), Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.93f));
            CreatePanel("MilestoneAccent", milestonePlate.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.08f), Vector2.zero, Vector2.zero, PrismaliaPalette.AuroraRose);
            _milestoneBannerRect = milestonePlate.rectTransform;
            _milestoneBannerText = CreateLabel("MilestoneLabel", milestonePlate.transform, "", 23f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0.03f, 0.10f), new Vector2(0.97f, 0.92f));
            milestonePlate.gameObject.SetActive(false);

            // Pre-allocate Zero-GC Floating Damage Number Pool
            var popupLayer = new GameObject("DamagePopupPool", typeof(RectTransform));
            popupLayer.transform.SetParent(_hudPanel.transform, false);
            StretchFull((RectTransform)popupLayer.transform);

            for (int i = 0; i < MaxDamagePopups; i++)
            {
                var go = new GameObject($"DmgPopup_{i}", typeof(RectTransform));
                go.transform.SetParent(popupLayer.transform, false);
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(220f, 52f);

                var tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.font = _runtimeFont;
                tmp.fontSize = 26f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = PrismaliaPalette.AlabasterIvory;
                tmp.outlineWidth = 0.24f;
                tmp.outlineColor = PrismaliaPalette.TwilightIndigo;
                tmp.raycastTarget = false;
                go.SetActive(false);

                _damagePopups[i].Rect = rt;
                _damagePopups[i].Label = tmp;
                _damagePopups[i].CharBuffer = new char[24];
                _damagePopups[i].Active = false;
            }

            // 3. PAUSE PANEL
            _pausePanel = CreatePanel("PauseOverlay", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.84f)).gameObject;
            CreateLabel("PauseHeader", _pausePanel.transform,
                "PAUSED  —  [ESC] RESUME   |   [R] RESTART CLEAN RUN", 32f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0.15f, 0.45f), new Vector2(0.85f, 0.60f));
        }

        private void EnsureFontAsset()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null)
            {
                _runtimeFont = TMP_Settings.defaultFontAsset;
            }

            if (_runtimeFont == null)
            {
                Font osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (osFont != null)
                {
                    _runtimeFont = TMP_FontAsset.CreateFontAsset(osFont);
                }
            }
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Image CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color paletteColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.AddComponent<Image>();
            img.color = paletteColor;
            return img;
        }

        private TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            string initialText,
            float fontSize,
            Color paletteColor,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_runtimeFont != null) tmp.font = _runtimeFont;
            tmp.text = initialText;
            tmp.fontSize = fontSize;
            tmp.color = paletteColor;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
