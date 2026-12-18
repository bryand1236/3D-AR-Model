using UnityEngine;

/// <summary>
/// Physics-based / inertial Wayang Kulit arm animator for rigged Wayang .glb models.
/// Shoulders and torso stay locked at rest to prevent mesh stretching.
/// The arms respond naturally with 2D pendulum/spring-damper inertia when the wayang is rotated or moved.
/// </summary>
public class WayangPuppetAnimator : MonoBehaviour
{
    public enum InteractionState
    {
        NormalInertia, // Standard loose 2D physics / inertia
        Fighting,      // Bad relationship: rapidly punch and strike at the opponent
        Celebrating,   // Good / neutral relationship: jump happily and wildly flail arms
        Cutscene,      // Pre-fight challenge & acceptance cutscene
        Victory,       // Duel winner triumphant pose
        Defeat         // Duel loser KO collapse pose
    }

    public enum CutscenePose
    {
        Challenge,     // Antagonist steps forward with bold boasting gesture
        WatchReady,    // Protagonist holds calm composed warrior stance
        Accept,        // Protagonist performs Sembah / salute and accepts the challenge
        Coiled         // Coiled Kuda-Kuda crouch right before the opening strike
    }

    [Header("Interaction State")]
    public InteractionState currentInteraction = InteractionState.NormalInertia;

    [Header("Physics & Inertia Tuning")]
    [Tooltip("Spring tightness pulling arms back to their rest hang position.")]
    public float springStiffness = 14f;

    [Tooltip("Damping to settle oscillation naturally.")]
    public float damping = 2.2f;

    [Tooltip("Sensitivity of arm swing to angular rotation of the puppet.")]
    public float angularSensitivity = 2.4f;

    [Tooltip("Sensitivity of arm swing to linear movement/acceleration of the puppet.")]
    public float linearSensitivity = 35f;

    [Tooltip("Maximum swing angle in degrees for upper arms.")]
    public float maxUpperAngle = 80f;

    [Tooltip("Maximum swing angle in degrees for lower arms.")]
    public float maxLowerAngle = 95f;

    [Tooltip("Influence of gravity pulling the arms downward in puppet local space.")]
    public float gravityForce = 9.8f;

    private Transform torso;
    private Transform leftUpperArm;
    private Transform leftLowerArm;
    private Transform rightUpperArm;
    private Transform rightLowerArm;

    private Quaternion torsoRest;
    private Quaternion leftUpperRest;
    private Quaternion leftLowerRest;
    private Quaternion rightUpperRest;
    private Quaternion rightLowerRest;
    private Vector3 modelBaseLocalPos;

    // 2D Swing angle (degrees) and angular velocities for the physics simulation
    private float leftUpperAngle = 0f;
    private float leftUpperVelocity = 0f;
    private float leftLowerAngle = 0f;
    private float leftLowerVelocity = 0f;

    private float rightUpperAngle = 0f;
    private float rightUpperVelocity = 0f;
    private float rightLowerAngle = 0f;
    private float rightLowerVelocity = 0f;

    // Tracking puppet motion
    private Vector3 lastWorldPos;
    private Quaternion lastWorldRot;
    private bool hasLastTransform = false;

    // Action timers
    private float actionTime = 0f;
    private float attackSeed = 0f;
    private Transform combatOpponent = null;
    private float prevCycleTime = 0f;
    private bool hasPrevCycleTime = false;

    // Coordinated duel state driven by WayangPairInteraction
    private bool hasCoordinatedDuel = false;
    private bool isDuelAttacker = true;
    private float coordinatedExchangeTime = 0f;
    private float coordinatedExchangeDuration = 2.4f;
    private int coordinatedExchangeIndex = 0;
    private float strikeReachMultiplier = 5.5f;

    // Combat HP tracking
    public const float MaxCombatHp = 100f;
    public float CurrentHp { get; private set; } = MaxCombatHp;
    private float stateElapsed = 0f;

    // Cutscene pose state
    private CutscenePose activeCutscenePose = CutscenePose.WatchReady;
    private float cutscenePhaseProgress = 0f;

    // Smoothed combat pose channels for fluid phase & role transitions
    private float smoothLeftUpper = 15f;
    private float smoothLeftLower = 55f;
    private float smoothRightUpper = 15f;
    private float smoothRightLower = 55f;
    private float smoothTorsoSway = 0f;
    private float smoothForwardLunge = 0f;
    private float smoothHopY = 0f;

    // Hit reaction state
    private float hitRecoilTimer = 0f;
    private float hitRecoilDuration = 0.16f;
    private Vector3 hitRecoilLocalDir = Vector3.zero;
    private float hitRecoilAmount = 0f;
    private float hitRecoilTilt = 0f;

    private bool isInitialized = false;
    private Renderer[] cachedRenderers;
    private bool hasCachedRenderers = false;

    private void EnsureCachedRenderers()
    {
        if (hasCachedRenderers) return;
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        if (cachedRenderers != null && cachedRenderers.Length > 0)
        {
            hasCachedRenderers = true;
        }
    }

    public void Initialize(string characterName = null)
    {
        modelBaseLocalPos = transform.localPosition;
        attackSeed = Random.Range(0f, 100f);

        // Torso and shoulders stay locked at rest
        torso = FindBone("Torso", "UpperTorso", "LowerTorso", "Body", "Spine", "Chest");
        leftUpperArm = FindBone("LeftUpperArm", "LeftUpperArn", "UpperArm_L", "L_UpperArm");
        leftLowerArm = FindBone("LeftLowerArm", "LeftForearm", "LowerArm_L", "L_Forearm");
        rightUpperArm = FindBone("RightUpperArm", "RightUpperArn", "UpperArm_R", "R_UpperArm");
        rightLowerArm = FindBone("RightLowerArm", "RightForearm", "LowerArm_R", "R_Forearm");

        if (torso == null && leftUpperArm == null && leftLowerArm == null && rightUpperArm == null && rightLowerArm == null)
        {
            isInitialized = false;
            enabled = false;
            return;
        }

        if (torso != null) torsoRest = torso.localRotation;
        if (leftUpperArm != null) leftUpperRest = leftUpperArm.localRotation;
        if (leftLowerArm != null) leftLowerRest = leftLowerArm.localRotation;
        if (rightUpperArm != null) rightUpperRest = rightUpperArm.localRotation;
        if (rightLowerArm != null) rightLowerRest = rightLowerArm.localRotation;

        ResetPhysicsState();

        isInitialized = true;
        enabled = true;
    }

