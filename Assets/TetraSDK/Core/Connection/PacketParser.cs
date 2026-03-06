using System;
using System.Collections.Generic;
using System.IO;

namespace Tetra.Connection
{
    public class PacketParser
    {
        public delegate void ON_READY_PACKET(Packet packet);
        public event ON_READY_PACKET onReadyPacket;
        private byte type;
        private byte meta1;
        private byte meta2;
        private int packetNumber;
        private int payloadLength;

        private byte readState;

        private List<byte> bufferBytes = new List<byte>(100000);
        private int bufferBytes_Count;

        public void NextParse(byte[] buffer, int count)
        {
            if (count > 0)
            {
                for (int currentIndex = 0; currentIndex < count; currentIndex++)
                {
                    switch (readState)
                    {
                        case 0://Read Type
                            type = buffer[currentIndex];
                            readState = 1;//Go to Read Meta1
                            break;
                        case 1://Read Meta1
                            meta1 = buffer[currentIndex];
                            readState = 2;//Go to Read Meta2
                            break;
                        case 2://Read Meta2
                            meta2 = buffer[currentIndex];
                            readState = 3;//Go to Read Meta3
                            break;
                        case 3://Read Meta3
                            bufferBytes.Add(buffer[currentIndex]);
                            bufferBytes_Count++;
                            if (bufferBytes_Count == 4)
                            {
                                packetNumber = BitConverter.ToInt32(bufferBytes.ToArray(), 0);

                                bufferBytes.Clear();
                                bufferBytes_Count = 0;
                                readState = 4;//Go to Read Payload
                            }
                            break;
                        case 4://Read PayloadLenght
                            bufferBytes.Add(buffer[currentIndex]);
                            bufferBytes_Count++;
                            if (bufferBytes_Count == 4)
                            {
                                payloadLength = BitConverter.ToInt32(bufferBytes.ToArray(), 0);

                                bufferBytes.Clear();
                                bufferBytes_Count = 0;
                                if (payloadLength == 0)
                                {
                                    readState = 0;//Go to Read Type
                                    onReadyPacket(MakePacket());
                                }
                                else
                                {
                                    readState = 5;//Go to Read Payload
                                }

                            }
                            break;
                        case 5://Read payload
                            
                                int startIndex = currentIndex;

                                for (currentIndex = startIndex; currentIndex < count; currentIndex++)
                                {
                                    bufferBytes.Add(buffer[currentIndex]);
                                    bufferBytes_Count++;
                                    if (payloadLength == bufferBytes_Count)
                                    {
                                        readState = 0;
                                        onReadyPacket(MakePacket());
                                        bufferBytes.Clear();
                                        bufferBytes_Count = 0;

                                        break;
                                    }
                                }

                            
                            break;

                    }
                }

            }
        }
        private Packet MakePacket()
        {
            return new Packet(type, meta1, meta2, packetNumber, payloadLength, bufferBytes.ToArray());
        }
        private Packet MakePacket(byte[] Payload)
        {
            return new Packet(type, meta1, meta2, packetNumber, payloadLength, Payload);
        }
    }


    //public class PacketParser
    //{
    //    public delegate void ON_READY_PACKET(Packet packet);
    //    public event ON_READY_PACKET onReadyPacket;
    //    private byte type;
    //    private byte meta1;
    //    private byte meta2;
    //    private int packetNumber;
    //    private int payloadLength;

    //    private byte readState;

    //    private List<byte> bufferBytes = new List<byte>();
    //    private int bufferBytesLenght;
    //    public void NextParse(byte[] buffer, int count)
    //    {

    //        if (count > 0)
    //        {
    //            for (int i = 0; i < count; i++)
    //            {
    //                byte currentByte = buffer[i];

    //                switch (readState)
    //                {
    //                    case 0://Read Type
    //                        type = currentByte;
    //                        readState = 1;//Go to Read Meta1
    //                        break;
    //                    case 1://Read Meta1
    //                        meta1 = currentByte;
    //                        readState = 2;//Go to Read Meta2
    //                        break;
    //                    case 2://Read Meta2
    //                        meta2 = currentByte;
    //                        readState = 3;//Go to Read Meta3
    //                        break;
    //                    case 3://Read Meta3
    //                        bufferBytes.Add(currentByte);
    //                        bufferBytesLenght++;
    //                        if (bufferBytesLenght == 4)
    //                        {
    //                            packetNumber = BitConverter.ToInt32(bufferBytes.ToArray(), 0);

    //                            bufferBytes.Clear();
    //                            bufferBytes.TrimExcess();
    //                            bufferBytesLenght = 0;
    //                            readState = 4;//Go to Read Payload
    //                        }
    //                        break;
    //                    case 4://Read PayloadLenght
    //                        bufferBytes.Add(currentByte);
    //                        bufferBytesLenght++;
    //                        if (bufferBytesLenght == 4)
    //                        {
    //                            payloadLength = BitConverter.ToInt32(bufferBytes.ToArray(), 0);

    //                            bufferBytes.Clear();
    //                            bufferBytes.TrimExcess();
    //                            bufferBytesLenght = 0;
    //                            if (payloadLength == 0)
    //                            {
    //                                readState = 0;//Go to Read Type
    //                                onReadyPacket(MakePacket());
    //                            }
    //                            else
    //                            {
    //                                readState = 5;//Go to Read Payload
    //                            }

    //                        }
    //                        break;
    //                    case 5:
    //                        {
    //                            bufferBytes.Add(currentByte);
    //                            bufferBytesLenght++;
    //                            if (payloadLength == bufferBytesLenght)
    //                            {
    //                                readState = 0;
    //                                onReadyPacket(MakePacket());
    //                                bufferBytes.Clear();
    //                                bufferBytes.TrimExcess();
    //                                bufferBytesLenght = 0;
    //                            }
    //                        }
    //                        break;
    //                }
    //            }

    //        }
    //    }
    //    private Packet MakePacket()
    //    {
    //        return new Packet(type, meta1, meta2, packetNumber, payloadLength, bufferBytes.ToArray());
    //    }
    //}
}
