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
        // Bad relationship: realistic martial arts combat with combos and defensive dodges!
        // Combo sequence runs on a looping 3.4-second choreography cycle:
        // - 0.0s - 0.5s: Strike 1 (Snappy Left Jab)
        // - 0.5s - 1.0s: Strike 2 (Powerful Right Cross)
        // - 1.0s - 1.6s: Strike 3 (Heavy Left Hook / Body blow)
        // - 1.6s - 2.5s: Defensive Dodge / Slip (Weave head, duck, lean back in tight guard to avoid counter-attack)
        // - 2.5s - 3.4s: Strike 4 (Explosive Right Uppercut / Finisher) followed by reset

        float cycleDuration = 3.4f;
        float cycleTime = (actionTime + attackSeed) % cycleDuration;

        float leftPitch = 10f;
        float leftYaw = 5f;
        float leftLift = 15f;
        float leftElbow = 65f;

        float rightPitch = 10f;
        float rightYaw = -5f;
        float rightLift = 15f;
        float rightElbow = 65f;

        float torsoTwist = 0f;
        float lungeZ = 0f;
        float bodyY = 0f;
        float bodyX = 0f;

        if (cycleTime < 0.5f) // Strike 1: Left Jab
        {
            float p = Mathf.Sin((cycleTime / 0.5f) * Mathf.PI);
            leftPitch = Mathf.Lerp(12f, 85f, p);      // Straight arm forward into 3D (-Z)
            leftYaw = Mathf.Lerp(5f, 22f, p);         // Aim fist towards opponent
            leftLift = Mathf.Lerp(15f, 32f, p);
            leftElbow = Mathf.Lerp(65f, 6f, p);       // Full snap extension

            // Right arm stays cocked in tight cheek guard
            rightPitch = 15f;
            rightYaw = -10f;
            rightLift = 25f;
            rightElbow = 75f;

            torsoTwist = p * 18f;                     // Left shoulder thrusts forward
            lungeZ = -p * 0.06f;                      // Step in
            bodyY = p * 0.02f;
        }
        else if (cycleTime < 1.05f) // Strike 2: Right Cross
        {
            float p = Mathf.Sin(((cycleTime - 0.5f) / 0.55f) * Mathf.PI);
            rightPitch = Mathf.Lerp(12f, 88f, p);     // Heavy straight cross
            rightYaw = Mathf.Lerp(-5f, -22f, p);
            rightLift = Mathf.Lerp(15f, 34f, p);
            rightElbow = Mathf.Lerp(65f, 5f, p);

            // Left arm returns to guard
            leftPitch = 15f;
            leftYaw = 10f;
            leftLift = 25f;
            leftElbow = 75f;

            torsoTwist = -p * 22f;                    // Right shoulder drives through
            lungeZ = -p * 0.08f;                      // Deep lunge
            bodyY = p * 0.02f;
        }
        else if (cycleTime < 1.65f) // Strike 3: Heavy Left Hook
        {
            float p = Mathf.Sin(((cycleTime - 1.05f) / 0.6f) * Mathf.PI);
            leftPitch = Mathf.Lerp(15f, 65f, p);
            leftYaw = Mathf.Lerp(5f, 40f, p);         // Swinging arc hook
            leftLift = Mathf.Lerp(15f, 42f, p);
            leftElbow = Mathf.Lerp(65f, 45f, p);      // Locked 90-deg hook elbow

            rightPitch = 18f;
            rightElbow = 80f;

            torsoTwist = p * 25f;                     // Powerful hook rotation
            lungeZ = -p * 0.05f;
            bodyY = p * 0.015f;
        }
        else if (cycleTime < 2.55f) // DEFENSIVE DODGE & WEAVE (Slip counter-attack)
        {
            float p = (cycleTime - 1.65f) / 0.9f;
            float dodgePhase = Mathf.Sin(p * Mathf.PI);

            // Duck & lean backwards away from opponent (+Z is back), slip sideways to the right
            lungeZ = dodgePhase * 0.075f;             // Pull back out of opponent's punch range
            bodyY = -dodgePhase * 0.05f;              // Duck down (bob & weave)
            bodyX = Mathf.Sin(p * Mathf.PI * 2f) * 0.045f; // Lateral head slip
            torsoTwist = Mathf.Sin(p * Mathf.PI * 2f) * 16f; // Weave torso

            // High protective guard: both fists raised up guarding chin and temples
            leftPitch = 25f;
            leftYaw = 18f;
            leftLift = 38f + dodgePhase * 12f;
            leftElbow = 85f;                          // Folded tight defense

            rightPitch = 25f;
            rightYaw = -18f;
            rightLift = 38f + dodgePhase * 12f;
            rightElbow = 85f;
        }
        else // Strike 4: Explosive Finisher Uppercut / Overhand Strike
        {
            float p = Mathf.Sin(((cycleTime - 2.55f) / 0.85f) * Mathf.PI);
            rightPitch = Mathf.Lerp(12f, 92f, p);     // Explosive upward/forward strike
            rightYaw = Mathf.Lerp(-5f, -15f, p);
            rightLift = Mathf.Lerp(15f, 55f, p);      // Rising uppercut
            rightElbow = Mathf.Lerp(75f, 15f, p);

            leftPitch = 20f;
            leftLift = 30f;
            leftElbow = 80f;

            torsoTwist = -p * 26f;
            lungeZ = -p * 0.09f;                      // Forward leap into finisher
            bodyY = p * 0.04f;                        // Rising explosion
        }

        // Apply dynamic torso rotation
        if (torso != null)
        {
            torso.localRotation = torsoRest * Quaternion.Euler(0f, torsoTwist, 0f);
        }

        // Position offset: lunge forward, retreat on dodge, bob & weave
        transform.localPosition = modelBaseLocalPos + new Vector3(bodyX, bodyY, lungeZ);

        // Apply 3D model space rotations to arms
        if (leftUpperArm != null)
        {
            Quaternion modelRot = Quaternion.Euler(leftPitch, leftYaw, -leftLift);
            ApplyModelSpaceRotation(leftUpperArm, leftUpperRest, modelRot);
        }
        if (leftLowerArm != null)
        {
            float forearmPitch = leftPitch * 0.35f;
            Quaternion modelRot = Quaternion.Euler(forearmPitch, 0f, leftElbow);
            ApplyModelSpaceRotation(leftLowerArm, leftLowerRest, modelRot);
        }

        if (rightUpperArm != null)
        {
            Quaternion modelRot = Quaternion.Euler(rightPitch, rightYaw, rightLift);
            ApplyModelSpaceRotation(rightUpperArm, rightUpperRest, modelRot);
        }
        if (rightLowerArm != null)
        {
            float forearmPitch = rightPitch * 0.35f;
            Quaternion modelRot = Quaternion.Euler(forearmPitch, 0f, -rightElbow);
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

    // Approach offset applied when stationary cards interact
    private Vector3 approachOffset = Vector3.zero;

    public void SetApproachOffset(Vector3 offset)
    {
        approachOffset = offset;
    }

    private void UpdateCelebrating(float dt)
    {
        // Good / neutral relationship: joyful, rhythmic jumping with smooth, cheerful arm gestures
        float jumpRate = 4.2f; // Relaxed, bouncy rhythm
        float jumpWave = Mathf.Abs(Mathf.Sin(actionTime * jumpRate));
        float jumpHeight = jumpWave * 0.08f; // Joyful hop
        
        // Base position accounts for stationary approach offset plus hop
        transform.localPosition = modelBaseLocalPos + approachOffset + new Vector3(0f, jumpHeight, 0f);

        // Smooth, friendly wave & cheer gestures (no erratic vibrating or crazy windmilling)
        float waveTime = actionTime * 4.5f;
        float leftWave = Mathf.Sin(waveTime) * 28f + 12f;
        float rightWave = Mathf.Sin(waveTime + Mathf.PI * 0.8f) * 28f + 12f;

        // Elbows have natural, gentle bend that flexes with the bounce
        float leftElbow = 28f + Mathf.Sin(waveTime * 1.2f) * 16f;
        float rightElbow = 28f + Mathf.Sin(waveTime * 1.2f + Mathf.PI * 0.8f) * 16f;

        // Slight cheerful torso sway
        if (torso != null)
        {
            float sway = Mathf.Sin(waveTime * 0.5f) * 4f;
            torso.localRotation = torsoRest * Quaternion.Euler(0f, 0f, sway);
        }

        if (leftUpperArm != null)
        {
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(0f, 0f, -leftWave);
        }
        if (leftLowerArm != null)
        {
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(0f, 0f, Mathf.Clamp(leftElbow, 10f, 75f));
        }

        if (rightUpperArm != null)
        {
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(0f, 0f, rightWave);
        }
        if (rightLowerArm != null)
        {
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(0f, 0f, -Mathf.Clamp(rightElbow, 10f, 75f));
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
