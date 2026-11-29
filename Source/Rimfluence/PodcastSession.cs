using System.Collections.Generic;
using System.Linq;
using Verse;

namespace Rimfluence
{
    public enum PodcastState
    {
        Gathering,  // participants walking to their seats
        Recording,  // everyone in place; progress ticks up
        Completed,  // paid out (exactly once)
        Cancelled,
    }

    /// One person at the podcast table: the host or a guest, with their seat.
    public class PodcastParticipant : IExposable
    {
        public Pawn pawn;
        public IntVec3 seat = IntVec3.Invalid;
        public bool isHost;
        public double followersAtStart = -1.0;   // snapshot taken when recording begins
        public double gain;                      // followers gained, set on completion

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref seat, "seat", IntVec3.Invalid);
            Scribe_Values.Look(ref isHost, "isHost", false);
            Scribe_Values.Look(ref followersAtStart, "followersAtStart", -1.0);
            Scribe_Values.Look(ref gain, "gain", 0.0);
        }
    }

    /// One podcast episode at a table, from scheduling to payout. Saved inside
    /// GameComponent_Rimfluence while unfinished, so a save mid-recording
    /// resumes from the same progress; the Completed state guarantees a single
    /// payout.
    public class PodcastSession : IExposable
    {
        public int id;
        public Thing table;
        public List<PodcastParticipant> participants = new List<PodcastParticipant>();
        public PodcastState state = PodcastState.Gathering;

        public int createdTick;
        public int recordingStartedTick = -1;
        public int progressTicks;
        public int finishedTick = -1;

        public int silverPaid;
        public string cancelReason;

        public bool IsActive => state == PodcastState.Gathering || state == PodcastState.Recording;

        public bool IsFinished => !IsActive;

        public float Progress => Tuning.PodcastDurationTicks <= 0 ? 1f : (float)progressTicks / Tuning.PodcastDurationTicks;

        public PodcastParticipant HostEntry => participants.FirstOrDefault(p => p.isHost);

        public Pawn Host => HostEntry?.pawn;

        public IEnumerable<PodcastParticipant> Guests => participants.Where(p => !p.isHost);

        public int GuestCount => participants.Count(p => !p.isHost);

        public PodcastParticipant EntryFor(Pawn pawn)
        {
            return pawn == null ? null : participants.FirstOrDefault(p => p.pawn == pawn);
        }

        public bool Involves(Pawn pawn)
        {
            return EntryFor(pawn) != null;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_References.Look(ref table, "table");
            Scribe_Collections.Look(ref participants, "participants", LookMode.Deep);
            Scribe_Values.Look(ref state, "state", PodcastState.Gathering);
            Scribe_Values.Look(ref createdTick, "createdTick", 0);
            Scribe_Values.Look(ref recordingStartedTick, "recordingStartedTick", -1);
            Scribe_Values.Look(ref progressTicks, "progressTicks", 0);
            Scribe_Values.Look(ref finishedTick, "finishedTick", -1);
            Scribe_Values.Look(ref silverPaid, "silverPaid", 0);
            Scribe_Values.Look(ref cancelReason, "cancelReason");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (participants == null)
                {
                    participants = new List<PodcastParticipant>();
                }
                participants.RemoveAll(p => p == null || p.pawn == null);
            }
        }
    }
}
