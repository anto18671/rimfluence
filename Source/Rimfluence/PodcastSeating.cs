using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    public enum PodcastSpotKind
    {
        ChairAtTable = 0,   // a chair touching the table's side
        ChairInRoom = 1,    // any other chair in the same room
        Standing = 2,       // open floor in the room
    }

    public struct PodcastSpot
    {
        public IntVec3 cell;
        public PodcastSpotKind kind;
        public Thing chair;   // the sittable building, if any
    }

    /// Seating for a podcast: the episode takes the whole room the table is in.
    /// Participants take chairs at the table first, then any other chair in the
    /// room, then stand in the room, always preferring spots closer to the table.
    public static class PodcastSeating
    {
        public static bool IsPodcastTable(Thing t)
        {
            return t != null && t.def.IsTable && t.def.category == ThingCategory.Building;
        }

        /// The table must stand in an enclosed, indoor room.
        public static bool RoomOk(Thing table, out Room room)
        {
            room = table != null && table.Spawned ? table.GetRoom() : null;
            return room != null && room.ProperRoom && !room.PsychologicallyOutdoors;
        }

        /// Every candidate spot in the table's room, best first.
        public static List<PodcastSpot> AllSpots(Thing table)
        {
            List<PodcastSpot> result = new List<PodcastSpot>();
            if (!RoomOk(table, out Room room))
            {
                return result;
            }
            Map map = table.Map;
            CellRect tableRect = table.OccupiedRect();
            List<PodcastSpot> atTable = new List<PodcastSpot>();
            List<PodcastSpot> inRoom = new List<PodcastSpot>();
            List<PodcastSpot> standing = new List<PodcastSpot>();

            foreach (IntVec3 c in room.Cells)
            {
                if (c.Fogged(map) || tableRect.Contains(c))
                {
                    continue;
                }
                Building edifice = c.GetEdifice(map);
                if (edifice != null && edifice.def.building != null && edifice.def.building.isSittable)
                {
                    // Thrones belong to their owner; single-seat chairs count once.
                    if (edifice.TryGetComp<CompAssignableToPawn_Throne>() != null)
                    {
                        continue;
                    }
                    if (!edifice.def.building.multiSittable && c != edifice.Position)
                    {
                        continue;
                    }
                    PodcastSpot spot = new PodcastSpot { cell = c, chair = edifice };
                    if (TouchesSide(c, tableRect))
                    {
                        spot.kind = PodcastSpotKind.ChairAtTable;
                        atTable.Add(spot);
                    }
                    else
                    {
                        spot.kind = PodcastSpotKind.ChairInRoom;
                        inRoom.Add(spot);
                    }
                    continue;
                }
                if (edifice != null || !c.Standable(map) || c.GetDoor(map) != null)
                {
                    continue;
                }
                standing.Add(new PodcastSpot { cell = c, kind = PodcastSpotKind.Standing });
            }

            SortByDistance(atTable, tableRect);
            SortByDistance(inRoom, tableRect);
            SortByDistance(standing, tableRect);
            result.AddRange(atTable);
            result.AddRange(inRoom);
            result.AddRange(standing);
            return result;
        }

        public static void CountSpots(Thing table, out int atTable, out int inRoom, out int standing)
        {
            atTable = inRoom = standing = 0;
            foreach (PodcastSpot spot in AllSpots(table))
            {
                switch (spot.kind)
                {
                    case PodcastSpotKind.ChairAtTable: atTable++; break;
                    case PodcastSpotKind.ChairInRoom: inRoom++; break;
                    default: standing++; break;
                }
            }
        }

        /// Gives each participant (host first) the best free spot they can
        /// reserve and reach. Fails if the room runs out of spots.
        public static bool TryAssignSeats(Thing table, List<Pawn> participants, out List<IntVec3> seats, out string problem)
        {
            seats = new List<IntVec3>();
            problem = null;
            if (!RoomOk(table, out _))
            {
                problem = "Rimfluence_PodcastNotInRoom".Translate();
                return false;
            }
            List<PodcastSpot> spots = AllSpots(table);
            HashSet<Thing> takenChairs = new HashSet<Thing>();
            HashSet<IntVec3> takenCells = new HashSet<IntVec3>();
            foreach (Pawn pawn in participants)
            {
                bool found = false;
                foreach (PodcastSpot spot in spots)
                {
                    bool singleSeat = spot.chair != null && !spot.chair.def.building.multiSittable;
                    if (takenCells.Contains(spot.cell) || (singleSeat && takenChairs.Contains(spot.chair)))
                    {
                        continue;
                    }
                    if (!pawn.CanReserveSittableOrSpot(spot.cell) || !pawn.CanReach(spot.cell, PathEndMode.OnCell, Danger.Deadly))
                    {
                        continue;
                    }
                    takenCells.Add(spot.cell);
                    if (singleSeat)
                    {
                        takenChairs.Add(spot.chair);
                    }
                    seats.Add(spot.cell);
                    found = true;
                    break;
                }
                if (!found)
                {
                    problem = "Rimfluence_PodcastNotEnoughSpots".Translate(participants.Count.ToString(), seats.Count.ToString());
                    return false;
                }
            }
            return true;
        }

        /// A chair "at the table" touches one of the table's sides (not a corner).
        private static bool TouchesSide(IntVec3 c, CellRect rect)
        {
            if (rect.Contains(c) || !rect.ExpandedBy(1).Contains(c))
            {
                return false;
            }
            bool alongX = c.x >= rect.minX && c.x <= rect.maxX;
            bool alongZ = c.z >= rect.minZ && c.z <= rect.maxZ;
            return alongX || alongZ;
        }

        private static void SortByDistance(List<PodcastSpot> spots, CellRect rect)
        {
            spots.Sort((a, b) =>
            {
                int byDistance = (a.cell - rect.ClosestCellTo(a.cell)).LengthHorizontalSquared
                    .CompareTo((b.cell - rect.ClosestCellTo(b.cell)).LengthHorizontalSquared);
                if (byDistance != 0)
                {
                    return byDistance;
                }
                return a.cell.x != b.cell.x ? a.cell.x.CompareTo(b.cell.x) : a.cell.z.CompareTo(b.cell.z);
            });
        }
    }
}
