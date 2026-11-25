using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SetupWayangGLBModels
{
    private struct CharacterConfig
    {
        public string TargetName;
        public string GlbPath;
        public Vector3 Position;
        public Vector3 Scale;
        public Vector3 Rotation;

        public CharacterConfig(string targetName, string glbPath, Vector3 position, Vector3 scale, Vector3 rotation)
        {
            TargetName = targetName;
            GlbPath = glbPath;
            Position = position;
            Scale = scale;
            Rotation = rotation;
        }
    }

    [MenuItem("Wayang/Inspect GLB Assets")]
    public static void InspectGlbAssets()
    {
        string[] glbPaths = new string[]
        {
            "Assets/3D Models/Arjuna/arjuna 3d.glb",
            "Assets/3D Models/Bima/bima 3d.glb",
            "Assets/3D Models/Gatotkaca/gatotkaca 3d.glb",
            "Assets/3D Models/Puntadewa/puntadewa 3d.glb",
            "Assets/3D Models/Rahwana/rahwana 3d.glb",
            "Assets/3D Models/Semar/semar 3d.glb"
        };

        foreach (string path in glbPaths)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError($"[GLB] Failed to load prefab at: {path}");
                continue;
            }

            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
            MeshRenderer mr = prefab.GetComponentInChildren<MeshRenderer>(true);
            int vertCount = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
            string matName = mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.name : "None";

            Debug.Log($"[GLB] Successfully inspected {path}: Name={prefab.name}, Vertices={vertCount}, Material={matName}");
        }
    }

    [MenuItem("Wayang/Setup GLB Models in Scene")]
    public static void SetupScene()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "MainARScene")
        {
            Debug.LogError($"Active scene is not MainARScene, it is {scene.name}");
            return;
        }

        // Standard Vuforia ImageTarget scale for wayang models:
        // Vuforia cards have scale 0.1 - 0.2 meters. Models scaled to (0.1, 0.1, 0.1) or (0.08, 0.08, 0.08)
        // Position at ~y=0.18 (standing above card)
        CharacterConfig[] configs = new CharacterConfig[]
        {
            new CharacterConfig("Arjuna", "Assets/3D Models/Arjuna/arjuna 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterConfig("Bima", "Assets/3D Models/Bima/bima 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterConfig("Gatotkaca", "Assets/3D Models/Gatotkaca/gatotkaca 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterConfig("Puntadewa", "Assets/3D Models/Puntadewa/puntadewa 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterConfig("Rahwana", "Assets/3D Models/Rahwana/rahwana 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero),
            new CharacterConfig("Semar", "Assets/3D Models/Semar/semar 3d.glb", new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.1f, 0.1f), Vector3.zero)
        };

        HashSet<string> activeCharacters = new HashSet<string>();
        foreach (var cfg in configs) activeCharacters.Add(cfg.TargetName);
        activeCharacters.Add("Wawa");

        foreach (var cfg in configs)
        {
            GameObject targetObj = GameObject.Find(cfg.TargetName);
            if (targetObj == null)
            {
                Debug.LogWarning($"Target GameObject not found: {cfg.TargetName}");
                continue;
            }

            targetObj.SetActive(true);

            // Reimport GLB
            AssetDatabase.ImportAsset(cfg.GlbPath, ImportAssetOptions.ForceUpdate);
            GameObject glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cfg.GlbPath);
            if (glbPrefab == null)
            {
                Debug.LogError($"Could not load GLB at {cfg.GlbPath}");
                continue;
            }

            // Clean up any old placeholder / model objects under target
            List<GameObject> toDestroy = new List<GameObject>();
            for (int i = 0; i < targetObj.transform.childCount; i++)
            {
                Transform child = targetObj.transform.GetChild(i);
                string cn = child.name.ToLower();
                if (cn.Contains("sphere") || cn.Contains("3d") || cn.Contains(cfg.TargetName.ToLower()))
                {
                    // Don't destroy UI elements like '3D Card'
                    if (child.name == "3D Card" || child.name == "Frame Description" || child.name == "NamePlate" || child.name == "tombol")
                        continue;

                    toDestroy.Add(child.gameObject);
                }
            }

            foreach (var go in toDestroy)
            {
                Undo.DestroyObjectImmediate(go);
            }

            // Instantiate GLB prefab under the ImageTarget
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, targetObj.transform);
            instance.name = $"{cfg.TargetName} 3D";
            instance.transform.localPosition = cfg.Position;
            instance.transform.localEulerAngles = cfg.Rotation;
            instance.transform.localScale = cfg.Scale;

            // Ensure RotateOnDrag, SmoothCardReveal, and Collider exist
            RotateOnDrag rod = instance.GetComponent<RotateOnDrag>();
            if (rod == null) rod = Undo.AddComponent<RotateOnDrag>(instance);

            SmoothCardReveal scr = instance.GetComponent<SmoothCardReveal>();
            if (scr == null) scr = Undo.AddComponent<SmoothCardReveal>(instance);

            // Ensure child renderers are enabled
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
            }

            Collider col = instance.GetComponent<Collider>();
            if (col == null)
            {
                BoxCollider box = Undo.AddComponent<BoxCollider>(instance);
                // Compute bounds from child renderers
                Renderer[] rends = instance.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                    box.center = instance.transform.InverseTransformPoint(b.center);
                    box.size = instance.transform.InverseTransformVector(b.size);
                    box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
                }
            }

            Debug.Log($"[Setup] Successfully attached {instance.name} to {cfg.TargetName}");
        }

        // Deactivate inactive character targets
        string[] allTargets = new string[] { "Bagong", "Gareng", "Hanoman", "Karna", "Kresna", "Petruk" };
        foreach (string tName in allTargets)
        {
            GameObject tObj = GameObject.Find(tName);
            if (tObj != null)
            {
                Undo.RecordObject(tObj, $"Deactivate {tName}");
                tObj.SetActive(false);
                Debug.Log($"[Setup] Deactivated inactive target: {tName}");
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Setup] All GLB models configured and scene saved successfully!");
    }
}
