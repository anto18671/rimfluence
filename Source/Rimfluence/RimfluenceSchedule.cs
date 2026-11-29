using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// Patched into the colonist need/work priority sorter (MainColonistBehaviorCore,
    /// see Patches/ThinkTree_Rimfluence.xml). During one of the pawn's Stream or
    /// Edit hours it outranks vanilla scheduled work, so the pawn streams (or
    /// edits) back-to-back. A pawn who owns a station of that kind on this map
    /// uses only that one; everyone else uses the nearest free unassigned one.
    /// Hungry pawns still eat first (9.5) and very tired pawns go to bed. If no
    /// station is usable, the pawn falls back to its normal behaviour for that moment.
    public class JobGiver_RimfluenceSchedule : ThinkNode_JobGiver
    {
        public override float GetPriority(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            if (comp == null || comp.CurrentActivity == ScheduleActivity.Off)
            {
                return 0f;
            }
            Need_Rest rest = pawn.needs?.rest;
            if (rest != null && rest.CurLevel < Tuning.ScheduleMinRest)
            {
                return 0f;
            }
            return Tuning.SchedulePriority;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            if (!pawn.Spawned || comp == null)
            {
                return null;
            }
            ThingDef def = InfluencerUtility.StationFor(comp.CurrentActivity);
            if (def == null)
            {
                return null;
            }
            Thing owned = StationOwnership.OwnedStation(pawn, def, pawn.Map);
            if (owned != null)
            {
                return InfluencerUtility.StationProblem(pawn, owned, def, forced: false) == null ? InfluencerUtility.MakeStationJob(owned) : null;
            }
            Thing station = GenClosest.ClosestThingReachable(
                pawn.Position,
                pawn.Map,
                ThingRequest.ForDef(def),
                PathEndMode.InteractionCell,
                TraverseParms.For(pawn),
                validator: t => StationOwnership.OwnerOf(t) == null && InfluencerUtility.StationProblem(pawn, t, def, forced: false) == null);
            return station == null ? null : InfluencerUtility.MakeStationJob(station);
        }
    }

    /// Right-click a streamer computer or an editor desk with a colonist
    /// selected: "Stream at ..." / "Edit content at ...". A player order works
    /// at any hour, regardless of the schedule.
    public class FloatMenuOptionProvider_ScheduledStation : FloatMenuOptionProvider
    {
        protected override bool Drafted => false;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            ThingDef def = clickedThing.def;
            bool isComputer = def == RimfluenceDefOf.Rimfluence_StreamerComputer;
            if (!isComputer && def != RimfluenceDefOf.Rimfluence_EditorDesk)
            {
                return null;
            }
            Pawn pawn = context.FirstSelectedPawn;
            if (pawn == null || !pawn.IsColonist || pawn.Influencer() == null)
            {
                return null;
            }
            string problem = InfluencerUtility.StationProblem(pawn, clickedThing, def, forced: true);
            if (problem != null)
            {
                return new FloatMenuOption(
                    isComputer
                        ? "Rimfluence_CannotStream".Translate(clickedThing.LabelShort, problem.CapitalizeFirst())
                        : "Rimfluence_CannotEdit".Translate(clickedThing.LabelShort, problem.CapitalizeFirst()),
                    null);
            }
            Job job = InfluencerUtility.MakeStationJob(clickedThing);
            if (pawn.CurJobDef == job.def && pawn.CurJob.targetA.Thing == clickedThing)
            {
                return new FloatMenuOption(
                    isComputer
                        ? "Rimfluence_AlreadyStreaming".Translate(pawn.LabelShort)
                        : "Rimfluence_AlreadyEditing".Translate(pawn.LabelShort),
                    null);
            }
            FloatMenuOption option = new FloatMenuOption(
                isComputer ? "Rimfluence_StreamAt".Translate(clickedThing.LabelShort) : "Rimfluence_EditAt".Translate(clickedThing.LabelShort),
                () => pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc));
            return FloatMenuUtility.DecoratePrioritizedTask(option, pawn, clickedThing);
        }
    }
}
