using UnityEngine;
using Mediapipe.Unity;

public class MirragenAR_LogoController : MonoBehaviour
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
    [SerializeField] private float stayDuration = 4f;
    [SerializeField] private float fadeOutDuration = 2f;
    
    [Header("Control Settings")]
    [SerializeField] private bool autoStart = false;
    
    private MultiHandLandmarkListAnnotation multiHandAnnotation;
    private Camera mainCamera;
    private bool isTracking = false;
    
    private Material logoMaterial;
    private Renderer logoRenderer;
    private Color originalColor;
    private bool isFading = false;
    private float fadeStartTime;
    
    public enum FadeState { Positioning, FadeIn, Stay, FadeOut, Complete }
    private FadeState currentFadeState = FadeState.Positioning;
    
    private float currentFadeInDuration;
    private float currentStayDuration;
    private float currentFadeOutDuration;

    void Start()
    {
        mainCamera = Camera.main;
        multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();
        transform.localScale = targetScale;
        
        logoRenderer = GetComponent<Renderer>();
        if (logoRenderer != null)
        {
            logoMaterial = logoRenderer.material;
            originalColor = logoMaterial.color;
        }
        
        SetLogoAlpha(0f);
        
        currentFadeInDuration = fadeInDuration;
        currentStayDuration = stayDuration;
        currentFadeOutDuration = fadeOutDuration;
        
        if (autoStart) StartLogoSequence();
    }

    void Update()
    {
        if (isTracking) UpdateHandTracking();
        if (isFading) UpdateFadeStates();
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
    
    public void StartFading()
    {
        isFading = true;
        fadeStartTime = Time.time;
        currentFadeState = FadeState.FadeIn;
        SetLogoAlpha(0f);
    }
    
    public void StopFading()
    {
        isFading = false;
        currentFadeState = FadeState.Complete;
        SetLogoAlpha(0f);
    }
    
    void UpdateFadeStates()
    {
        float elapsedTime = Time.time - fadeStartTime;
        
        switch (currentFadeState)
        {
            case FadeState.FadeIn:
                if (elapsedTime <= currentFadeInDuration)
                {
                    float fadeInProgress = elapsedTime / currentFadeInDuration;
                    SetLogoAlpha(Mathf.Lerp(0f, 1f, fadeInProgress));
                }
                else
                {
                    SetLogoAlpha(1f);
                    currentFadeState = FadeState.Stay;
                }
                break;
                
            case FadeState.Stay:
                SetLogoAlpha(1f);
                
                if (elapsedTime >= currentFadeInDuration + currentStayDuration)
                {
                    currentFadeState = FadeState.FadeOut;
                }
                break;
                
            case FadeState.FadeOut:
                float fadeOutStartTime = currentFadeInDuration + currentStayDuration;
                if (elapsedTime <= fadeOutStartTime + currentFadeOutDuration)
                {
                    float fadeOutProgress = (elapsedTime - fadeOutStartTime) / currentFadeOutDuration;
                    SetLogoAlpha(Mathf.Lerp(1f, 0f, fadeOutProgress));
                }
                else
                {
                    SetLogoAlpha(0f);
                    currentFadeState = FadeState.Complete;
                    isFading = false;
                }
                break;
                
            case FadeState.Complete:
                SetLogoAlpha(0f);
                break;
        }
    }
    
    void SetLogoAlpha(float alpha)
    {
        if (logoMaterial == null) return;
        
        Color newColor = originalColor;
        newColor.a = Mathf.Clamp01(alpha);
        logoMaterial.color = newColor;
        
        if (logoRenderer != null)
        {
            logoRenderer.enabled = alpha > 0f;
        }
    }
    
    public void StartLogoSequence()
    {
        StartPositioning();
        Invoke(nameof(StartFadingAfterPositioning), 0.5f);
    }
    
    public void StartPositioning()
    {
        StartTracking();
        currentFadeState = FadeState.Positioning;
        SetLogoAlpha(0f);
        isFading = false;
    }
    
    public void StartFadingAfterPositioning()
    {
        StartFading();
    }
    
    public void SetFadeTiming(float fadeIn, float stay, float fadeOut)
    {
        currentFadeInDuration = fadeIn;
        currentStayDuration = stay;
        currentFadeOutDuration = fadeOut;
    }
    
    public void SetAutoStart(bool autoStartValue) { autoStart = autoStartValue; }
    
    public bool IsTracking() => isTracking;
    public bool IsFading() => isFading;
    public FadeState GetFadeState() => currentFadeState;
    public float GetCurrentAlpha() => logoMaterial != null ? logoMaterial.color.a : 0f;
    public Vector3 GetHandOffset() => offset;

    public void StopAll()
    {
        StopTracking();
        StopFading();
    }
}
