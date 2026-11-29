using RimWorld;
using Verse;

namespace Rimfluence
{
    public class CompProperties_Influencer : CompProperties
    {
        public CompProperties_Influencer()
        {
            compClass = typeof(CompInfluencer);
        }
    }

    /// What a pawn does during one hour of their Rimfluence schedule.
    public enum ScheduleActivity
    {
        Off,
        Stream,
        Edit,
    }

    /// Personal influencer data, stored on the pawn itself so it is saved with
    /// the pawn and follows them into caravans, transporters and other maps.
    /// Kept completely separate from the house popularity score.
    public class CompInfluencer : ThingComp
    {
        /// Stored as a double so fractional gains are never rounded away; the UI floors it.
        public double followers;
        public int silverEarned;
        public int streamsCompleted;
        public int podcastsCompleted;
        public int ticketsHandled;
        public int editsCompleted;

        /// Schedule: bit h set = stream (or edit) during local hour h (0-23).
        /// An hour is never in both masks.
        public int streamHourMask = Tuning.DefaultStreamHourMask;
        public int editHourMask = Tuning.DefaultEditHourMask;

        public Pawn Pawn => parent as Pawn;

        public ScheduleActivity ActivityAt(int hour)
        {
            if (hour < 0 || hour >= 24)
            {
                return ScheduleActivity.Off;
            }
            int bit = 1 << hour;
            if ((streamHourMask & bit) != 0)
            {
                return ScheduleActivity.Stream;
            }
            return (editHourMask & bit) != 0 ? ScheduleActivity.Edit : ScheduleActivity.Off;
        }

        public void SetActivity(int hour, ScheduleActivity activity)
        {
            if (hour < 0 || hour >= 24)
            {
                return;
            }
            int bit = 1 << hour;
            streamHourMask &= ~bit;
            editHourMask &= ~bit;
            if (activity == ScheduleActivity.Stream)
            {
                streamHourMask |= bit;
            }
            else if (activity == ScheduleActivity.Edit)
            {
                editHourMask |= bit;
            }
        }

        public bool IsStreamHour(int hour) => ActivityAt(hour) == ScheduleActivity.Stream;

        public bool IsEditHour(int hour) => ActivityAt(hour) == ScheduleActivity.Edit;

        public bool HasSchedule => streamHourMask != 0 || editHourMask != 0;

        public int HoursPerDay(ScheduleActivity activity)
        {
            int count = 0;
            for (int h = 0; h < 24; h++)
            {
                if (ActivityAt(h) == activity)
                {
                    count++;
                }
            }
            return count;
        }

        public int StreamHoursPerDay => HoursPerDay(ScheduleActivity.Stream);

        public int EditHoursPerDay => HoursPerDay(ScheduleActivity.Edit);

        /// This pawn's scheduled activity right now, in the pawn's local time.
        public ScheduleActivity CurrentActivity => !HasSchedule || parent == null ? ScheduleActivity.Off : ActivityAt(GenLocalDate.HourOfDay(parent));

        public void ClearSchedule()
        {
            streamHourMask = 0;
            editHourMask = 0;
        }

        public int MilestoneIndex => Formulas.MilestoneIndexFor(followers);

        /// 1-based milestone number shown to players, 0 when none reached.
        public int MilestoneNumber => MilestoneIndex + 1;

        public int MarketValueBonus => Formulas.MarketValueBonusFor(followers);

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref followers, "rimfluenceFollowers", 0.0);
            Scribe_Values.Look(ref silverEarned, "rimfluenceSilverEarned", 0);
            Scribe_Values.Look(ref streamsCompleted, "rimfluenceStreams", 0);
            Scribe_Values.Look(ref podcastsCompleted, "rimfluencePodcasts", 0);
            Scribe_Values.Look(ref ticketsHandled, "rimfluenceTickets", 0);
            Scribe_Values.Look(ref editsCompleted, "rimfluenceEdits", 0);
            Scribe_Values.Look(ref streamHourMask, "rimfluenceStreamHours", Tuning.DefaultStreamHourMask);
            Scribe_Values.Look(ref editHourMask, "rimfluenceEditHours", Tuning.DefaultEditHourMask);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                editHourMask &= ~streamHourMask;
            }
        }

        public override string CompInspectStringExtra()
        {
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Faction == null || !pawn.Faction.IsPlayer || followers < 1.0)
            {
                return null;
            }
            return "Rimfluence_InspectFollowers".Translate(
                InfluencerUtility.FormatCount(followers),
                MilestoneNumber.ToString(),
                Tuning.Milestones.Length.ToString(),
                InfluencerUtility.FormatCount(MarketValueBonus));
        }
    }
}
