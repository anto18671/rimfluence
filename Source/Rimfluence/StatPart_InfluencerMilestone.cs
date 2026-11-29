using RimWorld;
using Verse;

namespace Rimfluence
{
    /// Adds the pawn's milestone bonus (silver) to its market value. Only the pawn
    /// whose followers reached the milestone is affected.
    public class StatPart_InfluencerMilestone : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            int bonus = BonusFor(req);
            if (bonus > 0)
            {
                val += bonus;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!(req.Thing is Pawn pawn))
            {
                return null;
            }
            CompInfluencer comp = pawn.Influencer();
            if (comp == null || comp.MarketValueBonus <= 0)
            {
                return null;
            }
            return "Rimfluence_StatExplanation".Translate(
                comp.MilestoneNumber.ToString(),
                InfluencerUtility.FormatCount(comp.followers),
                InfluencerUtility.FormatCount(comp.MarketValueBonus));
        }

        private static int BonusFor(StatRequest req)
        {
            if (!req.HasThing || !(req.Thing is Pawn pawn))
            {
                return 0;
            }
            CompInfluencer comp = pawn.Influencer();
            return comp == null ? 0 : comp.MarketValueBonus;
        }
    }
}
