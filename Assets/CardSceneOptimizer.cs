using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
#if !UNITY_WEBGL
using Vuforia;
#endif
#if ZAPPAR_ENABLED
using Zappar;
#endif
using UnityMeshSimplifier;

/// <summary>
/// Optimizes AR card UI geometry and runtime script execution on startup:
/// 1. Merges multi-part ornate card props (tombol, NamePlate) into single draw-call meshes
///    and simplifies high-poly card frame/button geometry once at startup, sharing the meshes across all cards.
/// 2. Disables shadow casting/receiving on all static card renderers.
/// 3. Attaches CardVisibilityController to every ImageTarget so untracked card scripts do zero work per frame.
/// </summary>
public static class CardSceneOptimizer
{
    private static bool s_HasRun = false;
    private static readonly List<Mesh> s_GeneratedMeshes = new List<Mesh>();

    public static void OptimizeScene()
    {
        if (s_HasRun) return;
        s_HasRun = true;

        OptimizeCardPropsAndFrames();
        AttachVisibilityControllers();
        AttachSceneMeshCleanup();
    }

    private static void AttachSceneMeshCleanup()
    {
        var cleanupGo = new GameObject("CardSceneOptimizer_MeshCleanup");
        cleanupGo.hideFlags = HideFlags.HideInHierarchy;
        cleanupGo.AddComponent<SceneMeshCleanup>();
    }

    private sealed class SceneMeshCleanup : MonoBehaviour
    {
        private void OnDestroy()
        {
            for (int i = 0; i < s_GeneratedMeshes.Count; i++)
            {
                if (s_GeneratedMeshes[i] != null) Object.Destroy(s_GeneratedMeshes[i]);
            }
            s_GeneratedMeshes.Clear();
            s_HasRun = false;
        }
    }

    private static void OptimizeCardPropsAndFrames()
    {
        var targetTransforms = new List<Transform>();

#if !UNITY_WEBGL
        var vuforiaObservers = Object.FindObjectsByType<ImageTargetBehaviour>(FindObjectsInactive.Include);
        for (int i = 0; i < vuforiaObservers.Length; i++)
        {
            if (vuforiaObservers[i] != null) targetTransforms.Add(vuforiaObservers[i].transform);
        }
#endif

        var mindarTargets = Object.FindObjectsByType<MindARImageTarget>(FindObjectsInactive.Include);
        for (int i = 0; i < mindarTargets.Length; i++)
        {
            if (mindarTargets[i] != null && !targetTransforms.Contains(mindarTargets[i].transform))
            {
                targetTransforms.Add(mindarTargets[i].transform);
            }
        }

#if ZAPPAR_ENABLED
        var zapparTargets = Object.FindObjectsByType<ZapparImageTrackingTarget>(FindObjectsInactive.Include);
        for (int i = 0; i < zapparTargets.Length; i++)
        {
            if (zapparTargets[i] != null && !targetTransforms.Contains(zapparTargets[i].transform))
            {
                targetTransforms.Add(zapparTargets[i].transform);
            }
        }
#endif

        if (targetTransforms.Count == 0) return;

        var combinedCache = new Dictionary<string, CombinedCacheEntry>();
        var simplifiedSharedMeshes = new Dictionary<Mesh, Mesh>();

        for (int i = 0; i < targetTransforms.Count; i++)
        {
            Transform target = targetTransforms[i];
            if (target == null) continue;

            // Disable shadows on all initial card renderers (3D Card, quads, frames, etc.)
            var allRenderers = target.GetComponentsInChildren<Renderer>(true);
            for (int rIdx = 0; rIdx < allRenderers.Length; rIdx++)
            {
                var r = allRenderers[rIdx];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // Simplify shared Frame_Description_Combined mesh once and reuse across all cards
            var meshFilters = target.GetComponentsInChildren<MeshFilter>(true);
            for (int mIdx = 0; mIdx < meshFilters.Length; mIdx++)
            {
                var mf = meshFilters[mIdx];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.GetComponent<TMP_Text>() != null) continue;

                Mesh orig = mf.sharedMesh;
                if (orig.name.Contains("Frame_Description_Combined"))
                {
                    if (!simplifiedSharedMeshes.TryGetValue(orig, out Mesh simplified))
                    {
                        simplified = SimplifySingleMesh(orig, 0.22f);
                        if (simplified != null && simplified != orig)
                        {
                            s_GeneratedMeshes.Add(simplified);
                        }
                        simplifiedSharedMeshes[orig] = simplified;
                    }
                    if (simplified != null && simplified != orig)
                    {
                        mf.sharedMesh = simplified;
                    }
                }
            }

            // Combine & simplify multi-part tombol and NamePlate hierarchies
            for (int c = 0; c < target.childCount; c++)
            {
                Transform child = target.GetChild(c);
                string lowerName = child.name.ToLowerInvariant();

                if (lowerName.Contains("tombol"))
                {
                    CombineAndSimplifyHierarchy(child, 0.14f, combinedCache);
                }
                else if (lowerName.Contains("nameplate"))
                {
                    CombineAndSimplifyHierarchy(child, 0.22f, combinedCache);
                }
            }
        }
    }

