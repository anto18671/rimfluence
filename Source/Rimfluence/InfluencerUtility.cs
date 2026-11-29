using System;
using System.Collections.Generic;
using System.Globalization;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    public static class InfluencerUtility
    {
        /// Set only while the dev-mode self-check runs, so it can test buildings
        /// that were spawned without a power connection.
        public static bool SelfCheckRunning;

        public static CompInfluencer Influencer(this Pawn pawn)
        {
            return pawn?.GetComp<CompInfluencer>();
        }

        // ---- Pawn inputs to the scaling rule ---------------------------------

        public static double BeautyOf(Pawn pawn)
        {
            return pawn.GetStatValue(StatDefOf.PawnBeauty);
        }

        /// Effective Social level with no Rimfluence cap. Vanilla clamps Level to
        /// 20; GetUnclampedLevel() keeps aptitude bonuses and levels that other
        /// mods push past 20, so the larger of the two is used.
        public static double SocialLevelOf(Pawn pawn)
        {
            return EffectiveLevel(pawn, SkillDefOf.Social);
        }

        public static double ArtisticLevelOf(Pawn pawn)
        {
            return EffectiveLevel(pawn, SkillDefOf.Artistic);
        }

        private static double EffectiveLevel(Pawn pawn, SkillDef skill)
        {
            SkillRecord record = pawn?.skills?.GetSkill(skill);
            if (record == null || record.TotallyDisabled)
            {
                return 0.0;
            }
            return Math.Max(record.Level, record.GetUnclampedLevel());
        }

        public static double StreamGainPreview(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            double followers = comp == null ? 0.0 : comp.followers;
            return Formulas.StreamFollowerGain(BeautyOf(pawn), SocialLevelOf(pawn), followers);
        }

        // ---- Applying results ------------------------------------------------

        /// Adds followers and announces the HIGHEST milestone crossed (a single
        /// gain can cross several thresholds; the bonus jumps straight there).
        public static void AddFollowers(Pawn pawn, double gain)
        {
            CompInfluencer comp = pawn.Influencer();
            if (comp == null || gain <= 0.0)
            {
                return;
            }
            int before = comp.MilestoneIndex;
            comp.followers += gain;
            int after = comp.MilestoneIndex;
            if (after > before)
            {
                Milestone reached = Tuning.Milestones[after];
                int crossed = after - before;
                string text = crossed > 1
                    ? "Rimfluence_MilestoneReachedMulti".Translate(pawn.LabelShort, (after + 1).ToString(), TierLabel(reached.tier), FormatCount(reached.followers), FormatCount(reached.totalMarketValueBonus), crossed.ToString())
                    : "Rimfluence_MilestoneReached".Translate(pawn.LabelShort, (after + 1).ToString(), TierLabel(reached.tier), FormatCount(reached.followers), FormatCount(reached.totalMarketValueBonus));
                Messages.Message(text, pawn, MessageTypeDefOf.PositiveEvent);
            }
        }

        /// Called exactly once per completed stream by JobDriver_Stream.
        public static void CompleteStream(Pawn pawn, Thing computer, double followersAtStart)
        {
            CompInfluencer comp = pawn.Influencer();
            if (comp == null)
            {
                return;
            }
            int silver = Formulas.StreamSilver(followersAtStart);
            double gain = Formulas.StreamFollowerGain(BeautyOf(pawn), SocialLevelOf(pawn), followersAtStart);

            AddFollowers(pawn, gain);
            comp.streamsCompleted++;
            comp.silverEarned += silver;
            SpawnSilver(silver, computer.InteractionCell, computer.Map);
            GameComponent_Rimfluence.Instance?.Notify_StreamCompleted(silver);

            Messages.Message(
                "Rimfluence_StreamFinished".Translate(pawn.LabelShort, FormatCount(gain), silver.ToString(), FormatCount(followersAtStart)),
                new LookTargets(pawn), MessageTypeDefOf.TaskCompletion);
        }

        public static void SpawnSilver(int amount, IntVec3 near, Map map)
        {
            if (amount <= 0 || map == null)
            {
                return;
            }
            int remaining = amount;
            while (remaining > 0)
            {
                Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                int count = Math.Min(remaining, silver.def.stackLimit);
                silver.stackCount = count;
                if (!GenPlace.TryPlaceThing(silver, near, map, ThingPlaceMode.Near))
                {
                    Log.Warning("[Rimfluence] Could not place " + count + " silver near " + near + ".");
                }
                remaining -= count;
            }
        }

        // ---- Buildings -------------------------------------------------------

        /// Null if the pawn can stream at this computer right now, otherwise a
        /// lower-case reason. Used by the stream schedule (forced = false) and
        /// by the right-click "Stream at" order (forced = true).
        public static string StreamProblem(Pawn pawn, Thing computer, bool forced)
        {
            if (computer == null || computer.def != RimfluenceDefOf.Rimfluence_StreamerComputer || !computer.Spawned || computer.Map != pawn.Map)
            {
                return "Rimfluence_PodcastNoVenue".Translate();
            }
            if (computer.Faction != pawn.Faction || computer.IsBurning())
            {
                return "Rimfluence_StreamUnavailable".Translate();
            }
            if (computer.IsForbidden(pawn))
            {
                return "Rimfluence_Forbidden".Translate();
            }
            Pawn owner = StreamerComputerOwnership.OwnerOf(computer);
            if (owner != null && owner != pawn)
            {
                return "Rimfluence_AssignedTo".Translate(owner.LabelShort);
            }
            if (!IsPowered(computer))
            {
                return "Rimfluence_NoPower".Translate();
            }
            if (GameComponent_Rimfluence.Instance?.ActiveSessionAt(computer) != null)
            {
                return "Rimfluence_ComputerBookedForPodcast".Translate();
            }
            if (pawn.Influencer() == null)
            {
                return "Rimfluence_StreamUnavailable".Translate();
            }
            if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
            {
                return "Rimfluence_PawnCannotTalk".Translate(pawn.LabelShort);
            }
            if (!pawn.CanReserve(computer, 1, -1, null, forced) || !pawn.CanReserveSittableOrSpot(computer.InteractionCell, forced))
            {
                Pawn user = computer.Map.reservationManager.FirstRespectedReserver(computer, pawn);
                return user != null
                    ? (string)"Rimfluence_StreamInUse".Translate(user.LabelShort)
                    : (string)"Rimfluence_StreamUnavailable".Translate();
            }
            if (!pawn.CanReach(computer, PathEndMode.InteractionCell, forced ? Danger.Deadly : Danger.Some))
            {
                return "Rimfluence_NoPath".Translate();
            }
            return null;
        }

        public static Job MakeStreamJob(Thing computer)
        {
            return JobMaker.MakeJob(RimfluenceDefOf.Rimfluence_Stream, computer);
        }

        public static bool IsPowered(Thing thing)
        {
            if (SelfCheckRunning)
            {
                return true;
            }
            CompPowerTrader power = thing.TryGetComp<CompPowerTrader>();
            return power == null || power.PowerOn;
        }

        /// The cell beside the host where the podcast guest sits: next to the
        /// interaction cell along the computer's long axis, so both pawns face
        /// the 3-tile computer. The axis rotates with the building.
        public static bool TryFindGuestCell(Thing venue, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (venue == null || !venue.Spawned)
            {
                return false;
            }
            Map map = venue.Map;
            IntVec3 hostCell = venue.InteractionCell;
            CellRect occupied = venue.OccupiedRect();
            IntVec3 axis = new IntVec3(1, 0, 0).RotatedBy(venue.Rotation);

            List<IntVec3> candidates = new List<IntVec3> { hostCell + axis, hostCell - axis };
            for (int i = 0; i < 8; i++)
            {
                candidates.Add(hostCell + GenAdj.AdjacentCells[i]);
            }
            foreach (IntVec3 c in candidates)
            {
                if (c != hostCell && c.InBounds(map) && !occupied.Contains(c) && c.Standable(map) && c.GetDoor(map) == null)
                {
                    cell = c;
                    return true;
                }
            }
            return false;
        }

        // ---- Colonists -------------------------------------------------------

        /// Every free player colonist, wherever they are, including colonists
        /// with zero followers. Returns a new list sorted by followers, then name.
        public static List<Pawn> AllColonists()
        {
            List<Pawn> list = new List<Pawn>(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoCryptosleep);
            list.SortBy(p => -(p.Influencer()?.followers ?? 0.0), p => p.LabelShort);
            return list;
        }

        // ---- Formatting ------------------------------------------------------

        public static string FormatCount(double value)
        {
            return Math.Floor(value).ToString("#,##0", CultureInfo.InvariantCulture);
        }

        public static string FormatNumber(double value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        public static string FormatMood(double value)
        {
            return (value >= 0 ? "+" : "") + value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        public static string FormatPercent(double fraction)
        {
            return (fraction * 100.0).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        /// "18:00-22:00, 02:00-03:00" style summary of a stream schedule.
        public static string ScheduleSummary(CompInfluencer comp)
        {
            List<string> ranges = new List<string>();
            int h = 0;
            while (h < 24)
            {
                if (!comp.IsStreamHour(h))
                {
                    h++;
                    continue;
                }
                int start = h;
                while (h < 24 && comp.IsStreamHour(h))
                {
                    h++;
                }
                ranges.Add(start.ToString("00", CultureInfo.InvariantCulture) + ":00-" + (h % 24).ToString("00", CultureInfo.InvariantCulture) + ":00");
            }
            return string.Join(", ", ranges);
        }

        public static string TierLabel(int tier)
        {
            return ("Rimfluence_Tier" + tier).Translate();
        }
    }
}
