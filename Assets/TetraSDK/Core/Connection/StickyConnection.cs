using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Tetra.Connection;
using UnityEngine;

namespace Tetra.Core
{
    [System.Serializable()]
    public class StickyConnection
    {
        #region Delegates
        public delegate void VOID();
        public delegate void DISCONNECT(DisconnectReason resone);
        public delegate void ON_RECEIVED_PACKET(byte[] bytes);
        #endregion
        #region Events
        public event VOID OnConnectedToServer;
        public event DISCONNECT OnDisconnect;
        public event ON_RECEIVED_PACKET OnReceivedPacket;
        public event ON_RECEIVED_PACKET OnReceivedUDPPacket;
        #endregion

        public int DisconnectTime = 15;

        public string Id { get; private set; }
        public bool IsLowConnection { get { return resumeing || CurrentConnection.IsLowConnection; } }

        public ConnectionStatus Status { get; private set; }

        public bool resumeing;

        private List<KeyValuePair<int, byte[]>> outputBuffer = new List<KeyValuePair<int, byte[]>>();

        private int _dublicateDetection = -1;

        private Connection CurrentConnection = new Connection();

        private int packetNumber;
        private string hostname;
        private int port;


        private string ListenerId;
        Thread resumeThread;

        bool backgroundMode;
        bool hold;
        public void SetBackgroundMode(bool flag)
        {
            backgroundMode = flag;
            using (MemoryStream ms2 = new MemoryStream())
            {
                using (BinaryWriter bw2 = new BinaryWriter(ms2))
                {
                    bw2.Write("BackgroundMode");
                    bw2.Write(flag);
                    SendCtr(ms2.ToArray());
                }
            }
        }
        public void SetHold(bool flag)
        {
            hold = flag;

            using (MemoryStream ms2 = new MemoryStream())
            {
                using (BinaryWriter bw2 = new BinaryWriter(ms2))
                {
                    bw2.Write("HoldMode");
                    bw2.Write(flag);
                    SendCtr(ms2.ToArray());
                }
            }
        }
        public StickyConnection()
        {
            Status = ConnectionStatus.Disconnected;
        }
        public void Connect(string Hostname, int Port, string ServiceName = null)
        {
            if (Status == ConnectionStatus.Disconnected)
            {
                this.hostname = Hostname;
                this.port = Port;
                this.serviceName = ServiceName;
                Status = ConnectionStatus.Connecting;
                resumeing = false;
                InternalConnection internalConnection = new InternalConnection() { StickyConnection = this };

                internalConnection.Connect(Hostname, Port,
                    () =>
                    {
                        lock (outputBuffer)
                        {
                            Connection newConnection = internalConnection.connection;
                            ListenerId = newConnection.ListenerId;
                            newConnection.DisconnectTime = 13;
                            newConnection.SetConfig(bufferSize, NoDelay);
                            #region BEGIN Connection

                            CurrentConnection = newConnection;

                            newConnection.OnReceivedPacket += Connection_onReceivedPacket;
                            newConnection.OnDisconnect += Try_Resume_Connection;

                            newConnection.OnReceivedUDPPacket += Connection_OnReceivedUDPPacket;
                            #region Send begin
                            using (MemoryStream ms2 = new MemoryStream())
                            {
                                using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                {
                                    bw2.Write((byte)20);//BEGIN
                                    newConnection.Send(ms2.ToArray());
                                }
                            }
                            #endregion

                            #endregion
                        }
                    },
                    (DisconnectReason reason) =>
                    {
                        Disconnect(reason);
                    },
                    ServiceName, "NONE", 13);

                CurrentConnection = internalConnection.connection;
            }
        }

        private void Connection_OnReceivedUDPPacket(byte[] bytes)
        {
            if (OnReceivedUDPPacket != null)
                OnReceivedUDPPacket(bytes);
        }

        private Stopwatch resumeTimeout = new Stopwatch();

        private string serviceName;
        public void Resume()
        {
            if (!resumeing)
            {
                resumeThread = Util.Run_newThread(() =>
                 {
                     Try_Resume_Connection(DisconnectReason.None);
                 }
                );
            }
            else
                Util.Log("ERROR IN RESUMEING");
        }

        private int bufferSize = 1024 * 10;
        private bool NoDelay = true;
        public void SetConfig(int bufferSize, bool NoDelay)
        {
            this.bufferSize = bufferSize;
            this.NoDelay = NoDelay;
            if (CurrentConnection != null)
                CurrentConnection.SetConfig(bufferSize, NoDelay);
        }

