using UnityEngine;

public class RealPalmTracker : MonoBehaviour
{
    [Header("Settings")]
    public float cubeSize = 0.3f;
    public float smoothing = 5f;
    
    [Header("Palm Detection")]
    public int palmLandmarkIndex = 0; // Try different values: 0 = wrist, 9 = middle finger base
    public bool calculatePalmCenter = true; // Calculate actual palm center
    
    void Start()
    {
        Debug.Log("=== Real Palm Tracker Started ===");
        
        transform.localScale = Vector3.one * cubeSize;
        
        var renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            var material = new Material(Shader.Find("Standard"));
            material.color = Color.green;
            renderer.material = material;
        }
        
        Debug.Log("✅ Real palm tracker ready");
    }
    
    void Update()
    {
        var pointAnnotations = FindObjectsOfType<Mediapipe.Unity.PointAnnotation>();
        
        if (pointAnnotations.Length > 17) // Need at least 18 landmarks
        {
            Vector3 palmPosition;
            
            if (calculatePalmCenter)
            {
                // Calculate actual palm center from multiple landmarks
                palmPosition = CalculatePalmCenter(pointAnnotations);
            }
            else
            {
                // Use specific landmark
                if (pointAnnotations.Length > palmLandmarkIndex)
                {
                    palmPosition = pointAnnotations[palmLandmarkIndex].transform.position;
                }
                else
                {
                    GetComponent<Renderer>().material.color = Color.red;
                    return;
                }
            }
            
            // Move cube to palm position
            transform.position = Vector3.Lerp(transform.position, palmPosition, Time.deltaTime * smoothing);
            GetComponent<Renderer>().material.color = Color.green;
            return;
        }
        
        // No hand found
        GetComponent<Renderer>().material.color = Color.red;
    }
    
    Vector3 CalculatePalmCenter(Mediapipe.Unity.PointAnnotation[] landmarks)
    {
        // Calculate palm center from key landmarks
        // Using landmarks: 0 (wrist), 1, 5, 9, 13, 17 (base of each finger)
        
        Vector3 palmCenter = Vector3.zero;
        int[] palmLandmarks = { 0, 1, 5, 9, 13, 17 }; // Key palm area landmarks
        
        foreach (int index in palmLandmarks)
        {
            if (index < landmarks.Length)
            {
                palmCenter += landmarks[index].transform.position;
            }
        }
        
        palmCenter /= palmLandmarks.Length; // Average position
        return palmCenter;
    }
    
    void OnGUI()
    {
        var annotations = FindObjectsOfType<Mediapipe.Unity.PointAnnotation>();
        
        GUILayout.BeginArea(new Rect(10, 10, 300, 150));
        GUILayout.Label("=== REAL PALM TRACKER ===");
        GUILayout.Label($"Annotations: {annotations.Length}");
        GUILayout.Label($"Using landmark: {palmLandmarkIndex}");
        GUILayout.Label($"Calculate center: {calculatePalmCenter}");
        GUILayout.Label($"Position: {transform.position}");
        
        if (GUILayout.Button("Try Wrist (0)"))
        {
            palmLandmarkIndex = 0;
            calculatePalmCenter = false;
        }
        
        if (GUILayout.Button("Calculate Palm Center"))
        {
            calculatePalmCenter = true;
        }
        
        GUILayout.EndArea();
    }
}
