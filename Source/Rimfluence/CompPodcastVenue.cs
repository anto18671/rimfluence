using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Rimfluence
{
    public class CompProperties_PodcastVenue : CompProperties
    {
        public CompProperties_PodcastVenue()
        {
            compClass = typeof(CompPodcastVenue);
        }
    }

    /// On the streamer computer: a "Record podcast" button and a status line.
    public class CompPodcastVenue : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Rimfluence_RecordPodcastGizmo".Translate(),
                defaultDesc = "Rimfluence_RecordPodcastGizmoDesc".Translate(),
                icon = RimfluenceStartup.PodcastIcon,
                action = () => Find.WindowStack.Add(new Dialog_RecordPodcast(parent.Map, parent)),
            };
        }

        public override string CompInspectStringExtra()
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null)
            {
                return null;
            }
            PodcastSession session = house.ActiveSessionAt(parent);
            if (session != null)
            {
                return session.state == PodcastState.Recording
                    ? "Rimfluence_InspectRecording".Translate(session.host.LabelShort, session.guest.LabelShort, InfluencerUtility.FormatPercent(session.Progress))
                    : "Rimfluence_InspectGathering".Translate(session.host.LabelShort, session.guest.LabelShort);
            }
            int cooldown = house.PodcastCooldownTicksLeft;
            return cooldown > 0
                ? "Rimfluence_InspectPodcastCooldown".Translate(cooldown.ToStringTicksToPeriod())
                : "Rimfluence_InspectPodcastReady".Translate();
        }
    }
}
