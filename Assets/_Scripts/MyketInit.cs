using UnityEngine;
using UnityEngine.UI;
using MyketPlugin;

public class MyketInit : MonoBehaviour
{
    public string publicKey = "MIGfMA0GCSqGSIb3DQEBAQUAA4GNADCBiQKBgQCd+u1nVl4TO276YXuMcwME8T9NNvTjHsAhjZN1jBJ5a2ERDTk1DR4cNZlE53iXcSLloAwxSs5txB7u7bpYM9WMtXmHrjeGfqIHwjuOjlsimh4b6ynefkNWFptFm7k76RAP9KCblZPXgzOPHQ0xEPXr10QezEshEWa4GufAqczqhQIDAQAB";
    public Text statusText;

    void Awake()
    {
        GameObject listener = GameObject.Find("MyketIABEventListener");
        if (listener == null)
        {
            listener = new GameObject("MyketIABEventListener");
            DontDestroyOnLoad(listener);
        }
        transform.SetParent(listener.transform);
    }

    void Start()
    {
        IABEventManager.billingSupportedEvent += OnBillingSupported;
        IABEventManager.billingNotSupportedEvent += OnBillingNotSupported;

        MyketIAB.enableLogging(true);
        MyketIAB.init(publicKey);
        statusText.text = "init called...";
    }

    void OnDestroy()
    {
        IABEventManager.billingSupportedEvent -= OnBillingSupported;
        IABEventManager.billingNotSupportedEvent -= OnBillingNotSupported;
    }

    void OnBillingSupported()
    {
        statusText.text = "Success!";
    }

    void OnBillingNotSupported(string error)
    {
        statusText.text = $"Failed {error}";
    }
}