        private void Try_Resume_Connection(DisconnectReason r)
        {
            lock (outputBuffer)
            {
                CurrentConnection.OnReceivedPacket -= Connection_onReceivedPacket;
                CurrentConnection.OnDisconnect -= Try_Resume_Connection;

                CurrentConnection.OnReceivedUDPPacket -= Connection_OnReceivedUDPPacket;
            }

            if (backgroundMode && !hold)
            {
                Disconnect(r);
            }
            else
            if (r == DisconnectReason.LowNetwork || r == DisconnectReason.NotFoundHost || r == DisconnectReason.ServerDown || r == DisconnectReason.None)
            {

                if (!resumeing)
                {
                    resumeing = true;
                    resumeTimeout.Reset();
                    resumeTimeout.Start();
                }

                CurrentConnection = new Connection();

                InternalConnection internalConnection = new InternalConnection() { StickyConnection = this };
                internalConnection.Connect(hostname, port,
                    () =>
                    {
                        lock (outputBuffer)
                        {
                            Connection newConnection = internalConnection.connection;
                            newConnection.SetConfig(bufferSize, NoDelay);
                            newConnection.DisconnectTime = 13;
                            CurrentConnection = newConnection;

                            newConnection.OnReceivedPacket += Connection_onReceivedPacket;
                            newConnection.OnDisconnect += Try_Resume_Connection;

                            newConnection.OnReceivedUDPPacket += Connection_OnReceivedUDPPacket;

                            #region Send Resume
                            using (MemoryStream ms2 = new MemoryStream())
                            {
                                using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                {
                                    bw2.Write((byte)21);//Resume
                                    bw2.Write(Id);//Id

                                    newConnection.Send(ms2.ToArray());
                                }
                            }
                            #endregion


                            resumeTimeout.Reset();
                            resumeTimeout.Start();
                        }


                    },
                    (DisconnectReason reason) =>
                    {

                        if (reason == DisconnectReason.RemoteDisconnect)
                        {
                            Disconnect(reason);
                        }
                        else if (resumeTimeout.Elapsed.TotalSeconds > DisconnectTime)
                        {
                            Disconnect(DisconnectReason.LowNetwork);
                        }
                        else
                        {
                            resumeThread = Util.Run_newThread(() =>
                            {
                                Thread.Sleep(2000);
                                Try_Resume_Connection(reason);
                            }
                            );
                        }
                    }, serviceName, ListenerId, 13 /*Disconnect time out*/);
            }
            else
            {
                Disconnect(r);
            }
        }
        public void Disconnect(bool mainThread = false)
        {
            if (Status != ConnectionStatus.Disconnected)
            {
                Disconnect(DisconnectReason.FromClient, mainThread);
            }
        }
        private void Disconnect(DisconnectReason Resone, bool mainThread = false)
        {
            if (Status != ConnectionStatus.Disconnected)
            {
                resumeing = false;
                Status = ConnectionStatus.Disconnected;


                if (Resone == DisconnectReason.FromClient)
                {
                    if (CurrentConnection != null)
                        CurrentConnection.Disconnect(mainThread);
                }

                try { if (resumeThread != null) resumeThread.Abort(); } catch { }

                if (OnDisconnect != null)
                    OnDisconnect(Resone);
            }

        }

        private void Connection_onReceivedPacket(byte[] bytes)
        {
            lock (outputBuffer)
            {
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    using (BinaryReader packetReader = new BinaryReader(ms))
                    {
                        byte type = packetReader.ReadByte();

                        switch (type)
                        {
                            case 20: //BEGIN COONECTION

                                Status = ConnectionStatus.Connected;

                                Id = packetReader.ReadString();

                                if (OnConnectedToServer != null)
                                    OnConnectedToServer();

                                break;
                            case 22: //RESUMED CONNECTION
                                resumeing = false;
                                resumeTimeout.Reset();
                                resumeTimeout.Stop();

                                #region Send Resumed
                                using (MemoryStream ms2 = new MemoryStream())
                                {
                                    using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                    {
                                        bw2.Write((byte)22);//RESUMED

                                        CurrentConnection.Send(ms2.ToArray());
                                    }
                                }
                                #endregion

                                //Send buffer

                                foreach (KeyValuePair<int, byte[]> a in outputBuffer)
                                    CurrentConnection.Send(a.Value);

                                // Util.Log("RESUMED  sent :" + outputBuffer.Count + " packets");

                                break;
                            case 5: //Deliver packet
                                {
                                    int deliverPacketNumber = packetReader.ReadInt32();

                                    outputBuffer.RemoveAll(i => i.Key <= deliverPacketNumber);
                                    outputBuffer.TrimExcess();
                                }
                                break;
                            case 7: //Received packet
                                {
                                    int packetNumber = packetReader.ReadInt32();

                                    #region Send deliver
                                    using (MemoryStream ms2 = new MemoryStream())
                                    {
                                        using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                        {
                                            bw2.Write((byte)5);//Deliver
                                            bw2.Write(packetNumber);

                                            CurrentConnection.Send(ms2.ToArray());
                                        }
                                    }
                                    #endregion

                                    if (_dublicateDetection == -1 || (_dublicateDetection + 1 == packetNumber))
                                    {
                                        _dublicateDetection = packetNumber;

                                        if (OnReceivedPacket != null)
                                        {
                                            byte[] payload = packetReader.ReadBytes(packetReader.ReadInt32());

                                            OnReceivedPacket(payload);
                                        }
                                    }
                                    else
                                    {
                                        //Util.Log("Dublicate");
                                    }
                                }
                                break;
                            case 9: //Send no Guaranty
                                {
                                    byte[] payload = packetReader.ReadBytes(packetReader.ReadInt32());
                                    if (OnReceivedPacket != null)
                                        OnReceivedPacket(payload);
                                }
                                break;

                            case 17: //Received bulk packet
                                {
                                    int packetNumber = packetReader.ReadInt32();
                                    bool isCtr = packetReader.ReadBoolean();
                                    #region Send deliver
                                    using (MemoryStream ms2 = new MemoryStream())
                                    {
                                        using (BinaryWriter bw2 = new BinaryWriter(ms2))
                                        {
                                            bw2.Write((byte)5);//Deliver
                                            bw2.Write(packetNumber);

                                            CurrentConnection.Send(ms2.ToArray());
                                        }
                                    }
                                    #endregion

                                    if (_dublicateDetection == -1 || (_dublicateDetection + 1 == packetNumber))
                                    {
                                        _dublicateDetection = packetNumber;

                                        if (OnReceivedPacket != null)
                                        {
                                            int packets = packetReader.ReadInt32();
                                            for (int i = 0; i < packets; i++)
                                            {
                                                byte[] payload = packetReader.ReadBytes(packetReader.ReadInt32());

                                                OnReceivedPacket(payload);
                                            }
                                        }
                                    }
                                    else
                                    {
                                        Util.Log("Dublicate");
                                    }
                                }
                                break;
                        }
                    }
                }
            }

        }
        public void Send(byte[] Bytes)
        {
            Send(Bytes, false);
        }
        public void BulkSend(List<byte[]> packets)
        {
            BulkSend(packets, false);
        }
        public void UDPSend(byte[] Bytes)
        {
            if (CurrentConnection != null)
                CurrentConnection.UDPSend(Bytes);
        }

