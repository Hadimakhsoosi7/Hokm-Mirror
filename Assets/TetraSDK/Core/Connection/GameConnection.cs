using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Tetra.Connection;
using UnityEngine;

namespace Tetra.Core
{
    //Packet type 0 = bytes 
    //Packet type 1 = string
    [System.Serializable()]
    public class GameConnection
    {
        #region Delegates
        public delegate void VOID();
        public delegate void DISCONNECT(DisconnectReason resone);
        public delegate void ON_RECEIVED_BYTES(byte[] bytes);
        public delegate void ON_RECEIVED_STRING(string message);
        #endregion

        #region Events
        public event VOID OnConnectedToServer;
        public event DISCONNECT OnDisconnect;
        public event ON_RECEIVED_BYTES OnRecievedBytes;
        public event ON_RECEIVED_STRING OnRecievedString;
        #endregion
        private bool isInit;
        private int packetNumber;
        private StickyConnection stickyConnection = new StickyConnection();

        public bool IsLowConnection { get { return stickyConnection.IsLowConnection; } }

        public ConnectionStatus Status { get; private set; }

        private Queue<Action> actionBuffer = new Queue<Action>();

        private List<byte> FlushBufferBytes = new List<byte>();
        private int FlushBufferCount = 0;

        Thread connectionThread;
        public GameConnection()
        {
            Status = ConnectionStatus.Disconnected;
        }
        public void Connect(string hostname, int port, string serviceName = null)
        {
            if (Status == ConnectionStatus.Disconnected)
            {
                Status = ConnectionStatus.Connecting;

                if (!isInit)
                {
                    stickyConnection.DisconnectTime = 30;
                    stickyConnection.OnConnectedToServer += Connection_onConnectedToServer;
                    stickyConnection.OnDisconnect += Connection_onDisconnect;
                    stickyConnection.OnReceivedPacket += Connection_onReceivedPacket;
                    isInit = true;

#if UNITY_EDITOR
                    //                    UnityEditor.EditorApplication.playModeStateChanged +=
                    //                    new Action<UnityEditor.PlayModeStateChange>((i =>
                    //                    {
                    //                        if (i == UnityEditor.PlayModeStateChange.ExitingEditMode || i == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                    //                        {
                    //                            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode &&
                    //                                UnityEditor.EditorApplication.isPlaying)
                    //                            {
                    //                                Dispose();
                    //                            }
                    //                        }
                    //                    }));

#endif
                }
                connectionThread = Util.Run_newThread(() =>
                {
                    stickyConnection.Connect(hostname, port, serviceName);
                });
            }
        }
        public void Resume()
        {
            stickyConnection.Resume();
        }
        SingleThreadPool SingleThreadPool = new SingleThreadPool();

        private void Connection_onReceivedPacket(byte[] bytes)
        {
            Packet packet = new Packet(bytes);

            MType mType = (MType)packet.type;

            switch (mType)
            {
                case MType.Group:
                    {
                        using (MemoryStream ms = new MemoryStream(packet.payload))
                        {
                            using (BinaryReader br = new BinaryReader(ms))
                            {
                                int packets = br.ReadInt32();

                                for (int i = 0; i < packets; i++)
                                {
                                    Connection_onReceivedPacket(br.ReadBytes(br.ReadInt32()));
                                }
                            }
                        }
                    }
                    break;
                default:
                    {
                        MCompress compress = (MCompress)packet.meta1;

                        byte[] _bytes;
                        if (compress == MCompress.Compress)
                            _bytes = Util.Decompress(packet.payload);
                        else
                            _bytes = packet.payload;

                        if (mType == MType.Bytes)
                        {
                            Util.Run_mainThread(() =>
                            {
                                if (OnRecievedBytes != null)
                                    OnRecievedBytes(_bytes);
                            });
                        }
                        else
                        {
                            string str = Encoding.UTF8.GetString(_bytes);
                            Util.Run_mainThread(() =>
                            {
                                if (OnRecievedString != null)
                                    OnRecievedString(str);
                            });
                        }
                    }
                    break;
            }
        }


