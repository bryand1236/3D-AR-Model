#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ReplaceWithFrameEmas
{
    private static readonly string[] OtherCards = new string[]
    {
        "Bima", "Gatotkaca", "Puntadewa", "Rahwana", "Semar", "Wawa"
    };

    [MenuItem("Wayang/Copy and Merge Frame Emas to All Cards")]
    public static void Run()
    {
        GameObject arjuna = GameObject.Find("Arjuna");
        if (arjuna == null)
        {
            Debug.LogError("[ReplaceWithFrameEmas] 'Arjuna' not found in active scene.");
            return;
        }

        Transform srcFrame = arjuna.transform.Find("Frame Emas 2");
        if (srcFrame == null)
        {
            srcFrame = arjuna.transform.Find("Frame Description");
        }
        if (srcFrame == null)
        {
            Debug.LogError("[ReplaceWithFrameEmas] Neither 'Frame Emas 2' nor 'Frame Description' found under Arjuna.");
            return;
        }

        // 1. Merge all child meshes of Arjuna's frame into one optimized shared Mesh asset
        var filters = srcFrame.GetComponentsInChildren<MeshFilter>(true);
        if (filters == null || filters.Length == 0)
        {
            Debug.LogError("[ReplaceWithFrameEmas] No MeshFilters found on Arjuna's frame.");
            return;
        }

        var matGroups = new Dictionary<Material, List<CombineInstance>>();
        var matOrder = new List<Material>();
        Matrix4x4 rootWorldToLocal = srcFrame.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            var mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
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

        if (matOrder.Count == 0)
        {
            Debug.LogError("[ReplaceWithFrameEmas] No valid materials/submeshes found to merge.");
            return;
        }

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

        Mesh combinedMesh = new Mesh();
        combinedMesh.name = "Frame_Emas_Combined";
        if (CountVertices(perMatMeshes) > 65535) combinedMesh.indexFormat = IndexFormat.UInt32;
        combinedMesh.CombineMeshes(finalCombines, false, false);
        combinedMesh.RecalculateBounds();
        combinedMesh.Optimize();

        for (int i = 0; i < perMatMeshes.Count; i++)
        {
            Object.DestroyImmediate(perMatMeshes[i]);
        }

        if (!Directory.Exists("Assets/Meshes")) Directory.CreateDirectory("Assets/Meshes");
        string meshAssetPath = "Assets/Meshes/Frame_Emas_Combined.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null)
        {
            AssetDatabase.DeleteAsset(meshAssetPath);
        }
        AssetDatabase.CreateAsset(combinedMesh, meshAssetPath);
        AssetDatabase.SaveAssets();

        // Remove old child mesh objects from Arjuna's frame (keep any non-mesh children like Description)
        var toDelete = new List<GameObject>();
        for (int i = 0; i < srcFrame.childCount; i++)
        {
            Transform ch = srcFrame.GetChild(i);
            if (ch.name.IndexOf("description", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (ch.GetComponentInChildren<MeshFilter>(true) != null)
            {
                toDelete.Add(ch.gameObject);
            }
        }
        foreach (var go in toDelete)
        {
            Undo.DestroyObjectImmediate(go);
        }

        Undo.RecordObject(srcFrame.gameObject, "Rename & Optimize Frame Description");
        srcFrame.gameObject.name = "Frame Description";

        MeshFilter rootMf = srcFrame.GetComponent<MeshFilter>();
        if (rootMf == null) rootMf = Undo.AddComponent<MeshFilter>(srcFrame.gameObject);
        rootMf.sharedMesh = combinedMesh;

        MeshRenderer rootMr = srcFrame.GetComponent<MeshRenderer>();
        if (rootMr == null) rootMr = Undo.AddComponent<MeshRenderer>(srcFrame.gameObject);
        rootMr.sharedMaterials = matOrder.ToArray();
        rootMr.shadowCastingMode = ShadowCastingMode.Off;
        rootMr.receiveShadows = false;
        rootMr.lightProbeUsage = LightProbeUsage.Off;
        rootMr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // 2. Copy to every other Wayang card, preserving each card's Description TMP child
        for (int i = 0; i < OtherCards.Length; i++)
        {
            GameObject card = GameObject.Find(OtherCards[i]);
            if (card == null) continue;

            Transform oldFrame = card.transform.Find("Frame Description");
            if (oldFrame != null)
            {
                // Preserve any Description TMP child by moving it directly under the card root (worldPositionStays: true)
                var moveList = new List<Transform>();
                for (int c = 0; c < oldFrame.childCount; c++)
                {
                    Transform ch = oldFrame.GetChild(c);
                    if (ch.name.IndexOf("description", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        ch.GetComponentInChildren<TMPro.TMP_Text>(true) != null)
                    {
                        moveList.Add(ch);
                    }
                }
                foreach (var m in moveList)
                {
                    Undo.SetTransformParent(m, card.transform, true, "Preserve Description Text");
                }

                Undo.DestroyObjectImmediate(oldFrame.gameObject);
            }

            // Also remove any leftover "Frame Emas" duplicates if present
            Transform oldEmas = card.transform.Find("Frame Emas 2");
            if (oldEmas != null) Undo.DestroyObjectImmediate(oldEmas.gameObject);

            GameObject clone = Object.Instantiate(srcFrame.gameObject, card.transform, false);
            Undo.RegisterCreatedObjectUndo(clone, "Copy Frame Description");
            clone.name = "Frame Description";
            clone.transform.localPosition = srcFrame.localPosition;
            clone.transform.localRotation = srcFrame.localRotation;
            clone.transform.localScale = srcFrame.localScale;
        }

        Scene scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[ReplaceWithFrameEmas] Merged Arjuna's frame ({matOrder.Count} materials, {combinedMesh.vertexCount} verts) -> 'Frame Description' and copied to all cards in {scene.name}.");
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
}
#endif
