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

        // ---- Rimfluence schedule (per pawn, 24 local hours, set in the Rimfluence tab)
        // Each hour is Off, Stream or Edit. There is no cooldown: a pawn streams
        // (or edits) back-to-back while one of those hours is active. Think
        // priority 9.2 sits above vanilla work during Work hours (9.0) and
        // meditation (9.0), and below eating when hungry (9.5), so scheduled
        // hours override the vanilla schedule but never starve a pawn.
        public const float SchedulePriority = 9.2f;
        public const float ScheduleMinRest = 0.3f;                // below this rest level the pawn goes to bed instead
        public const int DefaultStreamHourMask = 0;               // new colonists start with no stream hours ...
        public const int DefaultEditHourMask = 0;                 // ... and no edit hours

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

        // ---- Follower scaling (same rule for every follower source) ----------
        public const double FollowerGainMultiplier = 0.6;
        public const double BeautyCap = 16.0;              // Beauty above 16 counts as 16
        public const double BeautyFactorPerPoint = 1.12;   // beauty factor = 1.12 ^ min(Beauty, 16)
        public const double SocialFactorAtZero = 0.4;      // social factor = 0.4 + 0.08 * Social level, no upper cap
        public const double SocialFactorPerLevel = 0.08;

        // ---- Influencer join offer --------------------------------------------
        public const int JoinerMinFollowers = 500;
        public const int JoinerMaxFollowers = 10_000;

        // ---- House popularity and colony-wide buff ---------------------------
        public const double HouseMoodMax = 6.0;               // popularity mood = 6 * P / (P + 1500)
        public const double HouseMoodHalfPopularity = 1500.0; // popularity at which the mood is half of max
        public const double PopularityDecayPerDay = 0.04;     // popularity loses 4% per day
        public const int PopularityDecayIntervalTicks = 250;

        // ---- House tickets (house manager desk, house leader only) -----------
        // Tickets arrive on their own while the house has a leader and at least
        // one manager desk. The leader handles them at the desk, pinned tickets
        // first, then the one that expires soonest. Every popularity and silver
        // reward is scaled by the leader factor 0.5 + 0.05 * leader's Social (no cap).
        public const double TicketMeanDaysBetween = 0.25;          // about 4 tickets a day
        public const int TicketInboxMax = 8;                       // no new tickets while the inbox is full
        public const int TicketCheckIntervalTicks = 250;
        public const double LeaderFactorAtZero = 0.5;
        public const double LeaderFactorPerSocialLevel = 0.05;
        public const float TicketSocialXpPerTick = 0.05f;
        public const double SponsorshipBaseSilver = 40.0;          // sponsorship silver = (40 + 0.05 * popularity) * leader factor
        public const double SponsorshipSilverPerPopularity = 0.05;
        public const double CollabStreamShare = 1.0;               // a collab gives its influencer 1 stream's worth of followers
        public const double CrisisPenaltyFraction = 0.10;          // an ignored PR crisis costs 10% of popularity
        public const double ShoutoutStreamShare = 0.25;            // a shout-out swap gives EVERY colonist 1/4 of a stream's worth of followers
        public const double MerchBaseSilver = 20.0;                // merch silver = (20 + 0.1 * sqrt(colonists' combined followers)) * leader factor
        public const double MerchSilverPerSqrtFollower = 0.1;
        public const double TrollPenaltyFraction = 0.05;           // an ignored troll campaign costs its target 5% of their followers
        public const float MediaTrainingSocialXp = 3000f;          // media training: Social XP for the leader (passion and the daily limit apply)
        public const int TicketLogLength = 8;                      // recent results listed in the Tickets view

        // One entry per TicketKind, in enum order.
        public static readonly TicketSpec[] Tickets =
        {
            //             weight  work   deadline (ticks)   popularity  min popularity to appear
            new TicketSpec(3,       750, 2 * TicksPerDay,      15.0,       0), // FanMail
            new TicketSpec(2,      2500, 36 * TicksPerHour,    60.0,       0), // Interview
            new TicketSpec(2,      2000, TicksPerDay,          15.0,     100), // Sponsorship (+ silver from popularity)
            new TicketSpec(2,      1500, 2 * TicksPerDay,      10.0,       0), // Collab (+ followers for one influencer)
            new TicketSpec(1,      2000, TicksPerDay,          25.0,     300), // Crisis (ignored: -10% popularity)
            new TicketSpec(2,      1250, 2 * TicksPerDay,      10.0,       0), // Shoutout (+ followers for every colonist)
            new TicketSpec(2,      2000, TicksPerDay,          10.0,     200), // Merch (+ silver from the colonists' combined followers)
            new TicketSpec(1,      1500, TicksPerDay,          15.0,     500), // Troll (ignored: one influencer loses 5% of their followers)
            new TicketSpec(1,      5000, 3 * TicksPerDay,     120.0,    1500), // Award (big popularity, long work)
            new TicketSpec(1,      2500, 2 * TicksPerDay,       5.0,       0), // MediaTraining (+ Social XP for the leader)
        };

        // ---- Edit content (editor desk, follows the Edit hours of the schedule)
        public const int EditDurationTicks = 3000;
        public const double EditMoodBase = 1.0;                    // edit bonus = +1 + 0.15 * Artistic mood
        public const double EditMoodPerArtisticLevel = 0.15;
        public const int EditBonusDurationTicks = 2 * TicksPerDay; // bonus lasts 2 days; the latest edit sets it
        public const float EditArtisticXpPerTick = 0.06f;

        // ---- Housekeeping ----------------------------------------------------
        public const int FinishedSessionKeepTicks = TicksPerHour;  // finished podcast records kept 1 h for drivers/UI

        // =====================================================================
        // The 33 milestones give the total market-value bonus at each threshold.
        // The bonus grows between thresholds in steps of 5 silver, matching
        // RimWorld's market-value rounding above 200.
        // Tier indexes map to Languages/English/Keyed "Rimfluence_Tier{n}".
        // =====================================================================

        public const int MarketValueBonusStep = 5;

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
            new Milestone( 1_200_000, 10_800, 6),
            new Milestone( 1_700_000, 13_950, 6),
            new Milestone( 2_500_000, 18_150, 6),
            new Milestone( 3_500_000, 23_300, 7),
            new Milestone( 5_000_000, 30_000, 7),
        };

        public const int RequiredMilestoneCount = 33;
        public const int TierCount = 8;
    }

    // New kinds go at the end: saves store the kind of every open ticket.
    public enum TicketKind
    {
        FanMail,
        Interview,
        Sponsorship,
        Collab,
        Crisis,
        Shoutout,
        Merch,
        Troll,
        Award,
        MediaTraining,
    }

    public readonly struct TicketSpec
    {
        public readonly int weight;
        public readonly int workTicks;
        public readonly int deadlineTicks;
        public readonly double basePopularity;
        public readonly double minPopularity;

        public TicketSpec(int weight, int workTicks, int deadlineTicks, double basePopularity, double minPopularity)
        {
            this.weight = weight;
            this.workTicks = workTicks;
            this.deadlineTicks = deadlineTicks;
            this.basePopularity = basePopularity;
            this.minPopularity = minPopularity;
        }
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
