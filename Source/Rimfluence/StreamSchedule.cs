using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// Patched into the colonist need/work priority sorter (MainColonistBehaviorCore,
    /// see Patches/ThinkTree_Rimfluence.xml). During one of the pawn's stream
    /// hours it outranks vanilla scheduled work, so the pawn streams back-to-back.
    /// A pawn who owns a computer on this map streams only there; everyone else
    /// uses the nearest free unassigned computer. Hungry pawns still eat first
    /// (9.5) and very tired pawns go to bed. If no computer is usable, the pawn
    /// falls back to its normal behaviour for that moment.
    public class JobGiver_StreamOnSchedule : ThinkNode_JobGiver
    {
        public override float GetPriority(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            if (comp == null || !comp.IsStreamTimeNow)
            {
                return 0f;
            }
            Need_Rest rest = pawn.needs?.rest;
            if (rest != null && rest.CurLevel < Tuning.StreamScheduleMinRest)
            {
                return 0f;
            }
            return Tuning.StreamSchedulePriority;
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            CompInfluencer comp = pawn.Influencer();
            if (!pawn.Spawned || comp == null || !comp.IsStreamTimeNow)
            {
                return null;
            }
            Thing owned = StreamerComputerOwnership.OwnedComputer(pawn, pawn.Map);
            if (owned != null)
            {
                return InfluencerUtility.StreamProblem(pawn, owned, forced: false) == null ? InfluencerUtility.MakeStreamJob(owned) : null;
            }
            Thing computer = GenClosest.ClosestThingReachable(
                pawn.Position,
                pawn.Map,
                ThingRequest.ForDef(RimfluenceDefOf.Rimfluence_StreamerComputer),
                PathEndMode.InteractionCell,
                TraverseParms.For(pawn),
                validator: t => StreamerComputerOwnership.OwnerOf(t) == null && InfluencerUtility.StreamProblem(pawn, t, forced: false) == null);
            return computer == null ? null : InfluencerUtility.MakeStreamJob(computer);
        }
    }

    /// Right-click a streamer computer with a colonist selected: "Stream at ...".
    /// A player order works at any hour, regardless of the stream schedule.
    public class FloatMenuOptionProvider_Stream : FloatMenuOptionProvider
    {
        protected override bool Drafted => false;

        protected override bool Undrafted => true;

        protected override bool Multiselect => false;

        protected override FloatMenuOption GetSingleOptionFor(Thing clickedThing, FloatMenuContext context)
        {
            if (clickedThing.def != RimfluenceDefOf.Rimfluence_StreamerComputer)
            {
                return null;
            }
            Pawn pawn = context.FirstSelectedPawn;
            if (pawn == null || !pawn.IsColonist || pawn.Influencer() == null)
            {
                return null;
            }
            string problem = InfluencerUtility.StreamProblem(pawn, clickedThing, forced: true);
            if (problem != null)
            {
                return new FloatMenuOption("Rimfluence_CannotStream".Translate(clickedThing.LabelShort, problem.CapitalizeFirst()), null);
            }
            if (pawn.CurJobDef == RimfluenceDefOf.Rimfluence_Stream && pawn.CurJob.targetA.Thing == clickedThing)
            {
                return new FloatMenuOption("Rimfluence_AlreadyStreaming".Translate(pawn.LabelShort), null);
            }
            FloatMenuOption option = new FloatMenuOption("Rimfluence_StreamAt".Translate(clickedThing.LabelShort), () =>
            {
                pawn.jobs.TryTakeOrderedJob(InfluencerUtility.MakeStreamJob(clickedThing), JobTag.Misc);
            });
            return FloatMenuUtility.DecoratePrioritizedTask(option, pawn, clickedThing);
        }
    }
}
