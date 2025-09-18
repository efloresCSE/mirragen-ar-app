using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Mediapipe.Unity;

public class MirragenAR_FloatingTextController : MonoBehaviour
{
    [Header("Hand Tracking Settings")]
    [SerializeField] private float smoothing = 5f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.3f, 0f);
    [SerializeField] private Vector3 targetScale = new Vector3(0.3f, 0.3f, 0.3f);

    [Header("Position Constraints")]
    [SerializeField] private float maxZDistance = 70f;
    [SerializeField] private float minZDistance = 0.5f;

    [Header("Text Settings")]
    [SerializeField] private string displayText = "Discover more at www.ets123.com";
    [SerializeField] private float fontSize = 24f;
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private FontStyles fontStyle = FontStyles.Normal;
    [SerializeField] private bool useTMP = true;
    [SerializeField] private TMP_FontAsset fontAsset;

    [Header("Fade Settings")]
    [SerializeField] private float fadeInDuration = 2f;
    [SerializeField] private float stayDuration = 5f;
    [SerializeField] private float fadeOutDuration = 2f;

    [Header("Control Settings")]
    [SerializeField] private bool autoStart = false;
    [SerializeField] private bool lookAtCamera = true;

    private MultiHandLandmarkListAnnotation multiHandAnnotation;
    private Camera mainCamera;
    private bool isTracking = false;

    private TextMeshPro textMeshPro;
    private Canvas textCanvas;
    private Text uiText;
    private Color originalTextColor;
    private bool tmpResourcesAvailable = false;

    private bool isFading = false;
    private float fadeStartTime;

    public enum FadeState { Positioning, FadeIn, Stay, FadeOut, Complete }
    private FadeState currentFadeState = FadeState.Positioning;

    private float currentFadeInDuration;
    private float currentStayDuration;
    private float currentFadeOutDuration;

    void Start()
    {
        CheckTMPResources();
        
        mainCamera = Camera.main;
        multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();
        transform.localScale = targetScale;

        InitializeTextComponent();

        currentFadeInDuration = fadeInDuration;
        currentStayDuration = stayDuration;
        currentFadeOutDuration = fadeOutDuration;

        SetTextAlpha(0f);

        if (autoStart) StartTextSequence();
    }

    void CheckTMPResources()
    {
        try
        {
            var tmpSettings = TMP_Settings.instance;
            tmpResourcesAvailable = (tmpSettings != null);
        }
        catch (System.Exception)
        {
            tmpResourcesAvailable = false;
        }
    }

    void Update()
    {
        if (isTracking) UpdateHandTracking();

        if (lookAtCamera && mainCamera != null)
        {
            transform.LookAt(mainCamera.transform);
            transform.Rotate(0, 180, 0);
        }

        if (isFading) UpdateFadeStates();
    }

    void InitializeTextComponent()
    {
        textMeshPro = GetComponent<TextMeshPro>();
        if (textMeshPro != null)
        {
            SetupTextMeshPro();
            return;
        }

        textCanvas = GetComponentInChildren<Canvas>();
        if (textCanvas != null)
        {
            uiText = GetComponentInChildren<Text>();
            if (uiText != null)
            {
                SetupUIText();
                return;
            }
        }

        if (useTMP && tmpResourcesAvailable)
        {
            CreateTextMeshPro();
        }
        else
        {
            CreateUIText();
        }
    }

    void SetupTextMeshPro()
    {
        textMeshPro.text = displayText;
        textMeshPro.fontSize = fontSize;
        textMeshPro.color = textColor;
        textMeshPro.fontStyle = fontStyle;
        textMeshPro.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null)
        {
            textMeshPro.font = fontAsset;
        }
        originalTextColor = textColor;
    }

    void SetupUIText()
    {
        uiText.text = displayText;
        uiText.fontSize = (int)fontSize;
        uiText.color = textColor;
        uiText.alignment = TextAnchor.MiddleCenter;
        Font sourceSansPro = Resources.Load<Font>("Fonts/SourceSansPro-Regular");
        if (sourceSansPro != null)
        {
            uiText.font = sourceSansPro;
        }
        else
        {
            Font sourceSansProAlt = Resources.Load<Font>("Fonts/Source Sans Pro Regular");
            if (sourceSansProAlt != null)
            {
                uiText.font = sourceSansProAlt;
            }
            else
            {
                Font sourceSansProFallback = Resources.Load<Font>("Fonts/SourceSansPro");
                if (sourceSansProFallback != null)
                {
                    uiText.font = sourceSansProFallback;
                }
            }
        }
        originalTextColor = textColor;
    }

    void CreateTextMeshPro()
    {
        try
        {
            textMeshPro = gameObject.AddComponent<TextMeshPro>();
            SetupTextMeshPro();
        }
        catch (System.Exception)
        {
            CreateUIText();
        }
    }

    void CreateUIText()
    {
        GameObject canvasGO = new GameObject("TextCanvas");
        canvasGO.transform.SetParent(transform);
        canvasGO.transform.localPosition = Vector3.zero;
        canvasGO.transform.localRotation = Quaternion.identity;
        canvasGO.transform.localScale = Vector3.one;

        textCanvas = canvasGO.AddComponent<Canvas>();
        textCanvas.renderMode = RenderMode.WorldSpace;
        textCanvas.worldCamera = mainCamera;

        RectTransform canvasRect = textCanvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(200, 50);
        canvasRect.localScale = new Vector3(0.01f, 0.01f, 0.01f);

        GameObject textGO = new GameObject("Text");
        textGO.transform.SetParent(canvasGO.transform);
        textGO.transform.localPosition = Vector3.zero;
        textGO.transform.localRotation = Quaternion.identity;
        textGO.transform.localScale = Vector3.one;

        uiText = textGO.AddComponent<Text>();
        uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform textRect = uiText.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.sizeDelta = Vector2.zero;
        textRect.anchoredPosition = Vector2.zero;

        SetupUIText();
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
        SetTextAlpha(0f);
    }

    public void StopFading()
    {
        isFading = false;
        currentFadeState = FadeState.Complete;
        SetTextAlpha(0f);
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
                    SetTextAlpha(Mathf.Lerp(0f, 1f, fadeInProgress));
                }
                else
                {
                    SetTextAlpha(1f);
                    currentFadeState = FadeState.Stay;
                }
                break;

            case FadeState.Stay:
                SetTextAlpha(1f);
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
                    SetTextAlpha(Mathf.Lerp(1f, 0f, fadeOutProgress));
                }
                else
                {
                    SetTextAlpha(0f);
                    currentFadeState = FadeState.Complete;
                    isFading = false;
                }
                break;

            case FadeState.Complete:
                SetTextAlpha(0f);
                break;
        }
    }

    void SetTextAlpha(float alpha)
    {
        alpha = Mathf.Clamp01(alpha);

        if (textMeshPro != null)
        {
            Color color = originalTextColor;
            color.a = alpha;
            textMeshPro.color = color;
        }
        else if (uiText != null)
        {
            Color color = originalTextColor;
            color.a = alpha;
            uiText.color = color;
        }
    }

    public void StartTextSequence()
    {
        StartPositioning();
        Invoke(nameof(StartFadingAfterPositioning), 1f);
    }

    public void StartPositioning()
    {
        StartTracking();
        currentFadeState = FadeState.Positioning;
        SetTextAlpha(0f);
        isFading = false;
    }

    public void StartFadingAfterPositioning()
    {
        StartFading();
    }

    public void SetText(string newText)
    {
        displayText = newText;
        if (textMeshPro != null)
        {
            textMeshPro.text = displayText;
        }
        else if (uiText != null)
        {
            uiText.text = displayText;
        }
    }

    public void SetFadeTiming(float fadeIn, float stay, float fadeOut)
    {
        currentFadeInDuration = fadeIn;
        currentStayDuration = stay;
        currentFadeOutDuration = fadeOut;
    }

    public void SetTextColor(Color color)
    {
        textColor = color;
        originalTextColor = color;

        if (textMeshPro != null)
        {
            textMeshPro.color = color;
        }
        else if (uiText != null)
        {
            uiText.color = color;
        }
    }

    public void SetFontSize(float size)
    {
        fontSize = size;
        if (textMeshPro != null)
        {
            textMeshPro.fontSize = fontSize;
        }
        else if (uiText != null)
        {
            uiText.fontSize = (int)fontSize;
        }
    }

    public void SetHandOffset(Vector3 newOffset) { offset = newOffset; }
    public void SetLookAtCamera(bool lookAt) { lookAtCamera = lookAt; }
    public void SetAutoStart(bool auto) { autoStart = auto; }

    public bool IsTracking() => isTracking;
    public bool IsFading() => isFading;
    public FadeState GetFadeState() => currentFadeState;
    public string GetDisplayText() => displayText;
    public Vector3 GetHandOffset() => offset;
    public bool IsTMPAvailable() => tmpResourcesAvailable;

    public float GetCurrentAlpha()
    {
        if (textMeshPro != null) return textMeshPro.color.a;
        else if (uiText != null) return uiText.color.a;
        return 0f;
    }

    public void StopAll()
    {
        StopTracking();
        StopFading();
    }
}
