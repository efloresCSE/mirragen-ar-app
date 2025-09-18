using Mediapipe.Unity;
using UnityEngine;
using UnityEngine.Video;

public class MirragenAR_VideoController : MonoBehaviour
{
    [Header("Hand Tracking Settings")]
    [SerializeField]
    private float smoothing = 5f;

    [SerializeField]
    private Vector3 offset = new Vector3(0f, 0.2f, 0f);

    [SerializeField]
    private Vector3 targetScale = new Vector3(0.5f, 0.5f, 0.5f);

    [Header("Position Constraints")]
    [SerializeField]
    private float maxZDistance = 70f;

    [SerializeField]
    private float minZDistance = 0.5f;

    [Header("Video Settings")]
    [SerializeField]
    private VideoPlayer videoPlayer;

    [SerializeField]
    private VideoClip videoClip;

    [SerializeField]
    private bool loopVideo = false;

    [SerializeField]
    private float playbackSpeed = 1f;

    [SerializeField]
    private Renderer videoRenderer;

    [Header("Audio Settings")]
    [SerializeField]
    private bool enableAudio = false;

    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private float audioVolume = 1f;

    [Header("Video Timing")]
    [SerializeField]
    private bool useCustomTiming = false;

    [SerializeField]
    private float videoStartTime = 0f;

    [SerializeField]
    private float videoEndTime = -1f;

    [SerializeField]
    private bool showTimingInInspector = true;

    [Header("Fullscreen Animation")]
    [SerializeField]
    private bool enableFullscreenAnimation = true;

    [SerializeField]
    private float moveToScreenDuration = 2f;

    [SerializeField]
    private float screenCoverage = 1.2f;

    [Header("Fade Settings")]
    [SerializeField]
    private float fadeInDuration = 2f;

    [SerializeField]
    private float fadeOutDuration = 2f;

    [SerializeField]
    private bool fadeOutAfterVideo = true;

    [SerializeField]
    private float holdTimeAfterVideo = 1f;

    [Header("Control Settings")]
    [SerializeField]
    private bool autoStart = false;

    [Header("Audio Fade")]
    [SerializeField]
    private bool fadeAudioWithVideo = false;

    private Material videoMaterial;
    private Color originalVideoColor;
    private float originalAudioVolume;
    private MaterialPropertyBlock mpb;

    public enum VideoState
    {
        Positioning,
        FadingIn,
        FullscreenTransition,
        Fullscreen,
        Playing,
        Holding,
        FadingOut,
        Complete,
    }

    private VideoState currentVideoState = VideoState.Positioning;

    private bool isFading = false;
    private float fadeStartTime;
    private float videoStartTime_Runtime;
    private bool videoHasEnded = false;
    private float effectiveVideoEndTime;
    private float effectiveVideoDuration;

    private MultiHandLandmarkListAnnotation multiHandAnnotation;
    private bool isTracking = false;

    private Vector3 handPosition;
    private Vector3 fullscreenPosition;
    private Vector3 fullscreenScale;
    private Vector3 fullscreenLocalScale;
    private Vector3 animationStartPosition;
    private Vector3 animationStartScale;
    private float animationStartTime;
    private bool isAnimating = false;
    private Camera mainCamera;

    private bool startedWithPreroll = false;

    private bool audioFadingInTimeBased = false;
    private float audioFadeInStartTimeWall = 0f;

    void Start()
    {
        mainCamera = Camera.main;
        multiHandAnnotation = FindObjectOfType<MultiHandLandmarkListAnnotation>();
        transform.localScale = targetScale;

        InitializeVideoPlayer();
        InitializeMaterials();
        CalculateVideoTiming();
        CalculateFullscreenTransform();

        SetAlpha(0f);
        if (autoStart)
            StartVideoSequence();
    }