    public void SetInteraction(InteractionState state, Transform opponent = null)
    {
        combatOpponent = opponent;
        if (currentInteraction != state)
        {
            currentInteraction = state;
            stateElapsed = 0f;
            hasPrevCycleTime = false;
            if (state != InteractionState.Fighting)
            {
                hasCoordinatedDuel = false;
            }
            if (state != InteractionState.Celebrating)
            {
                approachOffset = Vector3.zero;
            }
            if (state == InteractionState.NormalInertia)
            {
                hitRecoilTimer = 0f;
                smoothForwardLunge = 0f;
                smoothHopY = 0f;
                smoothTorsoSway = 0f;
                transform.localPosition = modelBaseLocalPos;
                ResetPhysicsState();
            }
        }
    }

    public void ResetCombatHp()
    {
        CurrentHp = MaxCombatHp;
        hitRecoilTimer = 0f;
        hasPrevCycleTime = false;
    }

    public void ApplyCombatDamage(float damage)
    {
        CurrentHp = Mathf.Max(0f, CurrentHp - Mathf.Max(0f, damage));
    }

    /// <summary>
    /// Synchronizes turn-based Attacker vs Defender roles and exchange timing with the partner.
    /// </summary>
    public void SetDuelState(bool isAttacker, float exchangeTime, float exchangeDuration, int exchangeIndex, float reachMultiplier, Transform opponent)
    {
        if (!hasCoordinatedDuel || isDuelAttacker != isAttacker || coordinatedExchangeIndex != exchangeIndex)
        {
            hasPrevCycleTime = false;
        }
        hasCoordinatedDuel = true;
        isDuelAttacker = isAttacker;
        coordinatedExchangeTime = exchangeTime;
        coordinatedExchangeDuration = Mathf.Max(1.2f, exchangeDuration);
        coordinatedExchangeIndex = exchangeIndex;
        strikeReachMultiplier = reachMultiplier;
        combatOpponent = opponent;
    }

    /// <summary>
    /// Sets the dramatic pre-fight cutscene pose and normalized progress (0..1).
    /// </summary>
    public void SetCutsceneState(CutscenePose pose, float phaseProgress, Transform opponent)
    {
        activeCutscenePose = pose;
        cutscenePhaseProgress = Mathf.Clamp01(phaseProgress);
        combatOpponent = opponent;
        currentInteraction = InteractionState.Cutscene;
        hasCoordinatedDuel = false;
        hasPrevCycleTime = false;
    }

    /// <summary>
    /// True while this Wayang is actively ducking/parrying in combat.
    /// </summary>
    public bool IsDodging
    {
        get
        {
            if (currentInteraction != InteractionState.Fighting) return false;

            if (hasCoordinatedDuel)
            {
                if (isDuelAttacker) return false;

                float nt = Mathf.Clamp01(coordinatedExchangeTime / coordinatedExchangeDuration);
                bool slipStrike1 = (coordinatedExchangeIndex % 3 == 1);
                if (slipStrike1 && nt >= 0.12f && nt <= 0.25f) return true;
                if (!slipStrike1 && nt >= 0.27f && nt <= 0.40f) return true;
                if ((coordinatedExchangeIndex % 2 == 0) && nt >= 0.65f && nt <= 0.78f) return true;
                return false;
            }

            float cycleTime = (actionTime + attackSeed) % 1.6f;
            return cycleTime >= 0.72f && cycleTime <= 1.08f;
        }
    }

