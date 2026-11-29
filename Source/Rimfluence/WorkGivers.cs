using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// Shared checks for Rimfluence stations handed out through the Work tab.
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

    // Streaming and editing are not Work-tab jobs: they follow each pawn's
    // Rimfluence schedule (see RimfluenceSchedule.cs).

    /// Only the house leader works at a manager desk, and only while the ticket
    /// inbox has something in it.
    public class WorkGiver_HandleTickets : WorkGiver_RimfluenceStation
    {
        protected override ThingDef StationDef => RimfluenceDefOf.Rimfluence_ManagerDesk;
        protected override JobDef JobDef => RimfluenceDefOf.Rimfluence_HandleTicket;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (base.ShouldSkip(pawn, forced))
            {
                return true;
            }
            if (forced)
            {
                // A right-click order goes on to HasJobOnThing, which explains
                // why a non-leader (or an empty inbox) cannot work here.
                return false;
            }
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            return house == null || house.Leader != pawn || house.NextTicket == null;
        }

        protected override bool StationAvailable(Pawn pawn, Thing t, bool forced)
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            string problem = house == null ? (string)"Rimfluence_TicketNeedLeader".Translate() : house.TicketWorkProblem(pawn);
            if (problem != null)
            {
                JobFailReason.Is(problem);
                return false;
            }
            return true;
        }
    }
}
