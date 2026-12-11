namespace Boomguy
{
    public struct AudioPlayerStats
    {
        public int Plays;
        public int Culled;
        public int RejectedByRetrigger;
        public int RejectedByLimit;
        public int Stolen;
        public int Virtualized;
        public int Promoted;
        public int PeakVoices;
    }
}
