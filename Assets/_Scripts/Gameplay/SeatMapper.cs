namespace CardGame.Network
{
    public static class SeatMapper
    {
        public static int MyServerIndex { get; set; } = 0;

        public static int ServerToLocal(int serverIndex)
        {
            return (serverIndex - MyServerIndex + 4) % 4;
        }

        public static int LocalToServer(int localIndex)
        {
            return (localIndex + MyServerIndex) % 4;
        }
    }
}