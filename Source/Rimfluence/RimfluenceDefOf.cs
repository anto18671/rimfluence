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
        public static JobDef Rimfluence_HandleTicket;
        public static JobDef Rimfluence_EditContent;
        public static JobDef Rimfluence_PodcastHost;
        public static JobDef Rimfluence_PodcastGuest;

        public static WorkTypeDef Rimfluence_Managing;
        public static WorkGiverDef Rimfluence_TicketWork;

        public static ThoughtDef Rimfluence_HouseBuzz;

        public static MainButtonDef Rimfluence;

        static RimfluenceDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(RimfluenceDefOf));
        }
    }
}
