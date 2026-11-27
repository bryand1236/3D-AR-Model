#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SplitFrameDescription
{
    [MenuItem("Wayang/Split Arjuna Frame Description")]
    public static void SplitArjunaFrame()
    {
        GameObject arjuna = GameObject.Find("Arjuna");
        if (arjuna == null)
        {
            Debug.LogError("[SplitFrameDescription] 'Arjuna' not found in active scene.");
            return;
        }

        Transform frameTf = arjuna.transform.Find("Frame Description");
        if (frameTf == null)
        {
            Debug.LogError("[SplitFrameDescription] 'Arjuna/Frame Description' not found.");
            return;
        }

        MeshFilter mf = frameTf.GetComponent<MeshFilter>();
        MeshRenderer mr = frameTf.GetComponent<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null)
        {
            Debug.LogWarning("[SplitFrameDescription] 'Arjuna/Frame Description' has no MeshFilter/MeshRenderer to split.");
            return;
        }

        Mesh srcMesh = mf.sharedMesh;
        Material[] srcMats = mr.sharedMaterials;
        int subCount = srcMesh.subMeshCount;
        if (subCount <= 1)
        {
            Debug.LogWarning("[SplitFrameDescription] Mesh only has 1 submesh; nothing to split.");
            return;
        }

        string outDir = "Assets/Meshes/Arjuna_FrameParts";
        if (!Directory.Exists(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        Vector3[] srcVerts = srcMesh.vertices;
        Vector3[] srcNormals = srcMesh.normals;
        Vector4[] srcTangents = srcMesh.tangents;
        Vector2[] srcUv = srcMesh.uv;
        Vector2[] srcUv2 = srcMesh.uv2;
        Color[] srcColors = srcMesh.colors;

        for (int s = 0; s < subCount; s++)
        {
            int[] tris = srcMesh.GetTriangles(s);
            if (tris == null || tris.Length == 0) continue;

            var remap = new Dictionary<int, int>();
            var newVerts = new List<Vector3>();
            var newNormals = srcNormals != null && srcNormals.Length == srcVerts.Length ? new List<Vector3>() : null;
            var newTangents = srcTangents != null && srcTangents.Length == srcVerts.Length ? new List<Vector4>() : null;
            var newUv = srcUv != null && srcUv.Length == srcVerts.Length ? new List<Vector2>() : null;
            var newUv2 = srcUv2 != null && srcUv2.Length == srcVerts.Length ? new List<Vector2>() : null;
            var newColors = srcColors != null && srcColors.Length == srcVerts.Length ? new List<Color>() : null;
            int[] newTris = new int[tris.Length];

            for (int i = 0; i < tris.Length; i++)
            {
                int oldIdx = tris[i];
                if (!remap.TryGetValue(oldIdx, out int newIdx))
                {
                    newIdx = newVerts.Count;
                    remap[oldIdx] = newIdx;
                    newVerts.Add(srcVerts[oldIdx]);
                    if (newNormals != null) newNormals.Add(srcNormals[oldIdx]);
                    if (newTangents != null) newTangents.Add(srcTangents[oldIdx]);
                    if (newUv != null) newUv.Add(srcUv[oldIdx]);
                    if (newUv2 != null) newUv2.Add(srcUv2[oldIdx]);
                    if (newColors != null) newColors.Add(srcColors[oldIdx]);
                }
                newTris[i] = newIdx;
            }

            Mesh partMesh = new Mesh();
            Material mat = s < srcMats.Length ? srcMats[s] : null;
            string matName = mat != null ? mat.name : $"Part_{s}";
            string partName = $"FramePart_{s}_{matName}";
            partMesh.name = partName;

            partMesh.SetVertices(newVerts);
            if (newNormals != null) partMesh.SetNormals(newNormals);
            if (newTangents != null) partMesh.SetTangents(newTangents);
            if (newUv != null) partMesh.SetUVs(0, newUv);
            if (newUv2 != null) partMesh.SetUVs(1, newUv2);
            if (newColors != null) partMesh.SetColors(newColors);
            partMesh.SetTriangles(newTris, 0);
            partMesh.RecalculateBounds();

            string assetPath = $"{outDir}/{partName}.asset";
            AssetDatabase.CreateAsset(partMesh, assetPath);

            GameObject childGo = new GameObject(partName);
            Undo.RegisterCreatedObjectUndo(childGo, "Split Frame Part");
            childGo.transform.SetParent(frameTf, false);
            childGo.transform.localPosition = Vector3.zero;
            childGo.transform.localRotation = Quaternion.identity;
            childGo.transform.localScale = Vector3.one;

            var childMf = childGo.AddComponent<MeshFilter>();
            childMf.sharedMesh = partMesh;

            var childMr = childGo.AddComponent<MeshRenderer>();
            childMr.sharedMaterial = mat;
            childMr.shadowCastingMode = mr.shadowCastingMode;
            childMr.receiveShadows = mr.receiveShadows;
        }

        Undo.DestroyObjectImmediate(mr);
        Undo.DestroyObjectImmediate(mf);

        AssetDatabase.SaveAssets();
        Scene scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[SplitFrameDescription] Split Arjuna/Frame Description into {subCount} separate child meshes in {scene.name}.");
    }
}
#endif
