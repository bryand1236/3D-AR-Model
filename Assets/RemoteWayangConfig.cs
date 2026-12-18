using System;
using UnityEngine;

/// <summary>
/// Central configuration for fetching 3D GLB models from an external server (e.g. GitHub Pages).
/// You can place this component on the ARCamera or a manager GameObject in your scene.
/// </summary>
public class RemoteWayangConfig : MonoBehaviour
{
    private static RemoteWayangConfig _instance;
    public static RemoteWayangConfig Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<RemoteWayangConfig>();
            }
            return _instance;
        }
    }

    [Header("Remote Server Settings")]
    [Tooltip("Base URL of your GitHub Pages site or CDN hosting the GLB files.")]
    public string baseUrl = "https://bryand1236.github.io/Wayang-Models/models/";

    [Tooltip("Toggle between loading from remote server (true) or using local project assets (false).")]
    public bool useRemoteModels = true;

    [Tooltip("Cache downloaded .glb files on device disk so each model is only downloaded once.")]
    public bool enableLocalDiskCache = true;

    [Header("Loading Visuals")]
    [Tooltip("Optional prefab for a loading spinner/indicator shown while model downloads.")]
    public GameObject loadingIndicatorPrefab;

    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(this);
        }
    }

    public static string CacheBustToken { get; private set; } = "";

    public static void RefreshCacheBustToken()
    {
        CacheBustToken = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
    }

    /// <summary>
    /// Constructs the full URL for a given character and model filename.
    /// Handles directory structure and space encoding.
    /// </summary>
    public string GetFullModelUrl(string characterName, string fileName)
    {
        if (string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(fileName)) return string.Empty;

        string cleanBase = baseUrl.Trim();
        if (!cleanBase.EndsWith("/"))
        {
            cleanBase += "/";
        }

        string relativePath = string.IsNullOrEmpty(characterName) 
            ? fileName 
            : $"{characterName}/{fileName}";

        string url = cleanBase + relativePath.Replace(" ", "%20");
        if (!string.IsNullOrEmpty(CacheBustToken))
        {
            string separator = url.Contains("?") ? "&" : "?";
            url += $"{separator}v={CacheBustToken}";
        }
        return url;
    }
}
