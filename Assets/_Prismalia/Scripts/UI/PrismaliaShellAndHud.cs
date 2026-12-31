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
    /// Commercial-grade luminous fantasy Game Shell & HUD.
    /// Uses procedurally generated 9-sliced frosted-glass sprites, zero pure-white defaults,
    /// live directional compass with Leviathan bearing pip, delayed boss damage-drain bar,
    /// 5 interactive frosted-glass action cards, dynamic prism reticle, toggleable controls card,
    /// and interactive Pause Menu with live mouse sensitivity slider.
    /// Zero per-frame GC allocations for floating damage popups via char[] SetCharArray.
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

        private struct ActionCardRefs
        {
            public RectTransform Root;
            public Image Background;
            public Image AccentBar;
            public TextMeshProUGUI CountLabel;
            public TextMeshProUGUI CostLabel;
            public float PopTimer;
        }

        private const int MaxDamagePopups = 24;
        private const int ActionCardCount = 5;

        [SerializeField] private Camera targetCamera;
        [SerializeField] private AerialTravelerController traveler;
        [SerializeField] private ThirdPersonOrbitCamera orbitCamera;
        [SerializeField] private ModularOutpostManager outpostManager;
        [SerializeField] private PrismCombatDirector combatDirector;
        [SerializeField] private PrismaliaAudioDirector audioDirector;

        private Canvas _canvas;
        private GameObject _titlePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private GameObject _controlsCard;
        private Image _flashOverlay;

        private Sprite _glassCardSprite;
        private Sprite _keycapSprite;
        private Sprite _barFillSprite;
        private Sprite _diamondReticleSprite;

        private RectTransform _titlePromptRect;
        private TextMeshProUGUI _titlePromptText;
        private TextMeshProUGUI _compassText;
        private TextMeshProUGUI _beastTitleText;
        private TextMeshProUGUI _tierBadgeText;
        private TextMeshProUGUI _aetherValueText;
        private TextMeshProUGUI _coreBladeText;
        private TextMeshProUGUI _flightStateText;
        private TextMeshProUGUI _milestoneBannerText;
        private TextMeshProUGUI _sensitivityValueText;

        private RectTransform _milestoneBannerRect;
        private RectTransform _beastHpFillRect;
        private RectTransform _beastHpTrailRect;
        private RectTransform _staminaFillRect;
        private RectTransform _reticleRect;
        private Slider _sensitivitySlider;

        private readonly ActionCardRefs[] _actionCards = new ActionCardRefs[ActionCardCount];
        private readonly FloatingDamagePopup[] _damagePopups = new FloatingDamagePopup[MaxDamagePopups];

        private TMP_FontAsset _runtimeFont;
        private float _displayedBeastHp = 1.0f;
        private float _trailBeastHp = 1.0f;
        private float _displayedStamina = 1.0f;
        private float _hudRefreshTimer;
        private float _milestoneTimer;
        private float _flashTimer;
        private bool _controlsVisible = true;
        private EscalationTier _lastRecordedTier = EscalationTier.Awakening;
        private string _cachedRegionName = "Confluence Valley";
        private int _cachedChunkCount;
        private string _cachedMoodName = "MorningGold";

        public PrismaliaShellState ShellState { get; private set; } = PrismaliaShellState.Title;

        public event Action CycleMoodRequested;
        public event Action QuickSaveRequested;
        public event Action QuickLoadRequested;

        public void BindOrbitCamera(ThirdPersonOrbitCamera cam)
        {
            orbitCamera = cam;
            if (_sensitivitySlider != null && orbitCamera != null)
            {
                _sensitivitySlider.SetValueWithoutNotify(orbitCamera.MouseSensitivity);
                UpdateSensitivityLabel(orbitCamera.MouseSensitivity);
            }
            if (orbitCamera != null)
            {
                orbitCamera.SetGameplayInputActive(ShellState == PrismaliaShellState.Playing || ShellState == PrismaliaShellState.VictoryMilestone);
            }
        }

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
            if (orbitCamera == null && targetCamera != null)
            {
                orbitCamera = targetCamera.GetComponent<ThirdPersonOrbitCamera>();
            }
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

        public void QuitGame()
        {
            Time.timeScale = 1.0f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void SetWorldTelemetry(string regionName, int loadedChunkCount, string moodName)
        {
            _cachedRegionName = regionName;
            _cachedChunkCount = loadedChunkCount;
            _cachedMoodName = moodName;
        }

        private void SetShellState(PrismaliaShellState next)
        {
            ShellState = next;
            Time.timeScale = next == PrismaliaShellState.Paused ? 0.0f : 1.0f;

            if (_titlePanel != null) _titlePanel.SetActive(next == PrismaliaShellState.Title);
            if (_hudPanel != null) _hudPanel.SetActive(next == PrismaliaShellState.Playing || next == PrismaliaShellState.VictoryMilestone);
            if (_pausePanel != null) _pausePanel.SetActive(next == PrismaliaShellState.Paused);

            bool playing = (next == PrismaliaShellState.Playing || next == PrismaliaShellState.VictoryMilestone);
            if (traveler != null) traveler.enabled = playing;
            if (orbitCamera != null) orbitCamera.SetGameplayInputActive(playing);
        }

        private void Update()
        {
            float unscaledDt = Time.unscaledDeltaTime;
            Keyboard kb = Keyboard.current;

            if (ShellState == PrismaliaShellState.Title)
            {
                if (_titlePromptRect != null)
                {
                    float pulse = 1.0f + 0.025f * Mathf.Sin(Time.unscaledTime * 2.8f);
                    _titlePromptRect.localScale = new Vector3(pulse, pulse, 1.0f);
                }
                if (_titlePromptText != null)
                {
                    float alpha = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 3.2f);
                    Color c = PrismaliaPalette.AlabasterIvory;
                    c.a = alpha;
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
                if (kb != null && kb.rKey.wasPressedThisFrame) RestartCleanRun();
                else if (kb != null && kb.qKey.wasPressedThisFrame) QuitGame();
                return;
            }

            // Toggle Controls Cheat-Sheet [H]
            if (kb != null && kb.hKey.wasPressedThisFrame && _controlsCard != null)
            {
                _controlsVisible = !_controlsVisible;
                _controlsCard.SetActive(_controlsVisible);
                if (audioDirector != null) audioDirector.PlayUiClick();
            }

            // Frontier & Incremental Upgrade Hotkeys (1..5)
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) TryTriggerActionCard(0);
                else if (kb.digit2Key.wasPressedThisFrame) TryTriggerActionCard(1);
                else if (kb.digit3Key.wasPressedThisFrame) TryTriggerActionCard(2);
                else if (kb.digit4Key.wasPressedThisFrame) TryTriggerActionCard(3);
                else if (kb.digit5Key.wasPressedThisFrame) TryTriggerActionCard(4);

                if (kb.tKey.wasPressedThisFrame) CycleMoodRequested?.Invoke();
                else if (kb.f5Key.wasPressedThisFrame) QuickSaveRequested?.Invoke();
                else if (kb.f9Key.wasPressedThisFrame) QuickLoadRequested?.Invoke();
            }

            UpdateAnimatedBarsAndMilestones(unscaledDt);
            UpdateActionCardAnimations(unscaledDt);
            UpdateDamagePopups(unscaledDt);

            _hudRefreshTimer -= unscaledDt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.08f;
                RefreshHudTelemetry();
            }
        }

        private void TryTriggerActionCard(int index)
        {
            if (outpostManager == null || outpostManager.Economy == null) return;
            Vector3 buildRef = traveler != null ? traveler.transform.position : Vector3.zero;
            bool ok = false;
            string banner = null;

            switch (index)
            {
                case 0:
                    ok = outpostManager.Economy.TryUpgradeWeapon();
                    banner = "BLADE RESONANCE UPGRADED";
                    break;
                case 1:
                    ok = outpostManager.TryConstructNearPosition(OutpostStructureKind.AetherForge, buildRef, out _);
                    banner = "CONSTRUCTED: MODULAR AETHER FORGE";
                    break;
                case 2:
                    ok = outpostManager.TryConstructNearPosition(OutpostStructureKind.UpdraftSpire, buildRef, out _);
                    banner = "CONSTRUCTED: CELESTIAL UPDRAFT SPIRE";
                    break;
                case 3:
                    ok = outpostManager.TryConstructNearPosition(OutpostStructureKind.ResonanceAltar, buildRef, out _);
                    banner = "CONSTRUCTED: TRI-REALM RESONANCE ALTAR";
                    break;
                case 4:
                    ok = outpostManager.TryConstructNearPosition(OutpostStructureKind.DefenseTurret, buildRef, out _);
                    banner = "CONSTRUCTED: PRISM DEFENSE TURRET";
                    break;
            }

            if (ok && banner != null)
            {
                if (index >= 0 && index < ActionCardCount)
                {
                    _actionCards[index].PopTimer = 0.22f;
                }
                OnActionSucceeded(banner);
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
            _milestoneTimer = 1.95f;
            _flashTimer = Mathf.Max(_flashTimer, 0.12f);

            if (combatDirector != null && combatDirector.TotalBeastsSlain > 0 && ShellState == PrismaliaShellState.Playing)
            {
                ShellState = PrismaliaShellState.VictoryMilestone;
            }
        }

        private void UpdateAnimatedBarsAndMilestones(float unscaledDt)
        {
            float targetHp = (combatDirector != null && combatDirector.ActiveBeast != null)
                ? combatDirector.ActiveBeast.GetNormalizedHp()
                : 1.0f;
            _displayedBeastHp = Mathf.Lerp(_displayedBeastHp, targetHp, 1.0f - Mathf.Exp(-11.0f * unscaledDt));

            // Delayed brass damage trail drains more slowly than primary bar
            if (_trailBeastHp < _displayedBeastHp)
            {
                _trailBeastHp = _displayedBeastHp;
            }
            else
            {
                _trailBeastHp = Mathf.Lerp(_trailBeastHp, _displayedBeastHp, 1.0f - Mathf.Exp(-2.6f * unscaledDt));
            }

            if (_beastHpFillRect != null)
            {
                _beastHpFillRect.anchorMax = new Vector2(Mathf.Clamp01(_displayedBeastHp), 1.0f);
            }
            if (_beastHpTrailRect != null)
            {
                _beastHpTrailRect.anchorMax = new Vector2(Mathf.Clamp01(_trailBeastHp), 1.0f);
            }

            float targetStamina = traveler != null ? (traveler.CurrentStamina / Mathf.Max(1f, traveler.MaxStamina)) : 1.0f;
            _displayedStamina = Mathf.Lerp(_displayedStamina, targetStamina, 1.0f - Mathf.Exp(-12.0f * unscaledDt));
            if (_staminaFillRect != null)
            {
                _staminaFillRect.anchorMax = new Vector2(Mathf.Clamp01(_displayedStamina), 1.0f);
            }

            // Dynamic Prism Reticle expands gently while gliding / diving
            if (_reticleRect != null)
            {
                bool airborneBoost = traveler != null &&
                    (traveler.State == LocomotionState.Gliding || traveler.State == LocomotionState.DiveBoosting);
                float targetScale = airborneBoost ? 1.35f : 1.0f;
                float s = Mathf.Lerp(_reticleRect.localScale.x, targetScale, 1.0f - Mathf.Exp(-9.0f * unscaledDt));
                _reticleRect.localScale = new Vector3(s, s, 1.0f);
            }

            if (_flashOverlay != null)
            {
                if (_flashTimer > 0f)
                {
                    _flashTimer = Mathf.Max(0f, _flashTimer - unscaledDt);
                    Color fc = PrismaliaPalette.PrismCyan;
                    fc.a = (_flashTimer / 0.22f) * 0.28f;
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
                    float elapsed = 1.95f - _milestoneTimer;
                    float scale = elapsed < 0.28f
                        ? EaseOutBack(Mathf.Clamp01(elapsed / 0.28f))
                        : (_milestoneTimer < 0.22f ? Mathf.Clamp01(_milestoneTimer / 0.22f) : 1.0f);
                    _milestoneBannerRect.localScale = new Vector3(scale, scale, 1.0f);
                }
            }
        }

        private void UpdateActionCardAnimations(float unscaledDt)
        {
            for (int i = 0; i < ActionCardCount; i++)
            {
                if (_actionCards[i].Root == null) continue;
                if (_actionCards[i].PopTimer > 0f)
                {
                    _actionCards[i].PopTimer = Mathf.Max(0f, _actionCards[i].PopTimer - unscaledDt);
                    float t = _actionCards[i].PopTimer / 0.22f;
                    float scale = 1.0f + 0.12f * Mathf.Sin(t * Mathf.PI);
                    _actionCards[i].Root.localScale = new Vector3(scale, scale, 1.0f);
                }
                else if (_actionCards[i].Root.localScale.x != 1.0f)
                {
                    _actionCards[i].Root.localScale = Vector3.one;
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

            // Compass Ribbon
            if (_compassText != null)
            {
                float yaw = orbitCamera != null ? orbitCamera.Yaw : (targetCamera != null ? targetCamera.transform.eulerAngles.y : 0f);
                float deg = Mathf.Repeat(yaw, 360f);
                string cardinal = deg < 22.5f || deg >= 337.5f ? "N" :
                                  deg < 67.5f ? "NE" :
                                  deg < 112.5f ? "E" :
                                  deg < 157.5f ? "SE" :
                                  deg < 202.5f ? "S" :
                                  deg < 247.5f ? "SW" :
                                  deg < 292.5f ? "W" : "NW";

                string bossPip = "";
                if (combatDirector != null && combatDirector.ActiveBeast != null && traveler != null)
                {
                    Vector3 toBoss = combatDirector.ActiveBeast.transform.position - traveler.transform.position;
                    toBoss.y = 0f;
                    if (toBoss.sqrMagnitude > 1f)
                    {
                        float bossYaw = Mathf.Atan2(toBoss.x, toBoss.z) * Mathf.Rad2Deg;
                        float deltaAngle = Mathf.DeltaAngle(yaw, bossYaw);
                        string arrow = Mathf.Abs(deltaAngle) < 18f ? "▲" : (deltaAngle > 0f ? "►" : "◄");
                        bossPip = $"  |  ◆ LEVIATHAN {arrow}";
                    }
                }
                _compassText.text = $"{cardinal} {Mathf.RoundToInt(deg):000}°  •  {_cachedRegionName}  •  {_cachedMoodName}{bossPip}";
            }

            // Economy Card
            int broken = combatDirector != null ? combatDirector.TotalWeakPointsShattered : 0;
            if (_tierBadgeText != null)
            {
                _tierBadgeText.text = $"TIER {(int)eco.CurrentTier}  •  {eco.CurrentTier.ToString().ToUpperInvariant()}";
            }
            if (_aetherValueText != null)
            {
                _aetherValueText.text = $"{eco.AetherCrystals.ToCompactString()}  (+{eco.GetAetherPerSecond().ToCompactString()}/s)";
            }
            if (_coreBladeText != null)
            {
                _coreBladeText.text = $"CORES: {eco.PrismCores.ToCompactString()}   •   BLADE LV.{eco.WeaponLevel}   •   SHATTERS: {broken}";
            }

            // Flight State Pill
            if (_flightStateText != null && traveler != null)
            {
                string stateTag = traveler.IsInUpdraft ? "UPDRAFT SOARING" : traveler.State.ToString().ToUpperInvariant();
                _flightStateText.text = $"STAMINA   •   {stateTag}";
            }

            // Boss Bar Title
            if (_beastTitleText != null && combatDirector != null && combatDirector.ActiveBeast != null)
            {
                ColossalPrismBeast b = combatDirector.ActiveBeast;
                string staggerNote = b.IsStaggered ? "  [STAGGERED ×1.65]" : "";
                _beastTitleText.text =
                    $"VIRIDIAN PRISM LEVIATHAN  [Rank {b.AscensionRank}]{staggerNote}   —   " +
                    $"{b.CurrentHp.ToCompactString()} / {b.MaxHp.ToCompactString()}";
            }

            // 5 Interactive Action Cards (live count, cost, affordability tint)
            UpdateActionCard(0, $"Lv.{eco.WeaponLevel}", eco.GetNextWeaponUpgradeCost(), eco.AetherCrystals, PrismaliaPalette.PrismCyan);
            UpdateActionCard(1, $"x{eco.AetherForgeCount}", eco.GetNextStructureCost(eco.AetherForgeCount, 30), eco.AetherCrystals, PrismaliaPalette.TranslucentJade);
            UpdateActionCard(2, $"x{eco.UpdraftSpireCount}", eco.GetNextStructureCost(eco.UpdraftSpireCount, 45), eco.AetherCrystals, PrismaliaPalette.CeladonMist);
            UpdateActionCard(3, $"x{eco.ResonanceAltarCount}", eco.GetNextStructureCost(eco.ResonanceAltarCount, 80), eco.AetherCrystals, PrismaliaPalette.AuroraRose);
            UpdateActionCard(4, $"x{eco.DefenseTurretCount}", eco.GetNextStructureCost(eco.DefenseTurretCount, 110), eco.AetherCrystals, PrismaliaPalette.ToriiCinnabar);
        }

        private void UpdateActionCard(int index, string countStr, BigDouble cost, BigDouble wallet, Color accentColor)
        {
            ref ActionCardRefs card = ref _actionCards[index];
            if (card.CountLabel == null) return;

            card.CountLabel.text = countStr;
            card.CostLabel.text = cost.ToCompactString();

            bool affordable = wallet.CompareTo(cost) >= 0;
            if (card.Background != null)
            {
                Color bg = PrismaliaPalette.TwilightIndigo;
                bg.a = affordable ? 0.88f : 0.46f;
                card.Background.color = bg;
            }
            if (card.AccentBar != null)
            {
                Color ac = accentColor;
                ac.a = affordable ? 1.0f : 0.35f;
                card.AccentBar.color = ac;
            }
            card.CostLabel.color = affordable ? PrismaliaPalette.CelestialBrass : new Color(0.68f, 0.72f, 0.82f, 0.70f);
        }

        private void HandleDamageDealt(DamageFeedbackEvent ev)
        {
            if (audioDirector != null) audioDirector.PlayStrikeBlip();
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

        private void EnsureProceduralSprites()
        {
            if (_glassCardSprite != null) return;

            _glassCardSprite = CreateRoundedCardSprite(64, 14, 2f);
            _keycapSprite = CreateRoundedCardSprite(32, 7, 1.5f);
            _barFillSprite = CreateRoundedCardSprite(32, 5, 0.5f);
            _diamondReticleSprite = CreateDiamondReticleSprite(32);
        }

        private static Sprite CreateRoundedCardSprite(int size, int radius, float borderPx)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);

                    // Subtle inner luminous edge sheen along rim
                    float edgeFactor = Mathf.Clamp01(1f - Mathf.Abs(radius - dist - borderPx * 0.5f) / 1.4f);
                    byte lum = (byte)Mathf.Clamp(222 + Mathf.RoundToInt(edgeFactor * 33f), 0, 255);
                    if (y > size - radius * 0.8f) lum = (byte)Mathf.Min(255, lum + 12);

                    pixels[y * size + x] = new Color32(lum, lum, (byte)Mathf.Min(255, lum + 8), (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        private static Sprite CreateDiamondReticleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float manhattan = Mathf.Abs(x + 0.5f - half) + Mathf.Abs(y + 0.5f - half);
                    float ring = Mathf.Clamp01(1.35f - Mathf.Abs(manhattan - (half * 0.62f)));
                    float dot = Mathf.Clamp01(1.4f - manhattan);
                    float a = Mathf.Max(ring, dot * 0.8f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildCanvasHierarchy()
        {
            if (_canvas != null) return;

            EnsureFontAsset();
            EnsureProceduralSprites();

            var canvasObj = new GameObject("PrismaliaScreenCameraCanvas");
            canvasObj.transform.SetParent(transform, false);
            _canvas = canvasObj.AddComponent<Canvas>();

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

            Color glassIndigo = new Color(
                PrismaliaPalette.TwilightIndigo.r,
                PrismaliaPalette.TwilightIndigo.g,
                PrismaliaPalette.TwilightIndigo.b,
                0.80f);

            Color trackIndigo = new Color(0.14f, 0.17f, 0.30f, 0.92f);

            // Fullscreen Milestone Flash Overlay
            _flashOverlay = CreatePanel("MilestoneFlash", canvasObj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.PrismCyan.r, PrismaliaPalette.PrismCyan.g, PrismaliaPalette.PrismCyan.b, 0f));
            _flashOverlay.raycastTarget = false;
            _flashOverlay.gameObject.SetActive(false);

            // =========================================================================
            // 1. CINEMATIC UNOBSTRUCTED TITLE SCREEN (center Torii/Cathedral vista clear!)
            // =========================================================================
            _titlePanel = new GameObject("TitleScreen", typeof(RectTransform));
            _titlePanel.transform.SetParent(canvasObj.transform, false);
            StretchFull((RectTransform)_titlePanel.transform);

            // Subtle upper & lower atmospheric bands so sky title & CTA pop without hiding the world
            CreatePanel("TitleTopBand", _titlePanel.transform, new Vector2(0f, 0.68f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.30f));
            CreatePanel("TitleBottomBand", _titlePanel.transform, new Vector2(0f, 0f), new Vector2(1f, 0.24f), Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.38f));

            // Floating Upper-Sky Title Emblem (unboxed, clean, luminous)
            var logoLabel = CreateLabel("TitleLogo", _titlePanel.transform, "PRISMALIA", 84f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0.18f, 0.77f), new Vector2(0.82f, 0.93f));
            logoLabel.fontStyle = FontStyles.Bold;
            logoLabel.outlineWidth = 0.18f;
            logoLabel.outlineColor = PrismaliaPalette.TwilightIndigo;

            // Hairline Brass Rule
            CreatePanel("TitleBrassRule", _titlePanel.transform, new Vector2(0.32f, 0.758f), new Vector2(0.68f, 0.763f), Vector2.zero, Vector2.zero,
                PrismaliaPalette.CelestialBrass);
            var subtitle = CreateLabel("TitleSubtitle", _titlePanel.transform, "翠晶の交界録  —  CONFLUENCE OF THREE REALMS", 22f,
                PrismaliaPalette.AlabasterIvory, TextAlignmentOptions.Center, new Vector2(0.22f, 0.70f), new Vector2(0.78f, 0.755f));
            subtitle.outlineWidth = 0.14f;
            subtitle.outlineColor = PrismaliaPalette.TwilightIndigo;

            // Clickable Glass CTA Button in Lower Third
            Image ctaImg = CreateSlicedPanel("TitleStartButton", _titlePanel.transform,
                new Vector2(0.36f, 0.115f), new Vector2(0.64f, 0.195f), glassIndigo, _glassCardSprite);
            CreatePanel("TitleStartAccent", ctaImg.transform, new Vector2(0.08f, 0.0f), new Vector2(0.92f, 0.08f), Vector2.zero, Vector2.zero,
                PrismaliaPalette.PrismCyan);
            var ctaBtn = ctaImg.gameObject.AddComponent<Button>();
            ctaBtn.targetGraphic = ctaImg;
            ctaBtn.onClick.AddListener(StartGameFromTitle);
            _titlePromptRect = ctaImg.rectTransform;
            _titlePromptText = CreateLabel("TitlePrompt", ctaImg.transform, "SOAR INTO CONFLUENCE   [SPACE]", 22f,
                PrismaliaPalette.AlabasterIvory, TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            _titlePromptText.fontStyle = FontStyles.Bold;

            // Subtle Control Hint Strip
            CreateLabel("TitleControlsPreview", _titlePanel.transform,
                "WASD Move  •  Mouse Look  •  Scroll Zoom  •  Space Jump / Glide  •  1-5 Build Outposts  •  T Time of Day",
                16f, PrismaliaPalette.CeladonMist, TextAlignmentOptions.Center, new Vector2(0.15f, 0.035f), new Vector2(0.85f, 0.085f));

            // =========================================================================
            // 2. GAMEPLAY HUD PANEL
            // =========================================================================
            _hudPanel = new GameObject("GameplayHud", typeof(RectTransform));
            _hudPanel.transform.SetParent(canvasObj.transform, false);
            StretchFull((RectTransform)_hudPanel.transform);

            // Center Minimalist Prism Reticle
            var retGo = new GameObject("PrismReticle", typeof(RectTransform));
            retGo.transform.SetParent(_hudPanel.transform, false);
            _reticleRect = (RectTransform)retGo.transform;
            _reticleRect.anchorMin = new Vector2(0.5f, 0.5f);
            _reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            _reticleRect.sizeDelta = new Vector2(26f, 26f);
            var retImg = retGo.AddComponent<Image>();
            retImg.sprite = _diamondReticleSprite;
            retImg.color = new Color(PrismaliaPalette.PrismCyan.r, PrismaliaPalette.PrismCyan.g, PrismaliaPalette.PrismCyan.b, 0.58f);
            retImg.raycastTarget = false;

            // Top-Center Directional Compass Ribbon
            Image compassPlate = CreateSlicedPanel("CompassRibbon", _hudPanel.transform,
                new Vector2(0.32f, 0.944f), new Vector2(0.68f, 0.985f), glassIndigo, _glassCardSprite);
            _compassText = CreateLabel("CompassText", compassPlate.transform, "NE 044°  •  Confluence Valley  •  MorningGold",
                15f, PrismaliaPalette.CeladonMist, TextAlignmentOptions.Center, new Vector2(0.03f, 0f), new Vector2(0.97f, 1f));

            // Top-Center Colossal Boss Health Bar (with Delayed Brass Damage-Trail!)
            Image bossFrame = CreateSlicedPanel("BossHpFrame", _hudPanel.transform,
                new Vector2(0.30f, 0.875f), new Vector2(0.70f, 0.938f), glassIndigo, _glassCardSprite);
            _beastTitleText = CreateLabel("BossTitle", bossFrame.transform,
                "VIRIDIAN PRISM LEVIATHAN  [Rank 1]", 16.5f, PrismaliaPalette.AlabasterIvory,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.44f), new Vector2(0.96f, 0.95f));
            _beastTitleText.fontStyle = FontStyles.Bold;

            Image bossTrack = CreateSlicedPanel("BossHpTrack", bossFrame.transform,
                new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.40f), trackIndigo, _barFillSprite);
            Image bossTrail = CreateSlicedPanel("BossHpTrail", bossTrack.transform,
                Vector2.zero, Vector2.one, PrismaliaPalette.CelestialBrass, _barFillSprite);
            _beastHpTrailRect = bossTrail.rectTransform;
            Image bossFill = CreateSlicedPanel("BossHpFill", bossTrack.transform,
                Vector2.zero, Vector2.one, PrismaliaPalette.ToriiCinnabar, _barFillSprite);
            _beastHpFillRect = bossFill.rectTransform;

            // Top-Left Compact Economy & Tier Card
            Image ecoCard = CreateSlicedPanel("EconomyCard", _hudPanel.transform,
                new Vector2(0.018f, 0.855f), new Vector2(0.245f, 0.980f), glassIndigo, _glassCardSprite);
            CreatePanel("EcoAccentLeft", ecoCard.transform, new Vector2(0f, 0.12f), new Vector2(0.018f, 0.88f), Vector2.zero, Vector2.zero,
                PrismaliaPalette.PrismCyan);
            _tierBadgeText = CreateLabel("TierBadge", ecoCard.transform, "TIER 1  •  AWAKENING",
                14f, PrismaliaPalette.PrismCyan, TextAlignmentOptions.TopLeft, new Vector2(0.06f, 0.68f), new Vector2(0.95f, 0.92f));
            _tierBadgeText.fontStyle = FontStyles.Bold;
            _aetherValueText = CreateLabel("AetherValue", ecoCard.transform, "180  (+0/s)",
                28f, PrismaliaPalette.CelestialBrass, TextAlignmentOptions.Left, new Vector2(0.06f, 0.30f), new Vector2(0.95f, 0.72f));
            _aetherValueText.fontStyle = FontStyles.Bold;
            _coreBladeText = CreateLabel("CoreBladeLine", ecoCard.transform, "CORES: 0   •   BLADE LV.1",
                13.5f, PrismaliaPalette.AlabasterIvory, TextAlignmentOptions.BottomLeft, new Vector2(0.06f, 0.10f), new Vector2(0.95f, 0.32f));

            // Lower-Left Stamina & Flight State Pill
            Image stamCard = CreateSlicedPanel("StaminaPill", _hudPanel.transform,
                new Vector2(0.018f, 0.025f), new Vector2(0.210f, 0.098f), glassIndigo, _glassCardSprite);
            _flightStateText = CreateLabel("FlightStateLabel", stamCard.transform, "STAMINA  •  GROUNDED",
                14f, PrismaliaPalette.TranslucentJade, TextAlignmentOptions.Left, new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.90f));
            _flightStateText.fontStyle = FontStyles.Bold;
            Image stamTrack = CreateSlicedPanel("StaminaTrack", stamCard.transform,
                new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.42f), trackIndigo, _barFillSprite);
            Image stamFill = CreateSlicedPanel("StaminaFill", stamTrack.transform,
                Vector2.zero, Vector2.one, PrismaliaPalette.TranslucentJade, _barFillSprite);
            _staminaFillRect = stamFill.rectTransform;

            // Bottom-Center 5 Interactive Frosted-Glass Action Cards ([1]–[5])
            BuildActionCards(_hudPanel.transform, glassIndigo);

            // Bottom-Right Toggleable Controls Card ([H])
            Image ctrlImg = CreateSlicedPanel("ControlsCheatCard", _hudPanel.transform,
                new Vector2(0.792f, 0.025f), new Vector2(0.982f, 0.215f), glassIndigo, _glassCardSprite);
            _controlsCard = ctrlImg.gameObject;
            CreatePanel("CtrlHeaderLine", ctrlImg.transform, new Vector2(0.06f, 0.80f), new Vector2(0.94f, 0.82f), Vector2.zero, Vector2.zero,
                PrismaliaPalette.CelestialBrass);
            CreateLabel("CtrlTitle", ctrlImg.transform, "CONTROLS  [H] HIDE", 13.5f, PrismaliaPalette.CelestialBrass,
                TextAlignmentOptions.Left, new Vector2(0.06f, 0.82f), new Vector2(0.94f, 0.97f)).fontStyle = FontStyles.Bold;
            var ctrlBody = CreateLabel("CtrlBody", ctrlImg.transform,
                "WASD : Move   |   Mouse : Orbit\n" +
                "Scroll : Zoom   |   Alt : Cursor\n" +
                "Space : Jump / Glide   |   Ctrl : Dive\n" +
                "Click / F : Plunge   |   T : Time\n" +
                "F5 / F9 : Save/Load   |   Esc : Pause",
                13.5f, PrismaliaPalette.AlabasterIvory, TextAlignmentOptions.TopLeft,
                new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.76f));
            ctrlBody.textWrappingMode = TextWrappingModes.Normal;

            // Center-Top Milestone Banner (cleanly docked below Boss Bar)
            Image milestonePlate = CreateSlicedPanel("MilestoneBanner", _hudPanel.transform,
                new Vector2(0.30f, 0.800f), new Vector2(0.70f, 0.864f),
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.92f),
                _glassCardSprite);
            CreatePanel("MilestoneAccent", milestonePlate.transform,
                new Vector2(0.06f, 0f), new Vector2(0.94f, 0.08f), Vector2.zero, Vector2.zero, PrismaliaPalette.AuroraRose);
            _milestoneBannerRect = milestonePlate.rectTransform;
            _milestoneBannerText = CreateLabel("MilestoneLabel", milestonePlate.transform, "", 20f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0.04f, 0.10f), new Vector2(0.96f, 0.92f));
            _milestoneBannerText.fontStyle = FontStyles.Bold;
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
                if (_runtimeFont != null) tmp.font = _runtimeFont;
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

            // =========================================================================
            // 3. INTERACTIVE FROSTED-GLASS PAUSE MENU
            // =========================================================================
            BuildPauseMenu(canvasObj.transform, glassIndigo, trackIndigo);
        }

        private void BuildActionCards(Transform parent, Color glassIndigo)
        {
            string[] titles = { "BLADE", "FORGE", "SPIRE", "ALTAR", "TURRET" };
            Color[] accents =
            {
                PrismaliaPalette.PrismCyan,
                PrismaliaPalette.TranslucentJade,
                PrismaliaPalette.CeladonMist,
                PrismaliaPalette.AuroraRose,
                PrismaliaPalette.ToriiCinnabar
            };

            float totalMinX = 0.225f;
            float totalMaxX = 0.775f;
            float gap = 0.008f;
            float cardW = (totalMaxX - totalMinX - gap * (ActionCardCount - 1)) / ActionCardCount;

            for (int i = 0; i < ActionCardCount; i++)
            {
                float x0 = totalMinX + i * (cardW + gap);
                float x1 = x0 + cardW;

                Image cardBg = CreateSlicedPanel($"ActionCard_{titles[i]}", parent,
                    new Vector2(x0, 0.025f), new Vector2(x1, 0.125f), glassIndigo, _glassCardSprite);
                Image accent = CreatePanel($"Accent_{i}", cardBg.transform,
                    new Vector2(0.08f, 0.90f), new Vector2(0.92f, 0.97f), Vector2.zero, Vector2.zero, accents[i]);

                // Keycap Badge [1]..[5]
                Image badge = CreateSlicedPanel($"Key_{i + 1}", cardBg.transform,
                    new Vector2(0.06f, 0.56f), new Vector2(0.28f, 0.85f), new Color(0.14f, 0.17f, 0.30f, 0.95f), _keycapSprite);
                CreateLabel($"KeyTxt_{i + 1}", badge.transform, (i + 1).ToString(), 14f, PrismaliaPalette.CelestialBrass,
                    TextAlignmentOptions.Center, Vector2.zero, Vector2.one).fontStyle = FontStyles.Bold;

                var titleLbl = CreateLabel($"Title_{i}", cardBg.transform, titles[i], 15f, PrismaliaPalette.AlabasterIvory,
                    TextAlignmentOptions.Right, new Vector2(0.30f, 0.56f), new Vector2(0.94f, 0.85f));
                titleLbl.fontStyle = FontStyles.Bold;

                var countLbl = CreateLabel($"Count_{i}", cardBg.transform, i == 0 ? "Lv.1" : "x0", 14.5f, PrismaliaPalette.PrismCyan,
                    TextAlignmentOptions.Left, new Vector2(0.08f, 0.14f), new Vector2(0.48f, 0.48f));
                var costLbl = CreateLabel($"Cost_{i}", cardBg.transform, "0", 15.5f, PrismaliaPalette.CelestialBrass,
                    TextAlignmentOptions.Right, new Vector2(0.46f, 0.14f), new Vector2(0.92f, 0.48f));
                costLbl.fontStyle = FontStyles.Bold;

                int capturedIdx = i;
                var btn = cardBg.gameObject.AddComponent<Button>();
                btn.targetGraphic = cardBg;
                btn.onClick.AddListener(() => TryTriggerActionCard(capturedIdx));

                _actionCards[i] = new ActionCardRefs
                {
                    Root = cardBg.rectTransform,
                    Background = cardBg,
                    AccentBar = accent,
                    CountLabel = countLbl,
                    CostLabel = costLbl,
                    PopTimer = 0f
                };
            }
        }

        private void BuildPauseMenu(Transform canvasTransform, Color glassIndigo, Color trackIndigo)
        {
            _pausePanel = CreatePanel("PauseOverlay", canvasTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.62f)).gameObject;

            Image modal = CreateSlicedPanel("PauseModal", _pausePanel.transform,
                new Vector2(0.33f, 0.16f), new Vector2(0.67f, 0.84f),
                new Color(PrismaliaPalette.TwilightIndigo.r, PrismaliaPalette.TwilightIndigo.g, PrismaliaPalette.TwilightIndigo.b, 0.94f),
                _glassCardSprite);
            CreatePanel("PauseHeaderAccent", modal.transform, new Vector2(0.08f, 0.86f), new Vector2(0.92f, 0.87f), Vector2.zero, Vector2.zero,
                PrismaliaPalette.CelestialBrass);

            var header = CreateLabel("PauseHeader", modal.transform, "PAUSED  —  PRISMALIA", 28f, PrismaliaPalette.PrismCyan,
                TextAlignmentOptions.Center, new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.97f));
            header.fontStyle = FontStyles.Bold;

            // Mouse Sensitivity Slider
            CreateLabel("SensTitle", modal.transform, "MOUSE ORBIT SENSITIVITY", 15f, PrismaliaPalette.CeladonMist,
                TextAlignmentOptions.Left, new Vector2(0.10f, 0.77f), new Vector2(0.72f, 0.83f));
            _sensitivityValueText = CreateLabel("SensVal", modal.transform, "0.16", 16f, PrismaliaPalette.CelestialBrass,
                TextAlignmentOptions.Right, new Vector2(0.72f, 0.77f), new Vector2(0.90f, 0.83f));
            _sensitivityValueText.fontStyle = FontStyles.Bold;

            var sliderGo = new GameObject("MouseSensitivitySlider", typeof(RectTransform));
            sliderGo.transform.SetParent(modal.transform, false);
            var sRt = (RectTransform)sliderGo.transform;
            sRt.anchorMin = new Vector2(0.10f, 0.71f);
            sRt.anchorMax = new Vector2(0.90f, 0.76f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            Image sBg = CreateSlicedPanel("SliderBg", sliderGo.transform, new Vector2(0f, 0.30f), new Vector2(1f, 0.70f), trackIndigo, _barFillSprite);
            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var faRt = (RectTransform)fillArea.transform;
            faRt.anchorMin = new Vector2(0f, 0.30f);
            faRt.anchorMax = new Vector2(1f, 0.70f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;
            Image sFill = CreateSlicedPanel("SliderFill", fillArea.transform, Vector2.zero, Vector2.one, PrismaliaPalette.PrismCyan, _barFillSprite);

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchFull((RectTransform)handleArea.transform);
            Image sHandle = CreateSlicedPanel("SliderHandle", handleArea.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), PrismaliaPalette.CelestialBrass, _keycapSprite);
            sHandle.rectTransform.sizeDelta = new Vector2(22f, 0f);

            _sensitivitySlider = sliderGo.AddComponent<Slider>();
            _sensitivitySlider.minValue = 0.05f;
            _sensitivitySlider.maxValue = 0.50f;
            _sensitivitySlider.fillRect = sFill.rectTransform;
            _sensitivitySlider.handleRect = sHandle.rectTransform;
            _sensitivitySlider.targetGraphic = sHandle;
            _sensitivitySlider.direction = Slider.Direction.LeftToRight;
            float initSens = orbitCamera != null ? orbitCamera.MouseSensitivity : 0.16f;
            _sensitivitySlider.SetValueWithoutNotify(initSens);
            UpdateSensitivityLabel(initSens);
            _sensitivitySlider.onValueChanged.AddListener(v =>
            {
                if (orbitCamera != null) orbitCamera.MouseSensitivity = v;
                UpdateSensitivityLabel(v);
            });

            // Stacked Interactive Pause Buttons
            CreateMenuButton(modal.transform, "RESUME   [ESC]", 0.57f, 0.65f, PrismaliaPalette.PrismCyan, glassIndigo, TogglePause);
            CreateMenuButton(modal.transform, "CYCLE TIME OF DAY   [T]", 0.47f, 0.55f, PrismaliaPalette.CeladonMist, glassIndigo, () => CycleMoodRequested?.Invoke());
            CreateMenuButton(modal.transform, "QUICK SAVE   [F5]", 0.37f, 0.45f, PrismaliaPalette.TranslucentJade, glassIndigo, () => QuickSaveRequested?.Invoke());
            CreateMenuButton(modal.transform, "QUICK LOAD   [F9]", 0.27f, 0.35f, PrismaliaPalette.CelestialBrass, glassIndigo, () => QuickLoadRequested?.Invoke());
            CreateMenuButton(modal.transform, "RESTART RUN   [R]", 0.17f, 0.25f, PrismaliaPalette.AuroraRose, glassIndigo, RestartCleanRun);
            CreateMenuButton(modal.transform, "QUIT GAME   [Q]", 0.07f, 0.15f, PrismaliaPalette.ToriiCinnabar, glassIndigo, QuitGame);

            _pausePanel.SetActive(false);
        }

        private void UpdateSensitivityLabel(float value)
        {
            if (_sensitivityValueText != null) _sensitivityValueText.text = $"{value:0.00}";
        }

        private void CreateMenuButton(Transform parent, string label, float minY, float maxY, Color accent, Color bg, Action onClick)
        {
            Image img = CreateSlicedPanel($"Btn_{label}", parent, new Vector2(0.10f, minY), new Vector2(0.90f, maxY), bg, _glassCardSprite);
            CreatePanel("BtnAccent", img.transform, new Vector2(0f, 0.14f), new Vector2(0.025f, 0.86f), Vector2.zero, Vector2.zero, accent);
            var lbl = CreateLabel("BtnLabel", img.transform, label, 17f, PrismaliaPalette.AlabasterIvory,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one);
            lbl.fontStyle = FontStyles.Bold;

            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                if (audioDirector != null) audioDirector.PlayUiClick();
                onClick?.Invoke();
            });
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
                if (osFont != null) _runtimeFont = TMP_FontAsset.CreateFontAsset(osFont);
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

        private static Image CreateSlicedPanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color paletteColor,
            Sprite sprite)
        {
            var img = CreatePanel(name, parent, anchorMin, anchorMax, Vector2.zero, Vector2.zero, paletteColor);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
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
