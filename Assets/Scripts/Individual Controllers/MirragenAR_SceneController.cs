using System.Collections;
using Mediapipe.Unity;
using UnityEngine;

public class MirragenAR_SceneController : MonoBehaviour
{
    [Header("Controllers")]
    [SerializeField]
    private MirragenAR_WoundController woundController;

    [SerializeField]
    private MirragenAR_VideoController videoController;

    [SerializeField]
    private MirragenAR_LogoController etsLogoController;

    [SerializeField]
    private MirragenAR_FloatingTextController floatingTextController;

    [Header("Intro Component")]
    [SerializeField]
    private GameObject introComponent;

    [SerializeField]
    private float introFadeInDuration = 1f;

    [SerializeField]
    private float introFadeOutDuration = 0.5f;

    [Header("Logo Fade Component")]
    [SerializeField]
    private GameObject logoFadeComponent;

    [SerializeField]
    private float logoFadeStartTime = 3f;

    [SerializeField]
    private float logoFadeInDuration = 1f;

    [SerializeField]
    private float logoFadeStayDuration = 2f;

    [SerializeField]
    private float logoFadeOutDuration = 1f;

    [Header("Middle Break Component")]
    [SerializeField]
    private GameObject middleBreakComponent;

    [SerializeField]
    private float middleBreakTriggerTime = 18f;

    [SerializeField]
    private float middleBreakFadeInDuration = 1f;

    [SerializeField]
    private float middleBreakFadeOutDuration = 0.5f;

    [Header("Timing")]
    [SerializeField]
    private float startupDelay = 2f;

    [SerializeField]
    private float woundStartTime = 12f;

    [SerializeField]
    private float videoStartTime = 16f;

    [SerializeField]
    private float etsLogoStartTime = 20f;

    [SerializeField]
    private float floatingTextStartTime = 24f;

    [Header("Control")]
    [SerializeField]
    private bool autoStart = true;

    [Header("Hand Gate")]
    [SerializeField]
    private bool requireHandTrackingToStart = true;

    [SerializeField]
    private float handDetectHoldSeconds = 0.25f;

    [Header("Infinite Loop")]
    [SerializeField]
    private bool enableInfiniteLoop = true;

    [SerializeField]
    private float experienceRestartTime = 30f;

    private bool experienceStarted = false;
    private float experienceStartTime;
    private bool middleBreakTriggered = false;
    private bool middleBreakActive = false;
    private float pausedTime = 0f;

    private bool logoFadeStarted = false;
    private bool woundLaunched = false;
    private bool videoLaunched = false;
    private bool etsLogoLaunched = false;
    private bool floatingTextLaunched = false;

    private bool introShown = false;
    private Material introMaterial;
    private Renderer introRenderer;
    private Color originalIntroColor;

    private Material logoFadeMaterial;
    private Renderer logoFadeRenderer;
    private Color originalLogoFadeColor;

    private Material middleBreakMaterial;
    private Renderer middleBreakRenderer;
    private Color originalMiddleBreakColor;

    private MultiHandLandmarkListAnnotation multiHandAnnotation;

