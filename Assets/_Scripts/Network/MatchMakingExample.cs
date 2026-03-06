using UnityEngine;
using Tetra;
using Tetra.Data;
using UnityEngine.UI; 

public class MatchMakingExample : MonoBehaviour
{
    private TetraServer.Lobby currentLobby;

    void Start()
    {
        TetraServer.Wakeup();
        TetraServer.OnConnectToServer += OnServerConnected;

        if (!TetraServer.IsConnected)
        {
            TetraServer.Connect();
        }
    }

    private void OnServerConnected()
    {
        Debug.Log("<color=green>Server Connected. Ready to start matching!</color>");
    }

    public void StartMatchmaking()
    {
        if (!TetraServer.IsConnected)
        {
            Debug.LogError("Not connected to server!");
            return;
        }

        Debug.Log("Button Clicked: Connecting to Match 'main'...");

        FlexData inputFlexData = new FlexData();

        TetraServer.Match.Make("main", inputFlexData,
        (matchResult) => {
            if (matchResult.Status == Status.Success)
            {
                Debug.Log("Success! GameSession ID: " + matchResult.Id);
            }
            else
            {
                Debug.Log("<color=red>Matchmaking Failed!</color>");
                Debug.Log("Full Status: " + matchResult.Status.ToString());
            }
        },
        (lobby) => {
            HandleActiveLobby(lobby);
        });
    }

    private void HandleActiveLobby(TetraServer.Lobby lobby)
    {
        currentLobby = lobby;
        Debug.Log("<color=cyan>Lobby ACTIVE! ID: </color>" + lobby.Id);

        currentLobby.OnEnterMember += (member) => {
            Debug.Log("New Player: " + member.AccountInfo.Nickname);
            CheckPlayers();
        };

        CheckPlayers();
    }

    void CheckPlayers()
    {
        if (currentLobby != null)
            Debug.Log("Total Players: " + currentLobby.Members.Count);
    }

    private void OnDestroy()
    {
        TetraServer.OnConnectToServer -= OnServerConnected;
    }
}