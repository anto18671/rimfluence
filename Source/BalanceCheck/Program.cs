using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rimfluence;

internal static class Program
{
    // Config
    private const int StreamsPerDay = 4;          // 4 scheduled stream hours a day = 4 back-to-back 1 h streams (no cooldown)
    private const int SimulationYears = 12;
    private const int DaysPerYear = 60;
    private static readonly double[] LeaderSocials = { 0, 8, 20 };
    private const double TicketTableSocial = 8;
    private static readonly double[] SponsorshipPopularities = { 100, 500, 1500, 3000 };
    private static readonly double[] MerchAudiences = { 10_000, 100_000, 1_000_000, 5_000_000 };
    private static readonly int[] PacingMilestones = { 1, 5, 10, 14, 16, 20, 22, 25, 28, 30, 33 };
    private static readonly (string name, double beauty, double social)[] SamplePawns =
    {
        ("Average (Beauty 0, Social 6)", 0, 6),
        ("Charming (Beauty 2, Social 12)", 2, 12),
        ("Star (Beauty 4, Social 20)", 4, 20),
    };

    private static int failures;

    private static int Main()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        CheckRules();
        PrintMilestoneTable();
        PrintPayoutExamples();
        PrintPacing();
        PrintHouse();

        Console.WriteLine();
        Console.WriteLine(failures == 0 ? "ALL RULES PASS" : failures + " RULE(S) FAILED");
        return failures == 0 ? 0 : 1;
    }

    // ---- Rules ---------------------------------------------------------------

    private static void Rule(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
        if (!ok)
        {
            failures++;
        }
    }

    private static void CheckRules()
    {
        Console.WriteLine("## Rule checks");
        Console.WriteLine();
        Milestone[] table = Tuning.Milestones;

        Rule("Milestone table: exactly 33, thresholds and bonuses strictly increasing", Formulas.ValidateMilestoneTable() == null && table.Length == 33);
        Rule("Every milestone bonus matches market value rounding", table.All(m => m.totalMarketValueBonus % Tuning.MarketValueBonusStep == 0));

        double[] socials = { 0, 3, 6, 10, 15, 20, 25, 40 };
        double[] audiences = { 0, 50, 1000, 100000, 5000000 };

        bool beautyStrict = true;
        bool beautyCapped = true;
        foreach (double s in socials)
        {
            foreach (double f in audiences)
            {
                for (double b = -10; b + 0.5 <= 16.0 + 1e-9; b += 0.5)
                {
                    beautyStrict &= Formulas.StreamFollowerGain(b + 0.5, s, f) > Formulas.StreamFollowerGain(b, s, f);
                }
                beautyCapped &= Formulas.StreamFollowerGain(17, s, f) == Formulas.StreamFollowerGain(16, s, f);
                beautyCapped &= Formulas.StreamFollowerGain(40, s, f) == Formulas.StreamFollowerGain(16, s, f);
            }
        }
        Rule("Higher Beauty strictly improves gain from -10 up to and including 16", beautyStrict);
        Rule("Beauty 17 (and 40) gives exactly the same gain as Beauty 16 at equal Social", beautyCapped);

        bool socialStrict = true;
        for (int s = 0; s < 60; s++)
        {
            foreach (double f in audiences)
            {
                socialStrict &= Formulas.StreamFollowerGain(0, s + 1, f) > Formulas.StreamFollowerGain(0, s, f);
            }
        }
        Rule("Social strictly improves gain from 0 to 60 (no Rimfluence cap at 20)", socialStrict);

        bool podcastGain = true;
        bool podcastSilver = true;
        double[] beauties = { -4, 0, 2, 8, 16, 20 };
        foreach (double h in audiences.Concat(new double[] { 7, 333, 42000 }))
        {
            foreach (double g in audiences.Concat(new double[] { 7, 333, 42000 }))
            {
                foreach (double b in beauties)
                {
                    foreach (double s in socials)
                    {
                        podcastGain &= Formulas.PodcastFollowerGain(b, s, h, g) > Formulas.StreamFollowerGain(b, s, h);
                        podcastGain &= Formulas.PodcastFollowerGain(b, s, g, h) > Formulas.StreamFollowerGain(b, s, g);
                    }
                }
                int pod = Formulas.PodcastSilver(h, g);
                podcastSilver &= pod > Formulas.StreamSilver(h) + Formulas.StreamSilver(g);
            }
        }
        Rule("Podcast: host and guest each gain more than from their own comparable stream", podcastGain);
        Rule("Podcast pays more silver than the host's and guest's comparable streams combined", podcastSilver);
        bool panelOk = true;
        foreach (int size in new[] { 2, 3, 6, 12, 25 })
        {
            double[] panel = Enumerable.Range(0, size).Select(i => Math.Pow(7.0, i % 8)).ToArray();
            double total = panel.Sum();
            panelOk &= Formulas.PodcastSilver(panel) > panel.Sum(f => Formulas.StreamSilver(f));
            foreach (double b in beauties)
            {
                foreach (double s in socials)
                {
                    panelOk &= panel.All(f => Formulas.PodcastFollowerGain(b, s, f, total - f) > Formulas.StreamFollowerGain(b, s, f));
                }
            }
        }
        Rule("Any number of guests (2-25 participants): every participant beats their own stream; silver beats all solo streams combined", panelOk);
        Rule("A 0-follower stream pays silver (starting payout)", Formulas.StreamSilver(0) > 0);

        bool silverGrows = true;
        for (double f = 0; f < 6000000; f = f * 1.7 + 10)
        {
            silverGrows &= Formulas.StreamSilverExact(f * 1.7 + 10) > Formulas.StreamSilverExact(f);
        }
        Rule("Stream silver grows with the pawn's audience at stream start", silverGrows);

        bool moodGrows = Formulas.PopularityMood(0) == 0;
        for (double p = 0; p < 1e7; p = p * 1.5 + 1)
        {
            moodGrows &= Formulas.PopularityMood(p * 1.5 + 1) > Formulas.PopularityMood(p);
        }
        Rule("More house popularity always gives a stronger buff (0 at 0 popularity)", moodGrows);

        bool ticketsHelp = Formulas.EditMoodBonus(0) > 0;
        foreach (TicketKind kind in Enum.GetValues(typeof(TicketKind)))
        {
            ticketsHelp &= Formulas.TicketPopularityGain(kind, 0) > 0;
            for (int social = 0; social < 40; social++)
            {
                ticketsHelp &= Formulas.TicketPopularityGain(kind, social + 1) > Formulas.TicketPopularityGain(kind, social);
            }
        }
        Rule("Editing and every handled ticket always help; a more social leader always gets more from a ticket", ticketsHelp);
        bool sponsorGrows = true;
        for (double p = 0; p < 20000; p += 250)
        {
            sponsorGrows &= Formulas.SponsorshipSilver(p + 250, 8) >= Formulas.SponsorshipSilver(p, 8);
        }
        Rule("Sponsorship silver grows with popularity and is always positive",
            sponsorGrows && Formulas.SponsorshipSilver(0, 0) > 0 && Formulas.SponsorshipSilver(5000, 8) > Formulas.SponsorshipSilver(500, 8));
        bool merchGrows = true;
        for (double f = 0; f < 1e7; f = f * 1.7 + 10)
        {
            merchGrows &= Formulas.MerchSilver(f * 1.7 + 10, 8) >= Formulas.MerchSilver(f, 8);
        }
        Rule("Merch silver grows with the colonists' combined followers and is always positive",
            merchGrows && Formulas.MerchSilver(0, 0) > 0 && Formulas.MerchSilver(1000000, 8) > Formulas.MerchSilver(10000, 8));
        Rule("An ignored PR crisis costs popularity, never more than the house has",
            Formulas.CrisisPenalty(1000) > 0 && Formulas.CrisisPenalty(1000) < 1000 && Formulas.CrisisPenalty(0) == 0);
        Rule("An ignored troll campaign costs its target followers, never more than they have",
            Formulas.TrollPenalty(1000) > 0 && Formulas.TrollPenalty(1000) < 1000 && Formulas.TrollPenalty(0) == 0);
        bool shoutoutOk = true;
        foreach (double f in audiences)
        {
            shoutoutOk &= Formulas.ShoutoutFollowerGain(0, 6, f) > 0 && Formulas.ShoutoutFollowerGain(0, 6, f) < Formulas.CollabFollowerGain(0, 6, f);
        }
        Rule("A shout-out swap gives every colonist followers, each less than a collab would", shoutoutOk);
        bool kindsOk = true;
        int[] seen = new int[Tuning.Tickets.Length];
        for (double roll = 0; roll < 1.0; roll += 0.0005)
        {
            TicketKind early = Formulas.PickTicketKind(roll, 0, true);
            kindsOk &= Formulas.SpecFor(early).minPopularity <= 0 && !Formulas.TicketIsThreat(early);
            kindsOk &= !Formulas.TicketNeedsInfluencers(Formulas.PickTicketKind(roll, 5000, false));
            seen[(int)Formulas.PickTicketKind(roll, 5000, true)]++;
        }
        Rule("Ticket picks respect minimum popularity (no threats at 0) and need colonists for collabs, shout-outs and trolls; every kind can appear",
            kindsOk && Tuning.Tickets.Length == Enum.GetValues(typeof(TicketKind)).Length && seen.All(n => n > 0));

        bool highest = Formulas.MilestoneIndexFor(0) == -1 && Formulas.MilestoneIndexFor(table[0].followers - 0.001) == -1;
        for (int k = 0; k < table.Length; k++)
        {
            highest &= Formulas.MilestoneIndexFor(table[k].followers) == k;
            if (k > 0)
            {
                highest &= Formulas.MilestoneIndexFor(table[k].followers - 0.001) == k - 1;
            }
        }
        highest &= Formulas.MilestoneIndexFor(table[11].followers + 5) == 11;  // jump from 0 straight past 12 thresholds
        Rule("Highest threshold reached wins, including several crossed in one gain", highest);

        bool smoothBonus = Formulas.MarketValueBonusFor(0) == 0 && Formulas.MarketValueBonusFor(-1) == 0;
        long previousFollowers = 0;
        int previousBonus = 0;
        foreach (Milestone milestone in table)
        {
            int midpointBonus = Formulas.MarketValueBonusFor((previousFollowers + milestone.followers) / 2.0);
            double expectedMidpoint = (previousBonus + milestone.totalMarketValueBonus) / 2.0;
            smoothBonus &= Math.Abs(midpointBonus - expectedMidpoint) <= Tuning.MarketValueBonusStep / 2.0;
            smoothBonus &= midpointBonus % Tuning.MarketValueBonusStep == 0;
            smoothBonus &= Formulas.MarketValueBonusFor(milestone.followers - 0.001) == milestone.totalMarketValueBonus;
            smoothBonus &= Formulas.MarketValueBonusFor(milestone.followers) == milestone.totalMarketValueBonus;
            previousFollowers = milestone.followers;
            previousBonus = milestone.totalMarketValueBonus;
        }
        smoothBonus &= Formulas.MarketValueBonusFor(double.MaxValue) == table[table.Length - 1].totalMarketValueBonus;
        Rule("Market value grows between milestones and caps at the final bonus", smoothBonus);
        Console.WriteLine();
    }

    // ---- Tables --------------------------------------------------------------

    private static string N(double v) => Math.Floor(v).ToString("#,##0", CultureInfo.InvariantCulture);

    private static readonly string[] Tiers = { "Newcomer", "Up-and-comer", "Micro-influencer", "Influencer", "Rising star", "Celebrity", "Megastar", "Rim icon" };

    private static void PrintMilestoneTable()
    {
        Console.WriteLine("## Milestone table");
        Console.WriteLine();
        Console.WriteLine("| # | Followers | Total market value bonus (silver) | Tier |");
        Console.WriteLine("|---:|---:|---:|---|");
        for (int i = 0; i < Tuning.Milestones.Length; i++)
        {
            Milestone m = Tuning.Milestones[i];
            Console.WriteLine($"| {i + 1} | {N(m.followers)} | +{N(m.totalMarketValueBonus)} | {Tiers[m.tier]} |");
        }
        Console.WriteLine();
    }

    private static void PrintPayoutExamples()
    {
        Console.WriteLine("## Payout examples (average pawn: Beauty 0, Social 6)");
        Console.WriteLine();
        Console.WriteLine("| Followers at start | Stream silver | Stream followers | Podcast silver (two pawns, both this audience) | Podcast followers (each) |");
        Console.WriteLine("|---:|---:|---:|---:|---:|");
        foreach (double f in new double[] { 0, 100, 1000, 10000, 100000, 1000000, 5000000 })
        {
            Console.WriteLine($"| {N(f)} | {Formulas.StreamSilver(f)} | +{Formulas.StreamFollowerGain(0, 6, f):0.0} | {Formulas.PodcastSilver(f, f)} | +{Formulas.PodcastFollowerGain(0, 6, f, f):0.0} |");
        }
        Console.WriteLine();
    }

    private static void PrintPacing()
    {
        Console.WriteLine($"## Pacing: day each milestone is reached ({StreamsPerDay} stream hours/day; \"+ podcasts\" rows add 1 podcast/day with an equal partner)");
        Console.WriteLine();
        string header = "| Pawn | " + string.Join(" | ", PacingMilestones.Select(m => "M" + m)) + " |";
        Console.WriteLine(header);
        Console.WriteLine("|---|" + string.Join("|", PacingMilestones.Select(_ => "---:")) + "|");
        foreach (var pawn in SamplePawns)
        {
            foreach (bool podcasts in new[] { false, true })
            {
                Dictionary<int, int> reached = Simulate(pawn.beauty, pawn.social, podcasts);
                string cells = string.Join(" | ", PacingMilestones.Select(m => reached.TryGetValue(m, out int d) ? d.ToString() : "-"));
                Console.WriteLine($"| {pawn.name}{(podcasts ? " + podcasts" : "")} | {cells} |");
            }
        }
        Console.WriteLine();
        Console.WriteLine($"(1 year = {DaysPerYear} days; '-' = not reached within {SimulationYears} years.)");
        Console.WriteLine();
    }

    private static Dictionary<int, int> Simulate(double beauty, double social, bool podcasts)
    {
        Dictionary<int, int> reachedOnDay = new Dictionary<int, int>();
        double followers = 0;
        for (int day = 1; day <= SimulationYears * DaysPerYear; day++)
        {
            for (int s = 0; s < StreamsPerDay; s++)
            {
                followers += Formulas.StreamFollowerGain(beauty, social, followers);
            }
            if (podcasts)
            {
                followers += Formulas.PodcastFollowerGain(beauty, social, followers, followers);
            }
            int number = Formulas.MilestoneIndexFor(followers) + 1;
            for (int m = 1; m <= number; m++)
            {
                if (!reachedOnDay.ContainsKey(m))
                {
                    reachedOnDay[m] = day;
                }
            }
        }
        return reachedOnDay;
    }

    private static double TicketsPerDay => 1.0 / Tuning.TicketMeanDaysBetween;

    private static string KindName(TicketKind kind)
    {
        switch (kind)
        {
            case TicketKind.FanMail: return "Fan mail";
            case TicketKind.Interview: return "Press interview";
            case TicketKind.Sponsorship: return "Sponsorship offer";
            case TicketKind.Collab: return "Collab request";
            case TicketKind.Crisis: return "PR crisis";
            case TicketKind.Shoutout: return "Shout-out swap";
            case TicketKind.Merch: return "Merch drop";
            case TicketKind.Troll: return "Troll campaign";
            case TicketKind.Award: return "Award nomination";
            case TicketKind.MediaTraining: return "Media training";
            default: return kind.ToString();
        }
    }

    private static string KindAlso(TicketKind kind)
    {
        switch (kind)
        {
            case TicketKind.Sponsorship: return "silver from popularity (below)";
            case TicketKind.Collab: return $"{Tuning.CollabStreamShare:0.##} stream's worth of followers for one colonist";
            case TicketKind.Crisis: return $"ignored: -{Tuning.CrisisPenaltyFraction * 100:0}% popularity";
            case TicketKind.Shoutout: return $"{Tuning.ShoutoutStreamShare:0.##} stream's worth of followers for every colonist";
            case TicketKind.Merch: return "silver from the colonists' combined followers (below)";
            case TicketKind.Troll: return $"ignored: one colonist loses {Tuning.TrollPenaltyFraction * 100:0}% of their followers";
            case TicketKind.MediaTraining: return $"{Tuning.MediaTrainingSocialXp:#,##0} Social XP for the leader";
            default: return "";
        }
    }

    /// Expected popularity per ticket once every kind can arrive, if all are handled.
    private static double ExpectedPopularityPerTicket(double social)
    {
        int total = Tuning.Tickets.Sum(t => t.weight);
        double sum = 0;
        foreach (TicketKind kind in Enum.GetValues(typeof(TicketKind)))
        {
            sum += Formulas.SpecFor(kind).weight * Formulas.TicketPopularityGain(kind, social);
        }
        return sum / total;
    }

    private static void PrintHouse()
    {
        int totalWeight = Tuning.Tickets.Sum(t => t.weight);
        Console.WriteLine($"## House tickets (about {TicketsPerDay:0} a day, inbox of {Tuning.TicketInboxMax}; rewards for a leader with Social {TicketTableSocial:0})");
        Console.WriteLine();
        Console.WriteLine("| Ticket | Share | Work | Deadline | Popularity | Also | Appears from popularity |");
        Console.WriteLine("|---|---:|---:|---:|---:|---|---:|");
        foreach (TicketKind kind in Enum.GetValues(typeof(TicketKind)))
        {
            TicketSpec spec = Formulas.SpecFor(kind);
            Console.WriteLine($"| {KindName(kind)} | {100.0 * spec.weight / totalWeight:0}% | {spec.workTicks / (double)Tuning.TicksPerHour:0.0} h | {spec.deadlineTicks / (double)Tuning.TicksPerHour:0} h | +{Formulas.TicketPopularityGain(kind, TicketTableSocial):0.#} | {KindAlso(kind)} | {spec.minPopularity:0} |");
        }
        Console.WriteLine();
        double workPerTicket = Tuning.Tickets.Sum(t => (double)t.weight * t.workTicks) / totalWeight;
        Console.WriteLine($"The leader spends about {workPerTicket * TicketsPerDay / Tuning.TicksPerHour:0.0} h a day at the desk if every ticket is handled.");
        Console.WriteLine();
        Console.WriteLine("| Popularity | Sponsorship silver (Social 8) |");
        Console.WriteLine("|---:|---:|");
        foreach (double p in SponsorshipPopularities)
        {
            Console.WriteLine($"| {N(p)} | {Formulas.SponsorshipSilver(p, TicketTableSocial)} |");
        }
        Console.WriteLine();
        Console.WriteLine("| Colonists' combined followers | Merch silver (Social 8) |");
        Console.WriteLine("|---:|---:|");
        foreach (double f in MerchAudiences)
        {
            Console.WriteLine($"| {N(f)} | {Formulas.MerchSilver(f, TicketTableSocial)} |");
        }
        Console.WriteLine();
        Console.WriteLine("## House buff when the leader handles every ticket");
        Console.WriteLine();
        Console.WriteLine("| Leader Social | Popularity per ticket (avg) | Popularity per day | Steady-state popularity | Popularity mood |");
        Console.WriteLine("|---:|---:|---:|---:|---:|");
        foreach (double social in LeaderSocials)
        {
            double perTicket = ExpectedPopularityPerTicket(social);
            double daily = perTicket * TicketsPerDay;
            double steady = daily / Tuning.PopularityDecayPerDay;
            Console.WriteLine($"| {social:0} | +{perTicket:0.0} | +{daily:0} | {N(steady)} | +{Formulas.PopularityMood(steady):0.0} |");
        }
        Console.WriteLine();
        Console.WriteLine("| Editor Artistic | Edit bonus (mood, lasts 2 days) |");
        Console.WriteLine("|---:|---:|");
        foreach (double a in new double[] { 0, 5, 10, 15, 20 })
        {
            Console.WriteLine($"| {a:0} | +{Formulas.EditMoodBonus(a):0.00} |");
        }
        Console.WriteLine();
    }
}
