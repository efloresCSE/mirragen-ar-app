using System.Collections;
using UnityEngine;
using Mediapipe.Unity;

public class MediaPipeVisualHider : MonoBehaviour
{
    [Header("Visual Hiding Settings")]
    [SerializeField] private bool hideVisualsOnStart = true;
    [SerializeField] private bool continuousHiding = true;
    [SerializeField] private float hidingDuration = 1f;
    
    void Awake()
    {
        if (hideVisualsOnStart)
        {
            HideVisualsImmediately();
        }
    }
    
    void Start()
    {
        if (hideVisualsOnStart)
        {
            HideVisualsImmediately();
            
            if (continuousHiding)
            {
                StartCoroutine(ContinuousHiding());
            }
        }
    }
    
    void HideVisualsImmediately()
    {
        GameObject multiHandLandmarkList = GameObject.Find("Multi HandLandmarkList");
        if (multiHandLandmarkList != null)
        {
            MultiHandLandmarkListAnnotation annotation = multiHandLandmarkList.GetComponent<MultiHandLandmarkListAnnotation>();
            if (annotation != null)
            {
                annotation.SetLandmarkRadius(0f);
                annotation.SetConnectionWidth(0f);
                annotation.SetLeftLandmarkColor(Color.clear);
                annotation.SetRightLandmarkColor(Color.clear);
                annotation.SetConnectionColor(Color.clear);
            }
        }
        
        MultiHandLandmarkListAnnotation[] allAnnotations = FindObjectsOfType<MultiHandLandmarkListAnnotation>();
        foreach (var annotation in allAnnotations)
        {
            annotation.SetLandmarkRadius(0f);
            annotation.SetConnectionWidth(0f);
            annotation.SetLeftLandmarkColor(Color.clear);
            annotation.SetRightLandmarkColor(Color.clear);
            annotation.SetConnectionColor(Color.clear);
        }
        
        GameObject annotationLayer = GameObject.Find("Annotation Layer");
        if (annotationLayer != null)
        {
            MultiHandLandmarkListAnnotation[] layerAnnotations = annotationLayer.GetComponentsInChildren<MultiHandLandmarkListAnnotation>();
            foreach (var annotation in layerAnnotations)
            {
                annotation.SetLandmarkRadius(0f);
                annotation.SetConnectionWidth(0f);
                annotation.SetLeftLandmarkColor(Color.clear);
                annotation.SetRightLandmarkColor(Color.clear);
                annotation.SetConnectionColor(Color.clear);
            }
        }
    }
    
    IEnumerator ContinuousHiding()
    {
        float elapsed = 0f;
        while (elapsed < hidingDuration)
        {
            yield return new WaitForSeconds(0.1f);
            HideVisualsImmediately();
            elapsed += 0.1f;
        }
    }
    
    public void HideVisualsNow()
    {
        HideVisualsImmediately();
    }
    
    public void StartContinuousHidingManual()
    {
        StartCoroutine(ContinuousHiding());
    }
}
