using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rimfluence
{
    /// Runs once after all defs are loaded, before any game is created or loaded.
    [StaticConstructorOnStartup]
    public static class RimfluenceStartup
    {
        public static readonly Texture2D PodcastIcon = ContentFinder<Texture2D>.Get("UI/Rimfluence/Podcast");
        public static readonly Texture2D TicketsIcon = ContentFinder<Texture2D>.Get("UI/Rimfluence/Tickets");

        static RimfluenceStartup()
        {
            string tableError = Formulas.ValidateMilestoneTable();
            if (tableError != null)
            {
                Log.Error("[Rimfluence] Milestone table is invalid: " + tableError);
            }

            // Every humanlike race (vanilla and modded) gets the per-pawn follower data.
            // Pawns from older saves get the comp too: ThingWithComps rebuilds comps
            // from def.comps when it loads.
            int races = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.race == null || !def.race.Humanlike)
                {
                    continue;
                }
                if (def.comps == null)
                {
                    def.comps = new List<CompProperties>();
                }
                if (!def.comps.Any(c => c is CompProperties_Influencer))
                {
                    def.comps.Add(new CompProperties_Influencer());
                    races++;
                }
            }

            // Every table (vanilla and modded) can host a podcast.
            int tables = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.category != ThingCategory.Building || !def.IsTable)
                {
                    continue;
                }
                if (def.comps == null)
                {
                    def.comps = new List<CompProperties>();
                }
                if (!def.comps.Any(c => c is CompProperties_PodcastVenue))
                {
                    def.comps.Add(new CompProperties_PodcastVenue());
                    tables++;
                }
            }

            // The milestone bonus is a flat silver offset. It goes at the END of the
            // market value parts so health/age factors never scale it. Pawn market
            // value ignores ThingComp offsets, which is why this is a StatPart.
            AddMilestonePart(StatDefOf.MarketValue);
            AddMilestonePart(StatDefOf.MarketValueIgnoreHp);

            Log.Message("[Rimfluence] Ready: " + Tuning.Milestones.Length + " milestones, follower data on " + races + " humanlike race(s), podcasts on " + tables + " table type(s).");
        }

        private static void AddMilestonePart(StatDef stat)
        {
            if (stat.parts == null)
            {
                stat.parts = new List<StatPart>();
            }
            if (!stat.parts.Any(p => p is StatPart_InfluencerMilestone))
            {
                stat.parts.Add(new StatPart_InfluencerMilestone { parentStat = stat });
            }
        }
    }
}
