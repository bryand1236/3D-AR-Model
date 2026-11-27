using UnityEngine;

/// <summary>
/// Procedural Wayang Kulit (sabetan) arm animator for rigged Wayang .glb models.
/// Automatically finds UpperArm/LowerArm bones (keeping Shoulder/Torso still to avoid chest stretching)
/// and plays character-appropriate Wayang arm gestures.
/// </summary>
public class WayangPuppetAnimator : MonoBehaviour
{
    public enum WayangStyle
    {
        Alus,       // Noble / refined (Arjuna, Puntadewa)
        Gagah,      // Bold / strong (Bima, Gatotkaca, Rahwana)
        Punakawan   // Playful / expressive (Semar)
    }

    [Header("Character Style")]
    public WayangStyle style = WayangStyle.Alus;

    [Header("Animation Tuning")]
    public float speedMultiplier = 1.0f;
    public float amplitudeMultiplier = 1.0f;

    private Transform leftUpperArm;
    private Transform leftLowerArm;
    private Transform rightUpperArm;
    private Transform rightLowerArm;

    private Quaternion leftUpperRest;
    private Quaternion leftLowerRest;
    private Quaternion rightUpperRest;
    private Quaternion rightLowerRest;

    private bool isInitialized = false;
    private float animTime = 0f;

    private Renderer cachedRenderer;
    private bool hasCachedRenderer = false;

    public void Initialize(string characterName)
    {
        if (!string.IsNullOrEmpty(characterName))
        {
            string lower = characterName.ToLowerInvariant();
            if (lower.Contains("bima") || lower.Contains("gatot") || lower.Contains("rahwana"))
            {
                style = WayangStyle.Gagah;
            }
            else if (lower.Contains("semar"))
            {
                style = WayangStyle.Punakawan;
            }
            else
            {
                style = WayangStyle.Alus;
            }
        }

        // Support both exact spelling and common typos (e.g. LeftUpperArn)
        leftUpperArm = FindBone("LeftUpperArm", "LeftUpperArn", "UpperArm_L", "L_UpperArm");
        leftLowerArm = FindBone("LeftLowerArm", "LeftForearm", "LowerArm_L", "L_Forearm");
        rightUpperArm = FindBone("RightUpperArm", "RightUpperArn", "UpperArm_R", "R_UpperArm");
        rightLowerArm = FindBone("RightLowerArm", "RightForearm", "LowerArm_R", "R_Forearm");

        if (leftUpperArm == null && leftLowerArm == null && rightUpperArm == null && rightLowerArm == null)
        {
            isInitialized = false;
            enabled = false;
            return;
        }

        if (leftUpperArm != null) leftUpperRest = leftUpperArm.localRotation;
        if (leftLowerArm != null) leftLowerRest = leftLowerArm.localRotation;
        if (rightUpperArm != null) rightUpperRest = rightUpperArm.localRotation;
        if (rightLowerArm != null) rightLowerRest = rightLowerArm.localRotation;

        isInitialized = true;
        enabled = true;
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
        animTime = 0f;
    }

    void LateUpdate()
    {
        if (!isInitialized || !IsModelVisible()) return;

        animTime += Time.deltaTime * speedMultiplier;

        float cycleSpeed;
        float upperOutwardAmp;
        float upperForwardAmp;
        float lowerFlexBase;
        float lowerFlexAmp;

        switch (style)
        {
            case WayangStyle.Gagah:
                cycleSpeed = 1.5f;
                upperOutwardAmp = 18f;
                upperForwardAmp = 10f;
                lowerFlexBase = 24f;
                lowerFlexAmp = 16f;
                break;

            case WayangStyle.Punakawan:
                cycleSpeed = 1.85f;
                upperOutwardAmp = 14f;
                upperForwardAmp = 14f;
                lowerFlexBase = 20f;
                lowerFlexAmp = 18f;
                break;

            default: // Alus (Arjuna, Puntadewa) — poised, graceful Wayang gestures
                cycleSpeed = 1.15f;
                upperOutwardAmp = 14f;
                upperForwardAmp = 8f;
                lowerFlexBase = 18f;
                lowerFlexAmp = 14f;
                break;
        }

        float t = animTime * cycleSpeed;
        // Wayang-style eased wave with brief poised holds at peaks
        float leftWave = Mathf.Sin(t);
        float leftEase = leftWave * 0.75f + Mathf.Sin(t * 3f) * 0.10f;
        float rightWave = Mathf.Sin(t + Mathf.PI * 0.75f);
        float rightEase = rightWave * 0.75f + Mathf.Sin((t + Mathf.PI * 0.75f) * 3f) * 0.10f;

        float amp = amplitudeMultiplier;

        if (leftUpperArm != null)
        {
            float lift = (0.45f + 0.55f * leftEase) * upperOutwardAmp * amp;
            float fwd = Mathf.Cos(t * 0.5f) * upperForwardAmp * amp;
            leftUpperArm.localRotation = leftUpperRest * Quaternion.Euler(fwd, 0f, lift);
        }

        if (leftLowerArm != null)
        {
            float bend = (lowerFlexBase + leftEase * lowerFlexAmp) * amp;
            leftLowerArm.localRotation = leftLowerRest * Quaternion.Euler(bend * 0.35f, 0f, bend);
        }

        if (rightUpperArm != null)
        {
            float lift = (0.45f + 0.55f * rightEase) * upperOutwardAmp * amp;
            float fwd = Mathf.Sin(t * 0.5f) * upperForwardAmp * amp;
            rightUpperArm.localRotation = rightUpperRest * Quaternion.Euler(fwd, 0f, -lift);
        }

        if (rightLowerArm != null)
        {
            float bend = (lowerFlexBase + rightEase * lowerFlexAmp) * amp;
            rightLowerArm.localRotation = rightLowerRest * Quaternion.Euler(bend * 0.35f, 0f, -bend);
        }
    }
}
