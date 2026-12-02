// Pure balance formulas. No RimWorld types: callers pass in plain numbers
// (Beauty stat, Social level, follower counts). See Tuning.cs for the values.

using System;

namespace Rimfluence
{
    public static class Formulas
    {
        // ---- Pawn scale: the one rule applied to every follower source -------

        /// 1.12 ^ min(beauty, 16). Strictly increasing up to and including 16,
        /// flat above it, and always positive (ugly pawns gain less, never zero).
        public static double BeautyFactor(double beauty)
        {
            return Math.Pow(Tuning.BeautyFactorPerPoint, Math.Min(beauty, Tuning.BeautyCap));
        }

        /// 0.4 + 0.08 * social. Linear with no upper cap, so Social 25 from a
        /// mod (or from aptitudes) keeps scaling past 20.
        public static double SocialFactor(double socialLevel)
        {
            return Tuning.SocialFactorAtZero + Tuning.SocialFactorPerLevel * Math.Max(0.0, socialLevel);
        }

        public static double PawnScale(double beauty, double socialLevel)
        {
            return BeautyFactor(beauty) * SocialFactor(socialLevel);
        }

        // ---- Followers -------------------------------------------------------

        /// Audience-driven base gain before the pawn scale: 20 + 1.5 * sqrt(F).
        public static double StreamBaseGain(double followers)
        {
            return Tuning.StreamFlatFollowers + Tuning.StreamFollowersPerSqrtFollower * Math.Sqrt(Math.Max(0.0, followers));
        }

        public static double StreamFollowerGain(double beauty, double socialLevel, double followersAtStart)
        {
            return Tuning.FollowerGainMultiplier * PawnScale(beauty, socialLevel) * StreamBaseGain(followersAtStart);
        }

        /// Podcast gain for ONE participant, computed from that participant's own
        /// Beauty, Social and audience, plus exposure to the other participants'
        /// combined audience (square root, so big panels add less per guest).
        /// Always larger than the same pawn's stream gain because the multiplier
        /// is above 1 and the cross-audience term is never negative.
        public static double PodcastFollowerGain(double beauty, double socialLevel, double ownFollowers, double othersFollowersTotal)
        {
            double source = Tuning.PodcastFollowerMultiplier * StreamBaseGain(ownFollowers)
                          + Tuning.PodcastCrossAudienceFactor * Math.Sqrt(Math.Max(0.0, othersFollowersTotal));
            return Tuning.FollowerGainMultiplier * PawnScale(beauty, socialLevel) * source;
        }

        // ---- Silver ----------------------------------------------------------

        public static double StreamSilverExact(double followersAtStart)
        {
            return Tuning.StreamBaseSilver + Tuning.StreamSilverPerSqrtFollower * Math.Sqrt(Math.Max(0.0, followersAtStart));
        }

        public static int StreamSilver(double followersAtStart)
        {
            return (int)Math.Round(StreamSilverExact(followersAtStart), MidpointRounding.AwayFromZero);
        }

        /// 1.3 x the sum of every participant's solo-stream silver, using the
        /// audiences they had when recording began.
        public static int PodcastSilver(params double[] followersAtStart)
        {
            double sum = 0.0;
            foreach (double f in followersAtStart)
            {
                sum += StreamSilverExact(f);
            }
            return (int)Math.Round(Tuning.PodcastSilverMultiplier * sum, MidpointRounding.AwayFromZero);
        }

        // ---- House -----------------------------------------------------------

        /// 6 * P / (P + 1500): strictly increasing in P, 0 at P = 0, never above 6.
        public static double PopularityMood(double popularity)
        {
            double p = Math.Max(0.0, popularity);
            return Tuning.HouseMoodMax * p / (p + Tuning.HouseMoodHalfPopularity);
        }

        public static double PopularityAfterDecay(double popularity, int ticks)
        {
            double days = ticks / (double)Tuning.TicksPerDay;
            return popularity * Math.Pow(1.0 - Tuning.PopularityDecayPerDay, days);
        }

        // ---- House tickets ---------------------------------------------------