    void Update()
    {
        if (isTracking)
            UpdateHandTracking();

        if (
            currentVideoState == VideoState.FadingIn
            || (
                currentVideoState != VideoState.Positioning
                && currentVideoState != VideoState.Complete
            )
        )
        {
            UpdateVideoSequence();
        }

        if (isAnimating)
            UpdateAnimation();

        if (currentVideoState == VideoState.Fullscreen)
            CheckReturnToHandTiming();

        CheckVideoEndConditions();

        if (Input.deviceOrientation != DeviceOrientation.Unknown)
            CalculateFullscreenTransform();
    }

    void OnPrepared(VideoPlayer vp)
    {
        if (useCustomTiming)
        {
            vp.time = videoStartTime;
        }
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
            Transform t = multiHandAnnotation.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var child = t.GetChild(i);
                Vector3 p = child.position;
                if (p != Vector3.zero && p.z != 103f && p.magnitude > 0.1f)
                {
                    MoveToHandPosition(p);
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
                int valid = 0;
                for (int i = 0; i < Mathf.Min(points.Length, 18); i++)
                {
                    if (points[i].transform.position.magnitude > 0.1f)
                    {
                        palmSum += points[i].transform.position;
                        valid++;
                    }
                }
                if (valid > 0)
                    MoveToHandPosition(palmSum / valid);
            }
        }
    }

    void MoveToHandPosition(Vector3 handPosition)
    {
        this.handPosition = handPosition + offset;

        if (currentVideoState == VideoState.Positioning || currentVideoState == VideoState.FadingIn)
        {
            Vector3 target = handPosition + offset;
            target.z = Mathf.Clamp(target.z, minZDistance, maxZDistance);
            transform.position = Vector3.Lerp(
                transform.position,
                target,
                Time.deltaTime * smoothing
            );
            transform.localScale = targetScale;
        }
    }

    void CalculateVideoTiming()
    {
        if (videoClip == null)
            return;

        float videoDuration = (float)videoClip.length;

        if (useCustomTiming)
        {
            videoStartTime = Mathf.Clamp(videoStartTime, 0f, videoDuration - 0.1f);

            if (videoEndTime <= 0f || videoEndTime > videoDuration)
                effectiveVideoEndTime = videoDuration;
            else
                effectiveVideoEndTime = Mathf.Clamp(
                    videoEndTime,
                    videoStartTime + 0.1f,
                    videoDuration
                );

            effectiveVideoDuration = effectiveVideoEndTime - videoStartTime;
        }
        else
        {
            effectiveVideoEndTime = videoDuration;
            effectiveVideoDuration = videoDuration;
        }
    }

    void CheckVideoEndConditions()
    {
        if (videoPlayer == null)
            return;

        if (
            currentVideoState != VideoState.Playing
            && currentVideoState != VideoState.Fullscreen
            && currentVideoState != VideoState.FullscreenTransition
        )
            return;

        bool shouldEnd = false;

        if (useCustomTiming)
        {
            if (videoPlayer.time >= (effectiveVideoEndTime - 0.05f))
                shouldEnd = true;
        }
        else
        {
            if (!videoPlayer.isPlaying && !loopVideo)
                shouldEnd = true;
        }

        if (shouldEnd && !videoHasEnded)
        {
            videoHasEnded = true;

            if (fadeOutAfterVideo)
            {
                currentVideoState = VideoState.Holding;
                fadeStartTime = Time.time;
            }
        }
    }

    void InitializeVideoPlayer()
    {
        if (videoPlayer == null)
        {
            videoPlayer = GetComponent<VideoPlayer>();
            if (videoPlayer == null)
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
        }

        videoPlayer.clip = videoClip;
        videoPlayer.isLooping = loopVideo && !useCustomTiming;
        videoPlayer.playbackSpeed = playbackSpeed;
        videoPlayer.playOnAwake = false;
        videoPlayer.Stop();

        videoPlayer.prepareCompleted -= OnPrepared;
        videoPlayer.prepareCompleted += OnPrepared;

        if (enableAudio)
        {
            InitializeAudioSource();
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.SetTargetAudioSource(0, audioSource);
        }
        else
        {
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        }

        videoPlayer.renderMode = VideoRenderMode.MaterialOverride;
        if (videoRenderer != null)
        {
            videoPlayer.targetMaterialRenderer = videoRenderer;
            videoPlayer.targetMaterialProperty = "_MainTex";
        }

        videoPlayer.Prepare();
    }

    void InitializeAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.volume = (fadeAudioWithVideo) ? 0f : audioVolume;
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        originalAudioVolume = audioVolume;
    }

    void InitializeMaterials()
    {
        mpb = new MaterialPropertyBlock();

        if (!videoRenderer)
            return;

        videoRenderer.GetPropertyBlock(mpb);
        videoMaterial = videoRenderer.material;
        originalVideoColor = videoMaterial.color;

        if (videoMaterial.HasProperty("_Mode"))
            videoMaterial.SetFloat("_Mode", 2);
        if (videoMaterial.HasProperty("_SrcBlend"))
            videoMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (videoMaterial.HasProperty("_DstBlend"))
            videoMaterial.SetFloat(
                "_DstBlend",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
            );
        if (videoMaterial.HasProperty("_ZWrite"))
            videoMaterial.SetFloat("_ZWrite", 0f);

        SetAlpha(0f);
    }

    public void StartVideoSequence()
    {
        if (currentVideoState != VideoState.Positioning && currentVideoState != VideoState.Complete)
            return;

        if (currentVideoState == VideoState.Complete)
            videoHasEnded = false;

        if (videoRenderer != null)
        {
            videoRenderer.enabled = false;
        }
        SetAlpha(0f);

        CalculateVideoTiming();
        videoHasEnded = false;
        audioFadingInTimeBased = false;

        if (enableAudio)
            InitializeAudioSource();

        StartPositioning();
        Invoke(nameof(StartSequenceAfterPositioning), 1f);
    }

    public void StartPositioning()
    {
        StartTracking();
        currentVideoState = VideoState.Positioning;
        SetAlpha(0f);
        isFading = false;
        if (videoRenderer != null)
        {
            videoRenderer.enabled = false;
        }
    }

    public void StartSequenceAfterPositioning()
    {
        SetAlpha(0f);
        if (videoRenderer != null)
        {
            videoRenderer.enabled = true;
        }

        currentVideoState = VideoState.FadingIn;
        fadeStartTime = Time.time;

        startedWithPreroll = false;
        if (useCustomTiming && videoPlayer && videoClip)
        {
            if (!videoPlayer.isPrepared)
                videoPlayer.Prepare();

            if (videoPlayer.isPrepared)
            {
                videoPlayer.time = videoStartTime;
                videoPlayer.Play();
                startedWithPreroll = true;
            }
            else
            {
                videoPlayer.prepareCompleted -= OnPreparedForPreroll;
                videoPlayer.prepareCompleted += OnPreparedForPreroll;
            }

            if (enableAudio && audioSource && fadeAudioWithVideo)
                audioSource.volume = 0f;
        }
    }

    private void OnPreparedForPreroll(VideoPlayer vp)
    {
        if (useCustomTiming)
        {
            vp.time = videoStartTime;
        }

        vp.prepareCompleted -= OnPreparedForPreroll;
        if (enableAudio && audioSource && fadeAudioWithVideo)
            audioSource.volume = 0f;
        vp.Play();
        startedWithPreroll = true;
    }

    void UpdateVideoSequence()
    {
        float elapsed = Time.time - fadeStartTime;

        switch (currentVideoState)
        {
            case VideoState.FadingIn:
                UpdateFadeIn(elapsed);
                break;
            case VideoState.FullscreenTransition:
            case VideoState.Fullscreen:
            case VideoState.Playing:
                SetAlpha(1f);
                break;
            case VideoState.Holding:
                UpdateHolding(elapsed);
                break;
            case VideoState.FadingOut:
                UpdateFadeOut(elapsed);
                break;
        }
    }

    void UpdateFadeIn(float elapsedTime)
    {
        float dur = Mathf.Max(0.0001f, fadeInDuration);
        float a = Mathf.Clamp01(elapsedTime / dur);
        SetAlpha(a);

        if (enableAudio && audioSource && fadeAudioWithVideo)
            audioSource.volume = a * originalAudioVolume;

        if (elapsedTime > fadeInDuration)
        {
            SetAlpha(1f);

            if (!startedWithPreroll)
            {
                StartVideoPlayback();
            }
            else
            {
                if (enableFullscreenAnimation)
                    StartFullscreenTransition();
                else
                    currentVideoState = VideoState.Playing;

                if (enableAudio && audioSource && !fadeAudioWithVideo)
                    audioSource.volume = originalAudioVolume;

                if (useCustomTiming && videoPlayer.isPrepared)
                {
                    double drift = videoPlayer.time - videoStartTime;
                    if (Mathf.Abs((float)drift) > 0.1f)
                        videoPlayer.time = videoStartTime;
                }
            }
        }
    }

    void StartVideoPlayback()
    {
        if (videoPlayer != null && videoClip != null)
        {
            if (useCustomTiming)
            {
                if (!videoPlayer.isPrepared)
                {
                    videoPlayer.Prepare();
                    // Set time after preparation completes via OnPrepared callback
                }
                else
                {
                    videoPlayer.time = videoStartTime;
                }
            }

            if (enableAudio && audioSource)
            {
                if (!fadeAudioWithVideo)
                {
                    audioSource.volume = originalAudioVolume;
                }
            }

            videoPlayer.Play();
            videoStartTime_Runtime = Time.time;

            if (enableFullscreenAnimation)
                StartFullscreenTransition();
            else
                currentVideoState = VideoState.Playing;

            if (useCustomTiming && videoPlayer.isPrepared)
            {
                if (Mathf.Abs((float)videoPlayer.time - videoStartTime) > 0.1f)
                {
                    videoPlayer.time = videoStartTime;
                }
            }
        }
        else
        {
            if (fadeOutAfterVideo)
            {
                currentVideoState = VideoState.Holding;
                fadeStartTime = Time.time;
            }
        }
    }

    void StopVideoPlayback()
    {
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }
    }

    void SetAlpha(float a)
    {
        a = Mathf.Clamp01(a);

        if (enableAudio && audioSource && fadeAudioWithVideo)
        {
            bool allowAlphaToDriveAudio =
                currentVideoState == VideoState.FadingOut
                || currentVideoState == VideoState.Holding;

            if (allowAlphaToDriveAudio)
                audioSource.volume = a * originalAudioVolume;
        }

        if (videoRenderer)
        {
            if (mpb == null)
                mpb = new MaterialPropertyBlock();
            videoRenderer.GetPropertyBlock(mpb);
            mpb.SetFloat("_Alpha", a);
            videoRenderer.SetPropertyBlock(mpb);
        }

        if (videoMaterial)
        {
            if (videoMaterial.HasProperty("_Alpha"))
                videoMaterial.SetFloat("_Alpha", a);
            var c = originalVideoColor;
            c.a = a;
            videoMaterial.color = c;

            if (videoMaterial.HasProperty("_TintColor"))
            {
                var tc = videoMaterial.GetColor("_TintColor");
                tc.a = a;
                videoMaterial.SetColor("_TintColor", tc);
            }
        }
    }

    public void SetVideoClip(VideoClip clip)
    {
        videoClip = clip;
        if (videoPlayer != null)
        {
            videoPlayer.clip = clip;
            videoPlayer.Prepare();
        }
        CalculateVideoTiming();
    }

    public void SetVideoTiming(float startTime, float endTime)
    {
        videoStartTime = startTime;
        videoEndTime = endTime;
        useCustomTiming = true;
        CalculateVideoTiming();
    }

    public void SetAudioEnabled(bool enabled)
    {
        enableAudio = enabled;
        if (videoPlayer != null)
        {
            if (enableAudio)
            {
                InitializeAudioSource();
                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                videoPlayer.SetTargetAudioSource(0, audioSource);
            }
            else
            {
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            }
        }
    }

    public void SetAudioVolume(float volume)
    {
        audioVolume = Mathf.Clamp01(volume);
        originalAudioVolume = audioVolume;
        if (audioSource != null)
        {
            if (fadeAudioWithVideo)
            {
                float currentAlpha = GetCurrentAlpha();
                audioSource.volume = currentAlpha * audioVolume;
            }
            else
            {
                audioSource.volume = audioVolume;
            }
        }
    }

    public void SetFadeAudioWithVideo(bool fade)
    {
        fadeAudioWithVideo = fade;
        if (audioSource != null)
        {
            if (fadeAudioWithVideo)
            {
                float currentAlpha = GetCurrentAlpha();
                audioSource.volume = currentAlpha * originalAudioVolume;
            }
            else
            {
                audioSource.volume = originalAudioVolume;
            }
        }
    }

    public void MuteAudio()
    {
        if (audioSource != null)
            audioSource.volume = 0f;
    }

    public void UnmuteAudio()
    {
        if (audioSource != null)
        {
            if (fadeAudioWithVideo)
            {
                float currentAlpha = GetCurrentAlpha();
                audioSource.volume = currentAlpha * originalAudioVolume;
            }
            else
            {
                audioSource.volume = originalAudioVolume;
            }
        }
    }

    public bool IsSequenceActive() =>
        currentVideoState != VideoState.Positioning && currentVideoState != VideoState.Complete;

    public bool IsTracking() => isTracking;

    public VideoState GetVideoState() => currentVideoState;

    public bool IsVideoPlaying() => videoPlayer != null && videoPlayer.isPlaying;

    public float GetCurrentAlpha() =>
        (videoMaterial != null && videoMaterial.HasProperty("_Alpha"))
            ? videoMaterial.GetFloat("_Alpha")
            : 0f;

    public bool IsAudioEnabled() => enableAudio;

    public float GetAudioVolume() => audioVolume;

    public bool IsFadeAudioWithVideo() => fadeAudioWithVideo;

    public float GetCurrentAudioVolume() => audioSource != null ? audioSource.volume : 0f;

    [ContextMenu("Start Video Sequence")]
    public void StartVideoSequenceManual()
    {
        StartVideoSequence();
    }

    [ContextMenu("Stop All")]
    public void StopAll()
    {
        StopTracking();
        StopVideoPlayback();
        currentVideoState = VideoState.Complete;
        isFading = false;
        SetAlpha(0f);
        CancelInvoke();

        if (enableAudio && audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = audioVolume; // Reset to original volume
            originalAudioVolume = audioVolume; // Ensure original volume is preserved
        }

        if (videoPlayer != null)
        {
            videoPlayer.Stop();
            if (useCustomTiming)
            {
                videoPlayer.time = videoStartTime;
            }
        }

        isAnimating = false;
        videoHasEnded = false;
        startedWithPreroll = false;
        audioFadingInTimeBased = false;

        if (videoRenderer != null)
        {
            videoRenderer.enabled = false;
        }
    }

    [ContextMenu("Show Video Status")]
    public void ShowVideoStatus() { }

    [ContextMenu("Test Audio On")]
    public void TestAudioOn()
    {
        SetAudioEnabled(true);
        SetAudioVolume(0.8f);
    }

    [ContextMenu("Test Audio Off")]
    public void TestAudioOff()
    {
        SetAudioEnabled(false);
    }

    [ContextMenu("Test Mute/Unmute")]
    public void TestMuteUnmute()
    {
        if (audioSource != null && audioSource.volume > 0f)
            MuteAudio();
        else
            UnmuteAudio();
    }

    [ContextMenu("Show Audio Status")]
    public void ShowAudioStatus() { }

    [ContextMenu("Force Audio Volume to 1")]
    public void ForceAudioVolume()
    {
        if (audioSource != null)
        {
            audioSource.volume = 1f;
            audioSource.mute = false;
        }
    }

    [ContextMenu("Test Fullscreen Animation")]
    public void TestFullscreenAnimation()
    {
        if (enableFullscreenAnimation)
            StartFullscreenTransition();
    }

    void StartFullscreenTransition()
    {
        if (!enableFullscreenAnimation)
            return;

        animationStartPosition = transform.position;
        animationStartScale = transform.localScale;
        animationStartTime = Time.time;
        isAnimating = true;
        currentVideoState = VideoState.FullscreenTransition;
    }

    void UpdateHolding(float elapsedTime)
    {
        SetAlpha(1f);
        if (elapsedTime >= holdTimeAfterVideo)
        {
            currentVideoState = VideoState.FadingOut;
            fadeStartTime = Time.time;
        }
    }

    void UpdateFadeOut(float elapsedTime)
    {
        if (elapsedTime <= fadeOutDuration)
        {
            float t = elapsedTime / fadeOutDuration;
            float alpha = Mathf.Lerp(1f, 0f, t);
            SetAlpha(alpha);

            if (enableAudio && audioSource && fadeAudioWithVideo)
            {
                audioSource.volume = alpha * originalAudioVolume;
            }
        }
        else
        {
            SetAlpha(0f);
            StopVideoPlayback();
            currentVideoState = VideoState.Complete;
            isFading = false;
        }
    }

    void CalculateFullscreenTransform()
    {
        if (mainCamera == null)
            return;

        float cameraFOV = mainCamera.fieldOfView * Mathf.Deg2Rad;
        float distance = 15f;

        float screenHeight = 2f * distance * Mathf.Tan(cameraFOV / 2f);
        float screenWidth = screenHeight * mainCamera.aspect;

        float videoAspect = 16f / 9f;
        if (videoClip != null && videoClip.height > 0)
            videoAspect = (float)videoClip.width / videoClip.height;

        float screenAspect = mainCamera.aspect;

        float scaleX,
            scaleY;
        if (videoAspect > screenAspect)
        {
            scaleX = screenWidth * screenCoverage;
            scaleY = scaleX / videoAspect;
        }
        else
        {
            scaleY = screenHeight * screenCoverage;
            scaleX = scaleY * videoAspect;
        }

        fullscreenPosition =
            mainCamera.transform.position + mainCamera.transform.forward * distance;

        Vector3 desiredWorldScale = new Vector3(scaleX, scaleY, 1f);
        fullscreenScale = desiredWorldScale;
        fullscreenLocalScale = WorldToLocalScale(desiredWorldScale);
    }

    Vector3 WorldToLocalScale(Vector3 worldScale)
    {
        Transform p = transform.parent;
        if (p == null)
            return worldScale;
        Vector3 pls = p.lossyScale;
        float x = (pls.x != 0f) ? worldScale.x / pls.x : worldScale.x;
        float y = (pls.y != 0f) ? worldScale.y / pls.y : worldScale.y;
        float z = (pls.z != 0f) ? worldScale.z / pls.z : worldScale.z;
        return new Vector3(x, y, z);
    }

    void UpdateAnimation()
    {
        if (!isAnimating)
            return;

        float elapsed = Time.time - animationStartTime;
        float duration = moveToScreenDuration;

        if (elapsed >= duration)
        {
            isAnimating = false;

            if (currentVideoState == VideoState.FullscreenTransition)
            {
                transform.position = fullscreenPosition;
                transform.localScale = fullscreenLocalScale;
                currentVideoState = VideoState.Playing;
            }
        }
        else
        {
            float p = Mathf.SmoothStep(0f, 1f, elapsed / duration);

            if (currentVideoState == VideoState.FullscreenTransition)
            {
                transform.position = Vector3.Lerp(animationStartPosition, fullscreenPosition, p);
                transform.localScale = Vector3.Lerp(animationStartScale, fullscreenLocalScale, p);
            }
        }
    }

    void CheckReturnToHandTiming()
    {
        return;
    }
}