    void Start()
    {
        UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;

        multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();

        if (introComponent != null)
        {
            Debug.Log("[v0] Setting up intro component: " + introComponent.name);
            introRenderer = introComponent.GetComponent<Renderer>();
            if (introRenderer != null)
            {
                introMaterial = introRenderer.material;
                originalIntroColor = introMaterial.color;
                SetIntroAlpha(0f);
                introComponent.SetActive(true);
                Debug.Log(
                    "[v0] Intro component setup complete - alpha: "
                        + introMaterial.color.a
                        + ", active: "
                        + introComponent.activeInHierarchy
                );
            }
            else
            {
                Debug.LogWarning(
                    "Intro component needs a Renderer component for material-based fading!"
                );
            }
        }
        else
        {
            Debug.LogWarning("[v0] Intro component is not assigned in Inspector!");
        }

        if (middleBreakComponent != null)
        {
            Debug.Log("[v0] Setting up middle break component: " + middleBreakComponent.name);
            middleBreakRenderer = middleBreakComponent.GetComponent<Renderer>();
            if (middleBreakRenderer != null)
            {
                middleBreakMaterial = middleBreakRenderer.material;
                originalMiddleBreakColor = middleBreakMaterial.color;
                SetMiddleBreakAlpha(0f);
                middleBreakComponent.SetActive(false);
                Debug.Log("[v0] Middle break component setup complete");
            }
            else
            {
                Debug.LogWarning(
                    "Middle break component needs a Renderer component for material-based fading!"
                );
            }
        }

        if (logoFadeComponent != null)
        {
            Debug.Log("Setting up logo fade component: " + logoFadeComponent.name);
            logoFadeRenderer = logoFadeComponent.GetComponent<Renderer>();
            if (logoFadeRenderer != null)
            {
                logoFadeMaterial = logoFadeRenderer.material;
                originalLogoFadeColor = logoFadeMaterial.color;
                SetLogoFadeAlpha(0f);
                logoFadeComponent.SetActive(false);
                Debug.Log("Logo fade component setup complete");
            }
            else
            {
                Debug.LogWarning(
                    "Logo fade component needs a Renderer component for material-based fading!"
                );
            }
        }

        if (autoStart)
            StartExperience();
    }

    void Update()
    {
        if (experienceStarted && !middleBreakActive)
            CheckTimingEvents();
    }

    public void StartExperience()
    {
        if (experienceStarted)
            return;

        if (requireHandTrackingToStart)
        {
            StopAllCoroutines();
            StartCoroutine(ShowIntroAndWaitForHand());
            return;
        }

        Invoke(nameof(BeginExperience), startupDelay);
    }

    private IEnumerator ShowIntroAndWaitForHand()
    {
        if (introComponent != null && introMaterial != null)
        {
            Debug.Log("[v0] Starting intro fade in - duration: " + introFadeInDuration);
            yield return StartCoroutine(FadeIntroComponent(0f, 1f, introFadeInDuration));
            introShown = true;
            Debug.Log("[v0] Intro fade in complete - alpha: " + introMaterial.color.a);
        }
        else
        {
            Debug.LogWarning("[v0] Cannot fade intro - component or material is null");
        }

        float seenStart = -1f;
        while (true)
        {
            bool present = IsHandPresent();
            if (present)
            {
                if (seenStart < 0f)
                    seenStart = Time.time;

                if (Time.time - seenStart >= Mathf.Max(0.01f, handDetectHoldSeconds))
                {
                    if (introShown && introComponent != null && introMaterial != null)
                    {
                        yield return StartCoroutine(
                            FadeIntroComponent(1f, 0f, introFadeOutDuration)
                        );
                        introComponent.SetActive(false);
                        introShown = false;
                    }

                    Invoke(nameof(BeginExperience), startupDelay);
                    yield break;
                }
            }
            else
            {
                seenStart = -1f;
            }

            yield return null;
        }
    }

    private IEnumerator FadeIntroComponent(float fromAlpha, float toAlpha, float duration)
    {
        if (introMaterial == null)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float currentAlpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            SetIntroAlpha(currentAlpha);
            yield return null;
        }

