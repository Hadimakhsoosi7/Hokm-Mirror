using System;
using System.Collections.Generic;
using System.Linq;

namespace Tetra.Voice.UI
{
    internal sealed class VoiceRoomsPreview
    {
        private const string Self = "preview-self";
        private readonly List<VoiceRoomDetails> rooms = new List<VoiceRoomDetails>();
        private VoiceRoomDetails current;

        public VoiceRoomsPreview()
        {
            rooms.Add(CreateRoom("preview-public", "سارا", false, true, 1));
            rooms.Add(CreateRoom("preview-private", "آرمان", true, true, 2));
            rooms.Add(CreateRoom("preview-free", "نگار", false, false, 3));
            rooms.Add(CreateRoom("preview-closed", "پارسا", true, true, 4));
            rooms[^1].RequestsEnabled = false;
            rooms.Add(CreateRoom("preview-full", "زهرا", false, false, 5));
            var fullRoom = rooms[^1];
            fullRoom.Members = fullRoom.Members.Concat(Enumerable.Range(fullRoom.Count + 1,
                VoiceRoomsProtocol.Capacity - fullRoom.Count).Select(index =>
                    Person($"guest-{index}", $"مهمان {index}", "member", true, index))).ToArray();
            fullRoom.Count = fullRoom.Members.Length;
            rooms.Add(CreateRoom("preview-last", "امیرحسین", false, false, 6));
        }

        public VoiceRoomReply Execute(VoiceRoomCommand command)
        {
            var room = rooms.Find(item => item.RoomId == command.RoomId);
            var target = room?.Members.FirstOrDefault(person => person.Id == command.TargetId);
            string outcome = null;
            switch (command.Action)
            {
                case "create":
                    if (current != null) return Fail("already_in_room");
                    current = CreateRoom(Guid.NewGuid().ToString("N"), "شما", command.IsPrivate,
                        command.RequireSpeakPermission, 5, true);
                    rooms.Insert(0, current);
                    break;
                case "enter":
                    if (current != null) return Fail("already_in_room");
                    if (room == null) return Fail("room_missing");
                    if (room.Entry == "blocked") return Fail("blocked");
                    if (room.IsPrivate && room.Entry != "approved")
                    {
                        if (!room.RequestsEnabled) return Fail("requests_closed");
                        room.Entry = "pending";
                        outcome = "pending";
                        break;
                    }
                    if (room.Count >= VoiceRoomsProtocol.Capacity) return Fail("full");
                    room.Members = room.Members.Append(Person(Self, "شما", "member", !room.RequireSpeakPermission, 5)).ToArray();
                    room.Count = room.Members.Length;
                    current = room;
                    break;
                case "previewApproveEntry":
                    if (room?.Entry == "pending") room.Entry = "approved";
                    break;
                case "leave":
                    if (room == null) break;
                    if (room.Members.Any(person => person.Id == Self && person.Role == "owner")) rooms.Remove(room);
                    else
                    {
                        room.Members = room.Members.Where(person => person.Id != Self).ToArray();
                        room.Count = room.Members.Length;
                    }
                    if (room == current) current = null;
                    break;
                case "setRequests":
                    room.RequestsEnabled = command.Enabled;
                    break;
                case "approve":
                case "reject":
                    var request = room.Requests.FirstOrDefault(person => person.Id == command.TargetId);
                    if (request == null) return Fail("request_missing");
                    room.Requests = room.Requests.Where(person => person != request).ToArray();
                    if (command.Block) room.Blocked = room.Blocked.Append(request).ToArray();
                    break;
                case "kick":
                    if (target == null) return Fail("member_missing");
                    room.Members = room.Members.Where(person => person != target).ToArray();
                    room.Count = room.Members.Length;
                    if (command.Block) room.Blocked = room.Blocked.Append(target).ToArray();
                    break;
                case "unblock":
                    room.Blocked = room.Blocked.Where(person => person.Id != command.TargetId).ToArray();
                    break;
                case "promote":
                    if (target == null) return Fail("member_missing");
                    target.Role = "admin";
                    target.CanSpeak = true;
                    break;
                case "setSpeak":
                    if (target == null) return Fail("member_missing");
                    target.CanSpeak = command.Enabled;
                    target.SpeakRequested = false;
                    if (!command.Enabled) target.MicOn = false;
                    break;
                case "requestSpeak":
                    var self = room.Members.First(person => person.Id == Self);
                    self.SpeakRequested = true;
                    break;
                case "previewApproveSpeech":
                    var speaker = room.Members.First(person => person.Id == Self);
                    speaker.CanSpeak = true;
                    speaker.SpeakRequested = false;
                    break;
            }
            return new VoiceRoomReply { Ok = true, Outcome = outcome, Room = current, Rooms = rooms.ToArray() };
        }

        private static VoiceRoomReply Fail(string error) => new VoiceRoomReply { Error = error };

        private static VoiceRoomDetails CreateRoom(string id, string name, bool isPrivate, bool moderated, int avatar, bool owner = false)
        {
            var members = new[] {
                Person(owner ? "sara" : id + "-owner", owner ? "سارا" : name, owner ? "member" : "owner", true, 1),
                Person("ali", "علی", "member", !moderated, 2),
                Person("mina", "مینا", "member", !moderated, 3),
                Person("reza", "رضا", "member", !moderated, 4)
            };
            members[0].LastSpokeAt = 3;
            members[2].LastSpokeAt = 2;
            members[3].LastSpokeAt = 1;
            if (moderated && owner) members[1].SpeakRequested = true;
            if (owner) members = members.Append(Person(Self, "شما", "owner", true, 5)).ToArray();
            var creator = members.First(person => person.Role == "owner");
            creator.Avatar = $"Avatar{avatar:00}";

            return new VoiceRoomDetails {
                RoomId = id, Name = creator.Name, CreatorId = creator.Id, CreatorAvatarKey = creator.Avatar,
                IsPrivate = isPrivate, RequestsEnabled = isPrivate, Entry = "open",
                RequireSpeakPermission = moderated, SelfId = Self, Count = members.Length, Members = members,
                Requests = isPrivate ? new[] { Person("mahsa", "مهسا", "member", false, 6), Person("nima", "نیما", "member", false, 7) }
                    : Array.Empty<VoiceRoomPerson>(),
                Blocked = isPrivate ? new[] { Person("omid", "امید", "member", false, 8) } : Array.Empty<VoiceRoomPerson>()
            };
        }

        private static VoiceRoomPerson Person(string id, string name, string role, bool canSpeak, int joined) =>
            new VoiceRoomPerson { Id = id, Identity = id, Name = name, Role = role, CanSpeak = canSpeak,
                JoinedAt = joined, Avatar = $"Avatar{joined:00}" };
    }
}
