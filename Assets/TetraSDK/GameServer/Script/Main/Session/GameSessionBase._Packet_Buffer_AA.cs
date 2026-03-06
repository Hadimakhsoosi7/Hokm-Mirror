namespace Tetra
{
    public partial class GameSessionBase
    {
        public class Packet_BufferBase
        {
            public float serverTime;
        }
        public class Packet_BufferBytes : Packet_BufferBase
        {
            public float senderSimulateTime;
            public int playerId;
            public int objectId;
            public byte[] bytes;
        }
        public class _Packet_Buffer_BB : Packet_BufferBase
        {
            public byte[] bytes;
        }
    }


}
