using UnityEngine;
using System.Runtime.InteropServices;

public class iOSAudioFix : MonoBehaviour
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void ForceiOSAudioPlayback();

    void Start()
    {
        ForceiOSAudioPlayback();
    }
#endif
}
