using System;
using System.Collections.Generic;
using Tetra.Voice;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Voice buttons beside the other players of a friendly match. Each one shows who is talking and
/// silences that player on this device only. Players outside the voice room (bots, older builds) get none.
/// </summary>
public sealed class FriendlyVoiceSpeakers : MonoBehaviour
{
    [Serializable]
    private sealed class Speaker
    {
        [Tooltip("Table seat relative to the local player: 1 right, 2 teammate, 3 left.")]
        public int seat;
        public Button button;
        public VoiceBars bars;
    }

    private const float PollSeconds = 0.15f;

    // A silenced player can publish a new track after a reconnect, so the choice is re-applied.
    private const int PollsPerMuteRefresh = 7;

    [SerializeField] private HokmUIManager ui;
    [SerializeField] private Speaker[] speakers;

    private readonly HashSet<string> silenced = new HashSet<string>();
    private float nextPoll;
    private int pollCount;

    private void Awake()
    {
        foreach (var speaker in speakers)
        {
            var captured = speaker;
            speaker.button.onClick.AddListener(() => Toggle(captured));
            speaker.button.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + PollSeconds;

        var voice = VoiceChatManager.Instance;
        bool connected = voice != null && voice.InFriendlyVoice;
        bool refreshMutes = ++pollCount % PollsPerMuteRefresh == 0;

        foreach (var speaker in speakers)
        {
            string identity = connected ? GetIdentity(speaker) : null;
            float level = 0f;
            bool present = !string.IsNullOrEmpty(identity) && VoiceParticipants.TryGetLevel(identity, out level);
            if (speaker.button.gameObject.activeSelf != present) speaker.button.gameObject.SetActive(present);
            if (!present) continue;

            bool isSilenced = silenced.Contains(identity);
            if (isSilenced && refreshMutes) VoiceParticipants.SetListening(identity, false);
            // Speech levels sit near the bottom of the range; the root makes normal talk visible.
            speaker.bars.SetState(isSilenced, level > 0f ? Mathf.Clamp(Mathf.Sqrt(level) * 1.5f, 0.4f, 1f) : 0f);
        }
    }

    private void Toggle(Speaker speaker)
    {
        var voice = VoiceChatManager.Instance;
        string identity = voice != null && voice.InFriendlyVoice ? GetIdentity(speaker) : null;
        if (string.IsNullOrEmpty(identity)) return;

        bool silence = silenced.Add(identity);
        if (!silence) silenced.Remove(identity);
        VoiceParticipants.SetListening(identity, !silence);
        speaker.bars.SetState(silence, 0f);
    }

    private string GetIdentity(Speaker speaker)
    {
        if (ui == null || ui.session == null || ui.session.MyPlayerIndex < 0) return null;
        return ui.GetPlayerAccountId(ui.ToPlayerIndex(speaker.seat));
    }
}
