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

    [Header("Pair Interaction Settings")]
    [Tooltip("Rotation smoothing speed when turning to face each other.")]
    public float turnSpeed = 6f;

    [Tooltip("Yaw offset to orient the model's face directly toward the other character. Traditional wayangs face in profile (along model -X). To face the opponent with their face/front in 2D profile, offset yaw by 90 degrees.")]
    public float modelYawOffset = -90f;

    [Tooltip("Maximum distance (in meters/Unity units) to trigger interaction. Set <= 0 for any distance when 2 cards are visible.")]
    public float maxInteractDistance = 0f;

    [Tooltip("Maximum character-scale-normalized distance for punches to land (multiplied by average puppet world scale).")]
    public float strikeReachMultiplier = 3.8f;

    private static WayangPairInteraction instance;
    private readonly List<RemoteModelLoader> allLoaders = new List<RemoteModelLoader>();
    private readonly List<RemoteModelLoader> visibleLoaders = new List<RemoteModelLoader>();
    private readonly HashSet<RemoteModelLoader> interactingSet = new HashSet<RemoteModelLoader>();
    private float nextRefreshTime = 0f;

    // Track state to auto-hide extra 3D objects when 2 cards are scanned, and restore when separated
    private bool autoHiddenForPair = false;
    private bool wasUserHideState = false;

    // Dialogue cooldown tracking
    private float nextDialogueTime = 0f;
    private string lastDialoguePair = "";

    // Stationary tracking for friendly character movement
    private Vector3 lastPosA;
    private Vector3 lastPosB;
    private float stationaryTimer = 0f;
    private float currentApproachFactor = 0f;

    // Synchronized Wayang Kulit duel exchange state (Attacker vs Defender role swapping)
    [Header("Duel Choreography")]
    [Tooltip("Duration in seconds of each attack/defense exchange before the fighters swap roles.")]
    public float duelExchangeDuration = 2.4f;
    private float duelTimer = 0f;
    private string activeDuelPairKey = "";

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

                // Determine relationship interaction
                RelationshipType rel = GetRelationship(bestA.characterName, bestB.characterName);

                WayangPuppetAnimator.InteractionState animState;
                if (rel == RelationshipType.Bad)
                {
                    animState = WayangPuppetAnimator.InteractionState.Fighting;

                    string duelPairKey = string.CompareOrdinal(bestA.characterName, bestB.characterName) <= 0
                        ? $"{bestA.characterName}_{bestB.characterName}"
                        : $"{bestB.characterName}_{bestA.characterName}";

                    if (!string.Equals(activeDuelPairKey, duelPairKey))
                    {
                        activeDuelPairKey = duelPairKey;
                        duelTimer = 0f;
                    }
                    else
                    {
                        duelTimer += Time.deltaTime;
                    }

                    float exchangeDur = Mathf.Max(1.2f, duelExchangeDuration);
                    int exchangeIndex = Mathf.FloorToInt(duelTimer / exchangeDur);
                    float exchangeTime = duelTimer % exchangeDur;
                    bool aIsAttacker = (exchangeIndex % 2) == 0;

                    SetDuelState(bestA, aIsAttacker, exchangeTime, exchangeDur, exchangeIndex, strikeReachMultiplier, bestB.LoadedModel.transform);
                    SetDuelState(bestB, !aIsAttacker, exchangeTime, exchangeDur, exchangeIndex, strikeReachMultiplier, bestA.LoadedModel.transform);
                }
                else
                {
                    // Good or neutral relationship: jump happily and flail arms
                    animState = WayangPuppetAnimator.InteractionState.Celebrating;
                    activeDuelPairKey = "";
                    duelTimer = 0f;
                }

                SetAnimatorState(bestA, animState, bestB != null && bestB.LoadedModel != null ? bestB.LoadedModel.transform : null);
                SetAnimatorState(bestB, animState, bestA != null && bestA.LoadedModel != null ? bestA.LoadedModel.transform : null);

                // If cards have a Good/friendly relationship and are stationary on the table,
                // smoothly step the 3D models closer together!
                if (rel == RelationshipType.Good && bestA.LoadedModel != null && bestB.LoadedModel != null)
                {
                    Vector3 curCardPosA = bestA.transform.position;
                    Vector3 curCardPosB = bestB.transform.position;

                    float moveDist = (curCardPosA - lastPosA).magnitude + (curCardPosB - lastPosB).magnitude;
                    lastPosA = curCardPosA;
                    lastPosB = curCardPosB;

                    // If cards haven't moved more than 3mm this frame, increase stationary timer
                    if (moveDist < 0.003f)
                    {
                        stationaryTimer += Time.deltaTime;
                    }
                    else
                    {
                        stationaryTimer = Mathf.Max(0f, stationaryTimer - Time.deltaTime * 3f);
                    }

                    // Once stationary for > 0.4s, smoothly approach (sliding up to 35% closer together)
                    float targetApproach = (stationaryTimer > 0.4f) ? 0.35f : 0f;
                    currentApproachFactor = Mathf.MoveTowards(currentApproachFactor, targetApproach, Time.deltaTime * 0.6f);

                    Vector3 vecAToB = bestB.transform.position - bestA.transform.position;
                    // Convert approach direction into each model's parent (mountPoint) local space
                    Transform parentA = bestA.LoadedModel.transform.parent != null ? bestA.LoadedModel.transform.parent : bestA.transform;
                    Transform parentB = bestB.LoadedModel.transform.parent != null ? bestB.LoadedModel.transform.parent : bestB.transform;
                    Vector3 localOffsetA = parentA.InverseTransformDirection(vecAToB.normalized) * (vecAToB.magnitude * currentApproachFactor * 0.5f);
                    Vector3 localOffsetB = parentB.InverseTransformDirection((-vecAToB).normalized) * (vecAToB.magnitude * currentApproachFactor * 0.5f);

                    SetApproachOffset(bestA, localOffsetA);
                    SetApproachOffset(bestB, localOffsetB);
                }
                else
                {
                    stationaryTimer = 0f;
                    currentApproachFactor = 0f;
                    SetApproachOffset(bestA, Vector3.zero);
                    SetApproachOffset(bestB, Vector3.zero);
                }

                // Trigger relationship speech bubbles above each character's head
                TriggerRelationshipDialogue(bestA, bestB, rel);
            }
            else
            {
                stationaryTimer = 0f;
                currentApproachFactor = 0f;
                activeDuelPairKey = "";
                duelTimer = 0f;
            }
        }
        else
        {
            stationaryTimer = 0f;
            currentApproachFactor = 0f;
            activeDuelPairKey = "";
            duelTimer = 0f;
        }

        // Auto Hide 3D Objects and dim HUD when 2 cards are scanned/interacting
        bool hasInteractingPair = interactingSet.Count >= 2;
        var hud = ARGuidanceHUD.Instance;
        if (hud != null)
        {
            hud.SetPairInteracting(hasInteractingPair);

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
            else if (!hasInteractingPair && autoHiddenForPair)
            {
                // Restore previous user preference when pair is no longer interacting
                hud.SetHideExtraCardUI(wasUserHideState);
                autoHiddenForPair = false;
            }
        }

        // Reset any character not currently interacting back to NormalInertia
        for (int i = 0; i < allLoaders.Count; i++)
        {
            var loader = allLoaders[i];
            if (loader == null || loader.LoadedModel == null) continue;

            bool isPair = interactingSet.Contains(loader);

            // Pause autoRotate only for characters currently facing each other
            var rod = loader.LoadedModel.GetComponent<RotateOnDrag>();
            if (rod != null)
            {
                rod.autoRotate = !isPair;
            }

            if (!isPair)
            {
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

    private void TriggerRelationshipDialogue(RemoteModelLoader charA, RemoteModelLoader charB, RelationshipType rel)
    {
        if (charA == null || charB == null) return;
        string pairKey = $"{charA.characterName}_{charB.characterName}";

        if (Time.unscaledTime < nextDialogueTime && string.Equals(lastDialoguePair, pairKey)) return;

        lastDialoguePair = pairKey;
        nextDialogueTime = Time.unscaledTime + 5.5f; // Re-trigger cooldown

        GetDialogue(charA.characterName, charB.characterName, rel, out string idA, out string enA, out string jvA);
        GetDialogue(charB.characterName, charA.characterName, rel, out string idB, out string enB, out string jvB);

        ShowBubbleOnCharacter(charA, idA, enA, jvA);
        ShowBubbleOnCharacter(charB, idB, enB, jvB);
    }

    private static void ShowBubbleOnCharacter(RemoteModelLoader loader, string id, string en, string jv)
    {
        if (loader == null || loader.LoadedModel == null) return;
        var bubble = loader.LoadedModel.GetComponent<WayangSpeechBubble>();
        if (bubble == null)
        {
            bubble = loader.LoadedModel.AddComponent<WayangSpeechBubble>();
        }
        bubble.ShowDialogue(id, en, jv, 4.0f);
    }

    private static void GetDialogue(string self, string other, RelationshipType rel, out string id, out string en, out string jv)
    {
        string s = (self ?? "").ToLowerInvariant();
        string o = (other ?? "").ToLowerInvariant();

        if (rel == RelationshipType.Bad)
        {
            if (s.Contains("rahwana"))
            {
                id = "Hahaha! Rasakan murka Dasamuka!";
                en = "Hahaha! Feel the wrath of Dasamuka!";
                jv = "Hahaha! Rasakna dukané Dasamuka!";
            }
            else if (s.Contains("arjuna"))
            {
                id = "Kebenaran takkan pernah kalah, Rahwana!";
                en = "Righteousness will never fall, Rahwana!";
                jv = "Bebener ora bakal sirna, Rahwana!";
            }
            else if (s.Contains("bima"))
            {
                id = "Maju kau, raksasa angkara murka!";
                en = "Face me, demon of wicked greed!";
                jv = "Maju kéné, buta angkara murka!";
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

        // Check if at least one Renderer is enabled (Vuforia disables Renderer.enabled when lost)
        var renderers = loader.LoadedModel.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].enabled)
            {
                return true;
            }
        }
        return false;
    }
}
