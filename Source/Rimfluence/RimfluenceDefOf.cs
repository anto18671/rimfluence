using RimWorld;
using Verse;

namespace Rimfluence
{
    [DefOf]
    public static class RimfluenceDefOf
    {
        public static ThingDef Rimfluence_StreamerComputer;
        public static ThingDef Rimfluence_ManagerDesk;
        public static ThingDef Rimfluence_EditorDesk;

        public static JobDef Rimfluence_Stream;
        public static JobDef Rimfluence_PromoteHouse;
        public static JobDef Rimfluence_EditContent;
        public static JobDef Rimfluence_PodcastHost;
        public static JobDef Rimfluence_PodcastGuest;

        public static WorkGiverDef Rimfluence_PromoteWork;
        public static WorkGiverDef Rimfluence_EditWork;

        public static ThoughtDef Rimfluence_HouseBuzz;

        static RimfluenceDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RimfluenceDefOf));
        }
    }
}
