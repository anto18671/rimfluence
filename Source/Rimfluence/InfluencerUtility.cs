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

        public static double CollabGainPreview(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            double followers = comp == null ? 0.0 : comp.followers;
            return Formulas.CollabFollowerGain(BeautyOf(pawn), SocialLevelOf(pawn), followers);
        }

        public static double ShoutoutGainPreview(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            double followers = comp == null ? 0.0 : comp.followers;
            return Formulas.ShoutoutFollowerGain(BeautyOf(pawn), SocialLevelOf(pawn), followers);
        }

        /// Followers of every colonist added together (merch sales).
        public static double CombinedFollowers()
        {
            double total = 0.0;
            foreach (Pawn p in AllColonists())
            {
                total += Math.Max(0.0, p.Influencer()?.followers ?? 0.0);
            }
            return total;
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
                string bonus = FormatCount(comp.MarketValueBonus);
                string text = crossed > 1
                    ? "Rimfluence_MilestoneReachedMulti".Translate(pawn.LabelShort, (after + 1).ToString(), TierLabel(reached.tier), FormatCount(reached.followers), bonus, crossed.ToString())
                    : "Rimfluence_MilestoneReached".Translate(pawn.LabelShort, (after + 1).ToString(), TierLabel(reached.tier), FormatCount(reached.followers), bonus);
                Messages.Message(text, pawn, MessageTypeDefOf.PositiveEvent);
            }
        }

        /// Takes followers away (never below 0) and returns how many were lost.
        /// The market value bonus follows the new count on its own.
        public static double RemoveFollowers(Pawn pawn, double loss)
        {
            CompInfluencer comp = pawn.Influencer();
            if (comp == null || loss <= 0.0)
            {
                return 0.0;
            }
            double removed = Math.Min(Math.Max(0.0, comp.followers), loss);
            comp.followers -= removed;
            return removed;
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

        /// The station a schedule activity uses, or null for Off.
        public static ThingDef StationFor(ScheduleActivity activity)
        {
            switch (activity)
            {
                case ScheduleActivity.Stream:
                    return RimfluenceDefOf.Rimfluence_StreamerComputer;
                case ScheduleActivity.Edit:
                    return RimfluenceDefOf.Rimfluence_EditorDesk;
                default:
                    return null;
            }
        }

        /// Null if this pawn's body and skills allow using this kind of station,
        /// otherwise a lower-case reason. Streaming needs Talking; editing needs
        /// Manipulation, Sight and Artistic work.
        public static string CapabilityProblem(Pawn pawn, ThingDef stationDef)
        {
            if (stationDef == RimfluenceDefOf.Rimfluence_EditorDesk)
            {
                foreach (PawnCapacityDef capacity in new[] { PawnCapacityDefOf.Manipulation, PawnCapacityDefOf.Sight })
                {
                    if (!pawn.health.capacities.CapableOf(capacity))
                    {
                        return "Rimfluence_PawnMissingCapacity".Translate(pawn.LabelShort, capacity.label);
                    }
                }
                if (pawn.WorkTagIsDisabled(WorkTags.Artistic))
                {
                    return "Rimfluence_PawnIncapableArtistic".Translate(pawn.LabelShort);
                }
                return null;
            }
            if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
            {
                return "Rimfluence_PawnCannotTalk".Translate(pawn.LabelShort);
            }
            return null;
        }

        /// Null if the pawn can use this streamer computer or editor desk right
        /// now, otherwise a lower-case reason. Used by the schedule (forced =
        /// false) and by the right-click "Stream at" / "Edit content at" orders
        /// (forced = true).
        public static string StationProblem(Pawn pawn, Thing station, ThingDef expectedDef, bool forced)
        {
            if (station == null || station.def != expectedDef || !station.Spawned || station.Map != pawn.Map)
            {
                return "Rimfluence_WrongStation".Translate(expectedDef.label);
            }
            if (station.Faction != pawn.Faction || station.IsBurning())
            {
                return "Rimfluence_StreamUnavailable".Translate();
            }
            if (station.IsForbidden(pawn))
            {
                return "Rimfluence_Forbidden".Translate();
            }
            Pawn owner = StationOwnership.OwnerOf(station);
            if (owner != null && owner != pawn)
            {
                return "Rimfluence_AssignedTo".Translate(owner.LabelShort);
            }
            if (!IsPowered(station))
            {
                return "Rimfluence_NoPower".Translate();
            }
            if (pawn.Influencer() == null)
            {
                return "Rimfluence_StreamUnavailable".Translate();
            }
            string capability = CapabilityProblem(pawn, expectedDef);
            if (capability != null)
            {
                return capability;
            }
            if (!pawn.CanReserve(station, 1, -1, null, forced) || !pawn.CanReserveSittableOrSpot(station.InteractionCell, forced))
            {
                Pawn user = station.Map.reservationManager.FirstRespectedReserver(station, pawn);
                return user != null
                    ? (string)"Rimfluence_StreamInUse".Translate(user.LabelShort)
                    : (string)"Rimfluence_StreamUnavailable".Translate();
            }
            if (!pawn.CanReach(station, PathEndMode.InteractionCell, forced ? Danger.Deadly : Danger.Some))
            {
                return "Rimfluence_NoPath".Translate();
            }
            return null;
        }

        /// Stream job for a computer, edit job for an editor desk.
        public static Job MakeStationJob(Thing station)
        {
            JobDef def = station.def == RimfluenceDefOf.Rimfluence_EditorDesk ? RimfluenceDefOf.Rimfluence_EditContent : RimfluenceDefOf.Rimfluence_Stream;
            return JobMaker.MakeJob(def, station);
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

        /// "18:00-22:00, 02:00-03:00" style summary of one activity's hours.
        public static string ScheduleSummary(CompInfluencer comp, ScheduleActivity activity)
        {
            List<string> ranges = new List<string>();
            int h = 0;
            while (h < 24)
            {
                if (comp.ActivityAt(h) != activity)
                {
                    h++;
                    continue;
                }
                int start = h;
                while (h < 24 && comp.ActivityAt(h) == activity)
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
