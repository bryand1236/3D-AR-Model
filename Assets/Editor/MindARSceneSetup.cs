using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-click Unity Editor utility to configure WebGL MindAR template and wire
/// <see cref="MindARBridge"/> + <see cref="MindARImageTarget"/> in the active scene.
/// </summary>
public static class MindARSceneSetup
{
    private static readonly string[] CanonicalOrder =
    {
        "Arjuna", "Bima", "Gatotkaca", "Puntadewa", "Rahwana", "Semar"
    };

    public static void SetupBatchmode()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/ZapparARScene.unity", OpenSceneMode.Single);
        SetupCurrentScene();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("[MindARSceneSetup] Batchmode setup & scene save complete.");
    }

    [MenuItem("Tools/MindAR/Setup Current Scene")]
    public static void SetupCurrentScene()
    {
        PlayerSettings.WebGL.template = "PROJECT:MindAR";

        var bridge = UnityEngine.Object.FindAnyObjectByType<MindARBridge>(FindObjectsInactive.Include);
        if (bridge == null)
        {
            var go = new GameObject("MindARBridge");
            Undo.RegisterCreatedObjectUndo(go, "Create MindARBridge");
            bridge = go.AddComponent<MindARBridge>();
        }

        Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (cam != null)
        {
            var bridgeSo = new SerializedObject(bridge);
            bridgeSo.FindProperty("arCamera").objectReferenceValue = cam;
            bridgeSo.ApplyModifiedProperties();
        }

        var loaders = new List<RemoteModelLoader>(
            UnityEngine.Object.FindObjectsByType<RemoteModelLoader>(FindObjectsInactive.Include));
        loaders.Sort((a, b) => GetOrder(a.characterName).CompareTo(GetOrder(b.characterName)));

        int wired = 0;
        var usedIndices = new HashSet<int>();
        foreach (var loader in loaders)
        {
            if (loader == null) continue;
            int idx = GetOrder(loader.characterName);
            if (idx >= CanonicalOrder.Length) continue;

            if (!usedIndices.Add(idx))
            {
                Debug.LogWarning($"[MindARSceneSetup] Duplicate targetIndex {idx} for '{loader.characterName}' on '{loader.gameObject.name}'.");
            }

            var target = loader.GetComponent<MindARImageTarget>();
            if (target == null)
            {
                target = Undo.AddComponent<MindARImageTarget>(loader.gameObject);
            }

            var targetSo = new SerializedObject(target);
            targetSo.FindProperty("targetIndex").intValue = idx;
            targetSo.FindProperty("characterName").stringValue = CanonicalOrder[idx];
            targetSo.ApplyModifiedProperties();
            wired++;
        }

        // Remove Zappar camera/tracking behaviours so their Awake() never calls Zappar JS SDK
        int removedZappar = 0;
        string[] zapparTypes = new[] {
            "ZapparTargetVisibilityHandler",
            "ZapparImageTrackingTarget",
            "ZapparCameraBackground",
            "ZapparCamera"
        };
        foreach (string targetType in zapparTypes)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<Behaviour>(FindObjectsInactive.Include))
            {
                if (b != null && b.GetType().Name == targetType)
                {
                    Undo.DestroyObjectImmediate(b);
                    removedZappar++;
                }
            }
        }

        // Strip Zappar Preview Object GameObjects (embedded uncompressed preview textures)
        int removedPreviews = 0;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t != null && t.gameObject != null && t.gameObject.name == "Preview Object")
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                removedPreviews++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[MindARSceneSetup] WebGL Template set to PROJECT:MindAR, MindARBridge wired, {wired} MindARImageTarget components configured (0..5), {removedZappar} Zappar behaviours removed, and {removedPreviews} Zappar Preview Objects stripped.");
    }

    private static int GetOrder(string name)
    {
        if (string.IsNullOrEmpty(name)) return CanonicalOrder.Length;
        for (int i = 0; i < CanonicalOrder.Length; i++)
        {
            if (name.IndexOf(CanonicalOrder[i], StringComparison.OrdinalIgnoreCase) >= 0)
                return i;
        }
        return CanonicalOrder.Length;
    }
}