        public void Send(string msg, bool compress, bool AddToFlush = false)
        {
            lock (actionBuffer)
                actionBuffer.Enqueue(() =>
                {
                    InternalSend(MType.String, Encoding.UTF8.GetBytes(msg), compress ? MCompress.Compress : MCompress.Row, AddToFlush);
                });

            Call_Queue_Process();
        }
        public void Send(byte[] bytes, bool compress, bool AddToFlush = false)
        {
            lock (actionBuffer)
                actionBuffer.Enqueue(() =>
                {
                    InternalSend(MType.Bytes, bytes, compress ? MCompress.Compress : MCompress.Row, AddToFlush);
                });
            Call_Queue_Process();
        }
        public void SetBackgroundMode(bool flag)
        {
            stickyConnection.SetBackgroundMode(flag);
        }
        public void SetHold(bool flag)
        {
            stickyConnection.SetHold(flag);
        }
        private static object lockObj = new object();
        private void InternalSend(MType type, byte[] bytes, MCompress compress, bool AddToFlush = false)
        {
            packetNumber++;

            Packet packet = new Packet()
            {
                type = (byte)type,
                meta1 = (byte)compress,
                packetNumber = packetNumber
            };
            if (compress == MCompress.Row)
            {
                packet.payloadLength = bytes.Length;
                packet.payload = bytes;
            }
            else
            {

                byte[] compressBytes = Util.Compress(bytes);
                packet.payloadLength = compressBytes.Length;
                packet.payload = compressBytes;
            }

            if (AddToFlush)
            {

                byte[] _finalBytes = packet.ToBytes();

                lock (lockObj)
                {
                    FlushBufferBytes.AddRange(BitConverter.GetBytes(_finalBytes.Length));
                    FlushBufferBytes.AddRange(_finalBytes);
                }

                FlushBufferCount++;
            }
            else
            {
                stickyConnection.Send(packet.ToBytes());
            }

        }

        public void Flush()
        {
            if (FlushBufferCount > 0)
            {
                packetNumber++;
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        lock (lockObj)
                        {
                            bw.Write(FlushBufferCount);
                            bw.Write(FlushBufferBytes.ToArray());

                            FlushBufferCount = 0;
                            FlushBufferBytes.Clear();
                            FlushBufferBytes.TrimExcess();
                        }
                    }

                    byte[] _bytes = ms.ToArray();

                    Packet packet = new Packet()
                    {
                        type = (byte)MType.Group,
                        payloadLength = _bytes.Length,
                        payload = _bytes,
                        packetNumber = packetNumber
                    };

                    stickyConnection.Send(packet.ToBytes());
                }

            }
        }


        bool writing;
        private void Call_Queue_Process()
        {
            List<Action> copyBuffer = null;

            lock (actionBuffer)
            {
                if (!writing)
                {
                    if (actionBuffer.Count > 0)
                    {
                        copyBuffer = actionBuffer.ToList();
                        actionBuffer.Clear();
                        actionBuffer.TrimExcess();
                        writing = true;
                    }
                    else
                    {
                        return;
                    }

                }
                else
                {
                    return;
                }
            }


            // write_thread = Util.Run_newThread(
            SingleThreadPool.TaskQueue(
            () =>
             {
                 try
                 {
                     if (copyBuffer != null && copyBuffer.Count > 0)
                     {
                         foreach (Action action in copyBuffer)
                             action();
                     }

                     bool loop;
                     lock (actionBuffer)
                         loop = actionBuffer.Count > 0;

                     writing = false;

                     if (loop)
                         Call_Queue_Process();

                 }
                 catch (ThreadAbortException)
                 {

                 }
             }
              );
        }

        public void Disconnect(bool mainThread = false)
        {
            if (Status != ConnectionStatus.Disconnected)
            {
                FlushBufferBytes.Clear();
                FlushBufferBytes.TrimExcess();
                FlushBufferCount = 0;
                stickyConnection.Disconnect(mainThread);
            }
            //Dispose();
        }
        private void Connection_onDisconnect(DisconnectReason resone)
        {
            Status = ConnectionStatus.Disconnected;
            Dispose();
            Util.Run_mainThread(() =>
            {
                if (OnDisconnect != null)
                    OnDisconnect(resone);
            });
        }
        private void Connection_onConnectedToServer()
        {
            Status = ConnectionStatus.Connected;
            Util.Run_mainThread(() =>
            {
                if (OnConnectedToServer != null)
                    OnConnectedToServer();
            });
        }


        private void Dispose()
        {
            try { if (connectionThread != null) connectionThread.Abort(); } catch { }
        }
        public enum MType
        {
            Bytes = 0,
            String = 1,
            Group = 2,
        }
        public enum MCompress
        {
            Row = 0,
            Compress = 1,
        }

        public enum ConnectionStatus
        {
            Disconnected,
            Connected,
            Connecting,
        }


    }
}