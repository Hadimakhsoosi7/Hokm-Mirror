using NativeWebSocket;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Tetra.Connection;
using UnityEngine;

namespace Tetra.Core
{
    [Serializable()]
    public class Connection
    {
        #region Delegates
        public delegate void VOID();
        public delegate void DISCONNECT(DisconnectReason resone);
        public delegate void ON_RECEIVED_PACKET(byte[] bytes);
        #endregion
        public static long SentBytes { get; private set; }
        public static long ReceivedBytes { get; private set; }

        public int KeepAliveTime = 4;
        public int DisconnectTime = 15;

        #region Events
        public event VOID OnConnected;
        public event DISCONNECT OnDisconnect;
        public event ON_RECEIVED_PACKET OnReceivedPacket;
        public event ON_RECEIVED_PACKET OnReceivedUDPPacket;
        #endregion
        public bool IsLowConnection { get { return LastDataReceived.TotalSeconds > KeepAliveTime * 1.5f; } }

        #region Variables
        public ConnectionStatus Status { get; set; }
        private TcpClient TcpClient { get; set; }
        private NetworkStream NetworkStream { get; set; }
        private TetraUdpClient TetraUdpClient { get; set; }

        [HideInInspector()]
        private int bufferSize = 1024 * 10;
        private bool NoDelay = true;
        private byte[] buffer = new byte[1024 * 10];
        public void SetConfig(int bufferSize, bool NoDelay)
        {
            this.bufferSize = bufferSize;
            this.NoDelay = NoDelay;
            buffer = new byte[bufferSize];
            try
            {
                if (TcpClient != null)
                {
                    TcpClient.NoDelay = NoDelay;
                    TcpClient.ReceiveBufferSize = bufferSize;
                    TcpClient.SendBufferSize = bufferSize;
                }
            }
            catch
            {

            }
        }

        public string ListenerId { get; private set; }
        private PacketParser packetParser = new PacketParser();
        private Queue<byte[]> writeBuffer = new Queue<byte[]>();
        private bool writing;
        #endregion
        public string ServiceName { get; private set; }
        public long UdpId { get; private set; }
        public Connection()
        {
            Status = ConnectionStatus.Disconnected;
        }


        bool isWebSocket;
        // url "tetra://driftclub.ir:9339/mainserver
        WebSocket currentWebsocket;

        public async void Connect(string Hostname, int Port, string ServiceName = null, string ListenerId = "NONE")
        {
            Uri uri = null;

            try
            {
                uri = new Uri(Hostname);
            }
            catch
            {

            }

            if (uri != null && (uri.Scheme == "ws" || uri.Scheme == "wss"))
            {
                isWebSocket = true;
                string address = $"{uri.Scheme}://{uri.Host}:{Port}/tetra-websocket?ServiceName={ServiceName}";

                packetParser = new PacketParser();
                packetParser.onReadyPacket += PacketParser_onReadyPacket;

                currentWebsocket = new WebSocket(address);
                currentWebsocket.OnMessage += (data) => {
                    packetParser.NextParse(data, data.Length); 
                };
                currentWebsocket.OnClose += (x) =>
                {
                    _Disconnect(DisconnectReason.None);
                };
                currentWebsocket.OnOpen += () =>
                {
                    dataStopwatch.Reset();
                    dataStopwatch.Start();

                    if (ServiceName != null)
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            using (BinaryWriter bw = new BinaryWriter(ms))
                            {

                                bw.Write(ServiceName);
                                bw.Write(ListenerId);

                                byte[] bs = ms.ToArray();

                                Packet packet = new Packet()
                                {
                                    type = 50,//Connect to Proxy listener   
                                    payloadLength = bs.Length,
                                    payload = bs
                                };

                                lock (writeBuffer)
                                    writeBuffer.Enqueue(packet.ToBytes());

                                WriteQueueBytes_Process();

                            }
                        }
                    }

                    //Normal mode
                    if (string.IsNullOrEmpty(ServiceName))
                    {
                        Status = ConnectionStatus.Connected;
                        ListenerId = "NONE";

                        if (OnConnected != null)
                            OnConnected();
                    }
                    Loop_send_keepAliveWebscoket();

                };
                Status = ConnectionStatus.Connecting;

