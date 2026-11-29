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
        public int promotionsCompleted;
        public int editsCompleted;

        /// Stream schedule: bit h set = stream during local hour h (0-23).
        public int streamHourMask = Tuning.DefaultStreamHourMask;

        public Pawn Pawn => parent as Pawn;

        public bool IsStreamHour(int hour)
        {
            return hour >= 0 && hour < 24 && (streamHourMask & (1 << hour)) != 0;
        }

        public void SetStreamHour(int hour, bool on)
        {
            if (hour < 0 || hour >= 24)
            {
                return;
            }
            if (on)
            {
                streamHourMask |= 1 << hour;
            }
            else
            {
                streamHourMask &= ~(1 << hour);
            }
        }

        public int StreamHoursPerDay
        {
            get
            {
                int count = 0;
                for (int h = 0; h < 24; h++)
                {
                    if (IsStreamHour(h))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// True during one of this pawn's stream hours, in the pawn's local time.
        public bool IsStreamTimeNow => streamHourMask != 0 && parent != null && IsStreamHour(GenLocalDate.HourOfDay(parent));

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
            Scribe_Values.Look(ref promotionsCompleted, "rimfluencePromotions", 0);
            Scribe_Values.Look(ref editsCompleted, "rimfluenceEdits", 0);
            Scribe_Values.Look(ref streamHourMask, "rimfluenceStreamHours", Tuning.DefaultStreamHourMask);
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
