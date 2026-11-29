using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Rimfluence
{
    /// "Set owner" for the streamer computer (vanilla assign dialog, owner name
    /// drawn under the building, saved with the building, remembered while the
    /// computer is uninstalled). One owner per computer and one computer per
    /// colonist. Only the owner can stream at an assigned computer; colonists
    /// without their own computer use unassigned ones.
    public class CompAssignableToPawn_StreamerComputer : CompAssignableToPawn
    {
        public Pawn Owner => assignedPawns.Count > 0 ? assignedPawns[0] : null;

        protected override string GetAssignmentGizmoDesc()
        {
            return "Rimfluence_AssignComputerDesc".Translate();
        }

        public override AcceptanceReport CanAssignTo(Pawn pawn)
        {
            if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
            {
                return new AcceptanceReport("Rimfluence_PawnCannotTalk".Translate(pawn.LabelShort).CapitalizeFirst());
            }
            return AcceptanceReport.WasAccepted;
        }

        /// Makes the assign dialog say "Reassign" for colonists who already own a computer.
        public override bool AssignedAnything(Pawn pawn)
        {
            return StreamerComputerOwnership.OwnedComputer(pawn, null) != null;
        }

        public override void TryAssignPawn(Pawn pawn)
        {
            // One computer per colonist: taking this one releases any other.
            foreach (Thing other in StreamerComputerOwnership.AllComputers())
            {
                if (other != parent && other.TryGetComp<CompAssignableToPawn_StreamerComputer>() is CompAssignableToPawn_StreamerComputer comp && comp.assignedPawns.Contains(pawn))
                {
                    comp.TryUnassignPawn(pawn);
                }
            }
            // Single slot: the new owner replaces the old one.
            foreach (Pawn previous in assignedPawns.ToList())
            {
                if (previous != pawn)
                {
                    TryUnassignPawn(previous);
                }
            }
            base.TryAssignPawn(pawn);
        }

        /// Drops owners who died or left the colony, so their computer opens up.
        public void RemoveInvalidOwners()
        {
            foreach (Pawn p in assignedPawns.ToList())
            {
                if (p == null || p.Dead || p.Discarded || p.Faction != Faction.OfPlayer)
                {
                    ForceRemovePawn(p);
                }
            }
        }
    }

    public static class StreamerComputerOwnership
    {
        public static IEnumerable<Thing> AllComputers()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing t in map.listerThings.ThingsOfDef(RimfluenceDefOf.Rimfluence_StreamerComputer))
                {
                    yield return t;
                }
            }
        }

        public static Pawn OwnerOf(Thing computer)
        {
            return computer?.TryGetComp<CompAssignableToPawn_StreamerComputer>()?.Owner;
        }

        /// The computer this pawn owns, on the given map (or any map if null).
        public static Thing OwnedComputer(Pawn pawn, Map map)
        {
            IEnumerable<Thing> computers = map != null
                ? map.listerThings.ThingsOfDef(RimfluenceDefOf.Rimfluence_StreamerComputer)
                : AllComputers();
            foreach (Thing t in computers)
            {
                if (OwnerOf(t) == pawn)
                {
                    return t;
                }
            }
            return null;
        }

        /// Called periodically by the house component.
        public static void RemoveInvalidOwners()
        {
            foreach (Thing t in AllComputers())
            {
                t.TryGetComp<CompAssignableToPawn_StreamerComputer>()?.RemoveInvalidOwners();
            }
        }
    }
}
