using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace Tetra.Core
{
    public class TetraUdpClient
    {
        public delegate void D_OnReceivedPacket(byte[] data);
        public event D_OnReceivedPacket OnReceivedPacket;
        private readonly UdpClient udpClient;
        private Thread rThread;
        public IPEndPoint EndPoint { get; private set; }

        public TetraUdpClient(string serverAddress, int port)
        {

            udpClient = new UdpClient();
            udpClient.DontFragment = false;
            udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            EndPoint = new IPEndPoint(IPAddress.Parse(serverAddress), port);
            udpClient.Connect(serverAddress, port);

        }
        public void Start()
        {
            //rThread = new Thread(new ThreadStart(DoReceived));
            //rThread.IsBackground = true;
            //rThread.Start();
            udpClient.BeginReceive(DoReceivedUdpLoop, udpClient);
        }
        //private void DoReceived()
        //{
        //    try
        //    {
        //        while (true)
        //        {
        //            byte[] data = udpClient.Receive(ref anyIP);
        //            int length = data.Length;
        //            if (length > 0)
        //            {
        //                try
        //                {
        //                    using (MemoryStream ms = new MemoryStream(data))
        //                    {
        //                        using (BinaryReader br = new BinaryReader(ms))
        //                        {
        //                            long pKey = br.ReadInt32();
        //                            if (pKey == 91823945)
        //                            {
        //                                byte packetType = br.ReadByte();
        //                                if (packetType == 1)//Normal
        //                                {
        //                                    byte[] bytes = br.ReadBytes(br.ReadInt32());
        //                                    try
        //                                    {
        //                                        OnReceivedPacket?.Invoke(bytes);
        //                                    }
        //                                    catch(Exception e2)
        //                                    {
        //                                        Debug.LogError(e2);
        //                                    }
        //                                }
        //                            }
        //                        }
        //                    }
        //                }
        //                catch //(Exception e)
        //                {
        //                    //  Debug.Error(e);
        //                }
        //            }

        //        }


        //    }
        //    catch( Exception e)
        //    {
        //        Debug.LogError(e);
        //    }
        //}
        private void DoReceivedUdpLoop(IAsyncResult ar)
        {
            try
            {

                UdpClient udpListener = (UdpClient)ar.AsyncState;
                IPEndPoint listenIpep = default;
                byte[] data = udpListener.EndReceive(ar, ref listenIpep);
                int length = data.Length;
                EndPoint = listenIpep;
                if (length > 0)
                {
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(data))
                        {
                            using (BinaryReader br = new BinaryReader(ms))
                            {
                                long pKey = br.ReadInt32();
                                if (pKey == 91823945)
                                {
                                    byte packetType = br.ReadByte();
                                    if (packetType == 1)//Normal
                                    {
                                        byte[] bytes = br.ReadBytes(br.ReadInt32());
                                        OnReceivedPacket?.Invoke(bytes);
                                    }
                                }
                            }
                        }
                    }
                    catch //(Exception e)
                    {
                        //  Debug.Error(e);
                    }
                }

                udpListener.BeginReceive(DoReceivedUdpLoop, udpListener);
            }
            catch
            {

            }
        }
        public void Send(byte[] data)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write(91823945);//System key
                        bw.Write((byte)1);//NormalPacket
                        bw.Write(data.Length);
                        bw.Write(data);
                        byte[] bytes = ms.ToArray();
                        //udpClient.BeginSend(bytes, bytes.Length, DoSend, udpClient);
                        udpClient.Send(bytes, bytes.Length);
                    }
                }
            }
            catch (SocketException)
            {

            }
            catch (Exception e)
            {
                Debug.LogError(e);
            }
        }
        private void DoSend(IAsyncResult ar)
        {
            UdpClient udpClient = (UdpClient)ar.AsyncState;
            udpClient.EndSend(ar);
        }
    }
}