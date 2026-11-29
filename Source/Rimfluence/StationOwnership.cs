using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Rimfluence
{
    /// "Set owner" for the streamer computer and the editor desk (vanilla assign
    /// dialog, owner name drawn under the building, saved with the building,
    /// remembered while it is uninstalled). One owner per station, and each
    /// colonist owns at most one station of each kind: one computer and one
    /// editor desk. Only the owner can use an assigned station; colonists
    /// without their own use unassigned ones.
    public class CompAssignableToPawn_Station : CompAssignableToPawn
    {
        public Pawn Owner => assignedPawns.Count > 0 ? assignedPawns[0] : null;

        protected override string GetAssignmentGizmoDesc()
        {
            return parent.def == RimfluenceDefOf.Rimfluence_EditorDesk
                ? "Rimfluence_AssignEditorDeskDesc".Translate()
                : "Rimfluence_AssignComputerDesc".Translate();
        }

        public override AcceptanceReport CanAssignTo(Pawn pawn)
        {
            string problem = InfluencerUtility.CapabilityProblem(pawn, parent.def);
            return problem == null ? AcceptanceReport.WasAccepted : new AcceptanceReport(problem.CapitalizeFirst());
        }

        /// Makes the assign dialog say "Reassign" for colonists who already own one of these.
        public override bool AssignedAnything(Pawn pawn)
        {
            return StationOwnership.OwnedStation(pawn, parent.def, null) != null;
        }

        public override void TryAssignPawn(Pawn pawn)
        {
            // One station of each kind per colonist: taking this one releases any other.
            foreach (Thing other in StationOwnership.AllStations(parent.def))
            {
                if (other != parent && other.TryGetComp<CompAssignableToPawn_Station>() is CompAssignableToPawn_Station comp && comp.assignedPawns.Contains(pawn))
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

        /// Drops owners who died or left the colony, so their station opens up.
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

    public static class StationOwnership
    {
        /// The two stations that can have an owner.
        public static IEnumerable<ThingDef> OwnableDefs
        {
            get
            {
                yield return RimfluenceDefOf.Rimfluence_StreamerComputer;
                yield return RimfluenceDefOf.Rimfluence_EditorDesk;
            }
        }

        public static IEnumerable<Thing> AllStations(ThingDef def)
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing t in map.listerThings.ThingsOfDef(def))
                {
                    yield return t;
                }
            }
        }

        public static Pawn OwnerOf(Thing station)
        {
            return station?.TryGetComp<CompAssignableToPawn_Station>()?.Owner;
        }

        /// The station of this kind that the pawn owns, on the given map (or any map if null).
        public static Thing OwnedStation(Pawn pawn, ThingDef def, Map map)
        {
            IEnumerable<Thing> stations = map != null ? map.listerThings.ThingsOfDef(def) : AllStations(def);
            foreach (Thing t in stations)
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
            foreach (ThingDef def in OwnableDefs)
            {
                foreach (Thing t in AllStations(def))
                {
                    t.TryGetComp<CompAssignableToPawn_Station>()?.RemoveInvalidOwners();
                }
            }
        }
    }
}
