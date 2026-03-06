using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Collections.Concurrent;
using System.IO;
using Tetra.Data;
using Tetra.GameNetwork.General.Core.ServerSide;

namespace Tetra.GameNetwork.General.Core
{
    public partial class VirtualGameServerHandler : MonoBehaviour
    {
        private static VirtualGameServerHandler instance;
        private static bool instanceFlag;
        public static VirtualGameServerHandler Instance
        {
            get
            {
                if (instanceFlag)
                    return instance;
                else
                {
                    GameObject gameObject = new GameObject("VIRTUAL_GAME_SERVER", typeof(VirtualGameServerHandler));
                    // gameObject.hideFlags = HideFlags.HideAndDontSave;
                    instance = gameObject.GetComponent<VirtualGameServerHandler>();
                    instanceFlag = true;
                    return instance;
                }
            }
        }

        public void Wakeup()
        {
            instance = Instance;
        }

        public ServerSide.SGameSession gameSession = new ServerSide.SGameSession();

        void Awake()
        {
        }
        void Start()
        {
            RunAsSandbox();
        }
        float SendSyncTime_timer;
        float SyncNetworkObjects_timer;

        void Update()
        {
            gameSession.Time += Time.deltaTime;

            //SyncNetworkObjects_timer += Time.deltaTime;
            //if (SyncNetworkObjects_timer > 1 / 120f)
            //{
            //    SyncNetworkObjects_timer = 0;
            //    SyncNetworkObjects();
            //}
        }
        private void RunAsSandbox()
        {
            gameSession = new ServerSide.SGameSession();
            gameSession.Time = 0;
            gameSession.Init();
            ServerSide.SPlayer player = new ServerSide.SPlayer();
            player.AccountId = "_userTest_";
            player.Id = gameSession.GeneratePlayerId();
            player.GameSession = gameSession;
            player.ViewRadius = 100;
            GameNetworkHandler.Instance.MyPlayerId = player.Id;

            gameSession.EnterPlayer(player);
        }
        public void LoadSnapshot(byte[] data)
        {
            gameSession.LoadSnapshot(data);
            var player = gameSession.GetPlayer("_userTest_");
            gameSession.SendSnapshot(player);
        }

        public void InjectIncomeByte(uint playerId, byte[] bytes)
        {
            gameSession.OnData(playerId, bytes);
        }
        // Update is called once per frame


        private void OnDrawGizmos()
        {
            var engineCameraPos = UnityEngine.Camera.current.transform.position;

            int currentX = (int)Mathf.Ceil(engineCameraPos.x / gameSession.ClusterSize);
            int currentY = (int)Mathf.Ceil(engineCameraPos.y / gameSession.ClusterSize);
            int currentZ = (int)Mathf.Ceil(engineCameraPos.z / gameSession.ClusterSize);

            int size = 5;
            for (int xi = -size; xi < size; xi++)
            {
                for (int yi = -size; yi < size; yi++)
                {
                    for (int zi = -size; zi < size; zi++)
                    {
                        Vector3 pos = new Vector3(
                            (xi + currentX) * gameSession.ClusterSize,
                            (yi + currentY) * gameSession.ClusterSize,
                            (zi + currentZ) * gameSession.ClusterSize);

                        var color = Color.white;
                        color.a =
                           Mathf.Lerp(0.3f, 0,
                           Mathf.InverseLerp(gameSession.ClusterSize, gameSession.ClusterSize * 3, Vector3.Distance(engineCameraPos, pos)));
                        Gizmos.color = color;
                        Gizmos.DrawWireCube(pos, gameSession.ClusterSize * Vector3.one);
                    }
                }
            }
        }
    }
}