                await currentWebsocket.Connect();
            }
            else
            {
                this.ServiceName = ServiceName;
                if (Status == ConnectionStatus.Disconnected)
                {
                    connection_thread = Util.Run_newThread(new Action(() =>
                    {
                        try
                        {
                            Status = ConnectionStatus.Connecting;

                            Ckeck_disconnect_loop();

                            TcpClient client = new TcpClient();
                            dataStopwatch.Start();
                            client.Connect(Hostname, Port);
                            string address = client.Client.RemoteEndPoint.ToString().Split(':')[0];
                            TetraUdpClient = new TetraUdpClient(address, Port);
                            TetraUdpClient.OnReceivedPacket += TetraUdpClient_OnReceivedUDPPacket;
                            TetraUdpClient.Start();
                            client.NoDelay = NoDelay;
                            client.ReceiveBufferSize = bufferSize;
                            client.SendBufferSize = bufferSize;

                            TcpClient = client;
                            packetParser = new PacketParser();
                            NetworkStream = client.GetStream();

                            packetParser.onReadyPacket += PacketParser_onReadyPacket;

                            dataStopwatch.Reset();
                            dataStopwatch.Start();

                            if (ServiceName != null)
                            {
                                using (MemoryStream ms = new MemoryStream())
                                {
                                    using (BinaryWriter bw = new BinaryWriter(ms))
                                    {

                                        bw.Write(ServiceName);
                                        bw.Write(ListenerId);

                                        byte[] bs = ms.ToArray();

                                        Packet packet = new Packet()
                                        {
                                            type = 50,//Connect to Proxy listener   
                                            payloadLength = bs.Length,
                                            payload = bs
                                        };

                                        lock (writeBuffer)
                                            writeBuffer.Enqueue(packet.ToBytes());

                                        WriteQueueBytes_Process();

                                    }
                                }
                            }


                            //Normal mode
                            if (string.IsNullOrEmpty(ServiceName))
                            {
                                Status = ConnectionStatus.Connected;
                                ListenerId = "NONE";

                                if (OnConnected != null)
                                    OnConnected();
                            }

                            Loop_send_keepAlive();
                            Begin_Received();

                            //
                        }
                        catch (SocketException e)
                        {
                            Disconnect(e);
                            return;
                        }
                        catch (Exception)
                        {
                            Disconnect(SocketError.TimedOut);
                        }
                    }
                  ));

                }
            }
        }

        #region WebSocket
        private async void Loop_send_keepAliveWebscoket()
        {

            while (Status == ConnectionStatus.Connected)
            {
                await Task.Delay(KeepAliveTime * 1000);


                Packet packet = new Packet()
                {
                    type = 8,//Keep alive
                    packetNumber = 0,
                    payloadLength = 0,
                    payload = new byte[0]
                };
                lock (writeBuffer)
                    writeBuffer.Enqueue(packet.ToBytes());

                WriteQueueBytes_Process();
            }

        }
        #endregion

        private void TetraUdpClient_OnReceivedUDPPacket(byte[] data)
        {
            using (MemoryStream ms = new MemoryStream(data))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    long conId = br.ReadInt64();
                    if (UdpId == conId)
                    {
                        if (OnReceivedUDPPacket != null)
                            OnReceivedUDPPacket(br.ReadBytes(br.ReadInt32()));
                    }
                }
            }


        }

        private void PacketParser_onReadyPacket(Packet packet)
        {
            dataStopwatch.Reset();
            dataStopwatch.Start();

            switch (packet.type)
            {
                case 2://Message
                    {
                        if (OnReceivedPacket != null)
                            OnReceivedPacket(packet.payload);
                    }
                    break;
                case 7://Disconnect
                    {
                        _Disconnect(DisconnectReason.RemoteDisconnect);
                    }
                    break;
                case 8://KeepAlive
                    {
                    }
                    break;
                case 53://Errors
                    {
                        //switch (packet.meta1)
                        //{
                        //    case 1:
                        _Disconnect(DisconnectReason.NotFoundInstanceListener);
                        //        break;
                        //}
                    }
                    break;
                case 9://ListenerId
                    {
                        //Proxy mode
                        if (Status == ConnectionStatus.Connecting)
                        {
                            using (MemoryStream ms = new MemoryStream(packet.payload))
                            {
                                using (BinaryReader br = new BinaryReader(ms))
                                {
                                    ListenerId = br.ReadString();

                                    Status = ConnectionStatus.Connected;
                                    try
                                    {
                                        if (OnConnected != null)
                                            OnConnected();
                                    }
                                    catch (Exception e)
                                    {
                                        throw e;
                                    }
                                    finally
                                    {
                                        Loop_send_keepAlive();

                                    }
                                }
                            }
                        }
                        break;
                    }
                case 30://UDP ID
                    {
                        using (MemoryStream ms = new MemoryStream(packet.payload))
                        {
                            using (BinaryReader br = new BinaryReader(ms))
                            {
                                UdpId = br.ReadInt64();
                            }
                        }
                    }
                    break;
            }
        }

        private Thread connection_thread;
        private Thread keepAlive_thread;
        private Thread checkDisconnect_thread;
        private Thread read_thread;

        private Stopwatch dataStopwatch = new Stopwatch();

        public TimeSpan LastDataReceived { get { return dataStopwatch.Elapsed; } }
        private void Begin_Received()
        {
            read_thread = Util.Run_newThread(() =>
            {
                try
                {
                    while (Status != ConnectionStatus.Disconnected)
                    {
                        if (!TcpClient.Connected)
                        {
                            _Disconnect(DisconnectReason.None);
                            break;
                        }

                        if (NetworkStream.DataAvailable)
                        {
                            int c = NetworkStream.Read(buffer, 0, bufferSize);
                            if (c > 0)
                            {
                                packetParser.NextParse(buffer, c);
                                ReceivedBytes += c;
                                continue;
                            }
                            else
                            {
                                _Disconnect(DisconnectReason.None);
                                break;
                            }
                        }
                        else
                        {
                            Thread.Sleep(1);
                            //Thread.SpinWait(1);
                        }
                    }
                }
                catch (ThreadAbortException)
                {

                }
                catch (SocketException e)
                {
                    Disconnect(e);
                }
                catch (Exception)
                {
                    _Disconnect(DisconnectReason.None);
                }
            });
        }
        private void Loop_send_keepAlive()
        {
            keepAlive_thread = Util.Run_newThread(new Action(() =>
            {
                while (Status == ConnectionStatus.Connected)
                {
                    Thread.Sleep(KeepAliveTime * 1000);

                    Packet packet = new Packet()
                    {
                        type = 8,//Keep alive
                        packetNumber = 0,
                        payloadLength = 0,
                        payload = new byte[0]
                    };
                    lock (writeBuffer)
                        writeBuffer.Enqueue(packet.ToBytes());

                    WriteQueueBytes_Process();
                }

            }));
        }
        private void Ckeck_disconnect_loop()
        {
            checkDisconnect_thread = Util.Run_newThread(new Action(() =>
            {
                try
                {

                    while (Status != ConnectionStatus.Disconnected)
                    {
                        Thread.Sleep(KeepAliveTime * 1000);

                        if (LastDataReceived.TotalSeconds > DisconnectTime)
                            Disconnect(SocketError.TimedOut);
                    }
                }
                catch (ThreadAbortException)
                {

                }
            }));
        }
        public void Send(byte[] bytes)
        {
            if (Status == ConnectionStatus.Connected)
            {
                lock (writeBuffer)
                {
                    //packetNumber++;
                    Packet packet = new Packet()
                    {
                        type = 2,//Message
                        //packetNumber = packetNumber,
                        payloadLength = bytes.Length,
                        payload = bytes
                    };
                    writeBuffer.Enqueue(packet.ToBytes());
                }

                WriteQueueBytes_Process();
            }
        }
        public void UDPSend(byte[] bytes)
        {
            if (TetraUdpClient != null)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter br = new BinaryWriter(ms))
                    {
                        br.Write(UdpId);
                        br.Write(bytes.Length);
                        br.Write(bytes);
                    }
                    TetraUdpClient.Send(ms.ToArray());
                }
            }
        }
        private async void WriteQueueBytes_Process(bool mainThread = false)
        {
            List<byte[]> copyBuffer;
            lock (writeBuffer)
            {
                if (!writing)
                {
                    if (writeBuffer.Count > 0)
                    {
                        writing = true;
                        copyBuffer = writeBuffer.ToList();
                        writeBuffer.Clear();
                        copyBuffer.TrimExcess();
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
            if (mainThread)
            {
                #region Write to network
                try
                {
                    if (copyBuffer != null && copyBuffer.Count > 0)
                    {
                        foreach (byte[] bs in copyBuffer)
                        {
                            int length = bs.Length;
                            if (isWebSocket)
                            {
                                await currentWebsocket.Send(bs);
                            }
                            else
                            {
                                NetworkStream.Write(bs, 0, bs.Length);
                                if (mainThread)
                                    NetworkStream.Flush();
                            }
                            SentBytes += length;
                        }
                    }

                    bool loop;
                    lock (writeBuffer)
                        loop = writeBuffer.Count > 0;


                    writing = false;

                    if (loop)
                        WriteQueueBytes_Process(mainThread);
                }
                catch (ThreadAbortException)
                {
                }
                catch
                {
                    Disconnect(SocketError.SocketError);
                }
                #endregion
            }
            else
            {
                //write_thread = Util.Run_newThread(() =>
                ThreadPool.QueueUserWorkItem(async (x) =>
                {
                    #region Write to network
                    try
                    {
                        if (copyBuffer != null && copyBuffer.Count > 0)
                        {
                            foreach (byte[] bs in copyBuffer)
                            {
                                int length = bs.Length;
                                if (isWebSocket)
                                {
                                    await currentWebsocket.Send(bs);
                                }
                                else
                                {
                                    NetworkStream.Write(bs, 0, bs.Length);
                                }
                                SentBytes += length;
                            }
                        }

                        bool loop;
                        lock (writeBuffer)
                            loop = writeBuffer.Count > 0;


                        writing = false;

                        if (loop)
                            WriteQueueBytes_Process();
                    }
                    catch (ThreadAbortException)
                    {
                    }
                    catch
                    {
                        Disconnect(SocketError.SocketError);
                    }
                    #endregion
                });
            }
        }

        private void Disconnect(SocketException socketException)
        {
            Disconnect(socketException.SocketErrorCode);
        }
        private void Disconnect(SocketError error)
        {
            if (Status != ConnectionStatus.Disconnected)
            {
                _Disconnect();

                try
                {
                    switch (error)
                    {
                        case SocketError.TimedOut:
                            OnDisconnect(DisconnectReason.LowNetwork);
                            break;
                        case SocketError.HostNotFound:
                        case SocketError.HostUnreachable:
                        case SocketError.HostDown:
                            if (OnDisconnect != null)
                                OnDisconnect(DisconnectReason.NotFoundHost);
                            break;
                        case SocketError.ConnectionRefused:
                            if (OnDisconnect != null)
                                OnDisconnect(DisconnectReason.ServerDown);
                            break;
                        default:
                            if (OnDisconnect != null)
                                OnDisconnect(DisconnectReason.None);
                            break;
                    }

                }
                catch (Exception e)
                {
                    throw e;
                }
                finally
                {
                    Dispose();
                }
            }
        }
        private void _Disconnect()
        {
            Status = ConnectionStatus.Disconnected;
            writing = false;

            lock (writeBuffer)
            {
                writeBuffer.Clear();
                writeBuffer.TrimExcess();
            }
        }
        private void Dispose()
        {
            try { if (connection_thread != null) connection_thread.Abort(); } catch { }
            try { if (keepAlive_thread != null) keepAlive_thread.Abort(); } catch { }
            try { if (read_thread != null) read_thread.Abort(); } catch { }

            try { if (checkDisconnect_thread != null) checkDisconnect_thread.Abort(); } catch { }
        }
        private void _Disconnect(DisconnectReason resone)
        {
            try
            {
                if (Status != ConnectionStatus.Disconnected)
                {
                    _Disconnect();
                    if (OnDisconnect != null)
                        OnDisconnect(resone);
                }

            }
            catch (Exception e)
            {
                throw e;
            }
            finally
            {
                Dispose();
            }
        }
        public void Disconnect(bool mainThread = false)
        {
            if (Status != ConnectionStatus.Disconnected)
            {
                Packet packet = new Packet()
                {
                    type = 7,//Disconnect
                    packetNumber = 0,
                    payloadLength = 0,
                    payload = new byte[0]
                };
                lock (writeBuffer)
                    writeBuffer.Enqueue(packet.ToBytes());

                WriteQueueBytes_Process(mainThread == true);

                if (!mainThread)
                {
                    _Disconnect();

                    if (OnDisconnect != null)
                        OnDisconnect(DisconnectReason.FromClient);

                }
            }


        }

    }

    public enum DisconnectReason
    {
        RemoteDisconnect,
        FromClient,
        ServerDown,
        NotFoundHost,
        None,
        Error,
        LowNetwork,
        ServiceClosed,
        ServerError,
        NotFoundProxyServer,
        NotFoundInstanceListener,
        TimeOut,
    }
    public enum ConnectionStatus
    {
        Disconnected,
        Connected,
        Connecting,
    }
}