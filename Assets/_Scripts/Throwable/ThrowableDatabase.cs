using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "ThrowableDatabase", menuName = "Hokm/Throwable Database")]
public class ThrowableDatabase : ScriptableObject
{
    public enum PresentationMode
    {
        FlyToTarget,
        AtTarget
    }

    [System.Serializable]
    public class ThrowableItem
    {
        public string itemId;
        public string displayName;
        public Sprite icon;
        public GameObject flyPrefab;
        public GameObject hitEffect;
        public AudioClip hitSound; 
        [Min(0f), Tooltip("Seconds after Hit starts before the sound plays.")]
        public float hitSoundDelay = 0f;
        public PresentationMode presentation = PresentationMode.FlyToTarget;
        [Tooltip("Use the existing tumble rotation while flying to the target.")]
        public bool rotateDuringFlight = true;
        public bool shakeTarget = true;
        public HafezFortuneCollection fortunes;
    }

    public List<ThrowableItem> items = new List<ThrowableItem>();

    public ThrowableItem GetItem(string id)
    {
        return items.Find(x => x.itemId == id);
    }
}
