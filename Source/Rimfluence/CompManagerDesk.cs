using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Rimfluence
{
    public class CompProperties_ManagerDesk : CompProperties
    {
        public CompProperties_ManagerDesk()
        {
            compClass = typeof(CompManagerDesk);
        }
    }

    /// The house manager desk belongs to whoever leads the house: their name is
    /// drawn under it, its inspect pane shows the ticket inbox, and its button
    /// opens the Tickets view of the Rimfluence tab.
    public class CompManagerDesk : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned)
            {
                yield break;
            }
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            yield return new Command_Action
            {
                defaultLabel = "Rimfluence_TicketsGizmo".Translate((house?.TicketCount ?? 0).ToString()),
                defaultDesc = "Rimfluence_TicketsGizmoDesc".Translate(),
                icon = RimfluenceStartup.TicketsIcon,
                action = () => MainTabWindow_Rimfluence.OpenTickets(),
            };
        }

        public override string CompInspectStringExtra()
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null || parent.Faction != Faction.OfPlayer)
            {
                return null;
            }
            if (house.Leader == null)
            {
                return "Rimfluence_DeskNoLeader".Translate();
            }
            string text = "Rimfluence_DeskLeader".Translate(house.Leader.LabelShort, house.TicketCount.ToString());
            HouseTicket working = house.TicketInProgress;
            HouseTicket next = working ?? house.NextTicket;
            if (next != null)
            {
                text += "\n" + (working != null
                    ? "Rimfluence_DeskWorking".Translate(next.Label)
                    : "Rimfluence_DeskNext".Translate(next.Label, next.TicksLeft.ToStringTicksToPeriod()));
            }
            return text;
        }

        public override void DrawGUIOverlay()
        {
            if (Find.CameraDriver.CurrentZoom != CameraZoomRange.Closest || parent.Faction != Faction.OfPlayer)
            {
                return;
            }
            Pawn leader = GameComponent_Rimfluence.Instance?.Leader;
            GenMapUI.DrawThingLabel(parent, leader != null ? leader.LabelShort : (string)"Rimfluence_DeskNoLeaderShort".Translate(), GenMapUI.DefaultThingLabelColor);
        }
    }
}
