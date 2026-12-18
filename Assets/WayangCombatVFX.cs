using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Rendering;

/// <summary>
/// Pooled, camera-facing combat impact VFX for Wayang Kulit duels.
/// Renders a Javanese gold/crimson shockwave ring, core starburst flash, and radial spark streaks
/// using lightweight shared meshes and MaterialPropertyBlock tinting (no ParticleSystem module required).
/// </summary>
public class WayangCombatVFX : MonoBehaviour
{
    private static WayangCombatVFX instance;
    private static bool isQuitting = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        isQuitting = false;
        instance = null;
    }

    public static WayangCombatVFX Instance
    {
        get
        {
            if (isQuitting) return null;
            if (instance == null)
            {
                instance = Object.FindAnyObjectByType<WayangCombatVFX>();
                if (instance == null)
                {
                    var go = new GameObject("WayangCombatVFX");
                    instance = go.AddComponent<WayangCombatVFX>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
    }

    private const int SparksPerBurst = 10;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    // Palette matching the Wayang AR gold/crimson aesthetic
    private static readonly Color CreamFlash = new Color(1.00f, 0.96f, 0.84f, 1.0f);
    private static readonly Color JavaneseGold = new Color(1.00f, 0.80f, 0.24f, 1.0f);
    private static readonly Color CrimsonEmber = new Color(1.00f, 0.32f, 0.10f, 1.0f);

    private class SparkData
    {
        public Transform tf;
        public MeshRenderer renderer;
        public Vector2 dir;
        public float speed;
        public float length;
        public float thickness;
        public float lifetime;
        public Color baseColor;
    }

    private class ImpactBurstInstance
    {
        public GameObject root;
        public Transform rootTf;

        public Transform ringTf;
        public MeshRenderer ringRenderer;

        public Transform flashTf;
        public MeshRenderer flashRenderer;

        public SparkData[] sparks;

        public float elapsed;
        public float duration;
        public float worldScale;
        public bool isHeavy;
        public Vector3 basePosition;
    }

    private UnityEngine.Pool.ObjectPool<ImpactBurstInstance> pool;
    private readonly List<ImpactBurstInstance> activeBursts = new List<ImpactBurstInstance>(8);

    private Mesh sharedQuadMesh;
    private Material ringMaterial;
    private Material flashMaterial;
    private Material sparkMaterial;
    private Texture2D ringTexture;
    private Texture2D flashTexture;
    private Texture2D sparkTexture;
    private MaterialPropertyBlock propBlock;
    private bool useBaseColorProp;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureResources();
        pool = new UnityEngine.Pool.ObjectPool<ImpactBurstInstance>(
            createFunc: CreateBurstInstance,
            actionOnGet: inst => inst.root.SetActive(true),
            actionOnRelease: inst => inst.root.SetActive(false),
            actionOnDestroy: inst => { if (inst.root != null) Destroy(inst.root); },
            collectionCheck: false,
            defaultCapacity: 4,
            maxSize: 16);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (pool != null)
        {
            pool.Clear();
            pool = null;
        }
        if (sharedQuadMesh != null) Destroy(sharedQuadMesh);
        if (ringMaterial != null) Destroy(ringMaterial);
        if (flashMaterial != null) Destroy(flashMaterial);
        if (sparkMaterial != null) Destroy(sparkMaterial);
        if (ringTexture != null) Destroy(ringTexture);
        if (flashTexture != null) Destroy(flashTexture);
        if (sparkTexture != null) Destroy(sparkTexture);
    }

    /// <summary>
    /// Spawns a pooled Wayang hit impact effect at the given world position.
    /// Automatically scales to match either MainARScene (~0.1) or ZapparARScene (~1.0).
    /// </summary>
    public static void PlayHitEffect(Vector3 worldPos, Vector3 hitDirection, float worldScale, bool isHeavy)
    {
        WayangCombatVFX vfx = Instance;
        if (vfx == null) return;
        vfx.SpawnBurst(worldPos, hitDirection, worldScale, isHeavy);
    }

    private void SpawnBurst(Vector3 worldPos, Vector3 hitDirection, float worldScale, bool isHeavy)
    {
        EnsureResources();
        if (pool == null) return;

        ImpactBurstInstance burst = pool.Get();
        burst.elapsed = 0f;
        burst.duration = isHeavy ? 0.34f : 0.25f;
        burst.worldScale = Mathf.Max(0.05f, worldScale);
        burst.isHeavy = isHeavy;
        burst.basePosition = worldPos;
        burst.rootTf.position = worldPos;

        Transform cam = FaceCamera.MainCameraTransform;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        burst.rootTf.rotation = cam != null ? cam.rotation : Quaternion.identity;

        int activeSparkCount = isHeavy ? SparksPerBurst : 7;
        for (int i = 0; i < burst.sparks.Length; i++)
        {
            SparkData sp = burst.sparks[i];
            bool enableSpark = i < activeSparkCount;
            sp.renderer.enabled = enableSpark;
            if (!enableSpark) continue;

            // Fan sparks across 360 degrees with slight bias toward impact travel direction
            float baseAngle = (i / (float)activeSparkCount) * Mathf.PI * 2f + Random.Range(-0.28f, 0.28f);
            sp.dir = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
            sp.speed = Random.Range(1.6f, isHeavy ? 3.8f : 2.8f) * burst.worldScale;
            sp.length = Random.Range(0.20f, isHeavy ? 0.42f : 0.30f) * burst.worldScale;
            sp.thickness = Random.Range(0.035f, isHeavy ? 0.065f : 0.048f) * burst.worldScale;
            sp.lifetime = burst.duration * Random.Range(0.72f, 1.0f);
            sp.baseColor = (i % 3 == 0) ? CreamFlash : (i % 2 == 0 ? JavaneseGold : CrimsonEmber);

            float angleDeg = Mathf.Atan2(sp.dir.y, sp.dir.x) * Mathf.Rad2Deg;
            sp.tf.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            sp.tf.localPosition = Vector3.zero;
            sp.tf.localScale = new Vector3(sp.length, sp.thickness, 1f);
        }

        UpdateBurstVisuals(burst, 0f);
        activeBursts.Add(burst);
    }

    private void LateUpdate()
    {
        if (activeBursts.Count == 0) return;

        Transform cam = FaceCamera.MainCameraTransform;
        if (cam == null && Camera.main != null) cam = Camera.main.transform;

        float dt = Time.deltaTime;
        for (int i = activeBursts.Count - 1; i >= 0; i--)
        {
            ImpactBurstInstance burst = activeBursts[i];
            burst.elapsed += dt;

            if (cam != null)
            {
                burst.rootTf.rotation = cam.rotation;
            }

            if (burst.elapsed >= burst.duration)
            {
                activeBursts.RemoveAt(i);
                pool.Release(burst);
                continue;
            }

            UpdateBurstVisuals(burst, burst.elapsed);
        }
    }

    private void UpdateBurstVisuals(ImpactBurstInstance burst, float elapsed)
    {
        float t = Mathf.Clamp01(elapsed / burst.duration);
        float easeOut = 1f - Mathf.Pow(1f - t, 3f);
        float s = burst.worldScale;

        // 1. Expanding golden/crimson shockwave ring
        float ringMin = 0.14f * s;
        float ringMax = (burst.isHeavy ? 1.25f : 0.78f) * s;
        float ringScale = Mathf.Lerp(ringMin, ringMax, easeOut);
        burst.ringTf.localScale = new Vector3(ringScale, ringScale, 1f);

        Color ringCol = Color.Lerp(JavaneseGold, CrimsonEmber, t);
        ringCol.a = (1f - t) * (burst.isHeavy ? 0.95f : 0.85f);
        SetRendererColor(burst.ringRenderer, ringCol);

        // 2. Quick core starburst flash (snaps large quickly then shrinks & fades)
        float flashT = Mathf.Clamp01(elapsed / (burst.duration * 0.65f));
        float flashPulse = Mathf.Sin(flashT * Mathf.PI);
        float flashScale = (burst.isHeavy ? 0.82f : 0.54f) * s * (0.35f + 0.65f * flashPulse);
        burst.flashTf.localScale = new Vector3(flashScale, flashScale, 1f);
        burst.flashTf.localRotation = Quaternion.Euler(0f, 0f, elapsed * (burst.isHeavy ? 140f : 90f));

        Color flashCol = Color.Lerp(CreamFlash, JavaneseGold, flashT);
        flashCol.a = (1f - flashT) * 0.95f;
        SetRendererColor(burst.flashRenderer, flashCol);

        // 3. Radial spark streaks with deceleration and shrink-to-zero
        for (int i = 0; i < burst.sparks.Length; i++)
        {
            SparkData sp = burst.sparks[i];
            if (!sp.renderer.enabled) continue;

            float st = Mathf.Clamp01(elapsed / sp.lifetime);
            if (st >= 1f)
            {
                sp.renderer.enabled = false;
                continue;
            }

            float stEase = 1f - (1f - st) * (1f - st);
            float dist = sp.speed * sp.lifetime * stEase * 0.65f;
            float gravityDrop = 0.45f * s * st * st;

            sp.tf.localPosition = new Vector3(sp.dir.x * dist, sp.dir.y * dist - gravityDrop, -0.01f * s);
            float taper = 1f - st;
            sp.tf.localScale = new Vector3(sp.length * (0.4f + 0.6f * taper), sp.thickness * taper, 1f);

            Color sparkCol = sp.baseColor;
            sparkCol.a = taper;
            SetRendererColor(sp.renderer, sparkCol);
        }
    }

    private void SetRendererColor(MeshRenderer rend, Color color)
    {
        if (rend == null) return;
        propBlock.Clear();
        propBlock.SetColor(useBaseColorProp ? BaseColorId : ColorId, color);
        if (useBaseColorProp) propBlock.SetColor(ColorId, color);
        rend.SetPropertyBlock(propBlock);
    }

    private ImpactBurstInstance CreateBurstInstance()
    {
        var inst = new ImpactBurstInstance();
        inst.root = new GameObject("WayangImpactBurst");
        inst.root.transform.SetParent(transform, false);
        inst.rootTf = inst.root.transform;

        // Ring layer
        GameObject ringGo = CreateEffectQuad("ShockwaveRing", inst.rootTf, ringMaterial, 3001);
        inst.ringTf = ringGo.transform;
        inst.ringRenderer = ringGo.GetComponent<MeshRenderer>();

        // Flash layer
        GameObject flashGo = CreateEffectQuad("StarburstFlash", inst.rootTf, flashMaterial, 3002);
        inst.flashTf = flashGo.transform;
        inst.flashRenderer = flashGo.GetComponent<MeshRenderer>();

        // Radial sparks
        inst.sparks = new SparkData[SparksPerBurst];
        for (int i = 0; i < SparksPerBurst; i++)
        {
            GameObject sparkGo = CreateEffectQuad($"Spark_{i}", inst.rootTf, sparkMaterial, 3003);
            inst.sparks[i] = new SparkData
            {
                tf = sparkGo.transform,
                renderer = sparkGo.GetComponent<MeshRenderer>()
            };
        }

        return inst;
    }

    private GameObject CreateEffectQuad(string objName, Transform parent, Material mat, int sortingOrder)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(parent, false);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = sharedQuadMesh;

        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null)
        {
            mr.sharedMaterial = mat;
        }
        else
        {
            mr.enabled = false;
        }
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.sortingOrder = sortingOrder;

        return go;
    }

    private void EnsureResources()
    {
        if (propBlock == null) propBlock = new MaterialPropertyBlock();
        if (sharedQuadMesh == null) sharedQuadMesh = BuildUnitQuadMesh();
        if (ringTexture == null) ringTexture = BuildRingTexture(64);
        if (flashTexture == null) flashTexture = BuildStarburstTexture(64);
        if (sparkTexture == null) sparkTexture = BuildSparkTexture(64, 16);

        if (ringMaterial == null) ringMaterial = CreateTransparentMaterial(ringTexture, "WayangRingMat");
        if (flashMaterial == null) flashMaterial = CreateTransparentMaterial(flashTexture, "WayangFlashMat");
        if (sparkMaterial == null) sparkMaterial = CreateTransparentMaterial(sparkTexture, "WayangSparkMat");
    }

    private Material CreateTransparentMaterial(Texture2D tex, string matName)
    {
        // Load shader-safe base material from Resources so Unity never strips Sprites/Default in builds
        Material baseMat = Resources.Load<Material>("WayangVFXBase");
        if (baseMat == null)
        {
            baseMat = Resources.GetBuiltinResource<Material>("Sprites-Default.mat");
        }

        Material mat;
        if (baseMat != null)
        {
            mat = new Material(baseMat);
            useBaseColorProp = mat.HasProperty(BaseColorId);
        }
        else
        {
            Shader shader = Shader.Find("Sprites/Default");
            useBaseColorProp = false;

            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                useBaseColorProp = true;
            }
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
                useBaseColorProp = true;
            }
            if (shader == null)
            {
                return null;
            }

            mat = new Material(shader);
        }

        mat.name = matName;
        mat.mainTexture = tex;

        if (useBaseColorProp)
        {
            // Configure URP Transparent blending
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        return mat;
    }

    private static Mesh BuildUnitQuadMesh()
    {
        var mesh = new Mesh { name = "WayangVFXQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Texture2D BuildRingTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "WayangRingTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = (size - 1) * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                // Crisp shockwave ring peaked at r = 0.78
                float ringDist = Mathf.Abs(r - 0.78f) / 0.16f;
                float ringAlpha = Mathf.Exp(-ringDist * ringDist * 2.2f);
                if (r > 0.98f) ringAlpha = 0f;

                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(ringAlpha * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildStarburstTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "WayangStarburstTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float half = (size - 1) * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                // 8-point Javanese sunburst rays + bright core glow
                float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 4f);
                float maxR = Mathf.Lerp(0.38f, 0.95f, rays);
                float falloff = Mathf.Clamp01(1f - (r / maxR));
                float core = Mathf.Exp(-r * r * 12f);
                float alpha = Mathf.Clamp01(core + falloff * falloff * 0.85f);

                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildSparkTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "WayangSparkTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float halfW = (width - 1) * 0.5f;
        float halfH = (height - 1) * 0.5f;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float nx = (x - halfW) / halfW;
                float ny = (y - halfH) / halfH;
                float distSq = nx * nx + ny * ny;
                float alpha = Mathf.Clamp01(1f - distSq);
                alpha *= alpha;

                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                pixels[y * width + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