        public static TicketSpec SpecFor(TicketKind kind)
        {
            return Tuning.Tickets[(int)kind];
        }

        /// 0.5 + 0.05 * the leader's Social, no upper cap. Scales every ticket reward.
        public static double LeaderFactor(double leaderSocialLevel)
        {
            return Tuning.LeaderFactorAtZero + Tuning.LeaderFactorPerSocialLevel * Math.Max(0.0, leaderSocialLevel);
        }

        public static double TicketPopularityGain(TicketKind kind, double leaderSocialLevel)
        {
            return SpecFor(kind).basePopularity * LeaderFactor(leaderSocialLevel);
        }

        /// (40 + 0.05 * popularity) * leader factor, rounded.
        public static int SponsorshipSilver(double popularity, double leaderSocialLevel)
        {
            double silver = (Tuning.SponsorshipBaseSilver + Tuning.SponsorshipSilverPerPopularity * Math.Max(0.0, popularity))
                          * LeaderFactor(leaderSocialLevel);
            return (int)Math.Round(silver, MidpointRounding.AwayFromZero);
        }

        /// Popularity lost when a PR crisis expires unhandled.
        public static double CrisisPenalty(double popularity)
        {
            return Math.Max(0.0, popularity) * Tuning.CrisisPenaltyFraction;
        }

        /// Collab reward: the influencer's own stream gain (their Beauty, Social
        /// and audience) times the collab share.
        public static double CollabFollowerGain(double beauty, double socialLevel, double followers)
        {
            return Tuning.CollabStreamShare * StreamFollowerGain(beauty, socialLevel, followers);
        }

        /// Shout-out swap reward for ONE colonist: their own stream gain times
        /// the shout-out share. Every colonist gets this at once.
        public static double ShoutoutFollowerGain(double beauty, double socialLevel, double followers)
        {
            return Tuning.ShoutoutStreamShare * StreamFollowerGain(beauty, socialLevel, followers);
        }

        /// (20 + 0.1 * sqrt(colonists' combined followers)) * leader factor, rounded.
        public static int MerchSilver(double combinedFollowers, double leaderSocialLevel)
        {
            double silver = (Tuning.MerchBaseSilver + Tuning.MerchSilverPerSqrtFollower * Math.Sqrt(Math.Max(0.0, combinedFollowers)))
                          * LeaderFactor(leaderSocialLevel);
            return (int)Math.Round(silver, MidpointRounding.AwayFromZero);
        }

        /// Followers the target of an unhandled troll campaign loses.
        public static double TrollPenalty(double followers)
        {
            return Math.Max(0.0, followers) * Tuning.TrollPenaltyFraction;
        }

        /// Tickets about one named colonist (stored as the ticket's subject).
        public static bool TicketNeedsSubject(TicketKind kind)
        {
            return kind == TicketKind.Collab || kind == TicketKind.Troll;
        }

        /// Tickets that only make sense while the colony has colonists.
        public static bool TicketNeedsInfluencers(TicketKind kind)
        {
            return TicketNeedsSubject(kind) || kind == TicketKind.Shoutout;
        }

        /// Threats: letting them expire, or dismissing them, has a cost.
        public static bool TicketIsThreat(TicketKind kind)
        {
            return kind == TicketKind.Crisis || kind == TicketKind.Troll;
        }

        /// Total weight of the ticket kinds that can arrive at this popularity.
        public static int TicketWeightAt(double popularity, bool hasInfluencers)
        {
            int total = 0;
            for (int i = 0; i < Tuning.Tickets.Length; i++)
            {
                if (TicketCanArrive((TicketKind)i, popularity, hasInfluencers))
                {
                    total += Tuning.Tickets[i].weight;
                }
            }
            return total;
        }

        public static bool TicketCanArrive(TicketKind kind, double popularity, bool hasInfluencers)
        {
            if (TicketNeedsInfluencers(kind) && !hasInfluencers)
            {
                return false;
            }
            return popularity >= SpecFor(kind).minPopularity;
        }