    private struct CombinedCacheEntry
    {
        public Mesh Mesh;
        public Material[] Materials;
    }

    private static string BuildHierarchySignature(Transform root, List<MeshFilter> validFilters, float quality)
    {
        var sb = new System.Text.StringBuilder(128);
        sb.Append(quality.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
        sb.Append('|').Append(validFilters.Count);
        Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;

        for (int i = 0; i < validFilters.Count; i++)
        {
            var mf = validFilters[i];
            var mr = mf.GetComponent<MeshRenderer>();
            sb.Append(';').Append(mf.sharedMesh.GetEntityId().ToString());

            if (mr != null && mr.sharedMaterials != null)
            {
                Material[] mats = mr.sharedMaterials;
                sb.Append(':').Append(mats.Length);
                for (int m = 0; m < mats.Length; m++)
                {
                    sb.Append(',').Append(mats[m] != null ? mats[m].GetEntityId().ToString() : "0");
                }
            }

            Matrix4x4 rel = rootWorldToLocal * mf.transform.localToWorldMatrix;
            Vector3 pos = rel.GetColumn(3);
            sb.Append('@')
              .Append(pos.x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(pos.y.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(pos.z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    private static void CombineAndSimplifyHierarchy(Transform root, float quality, Dictionary<string, CombinedCacheEntry> cache)
    {
        if (root == null) return;

        // Collect active child mesh renderers/filters excluding TMP text objects
        var childFilters = root.GetComponentsInChildren<MeshFilter>(false);
        if (childFilters == null || childFilters.Length <= 1) return;

        var validFilters = new List<MeshFilter>(childFilters.Length);
        bool allReadable = true;
        for (int i = 0; i < childFilters.Length; i++)
        {
            var mf = childFilters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.GetComponent<TMP_Text>() != null) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            if (!mf.sharedMesh.isReadable) allReadable = false;
            validFilters.Add(mf);
        }

        if (validFilters.Count <= 1 || !allReadable) return;

        string signature = BuildHierarchySignature(root, validFilters, quality);
        if (!cache.TryGetValue(signature, out CombinedCacheEntry entry))
        {
            BuildCombinedSimplifiedMesh(root, validFilters, quality, out Mesh builtMesh, out Material[] builtMats);
            if (builtMesh != null)
            {
                s_GeneratedMeshes.Add(builtMesh);
            }
            entry = new CombinedCacheEntry { Mesh = builtMesh, Materials = builtMats };
            cache[signature] = entry;
        }

        Mesh cachedMesh = entry.Mesh;
        Material[] cachedMats = entry.Materials;
        if (cachedMesh == null || cachedMats == null || cachedMats.Length == 0) return;

        // Remove old sub-mesh visuals while leaving Colliders, Transforms, and TMP_Text intact
        for (int i = 0; i < validFilters.Count; i++)
        {
            var mf = validFilters[i];
            if (mf == null || mf.transform == root) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr != null) Object.Destroy(mr);
            Object.Destroy(mf);
        }

        MeshFilter rootMf = root.GetComponent<MeshFilter>();
        if (rootMf == null) rootMf = root.gameObject.AddComponent<MeshFilter>();
        rootMf.sharedMesh = cachedMesh;

        MeshRenderer rootMr = root.GetComponent<MeshRenderer>();
        if (rootMr == null) rootMr = root.gameObject.AddComponent<MeshRenderer>();
        rootMr.sharedMaterials = cachedMats;
        rootMr.shadowCastingMode = ShadowCastingMode.Off;
        rootMr.receiveShadows = false;
        rootMr.lightProbeUsage = LightProbeUsage.Off;
        rootMr.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private static void BuildCombinedSimplifiedMesh(
        Transform root,
        List<MeshFilter> filters,
        float quality,
        out Mesh resultMesh,
        out Material[] resultMats)
    {
        resultMesh = null;
        resultMats = null;

        var matGroups = new Dictionary<Material, List<CombineInstance>>();
        var matOrder = new List<Material>();
        Matrix4x4 rootWorldToLocal = root.worldToLocalMatrix;

        for (int i = 0; i < filters.Count; i++)
        {
            var mf = filters[i];
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;

            Material[] mats = mr.sharedMaterials;
            Mesh mesh = mf.sharedMesh;
            int subCount = Mathf.Min(mesh.subMeshCount, mats.Length);
            Matrix4x4 mtx = rootWorldToLocal * mf.transform.localToWorldMatrix;

            for (int s = 0; s < subCount; s++)
            {
                Material mat = mats[s];
                if (mat == null) continue;
                if (!matGroups.TryGetValue(mat, out var list))
                {
                    list = new List<CombineInstance>();
                    matGroups[mat] = list;
                    matOrder.Add(mat);
                }
                list.Add(new CombineInstance
                {
                    mesh = mesh,
                    subMeshIndex = s,
                    transform = mtx
                });
            }
        }

        if (matOrder.Count == 0) return;

        // First merge meshes sharing the same material, then combine into submeshes per material
        var perMatMeshes = new List<Mesh>(matOrder.Count);
        var finalCombines = new CombineInstance[matOrder.Count];

        for (int i = 0; i < matOrder.Count; i++)
        {
            var group = matGroups[matOrder[i]];
            var m = new Mesh();
            if (CountVertices(group) > 65535) m.indexFormat = IndexFormat.UInt32;
            m.CombineMeshes(group.ToArray(), true, true);
            perMatMeshes.Add(m);

            finalCombines[i] = new CombineInstance
            {
                mesh = m,
                subMeshIndex = 0,
                transform = Matrix4x4.identity
            };
        }

        var combined = new Mesh();
        combined.name = root.name + "_Combined";
        if (CountVertices(perMatMeshes) > 65535) combined.indexFormat = IndexFormat.UInt32;
        combined.CombineMeshes(finalCombines, false, false);

        for (int i = 0; i < perMatMeshes.Count; i++)
        {
            Object.Destroy(perMatMeshes[i]);
        }

        Mesh simplified = SimplifySingleMesh(combined, quality);
        if (simplified != null && simplified != combined)
        {
            Object.Destroy(combined);
            resultMesh = simplified;
        }
        else
        {
            combined.Optimize();
            combined.UploadMeshData(true);
            resultMesh = combined;
        }

        resultMats = matOrder.ToArray();
    }

    private static int CountVertices(List<CombineInstance> list)
    {
        int sum = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].mesh != null) sum += list[i].mesh.vertexCount;
        }
        return sum;
    }

    private static int CountVertices(List<Mesh> list)
    {
        int sum = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null) sum += list[i].vertexCount;
        }
        return sum;
    }