        public void SendNoGuaranty(byte[] Bytes)
        {
            lock (outputBuffer)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((byte)9);//Send no Guaranty

                        bw.Write(Bytes.Length);//PayloadLength
                        bw.Write(Bytes);//Payload

                        byte[] _wBytes = ms.ToArray();

                        if (!resumeing)
                            CurrentConnection.Send(_wBytes);
                    }
                }
            }
        }

        private void SendCtr(byte[] Bytes)
        {
            Send(Bytes, true);
        }
        private void Send(byte[] Bytes, bool ctrPacket)
        {
            lock (outputBuffer)
            {
                packetNumber++;

                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((byte)7);//Message
                        bw.Write(packetNumber);//PacketNumber


                        bw.Write(Bytes.Length);//PayloadLength
                        bw.Write(Bytes);//Payload
                        bw.Write(ctrPacket);//ctrPacket

                        byte[] _wBytes = ms.ToArray();
                        outputBuffer.Add(new KeyValuePair<int, byte[]>(packetNumber, _wBytes));

                        if (!resumeing)
                            CurrentConnection.Send(_wBytes);
                    }
                }

            }
        }

        private void BulkSend(List<byte[]> Packets, bool ctrPacket)
        {
            lock (outputBuffer)
            {
                packetNumber++;

                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write((byte)17);//Bulk Message
                        bw.Write(packetNumber);//PacketNumber
                        bw.Write(ctrPacket);//ctrPacket
                        bw.Write(Packets.Count);//Packets count
                        foreach (var p in Packets)
                        {
                            bw.Write(p.Length);//PayloadLength
                            bw.Write(p);//Payload
                        }


                        byte[] _wBytes = ms.ToArray();
                        outputBuffer.Add(new KeyValuePair<int, byte[]>(packetNumber, _wBytes));

                        if (!resumeing)
                            CurrentConnection.Send(_wBytes);
                    }
                }

            }
        }

        //private void Bult

        public class InternalConnection
        {
            public Connection connection;
            public StickyConnection StickyConnection;
            Action onConnect;
            Action<DisconnectReason> onDisconnect;

            public void Connect(string hostname, int port, Action onConnect, Action<DisconnectReason> onDisconnect, string serviceName, string ListenerId, int DisconnectTimeout)
            {
                this.onConnect = onConnect;
                this.onDisconnect = onDisconnect;

                connection = new Connection()
                {
                    DisconnectTime = DisconnectTimeout
                };
                connection.OnConnected += Connection_onConnected;
                connection.OnDisconnect += Connection_onDisconnect;

                connection.Connect(hostname, port, serviceName, ListenerId);
            }
            private void Connection_onDisconnect(DisconnectReason resone)
            {
                if (onDisconnect != null)
                    onDisconnect(resone);
                onConnect = null;
                onDisconnect = null;
            }

            private void Connection_onConnected()
            {
                if (onConnect != null)
                    onConnect();

                onConnect = null;
                onDisconnect = null;
            }
        }

        public enum ConnectionStatus
        {
            Disconnected,
            Connected,
            Connecting,
        }
    }
}
