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
            // ---------- پیدا کردن HokmGameSession ----------
            if (hokmSession == null)
            {
                hokmSession = FindObjectOfType<HokmGameSession>();
            }

            if (hokmSession == null)
            {
                Debug.LogError("[Bootstrap] HokmGameSession not found in scene!");
                return;
            }

            // ---------- بررسی وجود GameSession از سرور ----------
            if (!TetraServer.HasGameSession)
            {
                Debug.LogError("[Bootstrap] No GameSession from server! Did matchmaking complete?");
                return;
            }

            // ---------- اتصال Session ----------
            try
            {
                Debug.Log("<color=green>[Bootstrap] Binding HokmGameSession to TetraServer...</color>");

                bool success = TetraServer.BindSession(hokmSession);

                if (success)
                {
                    Debug.Log("<color=green>[Bootstrap] Session bound successfully! Game will start via NetStart.</color>");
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
