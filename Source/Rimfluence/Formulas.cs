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
            return PawnScale(beauty, socialLevel) * StreamBaseGain(followersAtStart);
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
            return PawnScale(beauty, socialLevel) * source;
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

        public static double PromotionGain(double promoterSocialLevel, bool houseHasLeader)
        {
            double gain = Tuning.PromoteBasePopularity
                        * (Tuning.PromoteFactorAtZero + Tuning.PromoteFactorPerSocialLevel * Math.Max(0.0, promoterSocialLevel));
            if (houseHasLeader)
            {
                gain *= 1.0 + Tuning.LeaderPromotionBonus;
            }
            return gain;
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
            int index = MilestoneIndexFor(followers);
            return index < 0 ? 0 : Tuning.Milestones[index].totalMarketValueBonus;
        }

        /// Fraction (0..1) of the way from the current milestone (or 0) to the
        /// next one. Returns 1 once the last milestone is reached.
        public static double ProgressToNextMilestone(double followers)
        {
            int index = MilestoneIndexFor(followers);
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
