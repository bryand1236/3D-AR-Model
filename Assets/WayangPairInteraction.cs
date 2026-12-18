using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detects when two Wayang cards are scanned simultaneously and smoothly turns
/// their 3D characters to face each other. Automatically spawns at runtime and
/// works across both Zappar (WebGL) and Vuforia (Android) scenes.
/// </summary>
[DefaultExecutionOrder(-10)]
public class WayangPairInteraction : MonoBehaviour
{
    public enum RelationshipType
    {
        Good,   // Pandava family / allies -> Celebrate & flail arms happily
        Bad,    // Arch-enemies (e.g., Pandavas vs Rahwana / Kurawa) -> Fight and punch each other
        Neutral // Acquaintances / No strong feud -> Celebrate & flail arms happily
    }

    public enum PairInteractionMode
    {
        WaitingChoice, // 2 cards scanned -> face each other & show Fight / Dance buttons
        Cutscene,      // Real-camera challenge & acceptance cutscene
        Fighting,      // Coordinated duel with HP bars until Winner & Loser
        Finished,      // KO result: Winner celebrates & Loser collapses defeated
        Dancing        // Both Wayangs dance together
    }

    [Header("Pair Interaction Settings")]
    [Tooltip("Rotation smoothing speed when turning to face each other.")]
    public float turnSpeed = 6f;

    [Tooltip("Yaw offset to orient the model's face directly toward the other character. Traditional wayangs face in profile (along model -X). To face the opponent with their face/front in 2D profile, offset yaw by 90 degrees.")]
    public float modelYawOffset = -90f;

    [Tooltip("Maximum distance (in meters/Unity units) to trigger interaction. Set <= 0 for any distance when 2 cards are visible.")]
    public float maxInteractDistance = 0f;

    [Tooltip("Maximum character-scale-normalized distance for punches to land (multiplied by average puppet world scale).")]
    public float strikeReachMultiplier = 5.5f;

    private static WayangPairInteraction instance;
    public static WayangPairInteraction Instance => instance;
    private readonly List<RemoteModelLoader> allLoaders = new List<RemoteModelLoader>();
    private readonly List<RemoteModelLoader> visibleLoaders = new List<RemoteModelLoader>();
    private readonly HashSet<RemoteModelLoader> interactingSet = new HashSet<RemoteModelLoader>();
    private readonly HashSet<RemoteModelLoader> pausedAutoRotateLoaders = new HashSet<RemoteModelLoader>();
    private static readonly List<Renderer> cachedRenderers = new List<Renderer>();
    private float nextRefreshTime = 0f;

    // Track state to auto-hide extra 3D objects when 2 cards are scanned, and restore when separated
    private bool autoHiddenForPair = false;
    private bool wasUserHideState = false;

    // Dialogue cooldown & turn-taking tracking (so Wayangs speak one at a time)
    private float nextDialogueTime = 0f;
    private string lastDialoguePair = "";
    private bool nextDialogueTurnIsA = true;
    private float pendingDefeatBubbleTimer = -1f;

    // Stationary tracking for friendly character movement
    private Vector3 lastPosA;
    private Vector3 lastPosB;
    private float stationaryTimer = 0f;
    private float currentApproachFactor = 0f;

    // Synchronized Wayang Kulit duel exchange state (Attacker vs Defender role swapping)
    [Header("Duel Choreography")]
    [Tooltip("Duration in seconds of each attack/defense exchange before the fighters swap roles.")]
    public float duelExchangeDuration = 2.4f;
    [Tooltip("Play the pre-fight challenge & acceptance cutscene over the real AR camera before combat begins.")]
    public bool enableDuelIntroCutscene = true;
    private PairInteractionMode currentMode = PairInteractionMode.WaitingChoice;
    private float duelTimer = 0f;
    private string activePairKey = "";
    private RemoteModelLoader activeCharA;
    private RemoteModelLoader activeCharB;
    private RemoteModelLoader winnerLoader;
    private RemoteModelLoader loserLoader;

