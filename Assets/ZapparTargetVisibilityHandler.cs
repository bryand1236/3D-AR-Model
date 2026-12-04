using System.Collections.Generic;
using UnityEngine;
using Zappar;

/// <summary>
/// Controls visibility of 3D models, canvases, colliders, child interaction scripts, and audio playback
/// when a ZapparImageTrackingTarget is detected (OnSeenEvent) or lost (OnNotSeenEvent).
/// Automatically integrates with ARGuidanceHUD, RemoteModelLoader, FaceCamera, and SmoothCardReveal.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ZapparImageTrackingTarget))]
public class ZapparTargetVisibilityHandler : MonoBehaviour
{
    private ZapparImageTrackingTarget trackingTarget;
    private RemoteModelLoader modelLoader;
    private Renderer[] childRenderers;
    private Collider[] childColliders;
    private Canvas[] childCanvases;
    private AudioSource[] childAudioSources;
    private readonly List<Behaviour> managedBehaviours = new List<Behaviour>();

    private bool isVisible = false;
    public bool IsVisible => isVisible;

    void Awake()
    {
        trackingTarget = GetComponent<ZapparImageTrackingTarget>();
        modelLoader = GetComponent<RemoteModelLoader>();
        if (modelLoader != null)
        {
            modelLoader.OnModelLoaded += HandleModelLoaded;
        }

        CacheChildComponents();
        SetVisibility(false);
    }

    void OnEnable()
    {
        if (trackingTarget != null)
        {
            trackingTarget.OnSeenEvent.AddListener(OnTargetSeen);
            trackingTarget.OnNotSeenEvent.AddListener(OnTargetNotSeen);
        }
    }

    void OnDisable()
    {
        if (trackingTarget != null)
        {
            trackingTarget.OnSeenEvent.RemoveListener(OnTargetSeen);
            trackingTarget.OnNotSeenEvent.RemoveListener(OnTargetNotSeen);
        }
        SetVisibility(false);
    }

    void OnDestroy()
    {
        if (modelLoader != null)
        {
            modelLoader.OnModelLoaded -= HandleModelLoaded;
        }
    }

    private void HandleModelLoaded(GameObject loaded)
    {
        CacheChildComponents();
        SetVisibility(isVisible);
    }

    public void CacheChildComponents()
    {
        childRenderers = GetComponentsInChildren<Renderer>(true);
        childColliders = GetComponentsInChildren<Collider>(true);
        childCanvases = GetComponentsInChildren<Canvas>(true);
        childAudioSources = GetComponentsInChildren<AudioSource>(true);

        managedBehaviours.Clear();
        Collect<LanguageSwitcher>();
        Collect<Tap3DButton>();
        Collect<FaceCamera>();
        Collect<RotateOnDrag>();
        Collect<SmoothCardReveal>();
    }

    private void Collect<T>() where T : Behaviour
    {
        var items = GetComponentsInChildren<T>(true);
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null) managedBehaviours.Add(items[i]);
        }
    }

    private void OnTargetSeen()
    {
        SetVisibility(true);
        if (ARGuidanceHUD.Instance != null)
        {
            ARGuidanceHUD.Instance.NotifyTargetSeen(gameObject.name);
        }
    }

    private void OnTargetNotSeen()
    {
        SetVisibility(false);
        if (ARGuidanceHUD.Instance != null)
        {
            ARGuidanceHUD.Instance.NotifyTargetLost(gameObject.name);
        }
    }

    private void SetVisibility(bool visible)
    {
        isVisible = visible;

        if (childRenderers != null)
        {
            for (int i = 0; i < childRenderers.Length; i++)
            {
                if (childRenderers[i] != null) childRenderers[i].enabled = visible;
            }
        }

        if (childColliders != null)
        {
            for (int i = 0; i < childColliders.Length; i++)
            {
                if (childColliders[i] != null) childColliders[i].enabled = visible;
            }
        }

        if (childCanvases != null)
        {
            for (int i = 0; i < childCanvases.Length; i++)
            {
                if (childCanvases[i] != null) childCanvases[i].enabled = visible;
            }
        }

        for (int i = 0; i < managedBehaviours.Count; i++)
        {
            if (managedBehaviours[i] != null) managedBehaviours[i].enabled = visible;
        }

        if (!visible)
        {
            if (ARAudioManager.ExistingInstance != null)
            {
                string charKey = (modelLoader != null && !string.IsNullOrEmpty(modelLoader.characterName))
                    ? modelLoader.characterName
                    : gameObject.name;
                ARAudioManager.ExistingInstance.StopCharacterVoiceline(charKey);
            }

            if (childAudioSources != null)
            {
                for (int i = 0; i < childAudioSources.Length; i++)
                {
                    if (childAudioSources[i] != null && childAudioSources[i].isPlaying)
                    {
                        childAudioSources[i].Stop();
                    }
                }
            }
        }
    }
}
