using UnityEngine;
using Tetra;
public class GlobalChatHandler : MonoBehaviour
{

    void Start()
    {
        TetraServer.ChatRoom.Join("main", (room) => { });
    }

    void Update()
    {
        
    }
}
