using UnityEngine;

public class AudioTest : MonoBehaviour
{
    public AudioClip testClip;
    private AudioSource source;

    void Start()
    {
        // چک کردن Audio Listener
        AudioListener listener = FindObjectOfType<AudioListener>();
        GameLog.Log($"[Test] Audio Listener exists: {listener != null}");

        // چک کردن AudioSource
        source = GetComponent<AudioSource>();
        if (source == null)
        {
            GameLog.LogWarning("[Test] No AudioSource, adding one...");
            source = gameObject.AddComponent<AudioSource>();
        }

        // تنظیمات AudioSource
        source.playOnAwake = false;
        source.volume = 1f;
        source.spatialBlend = 0f;
        source.mute = false;

        GameLog.Log($"[Test] AudioSource: {source != null}, Clip: {testClip != null}");
        GameLog.Log($"[Test] Volume: {source.volume}, Mute: {source.mute}, Enabled: {source.enabled}");
        GameLog.Log($"[Test] AudioSettings.GetConfiguration: {AudioSettings.GetConfiguration()}");

        if (testClip != null)
        {
            GameLog.Log($"[Test] Clip name: {testClip.name}, length: {testClip.length}s, loadState: {testClip.loadState}");
            source.PlayOneShot(testClip, 1f);
            GameLog.Log("[Test] PlayOneShot called!");
        }
        else
        {
            Debug.LogError("[Test] testClip is NULL! Assign an AudioClip in Inspector.");
        }
    }
}
