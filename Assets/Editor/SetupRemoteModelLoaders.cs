using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SetupRemoteModelLoaders
{
    private struct CharacterRemoteMapping
    {
        public string TargetName;
        public string FileName;
        public Vector3 PositionOffset;
        public Vector3 Scale;
        public Vector3 Rotation;

        public CharacterRemoteMapping(string targetName, string fileName, Vector3 positionOffset, Vector3 scale, Vector3 rotation)
        {
            TargetName = targetName;
            FileName = fileName;
            PositionOffset = positionOffset;
            Scale = scale;
            Rotation = rotation;
        }
    }

    [MenuItem("Wayang/Configure Remote Loaders in Scene")]
    public static void ConfigureRemoteLoaders()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MainARScene")
        {
            Debug.LogError($"Active scene is not MainARScene, it is {scene.name}");
            return;
        }

        // 1. Ensure RemoteWayangConfig exists in scene
        RemoteWayangConfig config = Object.FindAnyObjectByType<RemoteWayangConfig>();
        if (config == null)
        {
            GameObject configObj = new GameObject("RemoteModelManager");
            config = Undo.AddComponent<RemoteWayangConfig>(configObj);
            Debug.Log("[RemoteLoader] Created 'RemoteModelManager' with RemoteWayangConfig component.");
        }
        config.baseUrl = "https://bryand1236.github.io/Wayang-Models/models/";
        config.useRemoteModels = true;
        config.enableLocalDiskCache = true;

        StartupAssetDownloader downloader = config.GetComponent<StartupAssetDownloader>();
        if (downloader == null)
        {
            downloader = Undo.AddComponent<StartupAssetDownloader>(config.gameObject);
            Debug.Log("[RemoteLoader] Added 'StartupAssetDownloader' to RemoteModelManager.");
        }
        downloader.promptOnStartupIfMissing = true;

        CharacterRemoteMapping[] mappings = new CharacterRemoteMapping[]
        {
            new CharacterRemoteMapping("Arjuna", "arjuna 3d.glb", new Vector3(0, 0.081f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Bima", "bima 3d.glb", new Vector3(0, 0.071f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Gatotkaca", "gatotkaca 3d.glb", new Vector3(0, 0.071f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Puntadewa", "puntadewa 3d.glb", new Vector3(0, 0.071f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Rahwana", "rahwana 3d.glb", new Vector3(0, 0.071f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Semar", "semar 3d.glb", new Vector3(0, 0.071f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterRemoteMapping("Wawa", "wawa 3d.glb", new Vector3(0.0047f, 0.1237f, 0.0228f), new Vector3(0.08f, 0.08f, 0.08f), new Vector3(0, 180f, 0))
        };

        foreach (var m in mappings)
        {
            GameObject targetObj = GameObject.Find(m.TargetName);
            if (targetObj == null)
            {
                Debug.LogWarning($"Target GameObject not found: {m.TargetName}");
                continue;
            }

            // Remove any pre-instantiated static 3D models so the card uses remote streaming
            List<GameObject> oldModels = new List<GameObject>();
            for (int i = 0; i < targetObj.transform.childCount; i++)
            {
                Transform child = targetObj.transform.GetChild(i);
                string childName = child.name.ToLower();
                // Preserve UI/card elements: 3D Card, Frame Description, NamePlate, tombol
                if (childName.Contains("card") || childName.Contains("frame") || childName.Contains("plate") || childName.Contains("tombol"))
                {
                    continue;
                }

                // Any other child is a static 3D character model to be replaced by RemoteModelLoader
                oldModels.Add(child.gameObject);
            }
            foreach (var go in oldModels)
            {
                Debug.Log($"[RemoteLoader] Removing static model '{go.name}' from {m.TargetName}");
                Undo.DestroyObjectImmediate(go);
            }

            RemoteModelLoader loader = targetObj.GetComponent<RemoteModelLoader>();
            if (loader == null)
            {
                loader = Undo.AddComponent<RemoteModelLoader>(targetObj);
            }

            loader.characterName = m.TargetName;
            loader.modelFileName = m.FileName;
            loader.mountPoint = targetObj.transform;
            loader.localPositionOffset = m.PositionOffset;
            loader.localScale = m.Scale;
            loader.localRotation = m.Rotation;
            loader.preloadOnStart = false; // Downloads on demand when scanned
            loader.localFallbackPrefab = null;

            Debug.Log($"[RemoteLoader] Configured RemoteModelLoader on {m.TargetName} for file '{m.FileName}' (pos={m.PositionOffset}, scale={m.Scale}, rot={m.Rotation})");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[RemoteLoader] Scene successfully configured for all remote loaders (including Wawa) and saved!");
    }

    [MenuItem("Wayang/Open Startup Asset Downloader Dialog")]
    public static void OpenStartupAssetDownloader()
    {
        if (StartupAssetDownloader.Instance != null)
        {
            StartupAssetDownloader.Instance.OpenPrompt();
            Debug.Log("[RemoteLoader] Opened Startup Asset Downloader prompt dialog.");
        }
        else
        {
            StartupAssetDownloader existing = Object.FindAnyObjectByType<StartupAssetDownloader>();
            if (existing != null)
            {
                existing.OpenPrompt();
                Debug.Log("[RemoteLoader] Opened existing StartupAssetDownloader prompt dialog.");
            }
            else
            {
                Debug.LogWarning("[RemoteLoader] StartupAssetDownloader instance not found in scene. Run the scene or invoke 'Configure Remote Loaders in Scene'.");
            }
        }
    }

    [MenuItem("Wayang/Clear Local Model Cache (Simulate Clean Device)")]
    public static void ClearLocalCache()
    {
        string cacheDirPath = Path.Combine(Application.persistentDataPath, "ModelCache");
        if (Directory.Exists(cacheDirPath))
        {
            Directory.Delete(cacheDirPath, true);
            Debug.Log($"[RemoteLoader] Successfully cleared local model cache at: {cacheDirPath}");
        }
        else
        {
            Debug.Log($"[RemoteLoader] Local cache folder does not exist yet (clean).");
        }
    }

    [MenuItem("Wayang/Test Stream All Models Now")]
    public static async void TestStreamAllModels()
    {
        RemoteModelLoader[] loaders = Object.FindObjectsByType<RemoteModelLoader>();
        Debug.Log($"[RemoteLoader] Testing remote stream for {loaders.Length} loaders...");

        foreach (var loader in loaders)
        {
            Debug.Log($"[RemoteLoader] Starting stream test for '{loader.characterName}'...");
            GameObject result = await loader.EnsureModelLoadedAsync();
            if (result != null)
            {
                Debug.Log($"[RemoteLoader] SUCCESS: '{loader.characterName}' streamed and instantiated from GitHub Pages!");
            }
            else
            {
                Debug.LogError($"[RemoteLoader] FAILED: Could not stream '{loader.characterName}'");
            }
        }
    }
}
