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
        Celebrating    // Good / neutral relationship: jump happily and wildly flail arms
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

    private bool isInitialized = false;
    private Renderer cachedRenderer;
    private bool hasCachedRenderer = false;

    public void Initialize(string characterName = null)
    {
        modelBaseLocalPos = transform.localPosition;
        attackSeed = Random.Range(0f, 100f);

        // Torso and shoulders stay locked at rest
        torso = FindBone("Torso", "Body", "Spine", "Chest");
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
            if (state == InteractionState.NormalInertia)
            {
                transform.localPosition = modelBaseLocalPos;
                ResetPhysicsState();
            }
        }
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
        if (!hasCachedRenderer)
        {
            cachedRenderer = GetComponentInChildren<Renderer>(true);
            hasCachedRenderer = true;
        }
        return cachedRenderer == null || cachedRenderer.enabled;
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

        // Torso remains firmly locked at rest to prevent mesh stretching
        if (torso != null)
        {
            torso.localRotation = torsoRest;
        }

        if (currentInteraction == InteractionState.Fighting)
        {
            UpdateFighting(dt);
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

    private void UpdateFighting(float dt)
    {
        // Bad relationship: authentic 3D punch aimed directly out of the card plane towards the opponent!
        // In Wayang models, bones hang downward along character -Y, and the character faces forward at -Z.
        // To guarantee the arms move in 3D (reaching forward toward the opponent, not staying locked in the flat card plane),
        // we apply rotations in character model space:
        // - Pitch around Model X: Swings the arm FORWARD into 3D (-Z) towards the opponent!
        // - Inward Yaw around Model Y: Aims the fist toward the opponent's center chest.
        // - Roll / Lift around Model Z: Lifts the arm up from the hip to chest/punch height.

        float t = actionTime * 11f + attackSeed;
        
        // Alternating jab-cross boxing rhythm
        float leftCycle = Mathf.Sin(t);
        float rightCycle = Mathf.Sin(t + Mathf.PI * 0.95f);

        // Snap extension: 0 = pulled back guard, 1 = fully extended forward punch
        float leftPunch = Mathf.Clamp01(leftCycle * 1.6f);
        float rightPunch = Mathf.Clamp01(rightCycle * 1.6f);

        // Torso twists into each punch for full body 3D boxing realism
        if (torso != null)
        {
            float torsoTwist = (leftPunch - rightPunch) * 16f;
            torso.localRotation = torsoRest * Quaternion.Euler(0f, torsoTwist, 0f);
        }

        // Lunge forward slightly on punch strike (-Z is model forward)
        float hop = Mathf.Abs(Mathf.Sin(actionTime * 7f)) * 0.035f;
        float punchLunge = Mathf.Max(leftPunch, rightPunch) * -0.065f;
        transform.localPosition = modelBaseLocalPos + new Vector3(0f, hop, punchLunge);

        // --- LEFT ARM 3D PUNCH ---
        if (leftUpperArm != null)
        {
            // Pitch around Model X swings the downward-pointing arm directly FORWARD (-Z) into 3D depth!
            float pitchForward = Mathf.Lerp(10f, 75f, leftPunch);  // 75 degrees forward into 3D space
            float liftUp = Mathf.Lerp(12f, 35f, leftPunch);        // Lift up to punch height
            float yawInward = Mathf.Lerp(5f, 22f, leftPunch);       // Aim toward center opponent

            // Apply rotation in model space (relative to character root transform)
            Quaternion modelRot = Quaternion.Euler(pitchForward, yawInward, -liftUp);
            ApplyModelSpaceRotation(leftUpperArm, leftUpperRest, modelRot);
        }
        if (leftLowerArm != null)
        {
            // Forearm snaps straight forward on extension (from 60 deg bent guard to 5 deg extended strike)
            float elbowAngle = Mathf.Lerp(60f, 5f, leftPunch);
            float forearmPitch = Mathf.Lerp(5f, 30f, leftPunch);
            Quaternion modelRot = Quaternion.Euler(forearmPitch, 0f, elbowAngle);
            ApplyModelSpaceRotation(leftLowerArm, leftLowerRest, modelRot);
        }

        // --- RIGHT ARM 3D PUNCH ---
        if (rightUpperArm != null)
        {
            float pitchForward = Mathf.Lerp(10f, 75f, rightPunch);
            float liftUp = Mathf.Lerp(12f, 35f, rightPunch);
            float yawInward = Mathf.Lerp(-5f, -22f, rightPunch);

            Quaternion modelRot = Quaternion.Euler(pitchForward, yawInward, liftUp);
            ApplyModelSpaceRotation(rightUpperArm, rightUpperRest, modelRot);
        }
        if (rightLowerArm != null)
        {
            float elbowAngle = Mathf.Lerp(60f, 5f, rightPunch);
            float forearmPitch = Mathf.Lerp(5f, 30f, rightPunch);
            Quaternion modelRot = Quaternion.Euler(forearmPitch, 0f, -elbowAngle);
            ApplyModelSpaceRotation(rightLowerArm, rightLowerRest, modelRot);
        }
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

    private void UpdateCelebrating(float dt)
    {
        // Good / neutral relationship: lively jumping with arms flailing wildly in excitement!
        float jumpRate = 5.5f;
        float jumpWave = Mathf.Abs(Mathf.Sin(actionTime * jumpRate));
        float jumpHeight = jumpWave * 0.12f; // Big visible happy jumps
        transform.localPosition = modelBaseLocalPos + new Vector3(0f, jumpHeight, 0f);

        // Wild arm flailing: rapid waving + alternating windmill oscillation
        float flailTime = actionTime * 12f;
        float leftFlail = Mathf.Sin(flailTime) * 60f + Mathf.Cos(flailTime * 1.7f) * 25f;
        float rightFlail = Mathf.Sin(flailTime + Mathf.PI) * 60f + Mathf.Cos(flailTime * 1.7f + Mathf.PI) * 25f;

        // Elbows swinging wildly with the jump
        float leftElbow = 35f + Mathf.Sin(flailTime * 1.5f) * 45f;
        float rightElbow = 35f + Mathf.Sin(flailTime * 1.5f + Mathf.PI) * 45f;

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, leftFlail);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, Mathf.Clamp(leftElbow, 0f, 95f));
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, rightFlail);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -Mathf.Clamp(rightElbow, 0f, 95f));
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