    private static Mesh SimplifySingleMesh(Mesh source, float quality)
    {
        if (source == null || !source.isReadable) return source;
        if (source.triangles.Length / 3 < 1500) return source;

        var simplifier = new MeshSimplifier(source);
        simplifier.PreserveBorderEdges = true;
        simplifier.PreserveUVSeamEdges = true;
        simplifier.PreserveUVFoldoverEdges = true;
        simplifier.SimplifyMesh(quality);

        Mesh simplified = simplifier.ToMesh();
        if (simplified == null || simplified.vertexCount == 0 || simplified.subMeshCount != source.subMeshCount)
        {
            if (simplified != null) Object.Destroy(simplified);
            return source;
        }
        simplified.name = source.name + "_Opt";
        simplified.RecalculateBounds();
        simplified.Optimize();
        simplified.UploadMeshData(true);
        return simplified;
    }

    private static void AttachVisibilityControllers()
    {
#if !UNITY_WEBGL
        var targets = Object.FindObjectsByType<ImageTargetBehaviour>(FindObjectsInactive.Include);
        for (int i = 0; i < targets.Length; i++)
        {
            var t = targets[i];
            if (t == null) continue;
            if (t.GetComponent<CardVisibilityController>() == null)
            {
                t.gameObject.AddComponent<CardVisibilityController>();
            }
        }
#endif
    }
}

