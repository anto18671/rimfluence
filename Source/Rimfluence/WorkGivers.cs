using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// Shared checks for the three Rimfluence stations.
    public abstract class WorkGiver_RimfluenceStation : WorkGiver_Scanner
    {
        protected abstract ThingDef StationDef { get; }

        protected abstract JobDef JobDef { get; }

        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(StationDef);

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override Danger MaxPathDanger(Pawn pawn) => Danger.Some;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            return pawn.Map == null || pawn.Map.listerThings.ThingsOfDef(StationDef).Count == 0 || pawn.Influencer() == null;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (t.def != StationDef || t.Faction != pawn.Faction || t.IsForbidden(pawn) || t.IsBurning())
            {
                return false;
            }
            if (!StationAvailable(pawn, t, forced))
            {
                return false;
            }
            if (!pawn.CanReserve(t, 1, -1, null, forced) || !pawn.CanReserveSittableOrSpot(t.InteractionCell, forced))
            {
                return false;
            }
            return true;
        }

        /// Station-specific rules; set JobFailReason when returning false.
        protected virtual bool StationAvailable(Pawn pawn, Thing t, bool forced) => true;

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return JobMaker.MakeJob(JobDef, t);
        }
    }

    // Streaming is not a Work-tab job: it follows each pawn's stream schedule
    // (see StreamSchedule.cs).

    public class WorkGiver_PromoteHouse : WorkGiver_RimfluenceStation
    {
        protected override ThingDef StationDef => RimfluenceDefOf.Rimfluence_ManagerDesk;
        protected override JobDef JobDef => RimfluenceDefOf.Rimfluence_PromoteHouse;
    }

    public class WorkGiver_EditContent : WorkGiver_RimfluenceStation
    {
        protected override ThingDef StationDef => RimfluenceDefOf.Rimfluence_EditorDesk;
        protected override JobDef JobDef => RimfluenceDefOf.Rimfluence_EditContent;

        protected override bool StationAvailable(Pawn pawn, Thing t, bool forced)
        {
            // Unforced editing only when the current edit is about to run out.
            // A player-ordered edit always goes ahead (and replaces the bonus).
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (!forced && house != null && house.EditTicksLeft > Tuning.EditRefreshWindowTicks)
            {
                JobFailReason.Is("Rimfluence_ContentStillFresh".Translate(house.EditTicksLeft.ToStringTicksToPeriod()));
                return false;
            }
            return true;
        }
    }
}
