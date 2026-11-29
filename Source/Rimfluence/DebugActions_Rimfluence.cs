using System;
using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using Verse;

namespace Rimfluence
{
    /// Dev-mode tools under the "Rimfluence" category of the debug actions menu.
    public static class DebugActions_Rimfluence
    {
        [DebugAction("Rimfluence", "Run self-check", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RunSelfCheck()
        {
            SelfCheck.RunAndReport();
        }

        [DebugAction("Rimfluence", "+1,000 followers", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void AddThousandFollowers(Pawn p)
        {
            InfluencerUtility.AddFollowers(p, 1000.0);
        }

        [DebugAction("Rimfluence", "Jump 3 milestones", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void JumpThreeMilestones(Pawn p)
        {
            CompInfluencer comp = p.Influencer();
            if (comp == null)
            {
                return;
            }
            int target = Math.Min(comp.MilestoneIndex + 3, Tuning.Milestones.Length - 1);
            double needed = Tuning.Milestones[target].followers - comp.followers;
            if (needed > 0.0)
            {
                InfluencerUtility.AddFollowers(p, needed);
            }
        }

        [DebugAction("Rimfluence", "Reset followers to 0", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ResetFollowers(Pawn p)
        {
            CompInfluencer comp = p.Influencer();
            if (comp != null)
            {
                comp.followers = 0.0;
            }
        }

        [DebugAction("Rimfluence", "House popularity +500", allowedGameStates = AllowedGameStates.Playing)]
        private static void AddPopularity()
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            house?.Debug_SetPopularity(house.Popularity + 500.0);
        }

        [DebugAction("Rimfluence", "Schedule streaming this hour", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ScheduleStreamThisHour(Pawn p)
        {
            p.Influencer()?.SetActivity(GenLocalDate.HourOfDay(p), ScheduleActivity.Stream);
        }

        [DebugAction("Rimfluence", "Schedule editing this hour", actionType = DebugActionType.ToolMapForPawns, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ScheduleEditThisHour(Pawn p)
        {
            p.Influencer()?.SetActivity(GenLocalDate.HourOfDay(p), ScheduleActivity.Edit);
        }

        [DebugAction("Rimfluence", "Add house ticket...", allowedGameStates = AllowedGameStates.Playing)]
        private static void AddTicket()
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null)
            {
                return;
            }
            List<DebugMenuOption> options = new List<DebugMenuOption>();
            foreach (TicketKind kind in Enum.GetValues(typeof(TicketKind)))
            {
                TicketKind chosen = kind;
                options.Add(new DebugMenuOption(kind.ToString(), DebugMenuOptionMode.Action, () => house.AddTicket(chosen)));
            }
            Find.WindowStack.Add(new Dialog_DebugOptionListLister(options));
        }

        [DebugAction("Rimfluence", "Expire all house tickets", allowedGameStates = AllowedGameStates.Playing)]
        private static void ExpireTickets()
        {
            GameComponent_Rimfluence.Instance?.Debug_ExpireAllTickets();
        }

        [DebugAction("Rimfluence", "Reset podcast cooldown", allowedGameStates = AllowedGameStates.Playing)]
        private static void ResetPodcastCooldown()
        {
            GameComponent_Rimfluence.Instance?.Debug_ResetPodcastCooldown();
        }

        [DebugAction("Rimfluence", "Finish podcast recording in 1 second", allowedGameStates = AllowedGameStates.Playing)]
        private static void FinishRecordingSoon()
        {
            GameComponent_Rimfluence.Instance?.Debug_FinishRecordingSoon();
        }
    }
}