#if !UNITY_WEBGL
/// <summary>
/// Disables child interaction/animation scripts when an ImageTarget is not actively tracked
/// so untracked cards consume zero Update/LateUpdate CPU time.
/// </summary>
[DefaultExecutionOrder(-45)]
[DisallowMultipleComponent]
public class CardVisibilityController : MonoBehaviour
{
    private ObserverBehaviour observerBehaviour;
    private DefaultObserverEventHandler eventHandler;
    private RemoteModelLoader modelLoader;
    private readonly List<Behaviour> managedBehaviours = new List<Behaviour>();
    private bool isCurrentlyVisible = false;

    void Awake()
    {
        observerBehaviour = GetComponent<ObserverBehaviour>();
        eventHandler = GetComponent<DefaultObserverEventHandler>();
        modelLoader = GetComponent<RemoteModelLoader>();

        RefreshManagedBehaviours();

        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged += OnTargetStatusChanged;
        }
        if (modelLoader != null)
        {
            modelLoader.OnModelLoaded += OnModelLoaded;
        }
    }

    void Start()
    {
        bool visible = observerBehaviour != null && ShouldBeActive(observerBehaviour.TargetStatus.Status);
        ApplyVisibilityState(visible);
    }

    void OnDestroy()
    {
        if (observerBehaviour != null)
        {
            observerBehaviour.OnTargetStatusChanged -= OnTargetStatusChanged;
        }
        if (modelLoader != null)
        {
            modelLoader.OnModelLoaded -= OnModelLoaded;
        }
    }

    private void OnModelLoaded(GameObject loaded)
    {
        RefreshManagedBehaviours();
        bool visible = observerBehaviour != null && ShouldBeActive(observerBehaviour.TargetStatus.Status);
        ApplyVisibilityState(visible);
    }

    public void RefreshManagedBehaviours()
    {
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

    private void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
    {
        bool visible = ShouldBeActive(status.Status);
        if (visible != isCurrentlyVisible)
        {
            ApplyVisibilityState(visible);
        }
    }

    private bool ShouldBeActive(Status status)
    {
        if (status == Status.TRACKED) return true;
        if (eventHandler != null)
        {
            if (eventHandler.StatusFilter == DefaultObserverEventHandler.TrackingStatusFilter.Tracked_ExtendedTracked &&
                status == Status.EXTENDED_TRACKED)
                return true;
            if (eventHandler.StatusFilter == DefaultObserverEventHandler.TrackingStatusFilter.Tracked_ExtendedTracked_Limited &&
                (status == Status.EXTENDED_TRACKED || status == Status.LIMITED))
                return true;
        }
        return false;
    }

    private void ApplyVisibilityState(bool visible)
    {
        isCurrentlyVisible = visible;
        for (int i = 0; i < managedBehaviours.Count; i++)
        {
            if (managedBehaviours[i] != null)
            {
                managedBehaviours[i].enabled = visible;
            }
        }

        if (!visible && ARAudioManager.ExistingInstance != null)
        {
            string charKey = (modelLoader != null && !string.IsNullOrEmpty(modelLoader.characterName))
                ? modelLoader.characterName
                : gameObject.name;
            ARAudioManager.ExistingInstance.StopCharacterVoiceline(charKey);
        }
    }
}
#endif
