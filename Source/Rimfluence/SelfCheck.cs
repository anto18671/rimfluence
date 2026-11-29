using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// In-game verification, run from the dev-mode debug menu
    /// (Rimfluence > Run self-check). Every change it makes to the game is
    /// undone before it returns. Results go to the log and a message box.
    public static class SelfCheck
    {
        private static readonly StringBuilder report = new StringBuilder();
        private static int passed;
        private static int failed;

        public static void RunAndReport()
        {
            report.Clear();
            passed = 0;
            failed = 0;
            Map map = Find.CurrentMap;

            Section("Milestone table");
            string tableError = Formulas.ValidateMilestoneTable();
            Check("33 strictly increasing thresholds and bonuses", tableError == null, tableError);

            Section("Scaling rules");
            CheckRules();

            if (map == null)
            {
                Note("No current map: skipped the map checks.");
            }
            else
            {
                List<Pawn> colonists = new List<Pawn>(map.mapPawns.FreeColonistsSpawned);
                Section("Market value isolation");
                CheckMarketValueIsolation(colonists);
                Section("House buff on a zero-follower colonist");
                CheckHouseBuffReachesZeroFollowers(colonists);
                Section("Buildings in every rotation");
                CheckRotations(map, colonists);
                Section("Podcast seating");
                CheckPodcastSeating(map, colonists);
            }

            Section("Not automated");
            Note("Save/reload persistence and single payout: follow README.md > Testing in game > Save and reload.");

            string summary = "Rimfluence self-check: " + passed + " passed, " + failed + " failed.";
            string full = summary + "\n" + report;
            if (failed > 0)
            {
                Log.Warning(full);
            }
            else
            {
                Log.Message(full);
            }
            Find.WindowStack.Add(new Dialog_MessageBox(full, title: "Rimfluence"));
        }

        // ---- Pure rule checks ----------------------------------------------------

        private static void CheckRules()
        {
            bool beautyCap = true;
            bool beautyGrows = true;
            foreach (double social in new[] { 0.0, 5.0, 10.0, 20.0 })
            {
                foreach (double followers in new[] { 0.0, 1000.0, 250000.0 })
                {
                    double g15 = Formulas.StreamFollowerGain(15, social, followers);
                    double g16 = Formulas.StreamFollowerGain(16, social, followers);
                    double g17 = Formulas.StreamFollowerGain(17, social, followers);
                    double gMinus = Formulas.StreamFollowerGain(-3, social, followers);
                    double gZero = Formulas.StreamFollowerGain(0, social, followers);
                    beautyCap &= g16 == g17;
                    beautyGrows &= g16 > g15 && gZero > gMinus;
                }
            }
            Check("Beauty 17 gives the same gain as Beauty 16 at equal Social", beautyCap);
            Check("Higher Beauty gives more followers up to 16", beautyGrows);

            double s10 = Formulas.StreamFollowerGain(0, 10, 500);
            double s20 = Formulas.StreamFollowerGain(0, 20, 500);
            double s25 = Formulas.StreamFollowerGain(0, 25, 500);
            double s40 = Formulas.StreamFollowerGain(0, 40, 500);
            Check("Social keeps scaling above 20 (10 < 20 < 25 < 40)", s10 < s20 && s20 < s25 && s25 < s40);

            bool podcastFollowers = true;
            bool podcastSilver = true;
            double[] audiences = { 0, 40, 900, 12000, 400000, 5000000 };
            foreach (double h in audiences)
            {
                foreach (double g in audiences)
                {
                    foreach (double beauty in new[] { -2.0, 0.0, 4.0, 16.0 })
                    {
                        foreach (double social in new[] { 0.0, 8.0, 20.0, 30.0 })
                        {
                            podcastFollowers &= Formulas.PodcastFollowerGain(beauty, social, h, g) > Formulas.StreamFollowerGain(beauty, social, h);
                            podcastFollowers &= Formulas.PodcastFollowerGain(beauty, social, g, h) > Formulas.StreamFollowerGain(beauty, social, g);
                        }
                    }
                    int pod = Formulas.PodcastSilver(h, g);
                    podcastSilver &= pod > Formulas.StreamSilver(h) && pod > Formulas.StreamSilver(g);
                }
            }
            Check("Podcast gives each participant more followers than their own comparable stream", podcastFollowers);
            Check("Podcast pays more silver than either participant's comparable stream", podcastSilver);

            double[] panel = { 0, 75, 1200, 30000, 450000, 2000000 };
            double panelTotal = panel.Sum();
            int panelSolo = panel.Sum(f => Formulas.StreamSilver(f));
            bool panelGains = panel.All(f => Formulas.PodcastFollowerGain(1, 8, f, panelTotal - f) > Formulas.StreamFollowerGain(1, 8, f));
            Check("A 1-host, 5-guest podcast beats each participant's stream and pays more than all six solo streams",
                panelGains && Formulas.PodcastSilver(panel) > panelSolo);
            Check("A 0-follower stream still pays silver", Formulas.StreamSilver(0) > 0, "pays " + Formulas.StreamSilver(0));

            bool multiCross = Formulas.MilestoneIndexFor(0) == -1
                && Formulas.MilestoneIndexFor(Tuning.Milestones[4].followers - 1) == 3
                && Formulas.MilestoneIndexFor(Tuning.Milestones[9].followers + 1) == 9
                && Formulas.MilestoneIndexFor(double.MaxValue) == Tuning.Milestones.Length - 1;
            Check("Highest threshold reached is used, even when several are crossed at once", multiCross);
        }

        // ---- Market value --------------------------------------------------------

        private static void CheckMarketValueIsolation(List<Pawn> colonists)
        {
            if (colonists.Count < 2)
            {
                Note("Needs at least 2 colonists on this map: skipped.");
                return;
            }
            Pawn subject = colonists[0];
            CompInfluencer comp = subject.Influencer();
            if (comp == null)
            {
                Check("Colonist has follower data", false, subject.LabelShort + " has no CompInfluencer");
                return;
            }
            double saved = comp.followers;
            try
            {
                Dictionary<Pawn, float> before = colonists.ToDictionary(p => p, p => p.MarketValue);
                int oldIndex = comp.MilestoneIndex;
                int target = Math.Min(oldIndex + 3, Tuning.Milestones.Length - 1);
                if (target == oldIndex)
                {
                    comp.followers = 0.0;
                    before = colonists.ToDictionary(p => p, p => p.MarketValue);
                    oldIndex = -1;
                    target = 2;
                }
                int expected = Tuning.Milestones[target].totalMarketValueBonus - (oldIndex < 0 ? 0 : Tuning.Milestones[oldIndex].totalMarketValueBonus);
                comp.followers = Tuning.Milestones[target].followers;

                float delta = subject.MarketValue - before[subject];
                Check(subject.LabelShort + "'s market value rises by exactly the table bonus (milestone " + (oldIndex + 1) + " -> " + (target + 1) + ")",
                    Math.Abs(delta - expected) < 0.01f, "expected +" + expected + ", got " + InfluencerUtility.FormatNumber(delta, "+0.##;-0.##"));

                List<string> changed = colonists.Where(p => p != subject && Math.Abs(p.MarketValue - before[p]) > 0.01f).Select(p => p.LabelShort).ToList();
                Check("No other colonist's market value changed", changed.Count == 0, changed.Count == 0 ? null : string.Join(", ", changed));
            }
            finally
            {
                comp.followers = saved;
            }
        }

        // ---- House buff ----------------------------------------------------------

        private static void CheckHouseBuffReachesZeroFollowers(List<Pawn> colonists)
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null || colonists.Count == 0)
            {
                Note("No house or no colonists: skipped.");
                return;
            }
            Pawn zero = colonists.FirstOrDefault(p => p.Influencer() != null && p.Influencer().followers <= 0.0);
            CompInfluencer forcedComp = null;
            double forcedSaved = 0.0;
            if (zero == null)
            {
                zero = colonists[colonists.Count - 1];
                forcedComp = zero.Influencer();
                if (forcedComp == null)
                {
                    Note("No colonist with follower data: skipped.");
                    return;
                }
                forcedSaved = forcedComp.followers;
                forcedComp.followers = 0.0;
            }
            double savedPopularity = house.Popularity;
            try
            {
                if (house.TotalMood <= 0.0)
                {
                    house.Debug_SetPopularity(500.0);
                }
                ThoughtDef def = RimfluenceDefOf.Rimfluence_HouseBuzz;
                bool active = def.Worker.CurrentState(zero).Active;
                Check(zero.LabelShort + " (0 followers) qualifies for the house buff", active);

                List<Thought> thoughts = new List<Thought>();
                zero.needs?.mood?.thoughts?.situational?.AppendMoodThoughts(def, thoughts);
                Thought thought = thoughts.FirstOrDefault(t => t.def == def);
                float mood = thought?.MoodOffset() ?? 0f;
                Check(zero.LabelShort + " actually has the mood thought, matching the house buff",
                    thought != null && mood > 0f && Math.Abs(mood - (float)house.TotalMood) < 0.01f,
                    thought == null ? "thought missing" : "mood " + InfluencerUtility.FormatNumber(mood, "0.00") + " vs house " + InfluencerUtility.FormatNumber(house.TotalMood, "0.00"));
            }
            finally
            {
                house.Debug_SetPopularity(savedPopularity);
                if (forcedComp != null)
                {
                    forcedComp.followers = forcedSaved;
                }
            }
        }

        // ---- Rotations -----------------------------------------------------------

        private static void CheckRotations(Map map, List<Pawn> colonists)
        {
            Pawn tester = colonists.FirstOrDefault(p => !p.Downed && !p.InMentalState);
            if (tester == null)
            {
                Note("No able colonist on this map: skipped.");
                return;
            }
            if (!TryFindClearArea(map, tester, out IntVec3 center))
            {
                Note("No clear, reachable 5x5 area near " + tester.LabelShort + ": skipped. Clear some floor space and run again.");
                return;
            }
            Note("Test spot: " + center + ", tester: " + tester.LabelShort + ".");

            // The computer has no work giver: streaming follows the stream schedule,
            // so it is checked through the same rules the schedule and the
            // right-click order use (InfluencerUtility.StreamProblem).
            var stations = new (ThingDef def, WorkGiverDef giver, JobDef job)[]
            {
                (RimfluenceDefOf.Rimfluence_StreamerComputer, null, RimfluenceDefOf.Rimfluence_Stream),
                (RimfluenceDefOf.Rimfluence_ManagerDesk, RimfluenceDefOf.Rimfluence_PromoteWork, RimfluenceDefOf.Rimfluence_PromoteHouse),
                (RimfluenceDefOf.Rimfluence_EditorDesk, RimfluenceDefOf.Rimfluence_EditWork, RimfluenceDefOf.Rimfluence_EditContent),
            };

            InfluencerUtility.SelfCheckRunning = true;
            try
            {
                foreach (var station in stations)
                {
                    for (int r = 0; r < 4; r++)
                    {
                        CheckOneRotation(map, tester, center, station.def, station.giver, station.job, new Rot4(r));
                    }
                }
                Section("Stream schedule");
                CheckStreamSchedule(map, tester, center);
            }
            finally
            {
                InfluencerUtility.SelfCheckRunning = false;
            }
        }

        private static void CheckStreamSchedule(Map map, Pawn tester, IntVec3 center)
        {
            CompInfluencer comp = tester.Influencer();
            if (comp == null)
            {
                Note(tester.LabelShort + " has no follower data: skipped.");
                return;
            }
            int savedMask = comp.streamHourMask;
            Thing computer = ThingMaker.MakeThing(RimfluenceDefOf.Rimfluence_StreamerComputer);
            computer.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(computer, center, map, Rot4.North, WipeMode.Vanish);
            try
            {
                JobGiver_StreamOnSchedule giver = new JobGiver_StreamOnSchedule();
                int hour = GenLocalDate.HourOfDay(tester);

                comp.streamHourMask = 0;
                Check("With no stream hours, the schedule never sends " + tester.LabelShort + " to stream",
                    giver.GetPriority(tester) == 0f && giver.TryIssueJobPackage(tester, default(JobIssueParams)).Job == null);

                comp.streamHourMask = 1 << ((hour + 1) % 24);
                Check("Outside " + tester.LabelShort + "'s stream hours, the schedule stays idle", giver.GetPriority(tester) == 0f);

                comp.streamHourMask = 1 << hour;
                Need_Rest rest = tester.needs?.rest;
                if (rest != null && rest.CurLevel < Tuning.StreamScheduleMinRest)
                {
                    Note(tester.LabelShort + " is very tired, so the schedule yields to sleep: priority check skipped.");
                }
                else
                {
                    Check("During a stream hour the schedule outranks scheduled work (" + Tuning.StreamSchedulePriority + " > 9.0, below hungry 9.5)",
                        giver.GetPriority(tester) == Tuning.StreamSchedulePriority);
                }
                Job job = giver.TryIssueJobPackage(tester, default(JobIssueParams)).Job;
                Check("During a stream hour " + tester.LabelShort + " is given a stream job, with no cooldown",
                    job != null && job.def == RimfluenceDefOf.Rimfluence_Stream,
                    job == null ? "no job (" + (InfluencerUtility.StreamProblem(tester, computer, false) ?? "no reachable computer") + ")" : job.def.defName);

                // Ownership. ForceAdd/ForceRemove only touch the temporary test
                // computer, so nobody's real assignment changes.
                CompAssignableToPawn_StreamerComputer ownership = computer.TryGetComp<CompAssignableToPawn_StreamerComputer>();
                Pawn other = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p != tester);
                if (ownership == null)
                {
                    Check("Streamer computer can be assigned to a colonist", false, "no CompAssignableToPawn_StreamerComputer");
                }
                else
                {
                    if (other != null)
                    {
                        ownership.ForceAddPawn(other);
                        string problem = InfluencerUtility.StreamProblem(tester, computer, forced: true);
                        Job scheduled = giver.TryIssueJobPackage(tester, default(JobIssueParams)).Job;
                        Check("A computer assigned to " + other.LabelShort + " refuses " + tester.LabelShort + " (ordered and scheduled)",
                            problem != null && scheduled?.targetA.Thing != computer, problem ?? "no refusal");
                        ownership.ForceRemovePawn(other);
                    }
                    if (StreamerComputerOwnership.OwnedComputer(tester, null) == null)
                    {
                        ownership.ForceAddPawn(tester);
                        Job own = giver.TryIssueJobPackage(tester, default(JobIssueParams)).Job;
                        Check(tester.LabelShort + "'s schedule uses their own assigned computer",
                            own != null && own.targetA.Thing == computer, own == null ? "no job" : "picked " + own.targetA.Thing?.LabelShort);
                        ownership.ForceRemovePawn(tester);
                    }
                    else
                    {
                        Note(tester.LabelShort + " already owns a computer: own-computer check skipped.");
                    }
                }
            }
            finally
            {
                comp.streamHourMask = savedMask;
                if (!computer.Destroyed)
                {
                    computer.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static void CheckOneRotation(Map map, Pawn tester, IntVec3 center, ThingDef def, WorkGiverDef giver, JobDef jobDef, Rot4 rot)
        {
            Thing building = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            building.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(building, center, map, rot, WipeMode.Vanish);
            try
            {
                CellRect rect = building.OccupiedRect();
                IntVec3 ic = building.InteractionCell;
                List<string> problems = new List<string>();

                if (rect.Area != 3)
                {
                    problems.Add("footprint is " + rect.Area + " tiles, expected 3");
                }
                if (rect.Contains(ic))
                {
                    problems.Add("interaction cell is inside the building");
                }
                if (!rect.Cells.Any(c => (c - ic).LengthManhattan == 1))
                {
                    problems.Add("interaction cell is not next to the building");
                }
                if (!ic.Standable(map))
                {
                    problems.Add("interaction cell is not standable");
                }
                if (!tester.CanReach(building, PathEndMode.InteractionCell, Danger.Deadly))
                {
                    problems.Add(tester.LabelShort + " cannot reach the interaction cell");
                }
                if (giver == null)
                {
                    string streamProblem = InfluencerUtility.StreamProblem(tester, building, forced: true);
                    if (streamProblem != null)
                    {
                        problems.Add("cannot stream here (" + streamProblem + ")");
                    }
                }
                else
                {
                    WorkGiver_Scanner worker = (WorkGiver_Scanner)giver.Worker;
                    JobFailReason.Clear();
                    if (!worker.HasJobOnThing(tester, building, forced: true))
                    {
                        problems.Add("no job offered" + (JobFailReason.HaveReason ? " (" + JobFailReason.Reason + ")" : ""));
                    }
                    else
                    {
                        Job job = worker.JobOnThing(tester, building, forced: true);
                        if (job == null || job.def != jobDef)
                        {
                            problems.Add("wrong job: " + (job?.def?.defName ?? "null"));
                        }
                    }
                }
                Check(def.label + " facing " + rot.ToStringHuman() + " (interaction " + (ic - center).ToStringSafe() + ")", problems.Count == 0, string.Join("; ", problems));
            }
            finally
            {
                if (!building.Destroyed)
                {
                    building.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static void CheckPodcastSeating(Map map, List<Pawn> colonists)
        {
            Thing table = map.listerBuildings.allBuildingsColonist.FirstOrDefault(b => PodcastSeating.IsPodcastTable(b) && PodcastSeating.RoomOk(b, out _));
            if (table == null)
            {
                Note("No table inside an enclosed room on this map: skipped. Put a table and some chairs in a room to test podcast seating.");
                return;
            }
            PodcastSeating.RoomOk(table, out Room room);
            CellRect tableRect = table.OccupiedRect();
            List<PodcastSpot> spots = PodcastSeating.AllSpots(table);
            PodcastSeating.CountSpots(table, out int atTable, out int inRoom, out int standing);
            Note("Table at " + table.Position + ": " + atTable + " chairs at the table, " + inRoom + " other chairs, " + standing + " standing spots.");

            bool ordered = true;
            for (int i = 1; i < spots.Count; i++)
            {
                ordered &= spots[i].kind >= spots[i - 1].kind;
            }
            Check("Spots run chairs at the table, then other chairs in the room, then standing", ordered);
            Check("Every spot is inside the table's room and none is on the table",
                spots.All(sp => sp.cell.GetRoom(map) == room && !tableRect.Contains(sp.cell)));
            Check("No spot is listed twice", spots.Select(sp => sp.cell).Distinct().Count() == spots.Count);

            List<Pawn> lineup = colonists.Where(p => !p.Downed && !p.InMentalState).ToList();
            if (lineup.Count < 2)
            {
                Note("Needs 2 able colonists to test seat assignment.");
                return;
            }
            if (!PodcastSeating.TryAssignSeats(table, lineup, out List<IntVec3> seats, out string problem))
            {
                Note("Could not seat all " + lineup.Count + " colonists in this room (" + problem + "); the room is too small or busy, which the dialog reports the same way.");
                return;
            }
            Check("All " + lineup.Count + " participants get different spots", seats.Distinct().Count() == seats.Count);
            List<PodcastSpotKind> kinds = seats.Select(c => spots.First(sp => sp.cell == c).kind).ToList();
            bool chairsFirst = true;
            for (int i = 1; i < kinds.Count; i++)
            {
                chairsFirst &= kinds[i] >= kinds[i - 1];
            }
            Check("Participants take chairs before floor spots, the host first", chairsFirst, string.Join(", ", kinds));
        }

        private static bool TryFindClearArea(Map map, Pawn tester, out IntVec3 center)
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(tester.Position, 30f, useCenter: false))
            {
                if (IsClear(map, c, 2) && tester.CanReach(c, PathEndMode.OnCell, Danger.Deadly))
                {
                    center = c;
                    return true;
                }
            }
            center = IntVec3.Invalid;
            return false;
        }

        private static bool IsClear(Map map, IntVec3 center, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                    if (!c.InBounds(map) || c.Fogged(map) || !c.Standable(map) || map.thingGrid.ThingsListAtFast(c).Count > 0)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        // ---- Report helpers ------------------------------------------------------

        private static void Section(string title)
        {
            report.AppendLine().AppendLine("== " + title + " ==");
        }

        private static void Note(string text)
        {
            report.AppendLine("  - " + text);
        }

        private static void Check(string label, bool ok, string detail = null)
        {
            if (ok)
            {
                passed++;
            }
            else
            {
                failed++;
            }
            report.Append(ok ? "  PASS  " : "  FAIL  ").Append(label);
            if (!ok && !string.IsNullOrEmpty(detail))
            {
                report.Append(" -- ").Append(detail);
            }
            report.AppendLine();
        }
    }
}
