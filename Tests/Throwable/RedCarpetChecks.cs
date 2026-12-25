using UnityEngine;
using UnityEngine.UI;

public static partial class ThrowableChecks
{
    private static RedCarpetView NewCarpetView()
    {
        var host = new GameObject();
        host.SetActive(true);
        var view = host.AddComponent<RedCarpetView>();
        view.profileWalker = new GameObject().transform;
        view.profileWalker.gameObject.SetActive(true);
        view.profileUpright = new GameObject().transform;
        view.profileGroup = view.profileWalker.gameObject.AddComponent<CanvasGroup>();
        view.avatarImage = new GameObject().AddComponent<Image>();
        return view;
    }

    private static void CarpetTick(RedCarpetView view) => typeof(RedCarpetView).GetMethod("LateUpdate",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(view, null);

    private static void CarpetDisable(RedCarpetView view) => typeof(RedCarpetView).GetMethod("OnDisable",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(view, null);

    private static void CarpetDestroy(RedCarpetView view) => typeof(RedCarpetView).GetMethod("OnDestroy",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(view, null);

    private static void CheckRedCarpet()
    {
        var receiver = new GameObject();
        receiver.SetActive(true);
        var source = receiver.AddComponent<Image>();
        source.sprite = new Sprite();
        source.overrideSprite = new Sprite();
        var first = NewCarpetView();
        first.Initialize(source);
        Check(first.avatarImage.sprite == source.overrideSprite && source.enabled && first.profileGroup.alpha == 0,
            "Carpet binds the receiver's displayed sprite while keeping the original visible during flight");
        first.OnHit();
        CarpetTick(first);
        Check(source.enabled, "Impact alone does not hide an avatar while the profile proxy is still transparent");
        first.profileGroup.alpha = 1;
        CarpetTick(first);
        Check(!source.enabled && receiver.activeSelf, "Visible carpet profile hides only the source image, leaving its object active");
        var second = NewCarpetView();
        second.Initialize(source);
        second.OnHit();
        second.profileGroup.alpha = 1;
        CarpetTick(second);
        Check(second.profileWalker.gameObject.activeSelf && second.avatarImage.sprite == source.overrideSprite,
            "A second carpet can bind the same avatar while the first carpet owns its visibility");
        CarpetDisable(first);
        CarpetDestroy(first);
        Check(!source.enabled, "Disabling and destroying one overlapping carpet does not reveal the avatar early or release twice");
        second.profileGroup.alpha = 0;
        CarpetTick(second);
        Check(source.enabled, "The last visible carpet restores the original avatar as its profile fades away");

        first.Initialize(source);
        first.OnHit();
        first.profileGroup.alpha = 1;
        CarpetTick(first);
        CarpetDestroy(first);
        Check(source.enabled, "Destroying an active carpet restores the original even without a prior disable callback");
        first.Initialize(source);
        first.OnHit();
        first.profileGroup.alpha = 1;
        CarpetTick(first);
        first.Initialize(null);
        Check(source.enabled && !first.profileWalker.gameObject.activeSelf,
            "Reinitializing or losing the source releases visibility and hides the placeholder profile");

        source.enabled = false;
        first.Initialize(source);
        first.OnHit();
        first.profileGroup.alpha = 1;
        CarpetTick(first);
        CarpetDisable(first);
        Check(!source.enabled && !first.profileWalker.gameObject.activeSelf,
            "An avatar that was already intentionally disabled is never revealed by the carpet");
        source.enabled = true;

        var third = NewCarpetView();
        third.Initialize(source);
        third.profileGroup.alpha = 1;
        CarpetTick(third);
        Check(source.enabled, "Previewing a profile before Hit never hides a live avatar");
        source.overrideSprite = new Sprite();
        third.OnHit();
        Check(third.avatarImage.sprite == source.overrideSprite,
            "An avatar changed during flight is refreshed when the carpet reaches the receiver");
        third.profileGroup.alpha = 1;
        CarpetTick(third);
        third.profileWalker.gameObject.SetActive(false);
        CarpetTick(third);
        Check(source.enabled, "Hiding the authored profile child restores the original avatar");

        var canvasObject = new GameObject();
        canvasObject.SetActive(true);
        canvasObject.AddComponent<Canvas>();
        var positions = new[] { new Vector3(0, -300, 0), new Vector3(300, 0, 0), new Vector3(0, 300, 0), new Vector3(-300, 0, 0) };
        var expected = new[] { 180f, -90f, 0f, 90f };
        for (int i = 0; i < positions.Length; i++)
        {
            var facing = NewCarpetView();
            facing.transform.SetParent(canvasObject.transform, false);
            facing.transform.position = positions[i];
            facing.Initialize(source);
            facing.OnHit();
            Check(System.Math.Abs(System.Math.IEEERemainder(facing.transform.localRotation.zAngle - expected[i], 360)) < .01f &&
                System.Math.Abs(facing.transform.localRotation.zAngle + facing.profileUpright.localRotation.zAngle) < .01f,
                "Carpet points toward the table and keeps its profile upright for seat " + i);
            CarpetDisable(facing);
        }
        third.faceTableCenter = false;
        third.OnHit();
        Check(third.transform.localRotation.zAngle == 0 && third.profileUpright.localRotation.zAngle == 0,
            "The Inspector can retain the authored carpet direction instead of facing the table");
        CarpetDisable(third);
    }
}
