using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace Rimfluence
{
    public sealed class QuestNode_Root_InfluencerJoin : QuestNode_Root_WandererJoin_WalkIn
    {
        public override Pawn GeneratePawn_NewTemp(Map map)
        {
            var request = new PawnGenerationRequest(
                PawnKindDefOf.Villager,
                tile: map?.Tile,
                forceGenerateNewPawn: true,
                forceRecruitable: true,
                validatorPostGear: pawn => pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking)
                    && !pawn.skills.GetSkill(SkillDefOf.Social).TotallyDisabled);

            Pawn influencer = PawnGenerator.GeneratePawn(request);
            influencer.Influencer().followers = Rand.RangeInclusive(Tuning.JoinerMinFollowers, Tuning.JoinerMaxFollowers);
            Find.WorldPawns.PassToWorld(influencer);
            return influencer;
        }

        public override void SendLetter_NewTemp(Quest quest, Pawn pawn, Map map)
        {
            TaggedString title = "Rimfluence_JoinerLetterLabel".Translate(pawn.LabelShort);
            TaggedString text = "Rimfluence_JoinerLetterText".Translate(
                pawn.LabelShort, InfluencerUtility.FormatCount(pawn.Influencer().followers));
            PawnRelationUtility.TryAppendRelationsWithColonistsInfo(ref text, ref title, pawn);
            ApplyBestSkillInfoToLetter(ref text, pawn);

            var letter = (ChoiceLetter_AcceptJoiner)LetterMaker.MakeLetter(title, text, LetterDefOf.AcceptJoiner);
            // The inherited walk-in quest handles these signals and spawns the pawn on acceptance.
            letter.signalAccept = QuestGenUtility.HardcodedSignalWithQuestID("Accept");
            letter.signalReject = QuestGenUtility.HardcodedSignalWithQuestID("Reject");
            letter.quest = quest;
            letter.overrideMap = map;
            letter.StartTimeout(Tuning.TicksPerDay);
            Find.LetterStack.ReceiveLetter(letter);
        }
    }
}
