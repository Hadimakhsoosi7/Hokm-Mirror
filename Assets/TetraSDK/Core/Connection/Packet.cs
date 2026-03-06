using System.IO;
namespace Tetra.Connection
{
    public struct Packet
    {
        public byte type;
        public byte meta1;
        public byte meta2;
        public int packetNumber;
        public int payloadLength;
        public byte[] payload;

        public Packet(byte[] bytes)
        {
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                using (BinaryReader br = new BinaryReader(ms))
                {
                    type = br.ReadByte();
                    meta1 = br.ReadByte();
                    meta2 = br.ReadByte();
                    packetNumber = br.ReadInt32();
                    payloadLength = br.ReadInt32();
                    payload = br.ReadBytes(payloadLength);
                }
            }
        }
        public Packet(byte type, byte meta1, byte meta2, int packetNumber, int payloadLength, byte[] payload)
        {
            this.type = type;
            this.meta1 = meta1;
            this.meta2 = meta2;
            this.packetNumber = packetNumber;
            this.payloadLength = payloadLength;
            this.payload = payload;
        }
        public byte[] ToBytes()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter br = new BinaryWriter(ms))
                {
                    br.Write(type);
                    br.Write(meta1);
                    br.Write(meta2);
                    br.Write(packetNumber);
                    br.Write(payloadLength);
                    br.Write(payload);
                }
                return ms.ToArray();
            }
        }
    }
}
