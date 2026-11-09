using Hokm;
using Tetra;
using Tetra.Voice;
using UnityEngine;

/// <summary>
/// In-match voice of the Liars mode: everyone joins with an open mic, each avatar has a
/// mute button, and a ring lights up behind the avatar of whoever is talking.
/// </summary>
public sealed class LiarsVoice
{
    private const float PollSeconds = 0.2f;

    // A muted player can publish a new track after a reconnect, so mutes are re-applied.
    private const int PollsPerMuteRefresh = 5;

    private readonly HokmGameSession session;
    private readonly HokmUIManager ui;
    private readonly LiarsTableUI.SeatWidgets[] seats;
    private readonly Sprite micOn;
    private readonly Sprite micOff;
    private readonly bool[] muted = new bool[LiarsGame.PlayerCount];

    private bool started;
    private float nextPollTime;
    private int pollCount;

    public LiarsVoice(HokmGameSession session, HokmUIManager ui, LiarsTableUI.SeatWidgets[] seats, Sprite micOn, Sprite micOff)
    {
        this.session = session;
        this.ui = ui;
        this.seats = seats;
        this.micOn = micOn;
        this.micOff = micOff;

        for (int seat = 0; seat < seats.Length; seat++)
        {
            if (seats[seat] == null || seats[seat].muteButton == null) continue;

            int capturedSeat = seat;
            seats[seat].muteButton.onClick.AddListener(() => OnMuteClicked(capturedSeat));
        }
    }

    /// <summary>Joins the match's voice room. A table with no other human never opens the mic.</summary>
    public void TryStart()
    {
        if (started || session.IsCatchingUp || session.CurrentPhase == GamePhase.MatchOver) return;

        VoiceChatManager voice = VoiceChatManager.Instance;
        if (voice == null || !HasOtherHuman()) return;

        string roomId = session.ClientFlexData["MatchInfo"]["ChatRoomId"].asString;
        if (string.IsNullOrEmpty(roomId)) return;

        started = true;
        voice.IsGameplayVoice = true;
        voice.ConnectToRoom($"voice_match_{roomId}");
    }

    public void Stop()
    {
        if (!started) return;

        started = false;
        System.Array.Clear(muted, 0, muted.Length);

        VoiceChatManager voice = VoiceChatManager.Instance;
        if (voice == null) return;

        voice.Disconnect();
        voice.IsGameplayVoice = false;
    }

    public void Tick()
    {
        if (Time.unscaledTime >= nextPollTime)
        {
            nextPollTime = Time.unscaledTime + PollSeconds;
            Poll();
        }

        float pulse = 1f + 0.05f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
        foreach (LiarsTableUI.SeatWidgets widgets in seats)
        {
            if (widgets != null && widgets.speakingIndicator != null && widgets.speakingIndicator.activeSelf)
            {
                widgets.speakingIndicator.transform.localScale = Vector3.one * pulse;
            }
        }
    }

    private void Poll()
    {
        VoiceChatManager voice = VoiceChatManager.Instance;
        bool connected = started && voice != null && voice.CurrentState == VoiceConnectionState.Connected;
        bool refreshMutes = ++pollCount % PollsPerMuteRefresh == 0;
        bool matchRunning = session.CurrentPhase != GamePhase.MatchOver;

        for (int seat = 0; seat < seats.Length && seat < LiarsGame.PlayerCount; seat++)
        {
            LiarsTableUI.SeatWidgets widgets = seats[seat];
            if (widgets == null) continue;

            int player = ui.ToPlayerIndex(seat);
            bool isMe = player == session.MyPlayerIndex;
            bool isHuman = IsHuman(player);
            bool silenced = isMe ? voice == null || voice.IsMuted : muted[player];

            if (widgets.muteButton != null)
            {
                // The native voice never runs in the Editor; the buttons still show there for layout work.
                widgets.muteButton.gameObject.SetActive(matchRunning && (Application.isEditor || (started && isHuman)));
                Sprite icon = silenced ? micOff : micOn;
                if (icon != null && widgets.muteIcon != null) widgets.muteIcon.sprite = icon;
            }

            if (connected && !isMe && muted[player] && refreshMutes)
            {
                VoiceParticipants.SetListening(GetIdentity(player), false);
            }

            if (widgets.speakingIndicator != null)
            {
                bool speaking = connected && isHuman && !silenced &&
                                VoiceParticipants.IsSpeaking(isMe ? null : GetIdentity(player));
                widgets.speakingIndicator.SetActive(speaking);
            }
        }
    }

    private void OnMuteClicked(int seat)
    {
        int player = ui.ToPlayerIndex(seat);

        if (player == session.MyPlayerIndex)
        {
            VoiceChatManager voice = VoiceChatManager.Instance;
            if (voice != null) voice.ToggleMicrophone(!voice.IsMuted);
        }
        else
        {
            muted[player] = !muted[player];
            VoiceParticipants.SetListening(GetIdentity(player), !muted[player]);
        }

        nextPollTime = 0f;
    }

    private bool HasOtherHuman()
    {
        for (int player = 0; player < LiarsGame.PlayerCount; player++)
        {
            if (player != session.MyPlayerIndex && IsHuman(player)) return true;
        }

        return false;
    }

    private bool IsHuman(int player)
    {
        return session.Members != null && player < session.Members.Count &&
               session.Members[player] != null && session.Members[player].Type != MemberType.Bot;
    }

    /// <summary>The voice token uses the account id as the LiveKit identity.</summary>
    private string GetIdentity(int player)
    {
        return ui.GetPlayerAccountId(player);
    }
}
