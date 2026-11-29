using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detects when two Wayang cards are scanned simultaneously and smoothly turns
/// their 3D characters to face each other. Automatically spawns at runtime and
/// works across both Zappar (WebGL) and Vuforia (Android) scenes.
/// </summary>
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

    [Tooltip("Optional Y-axis yaw offset (180 since Wayang GLB front faces -Z).")]
    public float modelYawOffset = 180f;

    [Tooltip("Maximum distance (in meters/Unity units) to trigger interaction. Set <= 0 for any distance when 2 cards are visible.")]
    public float maxInteractDistance = 0f;

    [Tooltip("Maximum distance between models to trigger fighting/punching when cards have a bad relationship. Above this distance they face each other in ready stance.")]
    public float combatDistance = 0.65f;

    private static WayangPairInteraction instance;
    private readonly List<RemoteModelLoader> allLoaders = new List<RemoteModelLoader>();
    private readonly List<RemoteModelLoader> visibleLoaders = new List<RemoteModelLoader>();
    private readonly HashSet<RemoteModelLoader> interactingSet = new HashSet<RemoteModelLoader>();
    private float nextRefreshTime = 0f;

    // Track state to auto-hide extra 3D objects when 2 cards are scanned, and restore when separated
    private bool autoHiddenForPair = false;
    private bool wasUserHideState = false;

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
                float distance = Mathf.Sqrt(bestDistSq);

                WayangPuppetAnimator.InteractionState animState;
                if (rel == RelationshipType.Bad)
                {
                    // If close enough (or default interactive distance), engage in combat punching
                    if (combatDistance <= 0f || distance <= combatDistance)
                    {
                        animState = WayangPuppetAnimator.InteractionState.Fighting;
                    }
                    else
                    {
                        // Approaching: prepare combat / flail
                        animState = WayangPuppetAnimator.InteractionState.Fighting;
                    }
                }
                else
                {
                    // Good or neutral relationship: jump happily and flail arms
                    animState = WayangPuppetAnimator.InteractionState.Celebrating;
                }

                SetAnimatorState(bestA, animState, bestB != null && bestB.LoadedModel != null ? bestB.LoadedModel.transform : null);
                SetAnimatorState(bestB, animState, bestA != null && bestA.LoadedModel != null ? bestA.LoadedModel.transform : null);
            }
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
            }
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
