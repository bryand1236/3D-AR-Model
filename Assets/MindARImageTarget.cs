using UnityEngine;

/// <summary>
/// Represents a single MindAR.js tracked image target in Unity.
/// </summary>
public class MindARImageTarget : MonoBehaviour
{
    [SerializeField] private int targetIndex = 0;
    [SerializeField] private string characterName = "";

    public int TargetIndex => targetIndex;
    public bool IsTracked { get; private set; }

    private MindARBridge bridge;
    private RemoteModelLoader modelLoader;
    private ARGuidanceHUD hud;
    private bool hasValidPose = false;

    private void Awake()
    {
        modelLoader = GetComponent<RemoteModelLoader>();
        if (modelLoader != null)
            modelLoader.OnModelLoaded += HandleModelLoaded;
        hud = FindAnyObjectByType<ARGuidanceHUD>();
        if (string.IsNullOrEmpty(characterName) && modelLoader != null)
            characterName = modelLoader.characterName;
        transform.position = new Vector3(0f, 0f, -100f);
        SetChildrenActive(false);
    }

    private void OnDestroy()
    {
        if (modelLoader != null)
            modelLoader.OnModelLoaded -= HandleModelLoaded;
    }

    private void HandleModelLoaded(GameObject loadedModel)
    {
        if (!IsTracked || !hasValidPose)
        {
            if (loadedModel != null) loadedModel.SetActive(false);
            SetChildrenActive(false);
        }
    }

    private void OnEnable()
    {
        if (bridge == null) bridge = FindAnyObjectByType<MindARBridge>();
        if (bridge != null) bridge.RegisterTarget(this);
    }

    private void OnDisable()
    {
        if (IsTracked)
            SetTracked(false);
        if (bridge != null) bridge.UnregisterTarget(this);
    }

    public void SetTracked(bool tracked)
    {
        IsTracked = tracked;
        if (tracked)
        {
            if (!string.IsNullOrEmpty(characterName))
            {
                WayangCardGallery.UnlockCharacter(characterName);
                if (hud == null) hud = FindAnyObjectByType<ARGuidanceHUD>();
                if (hud != null) hud.NotifyTargetSeen(characterName);
            }
            if (modelLoader != null)
                _ = modelLoader.EnsureModelLoadedAsync();
            // Wait for the first valid MindAR matrix before showing children so the card
            // never flashes at its editor scene position before tracking updates it.
            if (hasValidPose)
                SetChildrenActive(true);
        }
        else
        {
            hasValidPose = false;
            if (!string.IsNullOrEmpty(characterName))
            {
                if (hud == null) hud = FindAnyObjectByType<ARGuidanceHUD>();
                if (hud != null) hud.NotifyTargetLost(characterName);
            }
            SetChildrenActive(false);
            transform.position = new Vector3(0f, 0f, -100f);
        }
    }

    private void SetChildrenActive(bool active)
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            transform.GetChild(i).gameObject.SetActive(active);
        }
    }

    public void ApplyMindARMatrix(Matrix4x4 m)
    {
        // Convert right-handed MindAR camera-space matrix (XY card, +Z normal)
        // to Unity left-handed space with Zappar-authored XZ card (+Y normal, +Z card-up).
        Vector3 pos = new Vector3(m.m03, m.m13, -m.m23);
        if (!float.IsFinite(pos.x) || !float.IsFinite(pos.y) || !float.IsFinite(pos.z) || pos.z <= 0.1f || pos.z > 25f)
            return;
        Vector3 forward = new Vector3(m.m01, m.m11, -m.m21);
        Vector3 up = new Vector3(m.m02, m.m12, -m.m22);
        bool validRot = float.IsFinite(forward.x) && float.IsFinite(forward.y) && float.IsFinite(forward.z) &&
                        float.IsFinite(up.x) && float.IsFinite(up.y) && float.IsFinite(up.z) &&
                        forward.sqrMagnitude > 0.0001f && up.sqrMagnitude > 0.0001f &&
                        Vector3.Cross(forward, up).sqrMagnitude > 1e-6f;
        if (validRot)
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(forward, up));
        else
            transform.position = pos;

        if (!hasValidPose)
        {
            hasValidPose = true;
            if (IsTracked)
                SetChildrenActive(true);
        }
    }
}
