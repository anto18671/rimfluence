// Rimfluence balance values. Every tunable number in the mod lives in this file.
//
// This file and Formulas.cs use plain C# only (no RimWorld types) so that
// Source/BalanceCheck can compile them on their own, check the design rules and
// print the milestone table used in README.md.
//
// Time reference: 2,500 ticks = 1 in-game hour, 60,000 ticks = 1 in-game day.

namespace Rimfluence
{
    public static class Tuning
    {
        // =====================================================================
        // Config
        // =====================================================================

        public const int TicksPerHour = 2500;
        public const int TicksPerDay = 60000;

        // ---- Streaming (streamer computer) ----------------------------------
        public const int StreamDurationTicks = 2500;              // 1 h at the computer; streams repeat back-to-back during stream hours
        public const double StreamBaseSilver = 15.0;             // starting payout: a 0-follower stream still pays 15
        public const double StreamSilverPerSqrtFollower = 0.35;   // silver = 15 + 0.35 * sqrt(followers at stream start)
        public const double StreamFlatFollowers = 20.0;           // base gain = 20 + 1.5 * sqrt(followers at start) ...
        public const double StreamFollowersPerSqrtFollower = 1.5; // ... then multiplied by the pawn scale (Beauty x Social)
        public const float StreamSocialXpPerTick = 0.06f;
        // Building costs and the computer's 250 W power draw live in
        // Defs/ThingDefs_Buildings/Buildings_Rimfluence.xml.

        // ---- Stream schedule (per pawn, 24 local hours, set in the Rimfluence tab)
        // There is no cooldown: a pawn streams whenever one of their stream hours
        // is active. Think priority 9.2 sits above vanilla work during Work hours
        // (9.0) and meditation (9.0), and below eating when hungry (9.5), so
        // stream hours override the vanilla schedule but never starve a pawn.
        public const float StreamSchedulePriority = 9.2f;
        public const float StreamScheduleMinRest = 0.3f;          // below this rest level the pawn goes to bed instead
        public const int DefaultStreamHourMask = 0;               // new colonists start with no stream hours

        // ---- Podcast (a host and any number of guests around a table) --------
        // Recorded at a table inside an enclosed room. Participants take chairs
        // at the table first, then other chairs in the room, then stand in the
        // room. An episode takes as long as a stream, so "comparable" means:
        // same pawn, same follower count, same time spent.
        public const int PodcastDurationTicks = StreamDurationTicks;
        public const int PodcastCooldownTicks = TicksPerDay;       // house records at most one episode per day
        public const int PodcastGatherTimeoutTicks = 3 * TicksPerHour; // after 3 h, recording starts without late guests
        public const int PodcastMinGuests = 1;                     // no maximum: limited only by spots in the room
        public const double PodcastSilverMultiplier = 1.3;         // pays 1.3 x (sum of every participant's solo-stream silver)
        public const double PodcastFollowerMultiplier = 1.75;      // each participant gets 1.75 x their own stream base gain ...
        public const double PodcastCrossAudienceFactor = 0.5;      // ... plus 0.5 * sqrt(other participants' combined followers), then x pawn scale
        public const float PodcastSocialXpPerTick = 0.06f;

        // ---- Personal follower scaling (same rule for every follower source) -
        public const double BeautyCap = 16.0;              // Beauty above 16 counts as 16
        public const double BeautyFactorPerPoint = 1.12;   // beauty factor = 1.12 ^ min(Beauty, 16)
        public const double SocialFactorAtZero = 0.4;      // social factor = 0.4 + 0.08 * Social level, no upper cap
        public const double SocialFactorPerLevel = 0.08;

        // ---- House popularity and colony-wide buff ---------------------------
        public const double HouseMoodMax = 6.0;               // popularity mood = 6 * P / (P + 1500)
        public const double HouseMoodHalfPopularity = 1500.0; // popularity at which the mood is half of max
        public const double PopularityDecayPerDay = 0.04;     // popularity loses 4% per day
        public const int PopularityDecayIntervalTicks = 250;

