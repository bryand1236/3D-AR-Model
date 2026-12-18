using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Bridges MindAR.js WebGL image tracking to Unity <see cref="MindARImageTarget"/> components.
/// </summary>
public class MindARBridge : MonoBehaviour
{
    [SerializeField] private Camera arCamera;
    [SerializeField] private string targetsFileName = "targets.mind";

    private readonly Dictionary<int, MindARImageTarget> targets = new Dictionary<int, MindARImageTarget>();
    private bool isPaused = false;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void MindARStart(string gameObjectName, string targetsUrl);

    [DllImport("__Internal")]
    private static extern void MindARStop();

    [DllImport("__Internal")]
    private static extern void MindARSwitchCamera();

    [DllImport("__Internal")]
    private static extern void MindARSetPaused(int paused);
#endif

    private void Awake()
    {
        if (arCamera == null) arCamera = Camera.main;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (arCamera != null)
        {
            arCamera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            if (cam == null) continue;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.allowMSAA = false;
            cam.allowHDR = false;
            var urpData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpData != null)
            {
                urpData.renderPostProcessing = false;
            }
        }
#endif
    }

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        string url = Application.streamingAssetsPath.TrimEnd('/') + "/" + targetsFileName;
        MindARStart(gameObject.name, url);
#endif
    }

    private void OnDestroy()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MindARStop();
#endif
    }

    public void RegisterTarget(MindARImageTarget target)
    {
        if (target == null) return;
        if (targets.TryGetValue(target.TargetIndex, out var existing) && existing != null && existing != target)
        {
            Debug.LogWarning($"[MindARBridge] Duplicate targetIndex {target.TargetIndex}: overwriting '{existing.name}' with '{target.name}'.");
        }
        targets[target.TargetIndex] = target;
    }

    public void UnregisterTarget(MindARImageTarget target)
    {
        if (target != null && targets.TryGetValue(target.TargetIndex, out var existing) && existing == target)
            targets.Remove(target.TargetIndex);
    }

    public void SwitchCamera()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        MindARSwitchCamera();
#endif
    }

    public void SetPaused(bool paused)
    {
        if (isPaused == paused) return;
        isPaused = paused;
#if UNITY_WEBGL && !UNITY_EDITOR
        MindARSetPaused(paused ? 1 : 0);
#endif
    }

    public void OnMindARProjection(string csv)
    {
        if (arCamera == null || string.IsNullOrEmpty(csv) || !TryParseMatrix4x4(csv.AsSpan(), out Matrix4x4 proj)) return;
        arCamera.projectionMatrix = proj;
    }

    public void OnMindARTargetFound(string idxStr)
    {
        if (int.TryParse(idxStr, out int idx) && targets.TryGetValue(idx, out var t) && t != null)
            t.SetTracked(true);
    }

    public void OnMindARTargetLost(string idxStr)
    {
        if (int.TryParse(idxStr, out int idx) && targets.TryGetValue(idx, out var t) && t != null)
            t.SetTracked(false);
    }

    public void OnMindARTargetUpdated(string payload)
    {
        if (string.IsNullOrEmpty(payload)) return;
        int sep = payload.IndexOf('|');
        if (sep <= 0) return;
        if (!int.TryParse(payload.AsSpan(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx)) return;
        if (!targets.TryGetValue(idx, out var t) || t == null) return;
        if (TryParseMatrix4x4(payload.AsSpan(sep + 1), out Matrix4x4 m))
            t.ApplyMindARMatrix(m);
    }

    private static bool TryParseMatrix4x4(ReadOnlySpan<char> csv, out Matrix4x4 mat)
    {
        mat = Matrix4x4.identity;
        if (csv.IsEmpty) return false;

        Span<float> v = stackalloc float[16];
        int start = 0;
        for (int i = 0; i < 16; i++)
        {
            int comma = csv.Slice(start).IndexOf(',');
            ReadOnlySpan<char> token;
            if (i < 15)
            {
                if (comma < 0) return false;
                token = csv.Slice(start, comma);
                start += comma + 1;
            }
            else
            {
                if (comma >= 0) return false;
                token = csv.Slice(start);
            }

            if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
                !float.IsFinite(parsed))
            {
                return false;
            }
            v[i] = parsed;
        }

        // Column-major 4x4 from MindAR -> Unity Matrix4x4
        mat.SetColumn(0, new Vector4(v[0], v[1], v[2], v[3]));
        mat.SetColumn(1, new Vector4(v[4], v[5], v[6], v[7]));
        mat.SetColumn(2, new Vector4(v[8], v[9], v[10], v[11]));
        mat.SetColumn(3, new Vector4(v[12], v[13], v[14], v[15]));
        return true;
    }
}
