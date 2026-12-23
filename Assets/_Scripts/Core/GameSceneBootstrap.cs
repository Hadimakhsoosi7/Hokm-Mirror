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

            // HOKM-007:
            // GameSessionBase.Start() inside TetraSDK is the single owner of
            // the BindSession call. Calling it here as well
            // replays CurrentSession.PacketBuffer a second time because the SDK
            // method is not idempotent.
            //
            // Keep this component only as a scene/setup diagnostic. Do not bind,
            // replay packets, or mutate session lifecycle state from here.
            GameLog.Log(
                "<color=green>[HOKM-007][Bootstrap] Session setup validated. " +
                "Binding is owned exclusively by GameSessionBase.Start().</color>");
        }
    }
}
