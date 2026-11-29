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

    /// Added at startup to every table (vanilla and modded): a "Record podcast"
    /// button, plus a status line while an episode is happening at this table.
    public class CompPodcastVenue : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer || !parent.Spawned)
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
            PodcastSession session = GameComponent_Rimfluence.Instance?.ActiveSessionAt(parent);
            if (session == null)
            {
                return null;
            }
            string host = session.Host?.LabelShort ?? "?";
            return session.state == PodcastState.Recording
                ? "Rimfluence_InspectRecording".Translate(host, session.GuestCount.ToString(), InfluencerUtility.FormatPercent(session.Progress))
                : "Rimfluence_InspectGathering".Translate(host, session.GuestCount.ToString());
        }
    }
}