        SetIntroAlpha(toAlpha);
    }

    private void SetIntroAlpha(float alpha)
    {
        if (introMaterial == null)
            return;

        Color newColor = originalIntroColor;
        newColor.a = Mathf.Clamp01(alpha);
        introMaterial.color = newColor;

        if (introRenderer != null)
        {
            introRenderer.enabled = alpha > 0f;
        }
    }

    private bool IsHandPresent()
    {
        if (multiHandAnnotation == null)
            multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();

        if (multiHandAnnotation != null)
        {
            Transform t = multiHandAnnotation.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Vector3 p = t.GetChild(i).position;
                if (p != Vector3.zero && p.z != 103f && p.magnitude > 0.1f)
                {
                    return true;
                }
            }
        }

        var points = FindObjectsOfType<PointAnnotation>();
        if (points != null && points.Length >= 5)
        {
            int valid = 0;
            int maxCheck = Mathf.Min(points.Length, 18);
            for (int i = 0; i < maxCheck; i++)
            {
                if (points[i].transform.position.magnitude > 0.1f)
                    valid++;
            }
            if (valid >= 5)
                return true;
        }

        return false;
    }

    void BeginExperience()
    {
        experienceStarted = true;
        experienceStartTime = Time.time;
    }

    void CheckTimingEvents()
    {
        float elapsedTime = GetAdjustedElapsedTime();

        if (enableInfiniteLoop && elapsedTime >= experienceRestartTime)
        {
            Debug.Log("[v0] Restarting experience at time: " + elapsedTime);
            RestartExperience();
            return;
        }

        if (elapsedTime >= middleBreakTriggerTime && !middleBreakTriggered)
        {
            middleBreakTriggered = true;
            StartCoroutine(ShowMiddleBreakAndWaitForHand());
            return;
        }

        if (elapsedTime >= logoFadeStartTime && logoFadeComponent != null && !logoFadeStarted)
        {
            StartCoroutine(HandleLogoFadeSequence());
            logoFadeStarted = true;
        }

        if (elapsedTime >= woundStartTime && woundController != null && !woundLaunched)
        {
            woundController.StartWoundSequence();
            woundLaunched = true;
        }

        if (elapsedTime >= videoStartTime && videoController != null && !videoLaunched)
        {
            videoController.StartVideoSequence();
            videoLaunched = true;
        }

        if (elapsedTime >= etsLogoStartTime && etsLogoController != null && !etsLogoLaunched)
        {
            etsLogoController.StartLogoSequence();
            etsLogoLaunched = true;
        }

        if (
            elapsedTime >= floatingTextStartTime
            && floatingTextController != null
            && !floatingTextLaunched
        )
        {
            floatingTextController.StartTextSequence();
            floatingTextLaunched = true;
        }
    }

    private IEnumerator HandleLogoFadeSequence()
    {
        if (logoFadeComponent != null && logoFadeMaterial != null)
        {
            logoFadeComponent.SetActive(true);

            // Fade in
            yield return StartCoroutine(FadeLogoFadeComponent(0f, 1f, logoFadeInDuration));

            // Stay visible
            yield return new WaitForSeconds(logoFadeStayDuration);

            // Fade out
            yield return StartCoroutine(FadeLogoFadeComponent(1f, 0f, logoFadeOutDuration));

            logoFadeComponent.SetActive(false);
        }
    }

    private IEnumerator FadeLogoFadeComponent(float fromAlpha, float toAlpha, float duration)
    {
        if (logoFadeMaterial == null)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float currentAlpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            SetLogoFadeAlpha(currentAlpha);
            yield return null;
        }

        SetLogoFadeAlpha(toAlpha);
    }

    private void SetLogoFadeAlpha(float alpha)
    {
        if (logoFadeMaterial == null)
            return;

        Color newColor = originalLogoFadeColor;
        newColor.a = Mathf.Clamp01(alpha);
        logoFadeMaterial.color = newColor;

        if (logoFadeRenderer != null)
        {
            logoFadeRenderer.enabled = alpha > 0f;
        }
    }

    private void SetMiddleBreakAlpha(float alpha)
    {
        if (middleBreakMaterial == null)
            return;

        Color newColor = originalMiddleBreakColor;
        newColor.a = Mathf.Clamp01(alpha);
        middleBreakMaterial.color = newColor;

        if (middleBreakRenderer != null)
        {
            middleBreakRenderer.enabled = alpha > 0f;
        }
    }

    private float GetAdjustedElapsedTime()
    {
        if (!experienceStarted)
            return 0f;
        return Time.time - experienceStartTime;
    }

    public float GetElapsedTime() => GetAdjustedElapsedTime();

    public void SetTiming(
        float startup,
        float wound,
        float video,
        float etsLogo,
        float floatingText
    )
    {
        startupDelay = startup;
        woundStartTime = wound;
        videoStartTime = video;
        etsLogoStartTime = etsLogo;
        floatingTextStartTime = floatingText;
    }

    public void SetAutoStart(bool auto)
    {
        autoStart = auto;
    }

    public bool IsExperienceActive() => experienceStarted;

    public void SetLogoFadeStartTime(float time)
    {
        logoFadeStartTime = time;
    }

    public void SetWoundStartTime(float time)
    {
        woundStartTime = time;
    }

    public void SetVideoStartTime(float time)
    {
        videoStartTime = time;
    }

    public void SetETSLogoStartTime(float time)
    {
        etsLogoStartTime = time;
    }

    public void SetFloatingTextStartTime(float time)
    {
        floatingTextStartTime = time;
    }

    public MirragenAR_WoundController GetWoundController() => woundController;

    public MirragenAR_VideoController GetVideoController() => videoController;

    public MirragenAR_LogoController GetETSLogoController() => etsLogoController;

    public MirragenAR_FloatingTextController GetFloatingTextController() => floatingTextController;

    void OnDestroy()
    {
        UnityEngine.Screen.sleepTimeout = SleepTimeout.SystemSetting;
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
            UnityEngine.Screen.sleepTimeout = SleepTimeout.SystemSetting;
        else
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    public void ResetExperience()
    {
        experienceStarted = false;
        logoFadeStarted = false;
        woundLaunched = false;
        videoLaunched = false;
        etsLogoLaunched = false;
        floatingTextLaunched = false;

        middleBreakTriggered = false;
        middleBreakActive = false;
        pausedTime = 0f;

        introShown = false;
        if (introComponent != null)
        {
            introComponent.SetActive(false);
            if (introMaterial != null)
                SetIntroAlpha(0f);
        }

        if (logoFadeComponent != null)
        {
            logoFadeComponent.SetActive(false);
            if (logoFadeMaterial != null)
                SetLogoFadeAlpha(0f);
        }

        if (middleBreakComponent != null)
        {
            middleBreakComponent.SetActive(false);
            if (middleBreakMaterial != null)
                SetMiddleBreakAlpha(0f);
        }

        CancelInvoke();
        StopAllCoroutines();

        if (videoController != null)
            videoController.StopAll();
        if (etsLogoController != null)
            etsLogoController.StopAll();
        if (floatingTextController != null)
            floatingTextController.StopAll();
    }

    private void RestartExperience()
    {
        ResetExperience();

        if (introComponent != null)
        {
            introComponent.SetActive(true);
            if (introMaterial != null)
                SetIntroAlpha(0f);
        }

        StartExperience();
    }

    private IEnumerator ShowMiddleBreakAndWaitForHand()
    {
        if (middleBreakComponent != null && middleBreakMaterial != null)
        {
            middleBreakComponent.SetActive(true);

            // Fade in
            yield return StartCoroutine(
                FadeMiddleBreakComponent(0f, 1f, middleBreakFadeInDuration)
            );

            middleBreakActive = true;

            float seenStart = -1f;
            while (true)
            {
                bool present = IsHandPresent();
                if (present)
                {
                    if (seenStart < 0f)
                        seenStart = Time.time;

                    if (Time.time - seenStart >= Mathf.Max(0.01f, handDetectHoldSeconds))
                    {
                        // Fade out
                        yield return StartCoroutine(
                            FadeMiddleBreakComponent(1f, 0f, middleBreakFadeOutDuration)
                        );

                        middleBreakComponent.SetActive(false);
                        middleBreakActive = false;
                        yield break;
                    }
                }
                else
                {
                    seenStart = -1f;
                }

                yield return null;
            }
        }
    }

    private IEnumerator FadeMiddleBreakComponent(float fromAlpha, float toAlpha, float duration)
    {
        if (middleBreakMaterial == null)
            yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float currentAlpha = Mathf.Lerp(fromAlpha, toAlpha, t);
            SetMiddleBreakAlpha(currentAlpha);
            yield return null;
        }

        SetMiddleBreakAlpha(toAlpha);
    }
}
