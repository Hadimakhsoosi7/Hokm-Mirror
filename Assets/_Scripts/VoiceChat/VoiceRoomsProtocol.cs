using System;
using Newtonsoft.Json;
using Tetra.Core;
using Tetra.Data;
using UnityEngine;

namespace Tetra.Voice.UI
{
    internal static class VoiceRoomsProtocol
    {
        public const int Capacity = 10;
        private const string EntityName = "LiveKitV2";
        private const string EntityGroup = "GameSetup";
        private static readonly Version MinimumVersion = new Version(1, 81);
        private static readonly Entity Endpoint = new Entity { name = EntityName, group = EntityGroup };

        public static bool IsSupportedVersion =>
            Version.TryParse(Application.version, out var version) && version >= MinimumVersion;

        public static void Send(VoiceRoomCommand command, Action<VoiceRoomReply> completed)
        {
            if (!TetraServer.IsOnline)
            {
                completed(new VoiceRoomReply { Error = "offline" });
                return;
            }

            command.ClientVersion = Application.version;
            command.RequestId = Guid.NewGuid().ToString("N");
            // Entity RPCs are addressed by name and group. The server enforces the rollout flag.
            Endpoint.RPC("VoiceRoomV2", (RPCCallBack callback) =>
            {
                if (!callback.Success)
                {
                    completed(new VoiceRoomReply { Error = "rpc_rejected" });
                    return;
                }

                if (string.IsNullOrWhiteSpace(callback.Value))
                {
                    completed(new VoiceRoomReply { Error = "empty_reply" });
                    return;
                }

                VoiceRoomReply reply;
                try { reply = JsonConvert.DeserializeObject<VoiceRoomReply>(callback.Value); }
                catch (JsonException) { reply = null; }
                completed(reply ?? new VoiceRoomReply { Error = "invalid_reply" });
            }, JsonConvert.SerializeObject(command));
        }
    }

    internal sealed class VoiceRoomCommand
    {
        public string Action;
        public string ClientVersion;
        public string RequestId;
        public string RoomId;
        public string LeaseId;
        public string TargetId;
        public bool Enabled;
        public bool IsPrivate;
        public bool RequireSpeakPermission;
        public bool Block;
        public bool Speaking;
    }

    internal sealed class VoiceRoomReply
    {
        public bool Ok;
        public string Error;
        public string Outcome;
        public VoiceRoomSummary[] Rooms;
        public VoiceRoomDetails Room;
        public string Token;
        public string ServerUrl;
        public string LeaseId;
    }

    internal class VoiceRoomSummary
    {
        public string RoomId;
        public string Name;
        public bool IsPrivate;
        public bool RequestsEnabled;
        public int Count;
        public string Entry;
    }

    internal sealed class VoiceRoomDetails : VoiceRoomSummary
    {
        public bool RequireSpeakPermission;
        public string SelfId;
        public VoiceRoomPerson[] Members = Array.Empty<VoiceRoomPerson>();
        public VoiceRoomPerson[] Requests = Array.Empty<VoiceRoomPerson>();
        public VoiceRoomPerson[] Blocked = Array.Empty<VoiceRoomPerson>();
    }

    internal sealed class VoiceRoomPerson
    {
        public string Id;
        public string Identity;
        public string Name;
        public string Avatar;
        public string Role;
        public bool CanSpeak;
        public bool MicOn;
        public bool SpeakRequested;
        public long JoinedAt;
        public long LastSpokeAt;
    }
}
