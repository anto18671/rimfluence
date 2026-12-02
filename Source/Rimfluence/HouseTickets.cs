using System;
using System.Collections.Generic;
using System.Linq;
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
        /// Collab and troll tickets only: the influencer the ticket is about.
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
                        return "Rimfluence_TicketCollab".Translate(SubjectName);
                    case TicketKind.Crisis:
                        return "Rimfluence_TicketCrisis".Translate();
                    case TicketKind.Shoutout:
                        return "Rimfluence_TicketShoutout".Translate();
                    case TicketKind.Merch:
                        return "Rimfluence_TicketMerch".Translate();
                    case TicketKind.Troll:
                        return "Rimfluence_TicketTroll".Translate(SubjectName);
                    case TicketKind.Award:
                        return "Rimfluence_TicketAward".Translate();
                    case TicketKind.MediaTraining:
                        return "Rimfluence_TicketMediaTraining".Translate();
                    default:
                        return kind.ToString();
                }
            }
        }

        private string SubjectName => subject?.LabelShort ?? "?";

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
                        return "Rimfluence_TicketCollabDesc".Translate(SubjectName);
                    case TicketKind.Crisis:
                        return "Rimfluence_TicketCrisisDesc".Translate(InfluencerUtility.FormatPercent(Tuning.CrisisPenaltyFraction));
                    case TicketKind.Shoutout:
                        return "Rimfluence_TicketShoutoutDesc".Translate(InfluencerUtility.FormatPercent(Tuning.ShoutoutStreamShare));
                    case TicketKind.Merch:
                        return "Rimfluence_TicketMerchDesc".Translate();
                    case TicketKind.Troll:
                        return "Rimfluence_TicketTrollDesc".Translate(SubjectName, InfluencerUtility.FormatPercent(Tuning.TrollPenaltyFraction));
                    case TicketKind.Award:
                        return "Rimfluence_TicketAwardDesc".Translate();
                    case TicketKind.MediaTraining:
                        return "Rimfluence_TicketMediaTrainingDesc".Translate(InfluencerUtility.FormatCount(Tuning.MediaTrainingSocialXp));
                    default:
                        return kind.ToString();
                }
            }
        }

        public bool IsThreat => Formulas.TicketIsThreat(kind);

        /// Collab and troll tickets lose their point once the influencer is gone.
        public bool SubjectGone => Formulas.TicketNeedsSubject(kind)
            && (subject == null || subject.Dead || subject.Discarded || subject.Faction == null || !subject.Faction.IsPlayer);

        /// Followers the troll target loses if this ticket is ignored right now.
        public double TrollPenaltyNow => subject == null ? 0.0 : Formulas.TrollPenalty(subject.Influencer()?.followers ?? 0.0);

        /// What handling this ticket would give right now, with this leader
        /// (null leader = Social 0) at this popularity.
        public string RewardText(Pawn leader, double popularity)
        {
            double social = leader == null ? 0.0 : InfluencerUtility.SocialLevelOf(leader);
            string gain = InfluencerUtility.FormatNumber(Formulas.TicketPopularityGain(kind, social), "0");
            switch (kind)
            {
                case TicketKind.Sponsorship:
                    return "Rimfluence_RewardSilver".Translate(Formulas.SponsorshipSilver(popularity, social).ToString(), gain);
                case TicketKind.Collab:
                    double followers = subject == null ? 0.0 : InfluencerUtility.CollabGainPreview(subject);
                    return "Rimfluence_RewardCollab".Translate(InfluencerUtility.FormatCount(followers), SubjectName, gain);
                case TicketKind.Crisis:
                    return "Rimfluence_RewardCrisis".Translate(gain, InfluencerUtility.FormatCount(Formulas.CrisisPenalty(popularity)));
                case TicketKind.Shoutout:
                {
                    List<Pawn> colonists = InfluencerUtility.AllColonists();
                    double total = colonists.Sum(p => InfluencerUtility.ShoutoutGainPreview(p));
                    return "Rimfluence_RewardShoutout".Translate(InfluencerUtility.FormatCount(total), colonists.Count.ToString(), gain);
                }
                case TicketKind.Merch:
                    return "Rimfluence_RewardSilver".Translate(Formulas.MerchSilver(InfluencerUtility.CombinedFollowers(), social).ToString(), gain);
                case TicketKind.Troll:
                    return "Rimfluence_RewardTroll".Translate(gain, SubjectName, InfluencerUtility.FormatCount(TrollPenaltyNow));
                case TicketKind.MediaTraining:
                    return "Rimfluence_RewardMediaTraining".Translate(InfluencerUtility.FormatCount(Tuning.MediaTrainingSocialXp), leader?.LabelShort ?? "?", gain);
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
