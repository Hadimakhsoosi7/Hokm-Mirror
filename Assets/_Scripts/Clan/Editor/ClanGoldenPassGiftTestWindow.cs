using System;
using Newtonsoft.Json.Linq;
using Tetra;
using UnityEditor;
using UnityEngine;

namespace Hokm.Clans
{
    // Sends a real golden pass gift message to the logged-in account's clan.
    // The server only accepts Unique IDs listed in Manager > ClanAccess > GoldenPassGiftTestAccounts.
    public sealed class ClanGoldenPassGiftTestWindow : EditorWindow
    {
        private const double RequestTimeoutSeconds = 30;

        private string status = "";
        private MessageType statusType = MessageType.None;
        private double requestStartedAt = -1;

        private bool IsWaiting => requestStartedAt >= 0 && EditorApplication.timeSinceStartup - requestStartedAt < RequestTimeoutSeconds;

        [MenuItem("Tools/Hokm/Clan/Golden Pass Gift Test")]
        private static void Open()
        {
            GetWindow<ClanGoldenPassGiftTestWindow>("Golden Pass Gift Test");
        }

        private void OnInspectorUpdate()
        {
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Sends a real gift message to your clan. Other members can claim its coins. " +
                "Your Unique ID must be listed in GoldenPassGiftTestAccounts on Manager > ClanAccess.",
                MessageType.Info);

            if (!Application.isPlaying || !TetraServer.IsOnline)
            {
                EditorGUILayout.HelpBox("Enter Play Mode and log in first.", MessageType.Warning);
                return;
            }

            string uniqueId = TetraServer.UniqueId ?? "";
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Unique ID");
                EditorGUILayout.SelectableLabel(uniqueId, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("Copy", GUILayout.Width(60)))
                    EditorGUIUtility.systemCopyBuffer = uniqueId;
            }

            using (new EditorGUI.DisabledScope(IsWaiting))
            {
                if (GUILayout.Button(IsWaiting ? "Sending..." : "Send Test Gift", GUILayout.Height(32)))
                    SendTestGift();
            }

            if (!string.IsNullOrEmpty(status))
                EditorGUILayout.HelpBox(status, statusType);
        }

        private void SendTestGift()
        {
            var entity = TetraServer.EntityManager.GetEntity("ClanAccess", "Manager");
            if (entity == null)
            {
                SetStatus("Entity Manager > ClanAccess was not found.", MessageType.Error);
                return;
            }

            requestStartedAt = EditorApplication.timeSinceStartup;
            SetStatus("Waiting for the server...", MessageType.None);
            try
            {
                entity.RPC("SendTestGoldenPassGift", (RPCCallBack callback) =>
                {
                    requestStartedAt = -1;
                    HandleResponse(callback);
                });
            }
            catch (Exception e)
            {
                requestStartedAt = -1;
                SetStatus("RPC failed: " + e.Message, MessageType.Error);
            }
        }

        private void HandleResponse(RPCCallBack callback)
        {
            if (!callback.Success)
            {
                SetStatus("RPC failed. Check that the latest Manager > ClanAccess script is deployed.", MessageType.Error);
                return;
            }

            try
            {
                var response = JObject.Parse(callback.Value);
                if ((string)response["Status"] == "Success")
                    SetStatus("Sent. Check the clan chat.", MessageType.Info);
                else
                    SetStatus(DescribeFailure((string)response["Code"]), MessageType.Error);
            }
            catch (Exception e)
            {
                SetStatus("Invalid server response: " + e.Message, MessageType.Error);
            }
        }

        private static string DescribeFailure(string code)
        {
            switch (code)
            {
                case "NotAllowed": return "This Unique ID is not listed in GoldenPassGiftTestAccounts.";
                case "NotInClan": return "This account is not an active member of a clan.";
                case "ClanUnavailable": return "The server could not load this account's clan.";
                case "AnnounceError": return "Sending the message failed. Search the server log for ClanGoldenPassGift.";
                default: return "Server error: " + code;
            }
        }

        private void SetStatus(string message, MessageType type)
        {
            status = message;
            statusType = type;
            Repaint();
        }
    }
}
