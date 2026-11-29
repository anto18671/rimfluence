using RimWorld;
using Verse;

namespace Rimfluence
{
    /// The colony-wide house buff. Applies to every player colonist (on any map,
    /// in caravans too), whether or not they have ever streamed: it depends only
    /// on the house's popularity and the editor's bonus, never on followers.
    public class ThoughtWorker_HouseBuzz : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.IsColonist)
            {
                return false;
            }
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null || house.TotalMood <= 0.0)
            {
                return false;
            }
            return ThoughtState.ActiveAtStage(0);
        }
    }

    public class Thought_HouseBuzz : Thought_Situational
    {
        protected override float BaseMoodOffset => (float)(GameComponent_Rimfluence.Instance?.TotalMood ?? 0.0);

        public override string Description
        {
            get
            {
                GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
                string text = base.Description;
                if (house == null)
                {
                    return text;
                }
                text += "\n\n" + "Rimfluence_ThoughtBreakdownPopularity".Translate(InfluencerUtility.FormatMood(house.PopularityMood), InfluencerUtility.FormatCount(house.Popularity));
                if (house.EditActive)
                {
                    text += "\n" + "Rimfluence_ThoughtBreakdownEdit".Translate(InfluencerUtility.FormatMood(house.EditMood), house.LastEditorName ?? "?", house.EditTicksLeft.ToStringTicksToPeriod());
                }
                return text;
            }
        }
    }
}
