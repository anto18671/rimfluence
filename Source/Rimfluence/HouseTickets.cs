using System;
using Verse;

namespace Rimfluence
{
    /// One request in the house's ticket inbox. Tickets arrive on their own,
    /// wait until their deadline, and are handled by the house leader at a
    /// house manager desk. Rewards are worked out when the ticket is handled,
    /// from the leader's Social and the house's popularity at that moment.
    public class HouseTicket : IExposable
    {
        public int id;
        public TicketKind kind;
        public int createdTick;
        public int expiresTick;
        /// Collab tickets only: the influencer the collab is for.
        public Pawn subject;
        /// Pinned by the player: handled before every unpinned ticket.
        public bool pinned;

        public TicketSpec Spec => Formulas.SpecFor(kind);

        public int TicksLeft => Math.Max(0, expiresTick - Find.TickManager.TicksGame);

        public string Label
        {
            get
            {
                switch (kind)
                {
                    case TicketKind.FanMail:
                        return "Rimfluence_TicketFanMail".Translate();
                    case TicketKind.Interview:
                        return "Rimfluence_TicketInterview".Translate();
                    case TicketKind.Sponsorship:
                        return "Rimfluence_TicketSponsorship".Translate();
                    case TicketKind.Collab:
                        return "Rimfluence_TicketCollab".Translate(subject?.LabelShort ?? "?");
                    default:
                        return "Rimfluence_TicketCrisis".Translate();
                }
            }
        }

        public string Description
        {
            get
            {
                switch (kind)
                {
                    case TicketKind.FanMail:
                        return "Rimfluence_TicketFanMailDesc".Translate();
                    case TicketKind.Interview:
                        return "Rimfluence_TicketInterviewDesc".Translate();
                    case TicketKind.Sponsorship:
                        return "Rimfluence_TicketSponsorshipDesc".Translate();
                    case TicketKind.Collab:
                        return "Rimfluence_TicketCollabDesc".Translate(subject?.LabelShort ?? "?");
                    default:
                        return "Rimfluence_TicketCrisisDesc".Translate(InfluencerUtility.FormatPercent(Tuning.CrisisPenaltyFraction));
                }
            }
        }

        /// Collab tickets lose their point once the influencer is gone.
        public bool SubjectGone => kind == TicketKind.Collab
            && (subject == null || subject.Dead || subject.Discarded || subject.Faction == null || !subject.Faction.IsPlayer);

        /// What handling this ticket would give right now, with this leader
        /// (null leader = Social 0) at this popularity.
        public string RewardText(Pawn leader, double popularity)
        {
            double social = leader == null ? 0.0 : InfluencerUtility.SocialLevelOf(leader);
            string gain = InfluencerUtility.FormatNumber(Formulas.TicketPopularityGain(kind, social), "0");
            switch (kind)
            {
                case TicketKind.Sponsorship:
                    return "Rimfluence_RewardSponsorship".Translate(Formulas.SponsorshipSilver(popularity, social).ToString(), gain);
                case TicketKind.Collab:
                    double followers = subject == null ? 0.0 : InfluencerUtility.CollabGainPreview(subject);
                    return "Rimfluence_RewardCollab".Translate(InfluencerUtility.FormatCount(followers), subject?.LabelShort ?? "?", gain);
                case TicketKind.Crisis:
                    return "Rimfluence_RewardCrisis".Translate(gain, InfluencerUtility.FormatCount(Formulas.CrisisPenalty(popularity)));
                default:
                    return "Rimfluence_RewardPopularity".Translate(gain);
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref kind, "kind", TicketKind.FanMail);
            Scribe_Values.Look(ref createdTick, "createdTick", 0);
            Scribe_Values.Look(ref expiresTick, "expiresTick", 0);
            Scribe_References.Look(ref subject, "subject");
            Scribe_Values.Look(ref pinned, "pinned", false);
        }
    }

    /// A line in the Tickets view's "recent" list.
    public class TicketLogEntry : IExposable
    {
        public int tick;
        public string text;
        public bool good;

        public void ExposeData()
        {
            Scribe_Values.Look(ref tick, "tick", 0);
            Scribe_Values.Look(ref text, "text");
            Scribe_Values.Look(ref good, "good", true);
        }
    }
}