        // ---- Promote the house (house manager desk) --------------------------
        public const int PromoteDurationTicks = 2000;
        public const double PromoteBasePopularity = 12.0;          // gain = 12 * (0.5 + 0.05 * Social) ...
        public const double PromoteFactorAtZero = 0.5;
        public const double PromoteFactorPerSocialLevel = 0.05;
        public const double LeaderPromotionBonus = 0.25;           // ... * 1.25 while the house has a leader
        public const float PromoteSocialXpPerTick = 0.05f;

        // ---- Edit content (editor desk) --------------------------------------
        public const int EditDurationTicks = 3000;
        public const double EditMoodBase = 1.0;                    // edit bonus = +1 + 0.15 * Artistic mood
        public const double EditMoodPerArtisticLevel = 0.15;
        public const int EditBonusDurationTicks = 2 * TicksPerDay; // bonus lasts 2 days
        public const int EditRefreshWindowTicks = TicksPerDay / 2; // unforced edit only when < 0.5 day remains
        public const float EditArtisticXpPerTick = 0.06f;

        // ---- Housekeeping ----------------------------------------------------
        public const int FinishedSessionKeepTicks = TicksPerHour;  // finished podcast records kept 1 h for drivers/UI

        // =====================================================================
        // Market-value milestones: exactly 33 strictly increasing follower
        // thresholds. Bonus is the TOTAL market-value bonus (silver) at that
        // milestone, not an increment. All bonuses are multiples of 5 because
        // RimWorld rounds market values above 200 to the nearest 5.
        // Tier indexes map to Languages/English/Keyed "Rimfluence_Tier{n}".
        // =====================================================================

        public static readonly Milestone[] Milestones =
        {
            new Milestone(        50,    25, 0),
            new Milestone(        75,    30, 0),
            new Milestone(       100,    40, 0),
            new Milestone(       150,    50, 0),
            new Milestone(       200,    60, 1),
            new Milestone(       300,    75, 1),
            new Milestone(       450,    90, 1),
            new Milestone(       600,   110, 1),
            new Milestone(       900,   140, 2),
            new Milestone(     1_250,   175, 2),
            new Milestone(     1_800,   215, 2),
            new Milestone(     2_500,   265, 2),
            new Milestone(     3_750,   330, 2),
            new Milestone(     5_000,   410, 3),
            new Milestone(     7_500,   510, 3),
            new Milestone(    10_000,   630, 3),
            new Milestone(    15_000,   780, 3),
            new Milestone(    22_500,   970, 3),
            new Milestone(    32_500, 1_200, 4),
            new Milestone(    47_500, 1_500, 4),
            new Milestone(    65_000, 1_850, 4),
            new Milestone(   100_000, 2_300, 4),
            new Milestone(   135_000, 2_850, 4),
            new Milestone(   200_000, 3_500, 5),
            new Milestone(   275_000, 4_350, 5),
            new Milestone(   400_000, 5_400, 5),
            new Milestone(   575_000, 6_700, 5),
            new Milestone(   825_000, 8_300, 5),
            new Milestone( 1_200_000, 10_300, 6),
            new Milestone( 1_700_000, 12_800, 6),
            new Milestone( 2_500_000, 15_900, 6),
            new Milestone( 3_500_000, 19_700, 7),
            new Milestone( 5_000_000, 24_400, 7),
        };

        public const int RequiredMilestoneCount = 33;
        public const int TierCount = 8;
    }

    public readonly struct Milestone
    {
        public readonly long followers;
        public readonly int totalMarketValueBonus;
        public readonly int tier;

        public Milestone(long followers, int totalMarketValueBonus, int tier)
        {
            this.followers = followers;
            this.totalMarketValueBonus = totalMarketValueBonus;
            this.tier = tier;
        }
    }
}