    /// <summary>
    /// Returns the world-space center of the puppet's torso/chest for combat range and VFX placement.
    /// </summary>
    public Vector3 GetChestWorldPosition()
    {
        EnsureCachedRenderers();
        bool hasBounds = false;
        Bounds combined = default;
        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                Renderer r = cachedRenderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
        }
        if (hasBounds)
        {
            return combined.center;
        }
        if (torso != null)
        {
            return torso.position;
        }
        float scaleY = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.y));
        return transform.position + transform.up * scaleY;
    }

    /// <summary>
    /// Triggers knockback recoil and torso stagger when struck by an opponent's punch.
    /// </summary>
    public void TriggerHitReaction(Vector3 worldHitDirection, bool isHeavy)
    {
        hitRecoilDuration = isHeavy ? 0.22f : 0.16f;
        hitRecoilTimer = hitRecoilDuration;

        float localScaleRef = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.y));
        hitRecoilAmount = (isHeavy ? 0.11f : 0.065f) * localScaleRef;
        hitRecoilTilt = isHeavy ? -18f : -11f;

        Vector3 localDir = transform.parent != null
            ? transform.parent.InverseTransformDirection(worldHitDirection)
            : worldHitDirection;
        localDir.y = 0f;
        if (localDir.sqrMagnitude < 0.0001f)
        {
            localDir = Vector3.right;
        }
        hitRecoilLocalDir = localDir.normalized;
    }

    private void ResetPhysicsState()
    {
        leftUpperAngle = 0f;
        leftUpperVelocity = 0f;
        leftLowerAngle = 0f;
        leftLowerVelocity = 0f;

        rightUpperAngle = 0f;
        rightUpperVelocity = 0f;
        rightLowerAngle = 0f;
        rightLowerVelocity = 0f;

        hasLastTransform = false;
    }

    private Transform FindBone(params string[] candidateNames)
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int c = 0; c < candidateNames.Length; c++)
        {
            string target = candidateNames[c];
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].name, target, System.StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
        }
        return null;
    }

    private bool IsModelVisible()
    {
        EnsureCachedRenderers();
        if (cachedRenderers == null || cachedRenderers.Length == 0) return true;
        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r != null && r.enabled && r.gameObject.activeInHierarchy) return true;
        }
        return false;
    }

    void OnEnable()
    {
        ResetPhysicsState();
    }

    void LateUpdate()
    {
        if (!isInitialized || !IsModelVisible()) return;

        float dt = Time.deltaTime;
        if (dt <= 0.0001f || dt > 0.1f)
        {
            dt = 0.016f; // Clamp large delta times (e.g., during lag spikes or pausing)
        }

        actionTime += dt;
        stateElapsed += dt;

        // Torso remains firmly locked at rest to prevent mesh stretching
        if (torso != null)
        {
            torso.localRotation = torsoRest;
        }

        if (currentInteraction == InteractionState.Fighting)
        {
            UpdateFighting(dt);
        }
        else if (currentInteraction == InteractionState.Cutscene)
        {
            UpdateCutscene(dt);
        }
        else if (currentInteraction == InteractionState.Victory)
        {
            UpdateVictory(dt);
        }
        else if (currentInteraction == InteractionState.Defeat)
        {
            UpdateDefeat(dt);
        }
        else if (currentInteraction == InteractionState.Celebrating)
        {
            UpdateCelebrating(dt);
        }
        else
        {
            UpdateNormalInertia(dt);
        }
    }

    private void UpdateVictory(float dt)
    {
        // Triumphant raised arms + proud warrior hops
        float t = stateElapsed;
        float cheerWave = Mathf.Sin(t * 5.5f);
        float hop = Mathf.Abs(Mathf.Sin(t * 4.2f)) * 0.085f;

        float targetLeftUpper = 78f + cheerWave * 10f;
        float targetLeftLower = 24f + cheerWave * 8f;
        float targetRightUpper = 112f + cheerWave * 12f;
        float targetRightLower = 18f - cheerWave * 6f;
        float targetTorsoSway = -6f + cheerWave * 3f;

        ApplySmoothedPose(dt, targetLeftUpper, targetLeftLower, targetRightUpper, targetRightLower, targetTorsoSway, 0.04f, hop, 14f, 12f);
    }

    private void UpdateDefeat(float dt)
    {
        // Dramatic KO slump onto the card with limp arms
        float settle = Mathf.Clamp01(stateElapsed / 0.45f);
        float ease = 1f - Mathf.Pow(1f - settle, 3f);

        float targetLeftUpper = Mathf.Lerp(24f, -26f, ease);
        float targetLeftLower = Mathf.Lerp(55f, 18f, ease);
        float targetRightUpper = Mathf.Lerp(24f, -26f, ease);
        float targetRightLower = Mathf.Lerp(55f, 18f, ease);
        float targetTorsoSway = Mathf.Lerp(-8f, -52f, ease);
        float targetForwardLunge = Mathf.Lerp(0f, -0.16f, ease);
        float targetHopY = Mathf.Lerp(0.02f, -0.08f, ease);

        ApplySmoothedPose(dt, targetLeftUpper, targetLeftLower, targetRightUpper, targetRightLower, targetTorsoSway, targetForwardLunge, targetHopY, 10f, 9f);
    }

    private void ApplySmoothedPose(
        float dt,
        float targetLeftUpper, float targetLeftLower,
        float targetRightUpper, float targetRightLower,
        float targetTorsoSway, float targetForwardLunge, float targetHopY,
        float armSpeed, float moveSpeed)
    {
        float armBlend = 1f - Mathf.Exp(-armSpeed * dt);
        float moveBlend = 1f - Mathf.Exp(-moveSpeed * dt);

        smoothLeftUpper = Mathf.Lerp(smoothLeftUpper, targetLeftUpper, armBlend);
        smoothLeftLower = Mathf.Lerp(smoothLeftLower, targetLeftLower, armBlend);
        smoothRightUpper = Mathf.Lerp(smoothRightUpper, targetRightUpper, armBlend);
        smoothRightLower = Mathf.Lerp(smoothRightLower, targetRightLower, armBlend);
        smoothTorsoSway = Mathf.Lerp(smoothTorsoSway, targetTorsoSway, armBlend);
        smoothForwardLunge = Mathf.Lerp(smoothForwardLunge, targetForwardLunge, moveBlend);
        smoothHopY = Mathf.Lerp(smoothHopY, targetHopY, moveBlend);

        float localScaleRef = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.y));
        Vector3 localForward = GetLocalDirectionToOpponent();

        transform.localPosition = modelBaseLocalPos
            + localForward * (smoothForwardLunge * localScaleRef)
            + new Vector3(0f, smoothHopY * localScaleRef, 0f);

        if (torso != null)
        {
            torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, smoothTorsoSway);
        }

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, -smoothLeftUpper);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, smoothLeftLower);
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, smoothRightUpper);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -smoothRightLower);
        }
    }

    private void UpdateCutscene(float dt)
    {
        float p = cutscenePhaseProgress;
        float targetLeftUpper = 24f;
        float targetLeftLower = 62f;
        float targetRightUpper = 24f;
        float targetRightLower = 62f;
        float targetTorsoSway = 0f;
        float targetForwardLunge = 0f;
        float targetHopY = 0f;

        if (activeCutscenePose == CutscenePose.Challenge)
        {
            // Antagonist boasts and points boldly toward the hero
            float emphasis = Mathf.Sin(p * Mathf.PI * 2f) * 0.5f + 0.5f;
            float rise = Mathf.Sin(Mathf.Min(1f, p * 1.4f) * Mathf.PI * 0.5f);
            targetRightUpper = Mathf.Lerp(26f, 82f, rise) + emphasis * 8f;
            targetRightLower = Mathf.Lerp(64f, 18f, rise);
            targetLeftUpper = 38f + emphasis * 8f;
            targetLeftLower = 74f;
            targetTorsoSway = -8f * rise;
            targetForwardLunge = 0.09f * rise;
            targetHopY = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2f)) * 0.03f;
        }
        else if (activeCutscenePose == CutscenePose.WatchReady)
        {
            // Calm, composed satria stance sizing up the antagonist
            float breathe = Mathf.Sin(p * Mathf.PI * 2f);
            targetLeftUpper = 26f + breathe * 3f;
            targetLeftLower = 68f;
            targetRightUpper = 18f - breathe * 3f;
            targetRightLower = 64f;
            targetTorsoSway = -2f;
            targetForwardLunge = -0.02f;
            targetHopY = breathe * 0.01f;
        }
        else if (activeCutscenePose == CutscenePose.Accept)
        {
            // Dignified warrior Sembah bow then crisp Kuda-Kuda readiness
            if (p < 0.45f)
            {
                float bow = Mathf.Sin((p / 0.45f) * Mathf.PI);
                targetLeftUpper = Mathf.Lerp(24f, 54f, bow);
                targetLeftLower = Mathf.Lerp(64f, 82f, bow);
                targetRightUpper = Mathf.Lerp(22f, 54f, bow);
                targetRightLower = Mathf.Lerp(64f, 82f, bow);
                targetTorsoSway = 8f * bow;
                targetForwardLunge = 0.02f;
                targetHopY = 0.02f * bow;
            }
            else
            {
                float snap = Mathf.Sin(((p - 0.45f) / 0.55f) * Mathf.PI * 0.5f);
                targetLeftUpper = Mathf.Lerp(28f, 44f, snap);
                targetLeftLower = Mathf.Lerp(66f, 76f, snap);
                targetRightUpper = Mathf.Lerp(24f, 34f, snap);
                targetRightLower = Mathf.Lerp(66f, 78f, snap);
                targetTorsoSway = 3f * snap;
                targetForwardLunge = Mathf.Lerp(0.02f, 0.08f, snap);
                targetHopY = Mathf.Sin(((p - 0.45f) / 0.55f) * Mathf.PI) * 0.055f;
            }
        }
        else // CutscenePose.Coiled
        {
            // Intense Kuda-Kuda coil right before the opening Sabetan lunge
            float coil = Mathf.Sin(p * Mathf.PI * 0.5f);
            targetLeftUpper = Mathf.Lerp(32f, 44f, coil);
            targetLeftLower = 74f;
            targetRightUpper = Mathf.Lerp(24f, -12f, coil);
            targetRightLower = 82f;
            targetTorsoSway = -6f * coil;
            targetForwardLunge = -0.05f * coil;
            targetHopY = 0.025f * coil;
        }

        float armBlend = 1f - Mathf.Exp(-14f * dt);
        float moveBlend = 1f - Mathf.Exp(-12f * dt);

        smoothLeftUpper = Mathf.Lerp(smoothLeftUpper, targetLeftUpper, armBlend);
        smoothLeftLower = Mathf.Lerp(smoothLeftLower, targetLeftLower, armBlend);
        smoothRightUpper = Mathf.Lerp(smoothRightUpper, targetRightUpper, armBlend);
        smoothRightLower = Mathf.Lerp(smoothRightLower, targetRightLower, armBlend);
        smoothTorsoSway = Mathf.Lerp(smoothTorsoSway, targetTorsoSway, armBlend);
        smoothForwardLunge = Mathf.Lerp(smoothForwardLunge, targetForwardLunge, moveBlend);
        smoothHopY = Mathf.Lerp(smoothHopY, targetHopY, moveBlend);

        float localScaleRef = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.y));
        Vector3 localForward = GetLocalDirectionToOpponent();

        transform.localPosition = modelBaseLocalPos
            + localForward * (smoothForwardLunge * localScaleRef)
            + new Vector3(0f, smoothHopY * localScaleRef, 0f);

        if (torso != null)
        {
            torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, smoothTorsoSway);
        }

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, -smoothLeftUpper);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, smoothLeftLower);
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, smoothRightUpper);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -smoothRightLower);
        }
    }

    private void UpdateFighting(float dt)
    {
        // Authentic Wayang Kulit Perang Kembang / Sabetan profile combat:
        // One Wayang takes the aggressive Attacker role while the partner holds defensive Tangkisan guard,
        // ducks/parries (Endha), and recoils from landed hits — then both fighters swap roles each exchange.

        float cycleDuration = hasCoordinatedDuel ? coordinatedExchangeDuration : 2.4f;
        float cycleTime = hasCoordinatedDuel
            ? Mathf.Clamp(coordinatedExchangeTime, 0f, cycleDuration)
            : ((actionTime + attackSeed) % cycleDuration);
        float nt = cycleTime / cycleDuration;

        // Only the active Attacker (or standalone fighter) fires strike impact checks at peak frames
        if (hasPrevCycleTime && (!hasCoordinatedDuel || isDuelAttacker))
        {
            float prevNt = prevCycleTime / cycleDuration;
            if (CrossedCyclePeak(prevNt, nt, 0.175f))
                EvaluateStrikeImpact(true, false, 0.12f);   // Strike 1: Sabetan Jab
            else if (CrossedCyclePeak(prevNt, nt, 0.335f))
                EvaluateStrikeImpact(false, false, 0.10f);  // Strike 2: Whip Cross
            else if (CrossedCyclePeak(prevNt, nt, 0.540f))
                EvaluateStrikeImpact(false, true, 0.20f);   // Strike 3: Acrobatic Flying Smash
            else if (CrossedCyclePeak(prevNt, nt, 0.715f))
                EvaluateStrikeImpact(true, true, 0.06f);    // Strike 4: Closing Hook
        }
        prevCycleTime = cycleTime;
        hasPrevCycleTime = true;

        float targetLeftUpper;
        float targetLeftLower;
        float targetRightUpper;
        float targetRightLower;
        float targetTorsoSway;
        float targetForwardLunge;
        float targetHopY;

        if (!hasCoordinatedDuel || isDuelAttacker)
        {
            EvaluateAttackerPose(nt, out targetLeftUpper, out targetLeftLower, out targetRightUpper, out targetRightLower, out targetTorsoSway, out targetForwardLunge, out targetHopY);

            // Some puppets (e.g. Rahwana) are rigged with only a right arm; route left-arm strikes to the right arm
            if (leftUpperArm == null && leftLowerArm == null && (rightUpperArm != null || rightLowerArm != null))
            {
                if ((nt >= 0.10f && nt < 0.26f) || (nt >= 0.64f && nt < 0.80f))
                {
                    targetRightUpper = targetLeftUpper;
                    targetRightLower = targetLeftLower;
                }
            }
        }
        else
        {
            EvaluateDefenderPose(nt, coordinatedExchangeIndex, out targetLeftUpper, out targetLeftLower, out targetRightUpper, out targetRightLower, out targetTorsoSway, out targetForwardLunge, out targetHopY);
        }

        // Smoothly interpolate toward target angles/position so role swaps and phase transitions feel fluid
        float armBlend = 1f - Mathf.Exp(-24f * dt);
        float moveBlend = 1f - Mathf.Exp(-16f * dt);

        smoothLeftUpper = Mathf.Lerp(smoothLeftUpper, targetLeftUpper, armBlend);
        smoothLeftLower = Mathf.Lerp(smoothLeftLower, targetLeftLower, armBlend);
        smoothRightUpper = Mathf.Lerp(smoothRightUpper, targetRightUpper, armBlend);
        smoothRightLower = Mathf.Lerp(smoothRightLower, targetRightLower, armBlend);
        smoothTorsoSway = Mathf.Lerp(smoothTorsoSway, targetTorsoSway, armBlend);
        smoothForwardLunge = Mathf.Lerp(smoothForwardLunge, targetForwardLunge, moveBlend);
        smoothHopY = Mathf.Lerp(smoothHopY, targetHopY, moveBlend);

        // Decay defender hit reaction recoil
        Vector3 recoilOffset = Vector3.zero;
        float recoilSway = 0f;
        if (hitRecoilTimer > 0f)
        {
            hitRecoilTimer = Mathf.Max(0f, hitRecoilTimer - dt);
            float recoilPhase = Mathf.Sin((hitRecoilTimer / hitRecoilDuration) * Mathf.PI);
            recoilOffset = hitRecoilLocalDir * (hitRecoilAmount * recoilPhase);
            recoilSway = hitRecoilTilt * recoilPhase;
        }

        // Torso rotation in 2D plane (Z axis)
        if (torso != null)
        {
            torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, smoothTorsoSway + recoilSway);
        }

        // Position offset: scale-aware lunge directly toward/away from opponent + vertical puppet bounce/flight + hit recoil
        float localScaleRef = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.y));
        Vector3 localForward = GetLocalDirectionToOpponent();
        transform.localPosition = modelBaseLocalPos
            + localForward * (smoothForwardLunge * localScaleRef)
            + new Vector3(0f, smoothHopY * localScaleRef, 0f)
            + recoilOffset;

        // Apply authentic 2D profile rotations to arms (rotation around Z axis in-plane)
        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, -smoothLeftUpper);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, smoothLeftLower);
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, smoothRightUpper);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -smoothRightLower);
        }
    }

    private static void EvaluateAttackerPose(
        float nt,
        out float leftUpper, out float leftLower,
        out float rightUpper, out float rightLower,
        out float torsoSway, out float forwardLunge, out float hopY)
    {
        if (nt < 0.10f) // Kuda-Kuda Coil & Windup
        {
            float p = Mathf.Sin((nt / 0.10f) * Mathf.PI * 0.5f);
            leftUpper = Mathf.Lerp(20f, 44f, p);
            leftLower = Mathf.Lerp(58f, 70f, p);
            rightUpper = Mathf.Lerp(18f, -14f, p);
            rightLower = Mathf.Lerp(58f, 82f, p);
            torsoSway = -6f * p;
            forwardLunge = -0.06f * p;
            hopY = 0.03f * p;
        }
        else if (nt < 0.26f) // Strike 1: Sabetan Snap Jab + Arch Hop
        {
            float p = Mathf.Sin(((nt - 0.10f) / 0.16f) * Mathf.PI);
            leftUpper = Mathf.Lerp(36f, 86f, p);
            leftLower = Mathf.Lerp(68f, 6f, p);
            rightUpper = 8f;
            rightLower = 74f;
            torsoSway = p * 9f;
            forwardLunge = Mathf.Lerp(0.02f, 0.17f, p);
            hopY = p * 0.055f;
        }
        else if (nt < 0.42f) // Strike 2: Double-Whip Rear Cross
        {
            float p = Mathf.Sin(((nt - 0.26f) / 0.16f) * Mathf.PI);
            rightUpper = Mathf.Lerp(14f, 88f, p);
            rightLower = Mathf.Lerp(72f, 5f, p);
            leftUpper = 24f;
            leftLower = 72f;
            torsoSway = p * 11f;
            forwardLunge = Mathf.Lerp(0.05f, 0.19f, p);
            hopY = p * 0.045f;
        }
        else if (nt < 0.64f) // Strike 3: Acrobatic Flying Leap & Overhead/Uppercut Smash
        {
            float seg = (nt - 0.42f) / 0.22f;
            if (seg < 0.35f) // Soar upward & coil overhead
            {
                float upP = seg / 0.35f;
                rightUpper = Mathf.Lerp(24f, 114f, upP);
                rightLower = Mathf.Lerp(65f, 38f, upP);
                leftUpper = Mathf.Lerp(22f, 58f, upP);
                leftLower = 68f;
                torsoSway = Mathf.Lerp(0f, -9f, upP);
                forwardLunge = Mathf.Lerp(0.04f, 0.10f, upP);
                hopY = Mathf.Sin(upP * Mathf.PI * 0.5f) * 0.17f;
            }
            else // Slam downward & forward into heavy clash
            {
                float slamP = (seg - 0.35f) / 0.65f;
                float snap = Mathf.Sin(Mathf.Min(1f, slamP * 1.35f) * Mathf.PI);
                rightUpper = Mathf.Lerp(114f, 82f, slamP);
                rightLower = Mathf.Lerp(38f, 10f, snap);
                leftUpper = 30f;
                leftLower = 66f;
                torsoSway = Mathf.Lerp(-6f, 14f, snap);
                forwardLunge = Mathf.Lerp(0.10f, 0.23f, snap);
                hopY = Mathf.Lerp(0.17f, 0.01f, slamP);
            }
        }
        else if (nt < 0.80f) // Strike 4: Follow-Up Rapid Hook
        {
            float p = Mathf.Sin(((nt - 0.64f) / 0.16f) * Mathf.PI);
            leftUpper = Mathf.Lerp(22f, 76f, p);
            leftLower = Mathf.Lerp(68f, 44f, p);
            rightUpper = 24f;
            rightLower = 68f;
            torsoSway = p * 10f;
            forwardLunge = Mathf.Lerp(0.04f, 0.14f, p);
            hopY = p * 0.035f;
        }
        else // Tancep Spring-Back & Proud Ready Stance before swapping to Defender
        {
            float seg = (nt - 0.80f) / 0.20f;
            float arc = Mathf.Sin(seg * Mathf.PI);
            leftUpper = Mathf.Lerp(34f, 32f, seg);
            leftLower = Mathf.Lerp(62f, 78f, seg);
            rightUpper = Mathf.Lerp(20f, 24f, seg);
            rightLower = Mathf.Lerp(62f, 76f, seg);
            torsoSway = Mathf.Lerp(4f, -3f, seg);
            forwardLunge = Mathf.Lerp(0.08f, -0.02f, seg);
            hopY = arc * 0.07f;
        }
    }

    private static void EvaluateDefenderPose(
        float nt, int exchangeIndex,
        out float leftUpper, out float leftLower,
        out float rightUpper, out float rightLower,
        out float torsoSway, out float forwardLunge, out float hopY)
    {
        bool slipStrike1 = (exchangeIndex % 3 == 1);
        bool parryStrike4 = (exchangeIndex % 2 == 0);

        // Subtle rhythmic Javanese pencak/tangkisan footwork bob
        float guardPulse = Mathf.Sin(nt * Mathf.PI * 6f) * 0.012f;

        if (slipStrike1 && nt >= 0.10f && nt <= 0.26f) // Quick Endha Back-Slip against Strike 1
        {
            float p = Mathf.Sin(((nt - 0.10f) / 0.16f) * Mathf.PI);
            leftUpper = 38f + p * 14f;
            leftLower = 82f;
            rightUpper = 24f + p * 10f;
            rightLower = 78f;
            torsoSway = -15f * p;
            forwardLunge = -0.11f * p;
            hopY = -0.03f * p;
        }
        else if (!slipStrike1 && nt >= 0.25f && nt <= 0.42f) // Low Endha Duck under Strike 2
        {
            float p = Mathf.Sin(((nt - 0.25f) / 0.17f) * Mathf.PI);
            leftUpper = 42f + p * 16f;
            leftLower = 84f;
            rightUpper = 28f + p * 12f;
            rightLower = 80f;
            torsoSway = -16f * p;
            forwardLunge = -0.10f * p;
            hopY = -0.095f * p;
        }
        else if (nt >= 0.43f && nt <= 0.64f) // High Cross-Arm Tangkisan Brace against Flying Smash
        {
            float p = Mathf.Sin(((nt - 0.43f) / 0.21f) * Mathf.PI);
            leftUpper = Mathf.Lerp(36f, 54f, p);
            leftLower = 86f;
            rightUpper = Mathf.Lerp(26f, 46f, p);
            rightLower = 84f;
            torsoSway = -6f - p * 4f;
            forwardLunge = -0.04f - p * 0.03f;
            hopY = -0.03f * p;
        }
        else if (parryStrike4 && nt >= 0.64f && nt <= 0.80f) // Sharp Forearm Parry & Check against Strike 4
        {
            float p = Mathf.Sin(((nt - 0.64f) / 0.16f) * Mathf.PI);
            leftUpper = Mathf.Lerp(34f, 64f, p);
            leftLower = Mathf.Lerp(78f, 66f, p);
            rightUpper = 28f;
            rightLower = 76f;
            torsoSway = p * 5f;
            forwardLunge = Mathf.Lerp(-0.03f, 0.05f, p);
            hopY = p * 0.025f;
        }
        else if (nt > 0.80f) // Coiling forward into Kuda-Kuda ready to become the next Attacker
        {
            float seg = (nt - 0.80f) / 0.20f;
            float arc = Mathf.Sin(seg * Mathf.PI);
            leftUpper = Mathf.Lerp(36f, 38f, seg);
            leftLower = Mathf.Lerp(80f, 68f, seg);
            rightUpper = Mathf.Lerp(26f, -8f, seg);
            rightLower = Mathf.Lerp(78f, 80f, seg);
            torsoSway = Mathf.Lerp(-5f, -4f, seg);
            forwardLunge = Mathf.Lerp(-0.04f, 0.02f, seg);
            hopY = arc * 0.045f;
        }
        else // Alert Tangkisan Guard Stance
        {
            leftUpper = 36f;
            leftLower = 82f;
            rightUpper = 24f;
            rightLower = 78f;
            torsoSway = -4f;
            forwardLunge = -0.03f;
            hopY = guardPulse;
        }
    }

    private Vector3 GetLocalDirectionToOpponent()
    {
        if (combatOpponent == null || transform.parent == null)
        {
            return Vector3.right;
        }

        Vector3 baseWorld = transform.parent.TransformPoint(modelBaseLocalPos);
        Vector3 cardUp = transform.parent.up.sqrMagnitude > 0.001f ? transform.parent.up.normalized : Vector3.up;
        Vector3 toOtherWorld = Vector3.ProjectOnPlane(combatOpponent.position - baseWorld, cardUp);
        if (toOtherWorld.sqrMagnitude < 0.0001f)
        {
            return Vector3.right;
        }

        Vector3 localDir = transform.parent.InverseTransformDirection(toOtherWorld.normalized);
        localDir.y = 0f;
        return localDir.sqrMagnitude > 0.0001f ? localDir.normalized : Vector3.right;
    }

    private static bool CrossedCyclePeak(float prevTime, float currTime, float peakTime)
    {
        if (currTime >= prevTime)
        {
            return prevTime < peakTime && currTime >= peakTime;
        }
        return prevTime < peakTime || currTime >= peakTime;
    }

    private void EvaluateStrikeImpact(bool useLeftArm, bool isHeavy, float verticalImpactBias)
    {
        if (combatOpponent == null || !combatOpponent.gameObject.activeInHierarchy) return;

        WayangPuppetAnimator oppAnim = combatOpponent.GetComponent<WayangPuppetAnimator>();
        Vector3 attackerChest = GetChestWorldPosition();
        Vector3 targetChest = oppAnim != null ? oppAnim.GetChestWorldPosition() : combatOpponent.position;

        float selfScale = Mathf.Max(0.05f, Mathf.Abs(transform.lossyScale.y));
        float oppScale = Mathf.Max(0.05f, Mathf.Abs(combatOpponent.lossyScale.y));
        float avgScale = (selfScale + oppScale) * 0.5f;

        Vector3 fistPos = GetStrikeFistWorldPosition(useLeftArm, attackerChest, selfScale);
        float charDist = Vector3.Distance(attackerChest, targetChest);
        float fistDist = Vector3.Distance(fistPos, targetChest);

        // Scale-aware reach check (works across MainARScene 0.1x and ZapparARScene 1.0x)
        bool withinReach = strikeReachMultiplier <= 0f
            || charDist <= strikeReachMultiplier * avgScale
            || fistDist <= (strikeReachMultiplier * 0.74f) * avgScale;
        if (!withinReach || (oppAnim != null && oppAnim.IsDodging))
        {
            if (ARAudioManager.Instance != null)
            {
                ARAudioManager.Instance.PlayPunchWhoosh();
            }
            return;
        }

        Vector3 hitDir = targetChest - attackerChest;
        if (hitDir.sqrMagnitude < 0.0001f) hitDir = transform.right;
        hitDir.Normalize();

        Vector3 impactPos = Vector3.Lerp(targetChest, fistPos, 0.30f);
        impactPos += Vector3.up * (verticalImpactBias * avgScale);

        // Nudge slightly toward camera so burst isn't occluded behind flat 2D puppet planes
        Transform cam = FaceCamera.MainCameraTransform;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        if (cam != null)
        {
            impactPos -= cam.forward * (0.08f * avgScale);
        }

        float damage = isHeavy ? Random.Range(21f, 29f) : Random.Range(12f, 18f);
        bool isKnockout = false;
        if (oppAnim != null)
        {
            oppAnim.ApplyCombatDamage(damage);
            isKnockout = oppAnim.CurrentHp <= 0.01f;
            oppAnim.TriggerHitReaction(hitDir, isHeavy || isKnockout);
        }

        WayangCombatVFX.PlayHitEffect(impactPos, hitDir, avgScale, isHeavy || isKnockout);

        if (ARAudioManager.Instance != null)
        {
            ARAudioManager.Instance.PlayPunchHit(isHeavy || isKnockout);
        }

        if (oppAnim != null && WayangPairInteraction.Instance != null)
        {
            WayangPairInteraction.Instance.ReportCombatHit(this, oppAnim);
        }
    }

    private Vector3 GetStrikeFistWorldPosition(bool useLeftArm, Vector3 fallbackChest, float selfScale)
    {
        Transform arm = useLeftArm
            ? (leftLowerArm != null ? leftLowerArm : (leftUpperArm != null ? leftUpperArm : (rightLowerArm != null ? rightLowerArm : rightUpperArm)))
            : (rightLowerArm != null ? rightLowerArm : (rightUpperArm != null ? rightUpperArm : (leftLowerArm != null ? leftLowerArm : leftUpperArm)));

        if (arm == null) return fallbackChest;
        return arm.position + arm.up * (0.38f * selfScale);
    }

    /// <summary>
    /// Applies an intended 3D rotation defined in character model coordinates onto a bone,
    /// regardless of how the bone was rigged or rolled in the glTF/Blender armature.
    /// </summary>
    private void ApplyModelSpaceRotation(Transform bone, Quaternion restLocalRot, Quaternion modelSpaceOffset)
    {
        if (bone == null) return;
        Transform parent = bone.parent != null ? bone.parent : transform;

        // Convert the model space offset into bone's local rotation space:
        // targetWorld = character.rotation * modelSpaceOffset * (character.rotation^-1 * restWorld)
        Quaternion restWorld = parent.rotation * restLocalRot;
        Quaternion deltaWorld = transform.rotation * modelSpaceOffset * Quaternion.Inverse(transform.rotation);
        Quaternion targetWorld = deltaWorld * restWorld;

        bone.localRotation = Quaternion.Inverse(parent.rotation) * targetWorld;
    }

    // Approach offset applied when stationary cards interact
    private Vector3 approachOffset = Vector3.zero;

    public void SetApproachOffset(Vector3 offset)
    {
        approachOffset = offset;
    }

    private void UpdateCelebrating(float dt)
    {
        // Authentic Javanese Wayang Kulit / Tari Bambangan celebratory dance (Beksan & Srisig):
        // Flowing asymmetrical arm sweeps, respectful Sembah greeting bow, and light rhythmic puppet hops.
        float danceDuration = 3.2f;
        float phaseOffset = (attackSeed % 1f) * 0.35f;
        float danceTime = (actionTime + phaseOffset) % danceDuration;
        float nt = danceTime / danceDuration;

        float targetLeftUpper;
        float targetLeftLower;
        float targetRightUpper;
        float targetRightLower;
        float targetTorsoSway;
        float targetSwayForward;
        float targetHopY;

        if (nt < 0.25f) // Beat 1: Graceful Sembah Greeting & Gentle Rise
        {
            float seg = nt / 0.25f;
            float arch = Mathf.Sin(seg * Mathf.PI);
            targetLeftUpper = Mathf.Lerp(24f, 48f, arch);
            targetLeftLower = Mathf.Lerp(56f, 76f, arch);
            targetRightUpper = Mathf.Lerp(24f, 48f, arch);
            targetRightLower = Mathf.Lerp(56f, 76f, arch);
            targetTorsoSway = arch * 7f; // Gentle bow forward
            targetSwayForward = arch * 0.04f;
            targetHopY = Mathf.Abs(Mathf.Sin(seg * Mathf.PI * 2f)) * 0.045f;
        }
        else if (nt < 0.55f) // Beat 2: Left High Ngrayung Sweep + Srisig Double-Step
        {
            float seg = (nt - 0.25f) / 0.30f;
            float arch = Mathf.Sin(seg * Mathf.PI);
            targetLeftUpper = Mathf.Lerp(26f, 74f, arch);
            targetLeftLower = Mathf.Lerp(60f, 18f, arch);
            targetRightUpper = Mathf.Lerp(22f, 16f, arch);
            targetRightLower = Mathf.Lerp(56f, 74f, arch);
            targetTorsoSway = -arch * 6f;
            targetSwayForward = Mathf.Sin(seg * Mathf.PI * 2f) * 0.035f;
            targetHopY = Mathf.Abs(Mathf.Sin(seg * Mathf.PI * 2f)) * 0.075f;
        }
        else if (nt < 0.82f) // Beat 3: Right High Sweep + Joyful Leap
        {
            float seg = (nt - 0.55f) / 0.27f;
            float arch = Mathf.Sin(seg * Mathf.PI);
            targetRightUpper = Mathf.Lerp(24f, 76f, arch);
            targetRightLower = Mathf.Lerp(60f, 16f, arch);
            targetLeftUpper = Mathf.Lerp(22f, 18f, arch);
            targetLeftLower = Mathf.Lerp(58f, 76f, arch);
            targetTorsoSway = arch * 5f;
            targetSwayForward = -Mathf.Sin(seg * Mathf.PI * 2f) * 0.035f;
            targetHopY = arch * 0.11f; // Joyful celebratory lift
        }
        else // Beat 4: Harmonious Double-Arm Flourish & Settle
        {
            float seg = (nt - 0.82f) / 0.18f;
            float arch = Mathf.Sin(seg * Mathf.PI);
            targetLeftUpper = Mathf.Lerp(24f, 52f, arch);
            targetLeftLower = Mathf.Lerp(54f, 38f, arch);
            targetRightUpper = Mathf.Lerp(24f, 52f, arch);
            targetRightLower = Mathf.Lerp(54f, 38f, arch);
            targetTorsoSway = Mathf.Sin(seg * Mathf.PI * 2f) * 4f;
            targetSwayForward = 0f;
            targetHopY = Mathf.Abs(Mathf.Sin(seg * Mathf.PI * 2f)) * 0.05f;
        }

        // Single-arm rigs (e.g. Rahwana) mirror left-arm sweeps onto the active right arm
        if (leftUpperArm == null && leftLowerArm == null && (rightUpperArm != null || rightLowerArm != null))
        {
            if (nt >= 0.25f && nt < 0.55f)
            {
                targetRightUpper = targetLeftUpper;
                targetRightLower = targetLeftLower;
            }
        }

        float armBlend = 1f - Mathf.Exp(-12f * dt);
        float moveBlend = 1f - Mathf.Exp(-10f * dt);

        smoothLeftUpper = Mathf.Lerp(smoothLeftUpper, targetLeftUpper, armBlend);
        smoothLeftLower = Mathf.Lerp(smoothLeftLower, targetLeftLower, armBlend);
        smoothRightUpper = Mathf.Lerp(smoothRightUpper, targetRightUpper, armBlend);
        smoothRightLower = Mathf.Lerp(smoothRightLower, targetRightLower, armBlend);
        smoothTorsoSway = Mathf.Lerp(smoothTorsoSway, targetTorsoSway, armBlend);
        smoothForwardLunge = Mathf.Lerp(smoothForwardLunge, targetSwayForward, moveBlend);
        smoothHopY = Mathf.Lerp(smoothHopY, targetHopY, moveBlend);

        float localScaleRef = Mathf.Max(0.05f, Mathf.Abs(transform.localScale.y));
        Vector3 localForward = GetLocalDirectionToOpponent();

        transform.localPosition = modelBaseLocalPos
            + approachOffset
            + localForward * (smoothForwardLunge * localScaleRef)
            + new Vector3(0f, smoothHopY * localScaleRef, 0f);

        if (torso != null)
        {
            torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, smoothTorsoSway);
        }

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, -smoothLeftUpper);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, Mathf.Clamp(smoothLeftLower, 10f, 82f));
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, smoothRightUpper);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -Mathf.Clamp(smoothRightLower, 10f, 82f));
        }
    }

    private void UpdateNormalInertia(float dt)
    {
        // Calculate motion delta of the character in local space
        float angularDeltaYaw = 0f;
        float linearDeltaX = 0f;

        if (hasLastTransform)
        {
            // Angular delta: yaw around the root's up vector (Y axis) or roll (Z axis)
            Quaternion deltaRot = Quaternion.Inverse(lastWorldRot) * transform.rotation;
            deltaRot.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;

            // Project rotation onto local Y axis (horizontal turn) and local Z axis (in-plane tilt)
            float yawComponent = Vector3.Dot(axis, Vector3.up) * angle;
            float rollComponent = Vector3.Dot(axis, Vector3.forward) * angle;

            // Inertia acts against the rotation direction
            angularDeltaYaw = (yawComponent * 0.7f + rollComponent * 1.0f) * angularSensitivity;

            // Linear delta in local X axis (lateral movement perpendicular to puppet facing)
            Vector3 worldLinearDelta = transform.position - lastWorldPos;
            Vector3 localLinearDelta = transform.InverseTransformVector(worldLinearDelta);
            linearDeltaX = localLinearDelta.x * linearSensitivity;
        }

        lastWorldPos = transform.position;
        lastWorldRot = transform.rotation;
        hasLastTransform = true;

        // Inertial force injected this frame (reaction opposite to movement)
        float inertialImpulse = -angularDeltaYaw - linearDeltaX;

        // Simulate 2D damped spring-pendulum for Left Arm
        SimulateSpring(ref leftUpperAngle, ref leftUpperVelocity, inertialImpulse, springStiffness, damping, maxUpperAngle, dt);
        // Lower arm has looser joint, lagging and swinging with upper arm movement
        float leftLowerImpulse = inertialImpulse * 1.3f + leftUpperVelocity * 0.35f;
        SimulateSpring(ref leftLowerAngle, ref leftLowerVelocity, leftLowerImpulse, springStiffness * 0.85f, damping * 0.8f, maxLowerAngle, dt);

        // Simulate 2D damped spring-pendulum for Right Arm
        SimulateSpring(ref rightUpperAngle, ref rightUpperVelocity, inertialImpulse, springStiffness, damping, maxUpperAngle, dt);
        float rightLowerImpulse = inertialImpulse * 1.3f + rightUpperVelocity * 0.35f;
        SimulateSpring(ref rightLowerAngle, ref rightLowerVelocity, rightLowerImpulse, springStiffness * 0.85f, damping * 0.8f, maxLowerAngle, dt);

        // Apply pure 2D in-plane rotation (around Z axis)
        // Upper arms swing with inertia; lower arms follow with natural hinge bend
        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, leftUpperAngle);
        }
        if (leftLowerArm != null)
        {
            // Elbow bend inwards/natural hinge with looser articulation
            float elbowBend = Mathf.Max(-15f, leftLowerAngle * 0.85f + leftUpperAngle * 0.45f);
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, elbowBend);
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, rightUpperAngle);
        }
        if (rightLowerArm != null)
        {
            // Elbow bend inwards/natural hinge with looser articulation
            float elbowBend = Mathf.Max(-15f, -rightLowerAngle * 0.85f - rightUpperAngle * 0.45f);
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -elbowBend);
        }
    }

    private void SimulateSpring(ref float currentAngle, ref float currentVelocity, float externalImpulse, float stiffness, float damp, float maxAngle, float dt)
    {
        // Acceleration = -stiffness * angle - damp * velocity + impulse
        float springForce = -stiffness * currentAngle;
        float dampingForce = -damp * currentVelocity;
        float acceleration = springForce + dampingForce + (externalImpulse / dt);

        currentVelocity += acceleration * dt;
        currentAngle += currentVelocity * dt;

        // Clamp to physical range
        if (currentAngle > maxAngle)
        {
            currentAngle = maxAngle;
            currentVelocity = -currentVelocity * 0.2f; // Slight restitution bounce
        }
        else if (currentAngle < -maxAngle)
        {
            currentAngle = -maxAngle;
            currentVelocity = -currentVelocity * 0.2f;
        }
    }
}
