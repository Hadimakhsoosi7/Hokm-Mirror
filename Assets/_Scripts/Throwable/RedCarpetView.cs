using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class RedCarpetView : MonoBehaviour
{
    [Header("Authored Profile")]
    public RectTransform profileWalker;
    public RectTransform profileUpright;
    public CanvasGroup profileGroup;
    public Image avatarImage;
    public bool faceTableCenter = true;

    private sealed class HiddenAvatar
    {
        public int users;
        public bool wasEnabled;
    }

    private static readonly Dictionary<Image, HiddenAvatar> hiddenAvatars = new Dictionary<Image, HiddenAvatar>();
    private Image sourceAvatar;
    private Image leasedAvatar;
    private bool hit;
    private float lastFacingAngle;

    public void Initialize(Image receiverAvatar)
    {
        RestoreAvatar();
        hit = false;
        sourceAvatar = receiverAvatar;
        if (profileWalker == null || profileGroup == null || avatarImage == null) return;
        bool ready = sourceAvatar != null && (sourceAvatar.enabled || hiddenAvatars.ContainsKey(sourceAvatar));
        profileWalker.gameObject.SetActive(ready);
        profileGroup.alpha = 0f;
        if (ready) CopyAvatar();
    }

    private void CopyAvatar()
    {
        // Frame, level badge and all other authored profile children stay unchanged.
        avatarImage.overrideSprite = null;
        avatarImage.sprite = sourceAvatar.overrideSprite;
    }

    public void OnHit()
    {
        if (sourceAvatar == null || avatarImage == null || profileGroup == null || profileWalker == null) return;
        bool ready = sourceAvatar.enabled || hiddenAvatars.ContainsKey(sourceAvatar);
        profileWalker.gameObject.SetActive(ready);
        if (!ready) return;
        CopyAvatar();
        hit = true;
        FaceTableCenter();
    }

    private void FaceTableCenter()
    {
        lastFacingAngle = 0f;
        if (faceTableCenter)
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                Transform parent = transform.parent;
                Vector3 center = canvas.rootCanvas.transform.position;
                Vector3 direction = parent != null ? parent.InverseTransformPoint(center) - parent.InverseTransformPoint(transform.position) : center - transform.position;
                if (direction.x * direction.x + direction.y * direction.y > 1f)
                    lastFacingAngle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
            }
        }
        transform.localRotation = Quaternion.Euler(0f, 0f, lastFacingAngle);
        if (profileUpright != null) profileUpright.localRotation = Quaternion.Euler(0f, 0f, -lastFacingAngle);
    }

    private void LateUpdate()
    {
        // The clip controls visibility; the original is hidden only while its proxy is visible.
        if (hit && sourceAvatar != null && profileGroup != null && profileGroup.alpha > 0.001f &&
            profileWalker != null && profileWalker.gameObject.activeInHierarchy)
        {
            if (leasedAvatar == null)
            {
                if (!hiddenAvatars.TryGetValue(sourceAvatar, out var state))
                {
                    state = new HiddenAvatar { wasEnabled = sourceAvatar.enabled };
                    hiddenAvatars.Add(sourceAvatar, state);
                }
                state.users++;
                leasedAvatar = sourceAvatar;
            }
            sourceAvatar.enabled = false;
        }
        else RestoreAvatar();
    }

    private void RestoreAvatar()
    {
        // Reference counting prevents overlapping carpets from revealing the original early.
        if (ReferenceEquals(leasedAvatar, null)) return;
        if (hiddenAvatars.TryGetValue(leasedAvatar, out var state))
        {
            if (--state.users == 0)
            {
                if (leasedAvatar != null) leasedAvatar.enabled = state.wasEnabled;
                hiddenAvatars.Remove(leasedAvatar);
            }
        }
        leasedAvatar = null;
    }

    private void OnDisable()
    {
        hit = false;
        RestoreAvatar();
    }

    private void OnDestroy()
    {
        RestoreAvatar();
    }
}
