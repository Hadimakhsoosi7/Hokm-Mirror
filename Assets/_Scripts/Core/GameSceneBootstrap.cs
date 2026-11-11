using UnityEngine;
using Tetra;

namespace HokmOnline
{
    public class GameSceneBootstrap : MonoBehaviour
    {
        [Header("Reference")]
        [SerializeField] private HokmGameSession hokmSession;

        private void Start()
        {
            // Find HokmGameSession
            if (hokmSession == null)
            {
                hokmSession = FindObjectOfType<HokmGameSession>();
            }

            if (hokmSession == null)
            {
                Debug.LogError("[Bootstrap] HokmGameSession not found in scene!");
                return;
            }

            // ---------- Check if GameSession exists from server ----------
            if (!TetraServer.HasGameSession)
            {
                Debug.LogError("[Bootstrap] No GameSession from server! Did matchmaking complete?");
                return;
            }

            // ---------- Bind Session ----------
            try
            {
                GameLog.Log("<color=green>[Bootstrap] Binding HokmGameSession to TetraServer...</color>");

                bool success = TetraServer.BindSession(hokmSession);

                if (success)
                {
                    GameLog.Log("<color=green>[Bootstrap] Session bound successfully! Game will start via NetStart.</color>");
                }
                else
                {
                    Debug.LogError("[Bootstrap] BindSession returned false! Session may already be bound.");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[Bootstrap] Failed to bind session: {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