        /// Picks a ticket kind from a roll in [0, 1), weighted by TicketSpec.weight
        /// among the kinds that can arrive.
        public static TicketKind PickTicketKind(double roll, double popularity, bool hasInfluencers)
        {
            int total = TicketWeightAt(popularity, hasInfluencers);
            double target = Math.Max(0.0, Math.Min(0.999999, roll)) * total;
            int running = 0;
            for (int i = 0; i < Tuning.Tickets.Length; i++)
            {
                if (!TicketCanArrive((TicketKind)i, popularity, hasInfluencers))
                {
                    continue;
                }
                running += Tuning.Tickets[i].weight;
                if (target < running)
                {
                    return (TicketKind)i;
                }
            }
            return TicketKind.FanMail;
        }

        public static double EditMoodBonus(double editorArtisticLevel)
        {
            return Tuning.EditMoodBase + Tuning.EditMoodPerArtisticLevel * Math.Max(0.0, editorArtisticLevel);
        }

        // ---- Milestones ------------------------------------------------------

        /// Index (0-based) of the HIGHEST milestone reached, or -1 if none.
        /// Scans the whole table, so a gain that crosses several thresholds at
        /// once lands on the highest one.
        public static int MilestoneIndexFor(double followers)
        {
            Milestone[] table = Tuning.Milestones;
            int reached = -1;
            for (int i = 0; i < table.Length; i++)
            {
                if (followers >= table[i].followers)
                {
                    reached = i;
                }
                else
                {
                    break;
                }
            }
            return reached;
        }

        public static int MarketValueBonusFor(double followers)
        {
            if (followers <= 0.0 || double.IsNaN(followers))
            {
                return 0;
            }

            Milestone[] table = Tuning.Milestones;
            int index = MilestoneIndexFor(followers);
            int lowerBonus = index < 0 ? 0 : table[index].totalMarketValueBonus;
            if (index == table.Length - 1)
            {
                return lowerBonus;
            }

            int upperBonus = table[index + 1].totalMarketValueBonus;
            double progress = ProgressToNextMilestone(followers, index);
            double bonus = lowerBonus + (upperBonus - lowerBonus) * progress;
            return (int)Math.Round(bonus / Tuning.MarketValueBonusStep, MidpointRounding.AwayFromZero) * Tuning.MarketValueBonusStep;
        }

        /// Fraction (0..1) of the way from the current milestone (or 0) to the
        /// next one. Returns 1 once the last milestone is reached.
        public static double ProgressToNextMilestone(double followers)
        {
            return ProgressToNextMilestone(followers, MilestoneIndexFor(followers));
        }

        private static double ProgressToNextMilestone(double followers, int index)
        {
            if (index >= Tuning.Milestones.Length - 1)
            {
                return 1.0;
            }
            double from = index < 0 ? 0.0 : Tuning.Milestones[index].followers;
            double to = Tuning.Milestones[index + 1].followers;
            return Math.Max(0.0, Math.Min(1.0, (followers - from) / (to - from)));
        }

        /// Returns null when the table is valid, otherwise a description of the problem.
        public static string ValidateMilestoneTable()
        {
            Milestone[] table = Tuning.Milestones;
            if (table.Length != Tuning.RequiredMilestoneCount)
            {
                return "expected " + Tuning.RequiredMilestoneCount + " milestones, found " + table.Length;
            }
            for (int i = 0; i < table.Length; i++)
            {
                if (table[i].followers <= 0 || table[i].totalMarketValueBonus <= 0)
                {
                    return "milestone " + (i + 1) + " must have positive followers and bonus";
                }
                if (table[i].tier < 0 || table[i].tier >= Tuning.TierCount)
                {
                    return "milestone " + (i + 1) + " has tier " + table[i].tier + " outside 0.." + (Tuning.TierCount - 1);
                }
                if (i > 0 && table[i].followers <= table[i - 1].followers)
                {
                    return "follower thresholds must strictly increase (milestone " + (i + 1) + ")";
                }
                if (i > 0 && table[i].totalMarketValueBonus <= table[i - 1].totalMarketValueBonus)
                {
                    return "market value bonuses must strictly increase (milestone " + (i + 1) + ")";
                }
            }
            return null;
        }
    }
}
