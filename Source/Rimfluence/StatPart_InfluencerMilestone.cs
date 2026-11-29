using RimWorld;
using Verse;

namespace Rimfluence
{
    /// Adds a silver bonus to the pawn's market value based on its followers.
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
            int bonus = comp?.MarketValueBonus ?? 0;
            if (bonus <= 0)
            {
                return null;
            }
            return "Rimfluence_StatExplanation".Translate(
                InfluencerUtility.FormatCount(comp.followers),
                InfluencerUtility.FormatCount(bonus));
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
