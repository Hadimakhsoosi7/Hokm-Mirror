using System;
using UnityEngine;

/// <summary>Slides of one game mode's how-to-play guide. Shown by ModeTutorialPanel.</summary>
[CreateAssetMenu(fileName = "ModeTutorial", menuName = "Hokm/Mode Tutorial")]
public class ModeTutorialData : ScriptableObject
{
    [Serializable]
    public class Slide
    {
        [Tooltip("Picture at the top of the slide. Leave empty to show only the text.")]
        public Sprite image;

        [TextArea(3, 8)]
        public string text;
    }

    [Tooltip("Session mode name, for example Tarneeb or Shelem. Picks the tutorial round in TutorialScripts.")]
    public string modeName;

    public string titleFa;

    public Slide[] slides = new Slide[0];
}
