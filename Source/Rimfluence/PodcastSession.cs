using Verse;

namespace Rimfluence
{
    public enum PodcastState
    {
        Gathering,  // host and guest walking to their seats
        Recording,  // both in place; progress ticks up
        Completed,  // paid out (exactly once)
        Cancelled,
    }

    /// One podcast episode from scheduling to payout. Saved inside
    /// GameComponent_Rimfluence, so a save mid-recording resumes from the same
    /// progress and the Completed state guarantees a single payout.
    public class PodcastSession : IExposable
    {
        public int id;
        public Pawn host;
        public Pawn guest;
        public Thing venue;
        public IntVec3 guestCell = IntVec3.Invalid;
        public PodcastState state = PodcastState.Gathering;

        public int createdTick;
        public int recordingStartedTick = -1;
        public int progressTicks;
        public int finishedTick = -1;

        // Audience snapshot taken when recording begins; payout uses these.
        public double hostFollowersAtStart = -1.0;
        public double guestFollowersAtStart = -1.0;

        // Results, kept for messages and the Rimfluence tab.
        public int silverPaid;
        public double hostGain;
        public double guestGain;
        public string cancelReason;

        public bool IsActive => state == PodcastState.Gathering || state == PodcastState.Recording;

        public bool IsFinished => !IsActive;

        public float Progress => Tuning.PodcastDurationTicks <= 0 ? 1f : (float)progressTicks / Tuning.PodcastDurationTicks;

        public bool Involves(Pawn pawn)
        {
            return pawn != null && (pawn == host || pawn == guest);
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_References.Look(ref host, "host");
            Scribe_References.Look(ref guest, "guest");
            Scribe_References.Look(ref venue, "venue");
            Scribe_Values.Look(ref guestCell, "guestCell", IntVec3.Invalid);
            Scribe_Values.Look(ref state, "state", PodcastState.Gathering);
            Scribe_Values.Look(ref createdTick, "createdTick", 0);
            Scribe_Values.Look(ref recordingStartedTick, "recordingStartedTick", -1);
            Scribe_Values.Look(ref progressTicks, "progressTicks", 0);
            Scribe_Values.Look(ref finishedTick, "finishedTick", -1);
            Scribe_Values.Look(ref hostFollowersAtStart, "hostFollowersAtStart", -1.0);
            Scribe_Values.Look(ref guestFollowersAtStart, "guestFollowersAtStart", -1.0);
            Scribe_Values.Look(ref silverPaid, "silverPaid", 0);
            Scribe_Values.Look(ref hostGain, "hostGain", 0.0);
            Scribe_Values.Look(ref guestGain, "guestGain", 0.0);
            Scribe_Values.Look(ref cancelReason, "cancelReason");
        }
    }
}