    // Pre-fight real-camera cutscene state
    private float cutsceneTimer = 0f;
    private int lastCutscenePhase = -1;
    private float pairLostGraceTimer = 0f;
    private const float CUTSCENE_CHALLENGE_END = 2.15f;
    private const float CUTSCENE_ACCEPT_END = 4.30f;
    private const float CUTSCENE_TOTAL_DURATION = 4.90f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance == null && FindAnyObjectByType<WayangPairInteraction>() == null)
        {
            var go = new GameObject("WayangPairInteraction");
            go.AddComponent<WayangPairInteraction>();
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        RefreshLoaders();
    }

    private void RefreshLoaders()
    {
        allLoaders.Clear();
        pausedAutoRotateLoaders.RemoveWhere(l => l == null);
        var found = FindObjectsByType<RemoteModelLoader>(FindObjectsInactive.Include);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null)
            {
                allLoaders.Add(found[i]);
            }
        }
        nextRefreshTime = Time.unscaledTime + 2.0f;
    }

    /// <summary>
    /// Evaluates the lore-accurate Mahabharata & Ramayana relationship between two Wayang characters:
    /// - Pandavas & Allies: Arjuna, Bima, Puntadewa, Gatotkaca, Semar (all Good with each other).
    /// - Antagonists: Rahwana (and Kurawa faction) is in a Bad/hostile relationship with Arjuna, Bima, Puntadewa, Gatotkaca.
    /// - Semar (divine Ismaya) acts as moral guide/neutral elder, but any Bad relationship triggers Fighting.
    /// </summary>
    public static RelationshipType GetRelationship(string charA, string charB)
    {
        if (string.IsNullOrEmpty(charA) || string.IsNullOrEmpty(charB))
            return RelationshipType.Good;

        string a = charA.Trim().ToLowerInvariant();
        string b = charB.Trim().ToLowerInvariant();

        if (a == b) return RelationshipType.Good;

        // Rahwana is the fierce demon king (Rakshasa/antagonist)
        bool aIsRahwana = a.Contains("rahwana");
        bool bIsRahwana = b.Contains("rahwana");

        if (aIsRahwana || bIsRahwana)
        {
            string other = aIsRahwana ? b : a;

            // Pandavas & divine champions fight Rahwana
            if (other.Contains("arjuna") || other.Contains("bima") || 
                other.Contains("gatot") || other.Contains("puntadewa"))
            {
                return RelationshipType.Bad; // Epic confrontation: Fight!
            }

            // Semar is divine protector of virtue, warns / combats evil
            if (other.Contains("semar"))
            {
                return RelationshipType.Bad;
            }
        }

        // Pandava brothers & descendants (Arjuna, Bima, Puntadewa, Gatotkaca) and Semar are allies
        return RelationshipType.Good;
    }

    private void LateUpdate()
    {
        if (WayangCardGallery.IsOpen)
        {
            if (ARAudioManager.Instance != null)
            {
                ARAudioManager.Instance.StopPairBackgroundMix();
            }
            if (WayangDuelCutsceneOverlay.HasInstance)
            {
                WayangDuelCutsceneOverlay.Instance.UpdatePairUI(false, currentMode, 2, "", 1f, "", 1f, "", "");
            }
            return;
        }

        if (Time.unscaledTime >= nextRefreshTime || allLoaders.Count == 0)
        {
            RefreshLoaders();
        }

        visibleLoaders.Clear();
        for (int i = 0; i < allLoaders.Count; i++)
        {
            RemoteModelLoader loader = allLoaders[i];
            if (IsCardCurrentlyVisible(loader))
            {
                visibleLoaders.Add(loader);
            }
        }

        interactingSet.Clear();

        if (visibleLoaders.Count >= 2)
        {
            // Find the closest visible pair
            RemoteModelLoader bestA = null;
            RemoteModelLoader bestB = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < visibleLoaders.Count; i++)
            {
                for (int j = i + 1; j < visibleLoaders.Count; j++)
                {
                    Vector3 pa = visibleLoaders[i].LoadedModel.transform.position;
                    Vector3 pb = visibleLoaders[j].LoadedModel.transform.position;
                    float dSq = (pa - pb).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestA = visibleLoaders[i];
                        bestB = visibleLoaders[j];
                    }
                }
            }

            bool withinRange = maxInteractDistance <= 0f || bestDistSq <= (maxInteractDistance * maxInteractDistance);
            if (bestA != null && bestB != null && withinRange)
            {
                interactingSet.Add(bestA);
                interactingSet.Add(bestB);

                FaceTarget(bestA, bestB.LoadedModel.transform.position);
                FaceTarget(bestB, bestA.LoadedModel.transform.position);

                pairLostGraceTimer = 0f;
                string pairKey = string.CompareOrdinal(bestA.characterName, bestB.characterName) <= 0
                    ? $"{bestA.characterName}_{bestB.characterName}"
                    : $"{bestB.characterName}_{bestA.characterName}";

                // Canonicalize A/B so left/right HP bars stay consistent regardless of list order
                if (string.CompareOrdinal(bestA.characterName, bestB.characterName) > 0)
                {
                    var temp = bestA;
                    bestA = bestB;
                    bestB = temp;
                }

                if (!string.Equals(activePairKey, pairKey))
                {
                    activePairKey = pairKey;
                    EnterWaitingChoice(bestA, bestB);
                }

                activeCharA = bestA;
                activeCharB = bestB;

                UpdateActivePairInteraction(bestA, bestB, pairKey);
            }
            else
            {
                HandlePairLost();
            }
        }
        else
        {
            HandlePairLost();
        }

        // Auto Hide 3D Objects and dim HUD when 2 cards are scanned/interacting (defer restore during 0.8s grace)
        bool hasInteractingPair = interactingSet.Count >= 2;
        bool keepPairState = hasInteractingPair || (!string.IsNullOrEmpty(activePairKey) && pairLostGraceTimer <= 0.8f);
        var hud = ARGuidanceHUD.Instance;
        if (hud != null)
        {
            hud.SetPairInteracting(keepPairState);

            if (hasInteractingPair && !autoHiddenForPair)
            {
                // Save whatever user preference was set before auto-hiding
                wasUserHideState = hud.HideExtraCardUI;
                if (!hud.HideExtraCardUI)
                {
                    hud.SetHideExtraCardUI(true);
                }
                autoHiddenForPair = true;
            }
            else if (!keepPairState && autoHiddenForPair)
            {
                // Restore previous user preference when pair is no longer interacting
                hud.SetHideExtraCardUI(wasUserHideState);
                autoHiddenForPair = false;
            }
        }

        // Reset any character not currently interacting (or within grace period) back to NormalInertia
        for (int i = 0; i < allLoaders.Count; i++)
        {
            var loader = allLoaders[i];
            if (loader == null || loader.LoadedModel == null) continue;

            bool isPair = interactingSet.Contains(loader)
                || (keepPairState && (loader == activeCharA || loader == activeCharB));

            // Pause autoRotate only for characters currently facing each other; avoid overwriting when idle
            var rod = loader.LoadedModel.GetComponent<RotateOnDrag>();
            if (isPair)
            {
                if (rod != null && rod.autoRotate)
                {
                    rod.autoRotate = false;
                    pausedAutoRotateLoaders.Add(loader);
                }
            }
            else
            {
                if (pausedAutoRotateLoaders.Remove(loader) && rod != null)
                {
                    rod.autoRotate = true;
                }
                SetAnimatorState(loader, WayangPuppetAnimator.InteractionState.NormalInertia);
                SetApproachOffset(loader, Vector3.zero);
            }
        }
    }

    private static void SetApproachOffset(RemoteModelLoader loader, Vector3 offset)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var anim = loader.LoadedModel.GetComponent<WayangPuppetAnimator>();
        if (anim != null)
        {
            anim.SetApproachOffset(offset);
        }
    }

    private static void SetAnimatorState(RemoteModelLoader loader, WayangPuppetAnimator.InteractionState state, Transform opponent = null)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var anim = loader.LoadedModel.GetComponent<WayangPuppetAnimator>();
        if (anim != null)
        {
            anim.SetInteraction(state, opponent);
        }
    }

    private static void SetDuelState(RemoteModelLoader loader, bool isAttacker, float exchangeTime, float exchangeDuration, int exchangeIndex, float reachMultiplier, Transform opponent)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var anim = loader.LoadedModel.GetComponent<WayangPuppetAnimator>();
        if (anim != null)
        {
            anim.SetDuelState(isAttacker, exchangeTime, exchangeDuration, exchangeIndex, reachMultiplier, opponent);
        }
    }

    private static bool IsAntagonist(string characterName)
    {
        return !string.IsNullOrEmpty(characterName)
            && characterName.ToLowerInvariant().Contains("rahwana");
    }

    public void RequestFightMode()
    {
        if (activeCharA == null || activeCharB == null) return;

        ResetCombatStateForPair(activeCharA, activeCharB);
        HideBubbleOnCharacter(activeCharA);
        HideBubbleOnCharacter(activeCharB);

        if (enableDuelIntroCutscene)
        {
            currentMode = PairInteractionMode.Cutscene;
            cutsceneTimer = 0f;
            lastCutscenePhase = -1;
        }
        else
        {
            currentMode = PairInteractionMode.Fighting;
            if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDuelStartCue();
        }
    }

    public void RequestDanceMode()
    {
        if (activeCharA == null || activeCharB == null) return;

        ResetCombatStateForPair(activeCharA, activeCharB);
        currentMode = PairInteractionMode.Dancing;
        nextDialogueTime = 0f; // Trigger cheerful dance dialogue immediately
        lastDialoguePair = "";
    }

    public void ReportCombatHit(WayangPuppetAnimator attacker, WayangPuppetAnimator defender)
    {
        if (currentMode != PairInteractionMode.Fighting) return;
        if (attacker == null || defender == null || defender.CurrentHp > 0.01f) return;

        currentMode = PairInteractionMode.Finished;

        bool aWon = (activeCharA != null && activeCharA.LoadedModel != null && activeCharA.LoadedModel.transform == attacker.transform);
        winnerLoader = aWon ? activeCharA : activeCharB;
        loserLoader = aWon ? activeCharB : activeCharA;

        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayDuelVictoryCue();
        }

        if (winnerLoader != null)
        {
            GetVictoryLine(winnerLoader.characterName, loserLoader != null ? loserLoader.characterName : "", out string wId, out string wEn, out string wJv);
            ShowBubbleOnCharacter(winnerLoader, wId, wEn, wJv, 3.0f);
        }
        if (loserLoader != null)
        {
            HideBubbleOnCharacter(loserLoader);
            pendingDefeatBubbleTimer = 1.6f; // Stagger loser reply after winner line
        }
    }

    private void EnterWaitingChoice(RemoteModelLoader charA, RemoteModelLoader charB)
    {
        currentMode = PairInteractionMode.WaitingChoice;
        ResetCombatStateForPair(charA, charB);
        HideBubbleOnCharacter(charA);
        HideBubbleOnCharacter(charB);
    }

    private void ResetCombatStateForPair(RemoteModelLoader charA, RemoteModelLoader charB)
    {
        duelTimer = 0f;
        cutsceneTimer = 0f;
        lastCutscenePhase = -1;
        winnerLoader = null;
        loserLoader = null;
        pendingDefeatBubbleTimer = -1f;
        nextDialogueTurnIsA = true;
        stationaryTimer = 0f;
        currentApproachFactor = 0f;

        if (charA != null && charA.LoadedModel != null)
        {
            var animA = charA.LoadedModel.GetComponent<WayangPuppetAnimator>();
            if (animA != null) animA.ResetCombatHp();
        }
        if (charB != null && charB.LoadedModel != null)
        {
            var animB = charB.LoadedModel.GetComponent<WayangPuppetAnimator>();
            if (animB != null) animB.ResetCombatHp();
        }
    }

    private void UpdateActivePairInteraction(RemoteModelLoader charA, RemoteModelLoader charB, string pairKey)
    {
        float hpA01 = GetHpNormalized(charA);
        float hpB01 = GetHpNormalized(charB);
        int cutscenePhase = 2;
        RemoteModelLoader antagonist = IsAntagonist(charB.characterName) && !IsAntagonist(charA.characterName) ? charB : charA;
        RemoteModelLoader hero = (antagonist == charA) ? charB : charA;

        if (currentMode == PairInteractionMode.WaitingChoice)
        {
            SetCutscenePose(charA, WayangPuppetAnimator.CutscenePose.WatchReady, 0.5f, charB.LoadedModel.transform);
            SetCutscenePose(charB, WayangPuppetAnimator.CutscenePose.WatchReady, 0.5f, charA.LoadedModel.transform);
            SetApproachOffset(charA, Vector3.zero);
            SetApproachOffset(charB, Vector3.zero);
        }
        else if (currentMode == PairInteractionMode.Cutscene)
        {
            SetApproachOffset(charA, Vector3.zero);
            SetApproachOffset(charB, Vector3.zero);
            UpdateDuelIntroCutscene(antagonist, hero, out cutscenePhase);
        }
        else if (currentMode == PairInteractionMode.Fighting)
        {
            SetApproachOffset(charA, Vector3.zero);
            SetApproachOffset(charB, Vector3.zero);

            duelTimer += Time.deltaTime;
            float exchangeDur = Mathf.Max(1.2f, duelExchangeDuration);
            int exchangeIndex = Mathf.FloorToInt(duelTimer / exchangeDur);
            float exchangeTime = duelTimer % exchangeDur;

            // Antagonist (or challenger) initiates exchange 0
            bool aStartsFirst = (charA == antagonist);
            bool aIsAttacker = aStartsFirst ? (exchangeIndex % 2) == 0 : (exchangeIndex % 2) != 0;

            SetDuelState(charA, aIsAttacker, exchangeTime, exchangeDur, exchangeIndex, strikeReachMultiplier, charB.LoadedModel.transform);
            SetDuelState(charB, !aIsAttacker, exchangeTime, exchangeDur, exchangeIndex, strikeReachMultiplier, charA.LoadedModel.transform);

            SetAnimatorState(charA, WayangPuppetAnimator.InteractionState.Fighting, charB.LoadedModel.transform);
            SetAnimatorState(charB, WayangPuppetAnimator.InteractionState.Fighting, charA.LoadedModel.transform);

            TriggerRelationshipDialogue(charA, charB, RelationshipType.Bad);
        }
        else if (currentMode == PairInteractionMode.Finished)
        {
            SetApproachOffset(charA, Vector3.zero);
            SetApproachOffset(charB, Vector3.zero);

            if (winnerLoader != null && loserLoader != null)
            {
                SetAnimatorState(winnerLoader, WayangPuppetAnimator.InteractionState.Victory, loserLoader.LoadedModel.transform);
                SetAnimatorState(loserLoader, WayangPuppetAnimator.InteractionState.Defeat, winnerLoader.LoadedModel.transform);

                if (pendingDefeatBubbleTimer > 0f)
                {
                    pendingDefeatBubbleTimer -= Time.deltaTime;
                    if (pendingDefeatBubbleTimer <= 0f)
                    {
                        pendingDefeatBubbleTimer = -1f;
                        GetDefeatLine(loserLoader.characterName, out string lId, out string lEn, out string lJv);
                        ShowBubbleOnCharacter(loserLoader, lId, lEn, lJv, 3.6f);
                    }
                }
            }
        }
        else if (currentMode == PairInteractionMode.Dancing)
        {
            SetAnimatorState(charA, WayangPuppetAnimator.InteractionState.Celebrating, charB.LoadedModel.transform);
            SetAnimatorState(charB, WayangPuppetAnimator.InteractionState.Celebrating, charA.LoadedModel.transform);
            UpdateFriendlyApproach(charA, charB);
            TriggerRelationshipDialogue(charA, charB, RelationshipType.Good);
        }

        if (ARAudioManager.Instance != null)
        {
            bool shouldMixPairBgm = currentMode == PairInteractionMode.Fighting
                || currentMode == PairInteractionMode.Dancing;
            ARAudioManager.Instance.UpdatePairBackgroundMix(charA.characterName, charB.characterName, shouldMixPairBgm);
        }

        if (WayangDuelCutsceneOverlay.Instance != null)
        {
            string winName = winnerLoader != null ? winnerLoader.characterName : "";
            string loseName = loserLoader != null ? loserLoader.characterName : "";
            string cutNameA = currentMode == PairInteractionMode.Cutscene ? antagonist.characterName : charA.characterName;
            string cutNameB = currentMode == PairInteractionMode.Cutscene ? hero.characterName : charB.characterName;

            WayangDuelCutsceneOverlay.Instance.UpdatePairUI(
                pairVisible: true,
                mode: currentMode,
                cutscenePhase: cutscenePhase,
                charAName: cutNameA, charAHp01: hpA01,
                charBName: cutNameB, charBHp01: hpB01,
                winnerName: winName, loserName: loseName);
        }
    }

    private void UpdateFriendlyApproach(RemoteModelLoader charA, RemoteModelLoader charB)
    {
        if (charA.LoadedModel == null || charB.LoadedModel == null) return;

        Vector3 curCardPosA = charA.transform.position;
        Vector3 curCardPosB = charB.transform.position;

        float moveDist = (curCardPosA - lastPosA).magnitude + (curCardPosB - lastPosB).magnitude;
        lastPosA = curCardPosA;
        lastPosB = curCardPosB;

        if (moveDist < 0.003f) stationaryTimer += Time.deltaTime;
        else stationaryTimer = Mathf.Max(0f, stationaryTimer - Time.deltaTime * 3f);

        float targetApproach = (stationaryTimer > 0.4f) ? 0.35f : 0f;
        currentApproachFactor = Mathf.MoveTowards(currentApproachFactor, targetApproach, Time.deltaTime * 0.6f);

        Vector3 vecAToB = charB.transform.position - charA.transform.position;
        Transform parentA = charA.LoadedModel.transform.parent != null ? charA.LoadedModel.transform.parent : charA.transform;
        Transform parentB = charB.LoadedModel.transform.parent != null ? charB.LoadedModel.transform.parent : charB.transform;
        Vector3 localOffsetA = parentA.InverseTransformDirection(vecAToB.normalized) * (vecAToB.magnitude * currentApproachFactor * 0.5f);
        Vector3 localOffsetB = parentB.InverseTransformDirection((-vecAToB).normalized) * (vecAToB.magnitude * currentApproachFactor * 0.5f);

        SetApproachOffset(charA, localOffsetA);
        SetApproachOffset(charB, localOffsetB);
    }

    private static float GetHpNormalized(RemoteModelLoader loader)
    {
        if (loader == null || loader.LoadedModel == null) return 1f;
        var anim = loader.LoadedModel.GetComponent<WayangPuppetAnimator>();
        return anim != null ? (anim.CurrentHp / WayangPuppetAnimator.MaxCombatHp) : 1f;
    }

    private void HandlePairLost()
    {
        stationaryTimer = 0f;
        currentApproachFactor = 0f;
        pairLostGraceTimer += Time.deltaTime;

        if (pairLostGraceTimer > 0.8f)
        {
            activePairKey = "";
            activeCharA = null;
            activeCharB = null;
            duelTimer = 0f;
            cutsceneTimer = 0f;
            lastCutscenePhase = -1;
            winnerLoader = null;
            loserLoader = null;
            currentMode = PairInteractionMode.WaitingChoice;

            if (ARAudioManager.Instance != null)
            {
                ARAudioManager.Instance.StopPairBackgroundMix();
            }

            if (WayangDuelCutsceneOverlay.HasInstance)
            {
                WayangDuelCutsceneOverlay.Instance.UpdatePairUI(false, currentMode, 2, "", 1f, "", 1f, "", "");
            }
        }
    }

    private void OnDisable()
    {
        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.StopPairBackgroundMix();
        }
    }

    private void UpdateDuelIntroCutscene(RemoteModelLoader antagonist, RemoteModelLoader hero, out int phaseIndex)
    {
        cutsceneTimer += Time.deltaTime;

        if (cutsceneTimer >= CUTSCENE_TOTAL_DURATION)
        {
            phaseIndex = 2;
            cutsceneTimer = 0f;
            lastCutscenePhase = -1;
            duelTimer = 0f;
            currentMode = PairInteractionMode.Fighting;
            nextDialogueTime = Time.unscaledTime + 5.0f;
            return;
        }

        phaseIndex = cutsceneTimer < CUTSCENE_CHALLENGE_END ? 0 : (cutsceneTimer < CUTSCENE_ACCEPT_END ? 1 : 2);
        bool phaseEntered = (phaseIndex != lastCutscenePhase);
        lastCutscenePhase = phaseIndex;

        if (phaseIndex == 0)
        {
            float p = Mathf.Clamp01(cutsceneTimer / CUTSCENE_CHALLENGE_END);
            SetCutscenePose(antagonist, WayangPuppetAnimator.CutscenePose.Challenge, p, hero.LoadedModel.transform);
            SetCutscenePose(hero, WayangPuppetAnimator.CutscenePose.WatchReady, p, antagonist.LoadedModel.transform);

            if (phaseEntered)
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDuelChallengeCue();
                GetCutsceneChallengeLine(antagonist.characterName, hero.characterName, out string id, out string en, out string jv);
                ShowBubbleOnCharacter(antagonist, id, en, jv, 2.0f);
                HideBubbleOnCharacter(hero);
            }
        }
        else if (phaseIndex == 1)
        {
            float p = Mathf.Clamp01((cutsceneTimer - CUTSCENE_CHALLENGE_END) / (CUTSCENE_ACCEPT_END - CUTSCENE_CHALLENGE_END));
            SetCutscenePose(antagonist, WayangPuppetAnimator.CutscenePose.Coiled, p, hero.LoadedModel.transform);
            SetCutscenePose(hero, WayangPuppetAnimator.CutscenePose.Accept, p, antagonist.LoadedModel.transform);

            if (phaseEntered)
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDuelAcceptCue();
                GetCutsceneAcceptLine(hero.characterName, antagonist.characterName, out string id, out string en, out string jv);
                ShowBubbleOnCharacter(hero, id, en, jv, 2.0f);
                HideBubbleOnCharacter(antagonist);
            }
        }
        else
        {
            float p = Mathf.Clamp01((cutsceneTimer - CUTSCENE_ACCEPT_END) / (CUTSCENE_TOTAL_DURATION - CUTSCENE_ACCEPT_END));
            SetCutscenePose(antagonist, WayangPuppetAnimator.CutscenePose.Coiled, p, hero.LoadedModel.transform);
            SetCutscenePose(hero, WayangPuppetAnimator.CutscenePose.Coiled, p, antagonist.LoadedModel.transform);

            if (phaseEntered)
            {
                if (ARAudioManager.Instance != null) ARAudioManager.Instance.PlayDuelStartCue();
                HideBubbleOnCharacter(antagonist);
                HideBubbleOnCharacter(hero);
            }
        }
    }

    private static void GetVictoryLine(string winner, string loser, out string id, out string en, out string jv)
    {
        string w = (winner ?? "").ToLowerInvariant();
        if (w.Contains("rahwana"))
        {
            id = $"Hahaha! Tiada yang mampu menandingi Dasamuka!";
            en = $"Hahaha! None can stand against Dasamuka!";
            jv = $"Hahaha! Ora ana sing bisa nandhingi Dasamuka!";
        }
        else
        {
            id = "Kemenangan ini untuk membela kebenaran!";
            en = "Victory belongs to righteousness!";
            jv = "Kamenangan iki kanggo mbela bebener!";
        }
    }

    private static void GetDefeatLine(string loser, out string id, out string en, out string jv)
    {
        id = "Ugh... kesaktianmu sungguh luar biasa...";
        en = "Ngh... your strength is formidable...";
        jv = "Aduh... kasektènmu pancèn linuwih...";
    }

    private static void SetCutscenePose(RemoteModelLoader loader, WayangPuppetAnimator.CutscenePose pose, float progress, Transform opponent)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var anim = loader.LoadedModel.GetComponent<WayangPuppetAnimator>();
        if (anim != null)
        {
            anim.SetCutsceneState(pose, progress, opponent);
        }
    }

    private static void HideBubbleOnCharacter(RemoteModelLoader loader)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var bubble = loader.LoadedModel.GetComponent<WayangSpeechBubble>();
        if (bubble != null)
        {
            bubble.HideDialogue();
        }
    }

    private static void GetCutsceneChallengeLine(string antagonist, string hero, out string id, out string en, out string jv)
    {
        string target = string.IsNullOrEmpty(hero) ? "ksatria" : hero;
        id = $"Berani kau hadapi aku, {target}? Tunjukkan nyalimu!";
        en = $"Dare you face me, {target}? Show me your courage!";
        jv = $"Wani kowé ngadhepi aku, {target}? Tuduhna kasektènmu!";
    }

    private static void GetCutsceneAcceptLine(string hero, string antagonist, out string id, out string en, out string jv)
    {
        string h = (hero ?? "").ToLowerInvariant();
        string foe = string.IsNullOrEmpty(antagonist) ? "lawan" : antagonist;
        if (h.Contains("arjuna"))
        {
            id = $"Demi kebenaran, aku terima tantanganmu, {foe}!";
            en = $"For righteousness, I accept your challenge, {foe}!";
            jv = $"Kagem bebener, dak tampi tantanganmu, {foe}!";
        }
        else if (h.Contains("bima"))
        {
            id = $"Hmph! Maju sini, {foe}, rasakan kekuatanku!";
            en = $"Hmph! Step forward, {foe}, and feel my might!";
            jv = $"Hmph! Maju méné, {foe}, rasakna kasektènku!";
        }
        else if (h.Contains("gatot"))
        {
            id = "Otot kawat tulang besi siap melayanimu!";
            en = "Muscles of wire, bones of iron, I accept!";
            jv = "Otot kawat balung wesi siap ngadhepi!";
        }
        else if (h.Contains("puntadewa"))
        {
            id = "Jika itu kehendakmu, dharma takkan mundur!";
            en = "If battle you seek, dharma shall not retreat!";
            jv = "Yen iku karepmu, dharma ora bakal mundur!";
        }
        else
        {
            id = "Baiklah, mari kita uji kesaktian di medan laga!";
            en = "Very well, let us settle this in battle!";
            jv = "Yèn mengkono, ayo tandhing ing paprangan!";
        }
    }

    private void TriggerRelationshipDialogue(RemoteModelLoader charA, RemoteModelLoader charB, RelationshipType rel)
    {
        if (charA == null || charB == null) return;
        string pairKey = $"{charA.characterName}_{charB.characterName}";

        if (Time.unscaledTime < nextDialogueTime && string.Equals(lastDialoguePair, pairKey)) return;

        if (!string.Equals(lastDialoguePair, pairKey))
        {
            nextDialogueTurnIsA = true;
        }
        lastDialoguePair = pairKey;
        nextDialogueTime = Time.unscaledTime + 3.2f; // Alternate speaker cleanly every 3.2s

        RemoteModelLoader speaker = nextDialogueTurnIsA ? charA : charB;
        RemoteModelLoader listener = nextDialogueTurnIsA ? charB : charA;
        nextDialogueTurnIsA = !nextDialogueTurnIsA;

        GetDialogue(speaker.characterName, listener.characterName, rel, out string id, out string en, out string jv);
        HideBubbleOnCharacter(listener);
        ShowBubbleOnCharacter(speaker, id, en, jv, 2.8f);
    }

    private static void ShowBubbleOnCharacter(RemoteModelLoader loader, string id, string en, string jv, float duration = 4.0f)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var bubble = loader.LoadedModel.GetComponent<WayangSpeechBubble>();
        if (bubble == null)
        {
            bubble = loader.LoadedModel.AddComponent<WayangSpeechBubble>();
        }
        bubble.ShowDialogue(id, en, jv, duration);
    }

    private static void GetDialogue(string self, string other, RelationshipType rel, out string id, out string en, out string jv)
    {
        string s = (self ?? "").ToLowerInvariant();
        string o = (other ?? "").ToLowerInvariant();

        if (rel == RelationshipType.Bad)
        {
            string foe = string.IsNullOrEmpty(other) ? "lawan" : other;
            if (s.Contains("rahwana"))
            {
                id = "Hahaha! Rasakan murka Dasamuka!";
                en = "Hahaha! Feel the wrath of Dasamuka!";
                jv = "Hahaha! Rasakna dukané Dasamuka!";
            }
            else if (s.Contains("arjuna"))
            {
                id = $"Kebenaran takkan pernah kalah, {foe}!";
                en = $"Righteousness will never fall, {foe}!";
                jv = $"Bebener ora bakal sirna, {foe}!";
            }
            else if (s.Contains("bima"))
            {
                id = $"Maju kau, {foe}! Rasakan pukulan Bima!";
                en = $"Step up, {foe}! Feel Bima's strike!";
                jv = $"Maju kéné, {foe}! Rasakna tandangku!";
            }
            else if (s.Contains("gatot"))
            {
                id = "Otot kawat tulang besi pantang mundur!";
                en = "Muscles of wire, bones of iron never retreat!";
                jv = "Otot kawat balung wesi pantang mundur!";
            }
            else if (s.Contains("puntadewa"))
            {
                id = "Hentikan angkara murkamu, Rahwana!";
                en = "Cease your wicked arrogance, Rahwana!";
                jv = "Sirepna angkara murkamu, Rahwana!";
            }
            else
            {
                id = "Eling, Hyang Widhi ora bakal sarujuk!";
                en = "Beware, dharma shall conquer evil!";
                jv = "Eling, Hyang Widhi ora bakal sarujuk!";
            }
            return;
        }

        // Friendly / Celebratory pairings
        if (s.Contains("arjuna") && o.Contains("bima"))
        {
            id = "Salam, Kakang Bima yang gagah!";
            en = "Greetings, mighty brother Bima!";
            jv = "Sembah bekti, Kakang Bima kang gagah!";
        }
        else if (s.Contains("bima") && o.Contains("arjuna"))
        {
            id = "Haha! Janaka, adikku panah sakti!";
            en = "Haha! Janaka, my brother of divine archery!";
            jv = "Haha! Janaka, adiku panah sakti!";
        }
        else if (s.Contains("arjuna") && o.Contains("puntadewa"))
        {
            id = "Sembah bekti untuk Kakang Prabu.";
            en = "My humble homage to my noble King.";
            jv = "Sembah bekti konjuk Kakang Prabu.";
        }
        else if (s.Contains("arjuna") && o.Contains("gatot"))
        {
            id = "Tetaplah gagah membela dharma, keponakanku!";
            en = "Stand stalwart defending dharma, my nephew!";
            jv = "Tetepa gagah mbela dharma, ponakanku!";
        }
        else if (s.Contains("gatot") && o.Contains("arjuna"))
        {
            id = "Sendika dhawuh, Paman Arjuna!";
            en = "At your command, Uncle Arjuna!";
            jv = "Sendika dhawuh, Paman Arjuna!";
        }
        else if (s.Contains("semar"))
        {
            id = "Bojoku bojoku, tansah rukun para satria!";
            en = "Aha, may unity remain among all warriors!";
            jv = "Gong li gong li, tansah rukun para satria!";
        }
        else
        {
            id = "Senang bertemu denganmu kembali!";
            en = "Great to meet together again!";
            jv = "Bungah bisa pepanggihan manèh!";
        }
    }

    private void FaceTarget(RemoteModelLoader selfLoader, Vector3 otherWorldPos)
    {
        Transform modelTf = selfLoader.LoadedModel.transform;
        Transform cardTf = selfLoader.transform;

        Vector3 up = cardTf.up.sqrMagnitude > 0.001f ? cardTf.up.normalized : Vector3.up;
        Vector3 toOther = otherWorldPos - modelTf.position;
        Vector3 planarDir = Vector3.ProjectOnPlane(toOther, up);

        if (planarDir.sqrMagnitude < 0.0001f) return;

        Quaternion targetWorldRot = Quaternion.LookRotation(planarDir.normalized, up);
        if (Mathf.Abs(modelYawOffset) > 0.01f)
        {
            targetWorldRot *= Quaternion.Euler(0f, modelYawOffset, 0f);
        }

        modelTf.rotation = Quaternion.Slerp(modelTf.rotation, targetWorldRot, Time.deltaTime * turnSpeed);
    }

    private static bool IsCardCurrentlyVisible(RemoteModelLoader loader)
    {
        if (loader == null || loader.LoadedModel == null) return false;
        if (string.Equals(loader.characterName, "Wawa", System.StringComparison.OrdinalIgnoreCase)) return false;
        if (!loader.gameObject.activeInHierarchy || !loader.LoadedModel.activeInHierarchy) return false;
        if (loader.LoadedModel.transform.lossyScale.sqrMagnitude < 0.00001f) return false;

        var zvh = loader.GetComponent<ZapparTargetVisibilityHandler>();
        if (zvh != null && !zvh.IsVisible) return false;

        var mindar = loader.GetComponent<MindARImageTarget>();
        if (mindar != null && !mindar.IsTracked) return false;

        // Check if at least one Renderer is enabled (Vuforia disables Renderer.enabled when lost)
        cachedRenderers.Clear();
        loader.LoadedModel.GetComponentsInChildren(false, cachedRenderers);
        for (int i = 0; i < cachedRenderers.Count; i++)
        {
            if (cachedRenderers[i] != null && cachedRenderers[i].enabled)
            {
                return true;
            }
        }
        return false;
    }
}
