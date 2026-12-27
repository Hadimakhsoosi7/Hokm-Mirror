using System;
using System.Reflection;
using UnityEngine;

public static partial class ThrowableChecks
{
    private static void CallAudio(HokmAudioManager audio, string method) =>
        typeof(HokmAudioManager).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(audio, null);

    private static void CheckMusicDucking(HokmAudioManager audio, ThrowableAnimator animator,
        ThrowableDatabase.ThrowableItem item)
    {
        var music = (AudioSource)typeof(HokmAudioManager).GetField("musicSource", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(audio);
        music.volume = 0.42f;
        float deltaTime = UnityEngine.Time.deltaTime;
        float unscaledDeltaTime = UnityEngine.Time.unscaledDeltaTime;
        UnityEngine.Time.deltaTime = 0f;
        UnityEngine.Time.unscaledDeltaTime = 0.05f;

        void Tick(int frames)
        {
            for (int i = 0; i < frames; i++) CallAudio(audio, "Update");
        }
        GameObject ThrowMusic()
        {
            animator.PlayThrowAnimation(0, 1, item);
            return (GameObject)UnityEngine.Object.LastInstantiated;
        }

        item.itemId = "Tomato";
        ThrowMusic();
        Tick(10);
        Check(Mathf.Approximately(music.volume, 0.42f), "Other throwables leave gameplay music unchanged");

        item.itemId = "Gramophone";
        item.hitSoundDelay = 0.2f;
        item.hitSound.length = 3.5f;
        var first = ThrowMusic();
        Check(Mathf.Approximately(music.volume, 0.42f), "Music duck starts without an abrupt volume jump");
        Check(LeanTween.Delay >= 3.7f, "Music throwable stays alive through its delayed sound tail");
        Tick(1);
        Check(music.volume > 0f && music.volume < 0.42f, "Gameplay music fades down while game time is paused");
        Tick(4);
        Check(music.volume == 0f, "Music reaches zero during the effect");

        var second = ThrowMusic();
        first.SetActive(false);
        Tick(10);
        Check(music.volume == 0f, "An overlapping music throw keeps music suppressed after the first ends");
        audio.ToggleMusic();
        Check(audio.IsMusicMuted && music.mute, "User can mute music during suppression");
        second.SetActive(false);
        Tick(1);
        Check(music.volume > 0f && music.volume < 0.42f && music.mute, "Restore fades without overriding the user's mute");

        var interruptedRestore = ThrowMusic();
        Tick(4);
        Check(music.volume == 0f && music.mute, "A new throw interrupts restoration and keeps the user's mute");
        audio.ToggleMusic();
        Check(!audio.IsMusicMuted && !music.mute && music.volume == 0f, "Unmuting during a throw still respects suppression");
        interruptedRestore.SetActive(false);
        Tick(10);
        Check(Mathf.Approximately(music.volume, 0.42f), "Music restores its original volume after the last throw");

        audio.ToggleMusic();
        var whileMuted = ThrowMusic();
        Tick(5);
        whileMuted.SetActive(false);
        Tick(10);
        Check(audio.IsMusicMuted && music.mute, "Starting and finishing a throw never unmutes previously muted music");
        audio.ToggleMusic();

        var interrupted = ThrowMusic();
        Tick(5);
        CallAudio(audio, "OnDisable");
        Check(Mathf.Approximately(music.volume, 0.42f), "Audio manager cleanup restores volume without leaving a stale hold");
        interrupted.SetActive(false);
        Tick(5);
        Check(Mathf.Approximately(music.volume, 0.42f), "Cleared effects cannot suppress subsequent playback");

        music.volume = 0f;
        var silent = ThrowMusic();
        Tick(5);
        silent.SetActive(false);
        Tick(10);
        Check(music.volume == 0f, "An originally silent music source stays silent after the effect");

        music.volume = 0.42f;
        audio.DuckMusicFor(null);
        audio.DuckMusicFor(new GameObject());
        Tick(5);
        Check(Mathf.Approximately(music.volume, 0.42f), "Missing or inactive effects do not suppress music");
        UnityEngine.Time.deltaTime = deltaTime;
        UnityEngine.Time.unscaledDeltaTime = unscaledDeltaTime;
    }
}
