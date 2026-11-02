#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class AccountRecoveryValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Tools/Account Recovery/Open Editable UI")]
    public static void OpenEditableUI() => AssetDatabase.OpenAsset(Resources.Load<PhoneAccountUIRoot>("PhoneAccountUI").gameObject);

    [MenuItem("Tools/Account Recovery/Validate and Render Preview")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode before rendering the preview.");
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
        RenderTexture target = null;
        Camera camera = null;
        try
        {
            ValidateAccounts();
            ValidateRecoveryFlow();
            var canvasObject = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            camera = new GameObject("PreviewCamera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 960;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.08f, .025f, .01f);
            camera.transform.position = new Vector3(0, 0, -20);
            target = new RenderTexture(1080, 1920, 24);
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            var template = Resources.Load<PhoneAccountUIRoot>("PhoneAccountUI");
            if (template == null || template.Panels.Length != 13) throw new Exception("Missing authored phone panels.");
            var root = UnityEngine.Object.Instantiate(template, canvas.transform, false);
            foreach (var panel in root.Panels)
            {
                if (panel.Title == null || panel.Message == null || panel.Primary == null || panel.Close == null)
                    throw new Exception("Missing serialized controls: " + panel.name);
                foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
                    if (text.font.name != "Lalezar-Underlay SDF" && text.font.name != "FarsiNumbersLalezar SDF")
                        throw new Exception("Unexpected UI font: " + text.font.name);
            }
            ValidateAuthoredLayout(root);
            var output = Path.GetFullPath("RecoveryPreview"); Directory.CreateDirectory(output);
            foreach (var panel in root.Panels)
            {
                foreach (var other in root.Panels) other.gameObject.SetActive(other == panel);
                var animator = panel.GetComponent<AutoPanelAnimator>(); if (animator != null) animator.enabled = false;
                var group = panel.GetComponent<CanvasGroup>(); group.alpha = 1;
                panel.transform.localScale = Vector3.one;
                Render(camera, target, Path.Combine(output, panel.name + ".png"));
            }
            File.WriteAllText(Path.Combine(output, "validation.txt"), "PASS: 13 authored editable panels; serialized control bindings; required fonts; account rows; controller preserves authored positions/font sizes/captions; mocked SMS recovery; cancellation revokes credentials; network failure. No real SMS, unlink or account switch performed.");
            Debug.Log("Editable phone-account UI validation passed: " + output);
        }
        finally
        {
            if (camera != null) camera.targetTexture = null;
            if (!Application.isBatchMode) EditorSceneManager.CloseScene(scene, true);
            if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
        }
    }

    private static void ValidateAuthoredLayout(PhoneAccountUIRoot root)
    {
        var host = new GameObject("ControllerLayoutTest");
        try
        {
            var controller = host.AddComponent<AccountLoginRecoveryUI>();
            var choice = root.FindPage("Choice");
            float originalMax = choice.Message.fontSizeMax;
            var message = choice.Message.rectTransform;
            message.anchoredPosition += new Vector2(7, 13);
            choice.Message.fontSizeMax = 29;
            choice.Primary.GetComponent<RectTransform>().sizeDelta += new Vector2(-20, 5);
            string snapshot = Snapshot(choice);
            string caption = PhoneAccountPanelView.AuthoredText(choice.Primary.GetComponentInChildren<TMP_Text>(true));
            typeof(AccountLoginRecoveryUI).GetMethod("BindView", Private).Invoke(controller, new object[] { root });
            typeof(AccountLoginRecoveryUI).GetMethod("ShowChoice", Private).Invoke(controller, null);
            if (snapshot != Snapshot(choice) || caption != PhoneAccountPanelView.AuthoredText(choice.Primary.GetComponentInChildren<TMP_Text>(true)))
                throw new Exception("Controller overwrote an authored UI edit.");
            // Restore only the deliberate test edits before producing previews.
            message.anchoredPosition -= new Vector2(7, 13); choice.Message.fontSizeMax = originalMax;
            choice.Primary.GetComponent<RectTransform>().sizeDelta -= new Vector2(-20, 5);
            var accounts = root.FindPage("Accounts");
            if (accounts.AccountRowPrefab == null || accounts.AccountsContent.GetComponent<VerticalLayoutGroup>() == null)
                throw new Exception("Editable account list layout is missing.");
            var row = UnityEngine.Object.Instantiate(accounts.AccountRowPrefab, accounts.AccountsContent);
            float max = row.PlayerName.fontSizeMax;
            var anchors = row.PlayerName.rectTransform.anchorMin;
            row.SetData("بازیکن آزمایشی", "TEST123", 5, 500, false);
            if (row.PlayerName.fontSizeMax != max || row.PlayerName.rectTransform.anchorMin != anchors)
                throw new Exception("Data binding changed row typography or layout.");
            UnityEngine.Object.DestroyImmediate(row.gameObject);
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    private static string Snapshot(PhoneAccountPanelView page)
    {
        string result = "";
        foreach (var rect in new[] { page.Title.rectTransform, page.Message.rectTransform, (RectTransform)page.Primary.transform, (RectTransform)page.Secondary.transform })
            result += rect.anchorMin.ToString("R") + rect.anchorMax.ToString("R") + rect.anchoredPosition.ToString("R") + rect.sizeDelta.ToString("R");
        return result + page.Message.fontSizeMin + "/" + page.Message.fontSizeMax;
    }

    private static void ValidateAccounts()
    {
        var parse = typeof(AccountRecoveryClient).GetMethod("ParseAccount", BindingFlags.Static | BindingFlags.NonPublic);
        var missing = parse.Invoke(null, new object[] { JObject.Parse("{\"id\":\"a\"}") });
        if (missing != null) throw new Exception("Account without credentials was accepted.");
        var current = (AccountRecoveryClient.Account)parse.Invoke(null, new object[] { JObject.Parse("{\"id\":\"a\",\"loginToken\":\"test-only\",\"xp\":100,\"trophy\":-1,\"nickName\":\"\"}") });
        if (current.Level != 2 || current.Trophy != 0 || current.Name != "بازیکن") throw new Exception("Current account payload parsing failed.");
        var legacy = (AccountRecoveryClient.Account)parse.Invoke(null, new object[] { JObject.Parse("{\"id\":\"b\",\"loginToken\":\"test-only\",\"level\":9,\"trophy\":100}") });
        if (legacy.Level != 9 || legacy.Trophy != 100) throw new Exception("Legacy account payload parsing failed.");
    }

    private static void ValidateRecoveryFlow()
    {
        var host = new GameObject("RecoveryClientTest");
        try
        {
            var client = host.AddComponent<AccountRecoveryClient>();
            int sent = 0, failures = 0;
            List<AccountRecoveryClient.Account> found = null;
            client.Failed += _ => failures++;
            client.AccountsReceived += value => found = value;
            var transport = typeof(AccountRecoveryClient).GetField("TestTransport", Private);
            var sms = typeof(AccountRecoveryClient).GetField("TestSms", Private);
            sms.SetValue(client, new Action<string, string>((to, text) => { if (to != "10000001847") throw new Exception("Bad destination"); sent++; }));
            transport.SetValue(client, new Func<string, string, Action<JObject>, IEnumerator>(FakeResponse));
            typeof(AccountRecoveryClient).GetField("expiresAt", Private).SetValue(client, Time.realtimeSinceStartup + 600);
            Drain((IEnumerator)typeof(AccountRecoveryClient).GetMethod("Recover", Private).Invoke(client, null));
            if (sent != 1 || failures != 0 || found == null || found.Count != 1) throw new Exception("Recovery sequence failed.");
            if (!client.TryGetLoginToken(found[0], out string token) || token != "test-only-token") throw new Exception("Explicit account selection failed.");
            client.Cancel();
            if (client.TryGetLoginToken(found[0], out _)) throw new Exception("Cancelled recovery retained account credentials.");
            transport.SetValue(client, new Func<string, string, Action<JObject>, IEnumerator>((endpoint, query, callback) => FakeFailure(callback)));
            Drain((IEnumerator)typeof(AccountRecoveryClient).GetMethod("Recover", Private).Invoke(client, null));
            if (failures != 1) throw new Exception("Network failure was not reported.");
        }
        finally { UnityEngine.Object.DestroyImmediate(host); }
    }

    private static IEnumerator FakeResponse(string endpoint, string query, Action<JObject> callback)
    {
        switch (endpoint)
        {
            case "generate-recovery-sms-text":
                if (query != null) throw new Exception("Unexpected account data on recovery start.");
                callback(JObject.Parse("{\"client_token\":\"test-client\",\"destination\":\"10000001847\",\"sms_text\":\"code: 123456789012345\"}"));
                break;
            case "recovery-get-access-token":
                callback(JObject.Parse("{\"state\":\"verify\",\"access_token\":\"test-access\"}"));
                break;
            case "recovery-list-accounts":
                callback(JObject.Parse("{\"accounts\":[{\"id\":\"test-account\",\"loginToken\":\"test-only-token\",\"level\":3}]}"));
                break;
            default: throw new Exception("Recovery called an unexpected endpoint: " + endpoint);
        }
        yield break;
    }

    private static IEnumerator FakeFailure(Action<JObject> callback) { callback(null); yield break; }

    private static void Drain(IEnumerator iterator)
    {
        int steps = 0;
        while (iterator.MoveNext())
        {
            if (++steps > 100) throw new Exception("Recovery test did not finish.");
            if (iterator.Current is IEnumerator nested && !(iterator.Current is CustomYieldInstruction)) Drain(nested);
        }
    }

    private static void Render(Camera camera, RenderTexture target, string path)
    {
        Canvas.ForceUpdateCanvases();
        int characters = 0;
        foreach (TMP_Text text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (text.gameObject.scene != camera.gameObject.scene) continue;
            text.ForceMeshUpdate(); characters += text.textInfo.characterCount;
        }
        if (characters == 0) throw new Exception("Preview contains no rendered text: " + path);
        Canvas.ForceUpdateCanvases(); camera.Render();
        var previous = RenderTexture.active; RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image); RenderTexture.active = previous;
    }
}
#endif
