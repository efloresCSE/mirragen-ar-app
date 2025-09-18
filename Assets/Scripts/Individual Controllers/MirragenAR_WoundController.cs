using UnityEngine;
using Mediapipe.Unity;

public class MirragenAR_WoundController : MonoBehaviour
{
    [Header("Hand Tracking Settings")]
    [SerializeField] private float smoothing = 5f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.2f, 0f);
    [SerializeField] private Vector3 targetScale = new Vector3(0.5f, 0.5f, 0.5f);

    [Header("Position Constraints")]
    [SerializeField] private float maxZDistance = 70f;
    [SerializeField] private float minZDistance = 0.5f;

    [Header("Fade Settings")]
    [SerializeField] private float fadeInDuration = 2f;
    [SerializeField] private float stayDuration = 12f;
    [SerializeField] private float fadeOutDuration = 2f;

    [Header("Crossfade Settings")]
    [SerializeField] private float crossFadeDuration = 0.4f;

    [Header("Multi-Texture Swapping")]
    [SerializeField] private Texture2D[] woundTextures = new Texture2D[6];
    [SerializeField] private float[] swapDelays = new float[5] { 2f, 4f, 6f, 8f, 10f };
    [SerializeField] private bool enableTextureSwapping = true;

    [Header("Control Settings")]
    [SerializeField] private bool startTrackingOnAwake = false;
    [SerializeField] private bool autoStart = false;

    private MultiHandLandmarkListAnnotation multiHandAnnotation;
    private Camera mainCamera;
    private bool isTracking = false;

    private Renderer woundRendererA;
    private Renderer woundRendererB;
    private Material woundMatA;
    private Material woundMatB;
    private Color baseColorA = Color.white;
    private Color baseColorB = Color.white;

    private float globalAlpha = 0f;
    private float layerAAlpha = 1f;
    private float layerBAlpha = 0f;

    private bool isFading = false;
    private float fadeStartTime;
    public enum FadeState { Hidden, Positioning, FadeIn, Stay, FadeOut, Complete }
    private FadeState currentFadeState = FadeState.Hidden;

    private float currentFadeInDuration;
    private float currentStayDuration;
    private float currentFadeOutDuration;

    private int currentTextureIndex = 0;
    private bool[] swapsCompleted = new bool[5];
    private bool[] swapsScheduled = new bool[5];
    private float sequenceStartTime;

    private bool isCrossfading = false;
    private float crossfadeStartTime;
    private int crossfadeTargetIndex = -1;

    void Start()
    {
        mainCamera = Camera.main;
        multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();
        transform.localScale = targetScale;

        InitializeRenderersAndMaterials();
        SetGlobalAlpha(0f);

        currentFadeInDuration = fadeInDuration;
        currentStayDuration = stayDuration;
        currentFadeOutDuration = fadeOutDuration;

        ResetSwapTracking();

        if (startTrackingOnAwake) StartTracking();
        if (autoStart) StartWoundSequence();
    }

    void Update()
    {
        if (isTracking) UpdateHandTracking();
        if (isFading) UpdateFadeStates();
        if (enableTextureSwapping && currentFadeState == FadeState.Stay) CheckTextureSwaps();
        if (isCrossfading) UpdateCrossfade();
    }

    void InitializeRenderersAndMaterials()
    {
        woundRendererA = GetComponent<Renderer>();
        if (!woundRendererA) return;

        woundMatA = new Material(woundRendererA.material);
        woundRendererA.material = woundMatA;
        baseColorA = woundMatA.color;
        SetupMaterialForFade(woundMatA);

        if (woundTextures.Length > 0 && woundTextures[0])
        {
            woundMatA.mainTexture = woundTextures[0];
            currentTextureIndex = 0;
        }

        CreateOverlayRendererIfNeeded();

        woundMatB = new Material(woundMatA);
        SetupMaterialForFade(woundMatB);
        baseColorB = woundMatB.color;

        if (woundRendererB)
        {
            woundRendererB.material = woundMatB;
            woundMatB.renderQueue = Mathf.Max(3001, woundMatA.renderQueue + 1);
        }

        layerAAlpha = 1f;
        layerBAlpha = 0f;
        ApplyAlphas();
    }

    void CreateOverlayRendererIfNeeded()
    {
        Transform existing = transform.Find("WoundOverlay");
        if (existing != null)
        {
            woundRendererB = existing.GetComponent<Renderer>();
            return;
        }

        GameObject child = new GameObject("WoundOverlay");
        child.transform.SetParent(transform, false);
        child.layer = gameObject.layer;
        child.tag = gameObject.tag;

        var parentMR = GetComponent<MeshRenderer>();
        var parentMF = GetComponent<MeshFilter>();
        if (parentMR && parentMF && parentMF.sharedMesh)
        {
            var mf = child.AddComponent<MeshFilter>();
            mf.sharedMesh = parentMF.sharedMesh;

            var mr = child.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            woundRendererB = mr;
            return;
        }

        var parentSR = GetComponent<SpriteRenderer>();
        if (parentSR)
        {
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = parentSR.sprite;
            sr.drawMode = parentSR.drawMode;
            sr.sortingLayerID = parentSR.sortingLayerID;
            sr.sortingOrder = parentSR.sortingOrder + 1;
            woundRendererB = sr;
            return;
        }

        var fallbackMr = child.AddComponent<MeshRenderer>();
        var fallbackMf = child.AddComponent<MeshFilter>();
        fallbackMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fallbackMr.receiveShadows = false;
        woundRendererB = fallbackMr;
    }

    static void SetupMaterialForFade(Material m)
    {
        if (!m) return;
        if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.renderQueue = 3000;
        var c = m.color; c.a = 1f; m.color = c;
    }

    public void StartTracking()
    {
        isTracking = true;
    }

    public void StopTracking()
    {
        isTracking = false;
    }

    void UpdateHandTracking()
    {
        bool foundValidHand = false;

        if (multiHandAnnotation != null)
        {
            Transform multiHandTransform = multiHandAnnotation.transform;
            for (int i = 0; i < multiHandTransform.childCount; i++)
            {
                Transform child = multiHandTransform.GetChild(i);
                Vector3 childPos = child.position;
                if (childPos != Vector3.zero && childPos.z != 103f && childPos.magnitude > 0.1f)
                {
                    MoveToHandPosition(childPos);
                    foundValidHand = true;
                    break;
                }
            }
        }

        if (!foundValidHand)
        {
            var points = FindObjectsOfType<PointAnnotation>();
            if (points.Length >= 5)
            {
                Vector3 palmSum = Vector3.zero;
                int validPoints = 0;
                for (int i = 0; i < Mathf.Min(points.Length, 18); i++)
                {
                    if (points[i].transform.position.magnitude > 0.1f)
                    {
                        palmSum += points[i].transform.position;
                        validPoints++;
                    }
                }
                if (validPoints > 0)
                {
                    Vector3 palm = palmSum / validPoints;
                    MoveToHandPosition(palm);
                    foundValidHand = true;
                }
            }
        }
    }

    void MoveToHandPosition(Vector3 handPosition)
    {
        Vector3 targetPosition = handPosition + offset;
        targetPosition.z = Mathf.Clamp(targetPosition.z, minZDistance, maxZDistance);
        transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * smoothing);
        transform.localScale = targetScale;
    }

    void CheckTextureSwaps()
    {
        if (sequenceStartTime == 0f) return;

        float elapsedTime = Time.time - sequenceStartTime;

        for (int i = 0; i < swapDelays.Length && i < woundTextures.Length - 1; i++)
        {
            if (!swapsCompleted[i] && elapsedTime >= swapDelays[i])
            {
                int targetIndex = i + 1;
                BeginCrossfadeTo(targetIndex, crossFadeDuration);
                swapsCompleted[i] = true;
            }
        }
    }

    void BeginCrossfadeTo(int textureIndex, float duration)
    {
        if (textureIndex < 0 || textureIndex >= woundTextures.Length) return;
        if (!woundTextures[textureIndex]) return;
        if (!woundRendererB || !woundMatB) return;

        woundMatB.mainTexture = woundTextures[textureIndex];
        crossfadeTargetIndex = textureIndex;
        crossfadeStartTime = Time.time;
        isCrossfading = true;

        layerBAlpha = 0f;
        layerAAlpha = 1f;
        ApplyAlphas();

        woundRendererB.enabled = true;
    }

    void UpdateCrossfade()
    {
        float t = (crossFadeDuration <= 0f) ? 1f : Mathf.Clamp01((Time.time - crossfadeStartTime) / crossFadeDuration);
        float a = Mathf.SmoothStep(0f, 1f, t);

        layerAAlpha = 1f - a;
        layerBAlpha = a;
        ApplyAlphas();

        if (t >= 1f)
        {
            if (crossfadeTargetIndex >= 0 && woundMatA != null && woundMatB != null)
            {
                woundMatA.mainTexture = woundMatB.mainTexture;
                currentTextureIndex = crossfadeTargetIndex;
            }

            layerAAlpha = 1f;
            layerBAlpha = 0f;
            ApplyAlphas();

            isCrossfading = false;
            crossfadeTargetIndex = -1;
        }
    }

    public void SwapToTextureNow(int textureIndex)
    {
        BeginCrossfadeTo(textureIndex, crossFadeDuration);
    }

    public void ResetToFirstTexture()
    {
        if (woundTextures.Length > 0 && woundTextures[0] && woundMatA != null)
        {
            isCrossfading = false;
            crossfadeTargetIndex = -1;

            woundMatA.mainTexture = woundTextures[0];
            currentTextureIndex = 0;

            layerAAlpha = 1f;
            layerBAlpha = 0f;
            ApplyAlphas();

            ResetSwapTracking();
        }
    }

    void ResetSwapTracking()
    {
        currentTextureIndex = 0;
        for (int i = 0; i < swapsCompleted.Length; i++)
        {
            swapsCompleted[i] = false;
            swapsScheduled[i] = false;
        }
    }

    public void StartFullSequence()
    {
        ResetSwapTracking();
        sequenceStartTime = Time.time;

        isFading = true;
        fadeStartTime = Time.time;
        currentFadeState = FadeState.FadeIn;
    }

    public void StartFadeIn()
    {
        isFading = true;
        fadeStartTime = Time.time;
        currentFadeState = FadeState.FadeIn;
    }

    public void StartFadeOut()
    {
        isFading = true;
        fadeStartTime = Time.time;
        currentFadeState = FadeState.FadeOut;
    }

    public void StopFading()
    {
        isFading = false;
        currentFadeState = FadeState.Complete;
    }

    public void SetVisible()
    {
        SetGlobalAlpha(1f);
        currentFadeState = FadeState.Stay;
        isFading = false;
    }

    public void SetHidden()
    {
        SetGlobalAlpha(0f);
        currentFadeState = FadeState.Hidden;
        isFading = false;
    }

    void UpdateFadeStates()
    {
        float elapsed = Time.time - fadeStartTime;

        switch (currentFadeState)
        {
            case FadeState.FadeIn:
                if (elapsed <= currentFadeInDuration)
                {
                    float p = (currentFadeInDuration <= 0f) ? 1f : Mathf.Clamp01(elapsed / currentFadeInDuration);
                    SetGlobalAlpha(Mathf.Lerp(0f, 1f, p));
                }
                else
                {
                    SetGlobalAlpha(1f);
                    currentFadeState = FadeState.Stay;
                }
                break;

            case FadeState.Stay:
                SetGlobalAlpha(1f);
                if (elapsed >= currentFadeInDuration + currentStayDuration)
                {
                    currentFadeState = FadeState.FadeOut;
                }
                break;

            case FadeState.FadeOut:
                float outStart = currentFadeInDuration + currentStayDuration;
                if (elapsed <= outStart + currentFadeOutDuration)
                {
                    float pOut = (currentFadeOutDuration <= 0f) ? 1f : Mathf.Clamp01((elapsed - outStart) / currentFadeOutDuration);
                    SetGlobalAlpha(Mathf.Lerp(1f, 0f, pOut));
                }
                else
                {
                    SetGlobalAlpha(0f);
                    currentFadeState = FadeState.Complete;
                    isFading = false;
                }
                break;

            case FadeState.Complete:
                SetGlobalAlpha(0f);
                break;
        }
    }

    void SetGlobalAlpha(float a)
    {
        globalAlpha = Mathf.Clamp01(a);
        ApplyAlphas();
    }

    void ApplyAlphas()
    {
        if (woundMatA)
        {
            var cA = baseColorA;
            cA.a = globalAlpha * Mathf.Clamp01(layerAAlpha);
            woundMatA.color = cA;
        }
        if (woundMatB)
        {
            var cB = baseColorB;
            cB.a = globalAlpha * Mathf.Clamp01(layerBAlpha);
            woundMatB.color = cB;
        }

        if (woundRendererA) woundRendererA.enabled = (globalAlpha > 0f && layerAAlpha > 0f) || isCrossfading;
        if (woundRendererB) woundRendererB.enabled = (globalAlpha > 0f && layerBAlpha > 0f) || isCrossfading;
    }

    public void StartWoundSequence()
    {
        StartPositioning();
        Invoke(nameof(StartSequenceAfterPositioning), 1f);
    }

    public void StartPositioning()
    {
        StartTracking();
        currentFadeState = FadeState.Positioning;
        SetGlobalAlpha(0f);
        isFading = false;
    }

    public void StartSequenceAfterPositioning()
    {
        if (woundTextures.Length > 0 && woundTextures[0] && woundMatA)
        {
            woundMatA.mainTexture = woundTextures[0];
            currentTextureIndex = 0;
        }
        layerAAlpha = 1f;
        layerBAlpha = 0f;
        isCrossfading = false;
        ApplyAlphas();

        StartFullSequence();
    }

    public void SetOffset(Vector3 newOffset) { offset = newOffset; }
    public void SetSmoothing(float newSmoothing) { smoothing = newSmoothing; }
    public void SetScale(Vector3 newScale) { targetScale = newScale; transform.localScale = targetScale; }
    public void SetFadeTiming(float fadeIn, float stay, float fadeOut)
    {
        currentFadeInDuration = fadeIn;
        currentStayDuration = stay;
        currentFadeOutDuration = fadeOut;
    }
    public void SetSwapDelays(float[] delays)
    {
        if (delays.Length <= swapDelays.Length)
        {
            for (int i = 0; i < delays.Length; i++)
                swapDelays[i] = delays[i];
        }
    }
    public void SetEnableTextureSwapping(bool enable) { enableTextureSwapping = enable; }
    public void SetAutoStart(bool autoStartValue) { autoStart = autoStartValue; }

    public bool IsTracking() => isTracking;
    public bool IsFading() => isFading;
    public FadeState GetFadeState() => currentFadeState;
    public float GetCurrentAlpha() => globalAlpha;
    public int GetCurrentTextureIndex() => currentTextureIndex;
    public float[] GetSwapDelays() => swapDelays;
    public Vector3 GetHandOffset() => offset;
    public Vector3 GetCurrentPosition() => transform.position;
}
