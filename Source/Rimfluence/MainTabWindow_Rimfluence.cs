using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Rimfluence
{
    /// The Rimfluence tab: house popularity, the colony-wide buff (with the
    /// editor's share broken out), the leader, podcasts, every influencer, the
    /// per-pawn Stream/Edit schedule and the leader's ticket inbox.
    public class MainTabWindow_Rimfluence : MainTabWindow
    {
        private const float HouseHeight = 290f;
        private const float HeaderRowHeight = 28f;
        private const float RowHeight = 34f;

        private static readonly Color Muted = new Color(0.72f, 0.72f, 0.72f);
        private static readonly Color Good = new Color(0.55f, 0.88f, 0.55f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.35f);
        private static readonly Color Bad = new Color(0.95f, 0.5f, 0.45f);
        private static readonly Color StreamHourColor = new Color(0.78f, 0.33f, 0.62f);
        private static readonly Color EditHourColor = new Color(0.25f, 0.62f, 0.72f);
        private static readonly Color FreeHourColor = new Color(0.22f, 0.22f, 0.25f);

        // Schedule grid layout (fits the same 950 px as the table).
        private const float ScheduleNameWidth = 140f;
        private const float ScheduleCellWidth = 22f;
        private const float ScheduleHoursWidth = 52f;
        private const float ScheduleButtonWidth = 52f;
        private const float BrushWidth = 110f;

        // Column widths of the influencer table (sum must fit 1010 - margins - scrollbar = 958).
        private static readonly float[] Columns = { 180f, 100f, 170f, 115f, 180f, 100f, 100f };

        // Ticket table: ticket, reward, work, due, pin, dismiss (sum 940).
        private static readonly float[] TicketColumns = { 300f, 310f, 70f, 110f, 80f, 70f };
        private const float TicketRowHeight = 30f;

        private enum View
        {
            Influencers,
            Schedule,
            Tickets,
        }

        private static View view = View.Influencers;
        private Vector2 scroll;
        private Vector2 scheduleScroll;
        private Vector2 ticketScroll;

        // Schedule painting works like the vanilla Schedule tab: pick a brush,
        // then click or drag across hours to paint them with it.
        private static ScheduleActivity brush = ScheduleActivity.Stream;
        private static (int stream, int edit)? copiedSchedule;

        /// Opens the Rimfluence tab on the Tickets view (manager desk button).
        public static void OpenTickets()
        {
            view = View.Tickets;
            Find.MainTabsRoot.SetCurrentTab(RimfluenceDefOf.Rimfluence);
        }

        public override Vector2 RequestedTabSize => new Vector2(1010f, 700f);

        public override void DoWindowContents(Rect inRect)
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null)
            {
                return;
            }
            Text.Font = GameFont.Small;
            Rect houseRect = new Rect(inRect.x, inRect.y, inRect.width, HouseHeight);
            DrawHouse(houseRect, house);
            float tabsTop = houseRect.yMax + 8f;
            Rect contentRect = new Rect(inRect.x, tabsTop + TabDrawer.TabHeight, inRect.width, inRect.yMax - tabsTop - TabDrawer.TabHeight);
            Widgets.DrawMenuSection(contentRect);
            List<TabRecord> views = new List<TabRecord>
            {
                new TabRecord("Rimfluence_ViewInfluencers".Translate(), () => view = View.Influencers, view == View.Influencers),
                new TabRecord("Rimfluence_ViewSchedule".Translate(), () => view = View.Schedule, view == View.Schedule),
                new TabRecord("Rimfluence_ViewTickets".Translate(house.TicketCount.ToString()), () => view = View.Tickets, view == View.Tickets),
            };
            TabDrawer.DrawTabs(contentRect, views, 220f);
            Rect inner = contentRect.ContractedBy(4f);
            switch (view)
            {
                case View.Schedule:
                    DrawSchedule(inner);
                    break;
                case View.Tickets:
                    DrawTickets(inner, house);
                    break;
                default:
                    DrawInfluencers(inner, house);
                    break;
            }
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
        }

        // ---- House panel ---------------------------------------------------------

        private void DrawHouse(Rect rect, GameComponent_Rimfluence house)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(10f);
            float colWidth = (inner.width - 20f) / 2f;
            Rect left = new Rect(inner.x, inner.y, colWidth, inner.height);
            Rect right = new Rect(left.xMax + 20f, inner.y, colWidth, inner.height);

            // Left: popularity and buff
            float y = left.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(left.x, y, left.width, 34f), "Rimfluence_TabTitle".Translate());
            y += 36f;
            Text.Font = GameFont.Small;

            Line(left, ref y, "Rimfluence_TabPopularity".Translate(InfluencerUtility.FormatCount(house.Popularity), InfluencerUtility.FormatPercent(Tuning.PopularityDecayPerDay)));

            GUI.color = house.TotalMood > 0.0 ? Good : Muted;
            Line(left, ref y, "Rimfluence_TabBuff".Translate(InfluencerUtility.FormatMood(house.TotalMood)));
            GUI.color = Color.white;

            Line(left, ref y, "    " + "Rimfluence_TabBuffPopularity".Translate(InfluencerUtility.FormatMood(house.PopularityMood), InfluencerUtility.FormatMood(Tuning.HouseMoodMax)));

            if (house.EditActive)
            {
                GUI.color = Good;
                Line(left, ref y, "    " + "Rimfluence_TabBuffEdit".Translate(InfluencerUtility.FormatMood(house.EditMood), house.LastEditorName ?? "?", house.EditTicksLeft.ToStringTicksToPeriod()));
                GUI.color = Color.white;
            }
            else
            {
                GUI.color = Muted;
                Line(left, ref y, "    " + "Rimfluence_TabBuffNoEdit".Translate(Tuning.EditBonusDurationTicks.ToStringTicksToPeriod()));
                GUI.color = Color.white;
            }

            TicketLogEntry last = house.TicketLog.FirstOrDefault();
            if (last != null)
            {
                GUI.color = Muted;
                Line(left, ref y, "Rimfluence_TabLastTicket".Translate(last.text, (Find.TickManager.TicksGame - last.tick).ToStringTicksToPeriod()));
                GUI.color = Color.white;
            }

            GUI.color = Muted;
            Line(left, ref y, "Rimfluence_TabTotals".Translate(
                InfluencerUtility.FormatCount(house.TotalSilverEarned),
                house.TotalStreams.ToString(),
                house.TotalPodcasts.ToString(),
                house.TotalTickets.ToString(),
                house.TotalEdits.ToString()));
            GUI.color = Color.white;

            // Right: leader and podcasts
            y = right.y + 4f;
            Pawn leader = house.Leader;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(right.x, y, right.width - 170f, 30f),
                "Rimfluence_TabLeader".Translate(leader != null ? leader.LabelShort : (string)"Rimfluence_TabNoLeader".Translate()));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(new Rect(right.xMax - 165f, y, 165f, 30f), leader == null ? "Rimfluence_TabAppointLeader".Translate() : "Rimfluence_TabReplaceLeader".Translate()))
            {
                OpenLeaderMenu(house);
            }
            y += 34f;
            GUI.color = Muted;
            Line(right, ref y, "Rimfluence_TabLeaderEffect".Translate());
            GUI.color = Color.white;
            string leaderWarning = LeaderWarning(leader);
            if (leaderWarning != null)
            {
                GUI.color = Bad;
                Line(right, ref y, leaderWarning);
                GUI.color = Color.white;
            }
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(right.x, y, right.width - 170f, 30f), TicketStatus(house));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(new Rect(right.xMax - 165f, y, 165f, 30f), "Rimfluence_TabOpenTickets".Translate()))
            {
                view = View.Tickets;
            }
            y += 34f;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(right.x, y, right.width - 170f, 30f), PodcastStatus(house));
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(new Rect(right.xMax - 165f, y, 165f, 30f), "Rimfluence_TabRecordPodcast".Translate()))
            {
                if (Find.CurrentMap == null)
                {
                    Messages.Message("Rimfluence_PodcastNoMap".Translate(), MessageTypeDefOf.RejectInput, historical: false);
                }
                else
                {
                    Find.WindowStack.Add(new Dialog_RecordPodcast(Find.CurrentMap));
                }
            }
            y += 34f;

            if (house.HasLastEpisode)
            {
                GUI.color = Muted;
                Line(right, ref y, "Rimfluence_TabLastEpisode".Translate(house.LastEpisodeHost, house.LastEpisodeGuestCount.ToString(), house.LastEpisodeSilver.ToString()));
                GUI.color = Color.white;
            }

            if (Widgets.ButtonText(new Rect(right.xMax - 165f, right.yMax - 30f, 165f, 30f), "Rimfluence_TabMilestoneTable".Translate()))
            {
                Find.WindowStack.Add(new Window_MilestoneTable());
            }
        }

        private static string PodcastStatus(GameComponent_Rimfluence house)
        {
            PodcastSession active = house.ActiveSession;
            if (active != null)
            {
                return active.state == PodcastState.Recording
                    ? "Rimfluence_TabPodcastRecording".Translate(active.Host?.LabelShort ?? "?", active.GuestCount.ToString(), InfluencerUtility.FormatPercent(active.Progress))
                    : "Rimfluence_TabPodcastGathering".Translate(active.Host?.LabelShort ?? "?", active.GuestCount.ToString());
            }
            int cooldown = house.PodcastCooldownTicksLeft;
            return cooldown > 0
                ? "Rimfluence_TabPodcastCooldown".Translate(cooldown.ToStringTicksToPeriod())
                : "Rimfluence_TabPodcastReady".Translate();
        }

        /// Why the current leader might not get to the ticket inbox, or null.
        private static string LeaderWarning(Pawn leader)
        {
            if (leader == null)
            {
                return null;
            }
            WorkTypeDef managing = RimfluenceDefOf.Rimfluence_Managing;
            if (leader.WorkTypeIsDisabled(managing))
            {
                return "Rimfluence_TabLeaderCannotManage".Translate(leader.LabelShort);
            }
            if (leader.workSettings != null && !leader.workSettings.WorkIsActive(managing))
            {
                return "Rimfluence_TabLeaderManagingOff".Translate(leader.LabelShort);
            }
            return null;
        }

        private static string TicketStatus(GameComponent_Rimfluence house)
        {
            if (house.Leader == null)
            {
                return "Rimfluence_TabTicketsNoLeader".Translate();
            }
            if (!GameComponent_Rimfluence.AnyManagerDesk())
            {
                return "Rimfluence_TabTicketsNoDesk".Translate();
            }
            HouseTicket next = house.NextTicket;
            return next == null
                ? (string)"Rimfluence_TabTicketsEmpty".Translate()
                : (string)"Rimfluence_TabTicketsOpen".Translate(house.TicketCount.ToString(), next.TicksLeft.ToStringTicksToPeriod());
        }

        private static void OpenLeaderMenu(GameComponent_Rimfluence house)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in InfluencerUtility.AllColonists())
            {
                if (p == house.Leader)
                {
                    continue;
                }
                Pawn chosen = p;
                string label = p.WorkTypeIsDisabled(RimfluenceDefOf.Rimfluence_Managing)
                    ? (string)"Rimfluence_TabLeaderOptionIncapable".Translate(p.LabelShort)
                    : p.LabelShort;
                options.Add(new FloatMenuOption(label, () => house.SetLeader(chosen)));
            }
            if (house.Leader != null)
            {
                options.Add(new FloatMenuOption("Rimfluence_TabRemoveLeader".Translate(), () => house.SetLeader(null)));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("Rimfluence_TabNoColonists".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void Line(Rect column, ref float y, string text)
        {
            float h = Text.CalcHeight(text, column.width);
            Widgets.Label(new Rect(column.x, y, column.width, h), text);
            y += h + 2f;
        }

        // ---- Influencer table ----------------------------------------------------

        private void DrawInfluencers(Rect rect, GameComponent_Rimfluence house)
        {
            List<Pawn> colonists = InfluencerUtility.AllColonists();

            Rect header = new Rect(rect.x, rect.y, rect.width - 16f, HeaderRowHeight);
            string[] headers =
            {
                "Rimfluence_ColInfluencer".Translate(),
                "Rimfluence_ColFollowers".Translate(),
                "Rimfluence_ColMilestone".Translate(),
                "Rimfluence_ColValueBonus".Translate(),
                "Rimfluence_ColNextMilestone".Translate(),
                "Rimfluence_ColSilverEarned".Translate(),
                "Rimfluence_ColMarketValue".Translate(),
            };
            Text.Font = GameFont.Tiny;
            GUI.color = Muted;
            float x = header.x;
            for (int i = 0; i < headers.Length; i++)
            {
                Text.Anchor = TextAnchor.LowerLeft;
                Widgets.Label(new Rect(x + 4f, header.y, Columns[i] - 4f, header.height), headers[i]);
                x += Columns[i];
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Widgets.DrawLineHorizontal(rect.x, header.yMax, rect.width);

            Rect outRect = new Rect(rect.x, header.yMax + 2f, rect.width, rect.height - HeaderRowHeight - 2f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(colonists.Count * RowHeight, outRect.height - 1f));
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < colonists.Count; i++)
            {
                DrawRow(new Rect(0f, i * RowHeight, viewRect.width, RowHeight), colonists[i], house, i);
            }
            if (colonists.Count == 0)
            {
                GUI.color = Muted;
                Widgets.Label(new Rect(4f, 4f, viewRect.width, 30f), "Rimfluence_TabNoColonists".Translate());
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
        }

        private static void DrawRow(Rect row, Pawn pawn, GameComponent_Rimfluence house, int index)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(row);
            }
            Widgets.DrawHighlightIfMouseover(row);
            CompInfluencer comp = pawn.Influencer();
            double followers = comp?.followers ?? 0.0;
            int milestoneIndex = Formulas.MilestoneIndexFor(followers);

            float x = row.x;
            Text.Anchor = TextAnchor.MiddleLeft;

            // Name (click to jump to the pawn)
            Rect nameRect = new Rect(x + 4f, row.y, Columns[0] - 8f, row.height);
            bool isLeader = pawn == house.Leader;
            string name = pawn.LabelShort + (isLeader ? " " + "Rimfluence_LeaderTag".Translate() : "");
            if (isLeader)
            {
                GUI.color = Gold;
            }
            Widgets.Label(nameRect, name.Truncate(nameRect.width));
            GUI.color = Color.white;
            if (Widgets.ButtonInvisible(nameRect))
            {
                CameraJumper.TryJumpAndSelect(pawn);
            }
            TooltipHandler.TipRegion(nameRect, PawnTooltip(pawn, comp));
            x += Columns[0];

            // Followers (tooltip explains the scaling rule for this pawn)
            Rect followersRect = new Rect(x + 4f, row.y, Columns[1] - 8f, row.height);
            Widgets.Label(followersRect, InfluencerUtility.FormatCount(followers));
            TooltipHandler.TipRegion(followersRect, ScalingTooltip(pawn));
            x += Columns[1];

            // Milestone
            string milestoneText = milestoneIndex < 0
                ? (string)"Rimfluence_NoMilestone".Translate(Tuning.Milestones.Length.ToString())
                : "Rimfluence_MilestoneCell".Translate((milestoneIndex + 1).ToString(), Tuning.Milestones.Length.ToString(), InfluencerUtility.TierLabel(Tuning.Milestones[milestoneIndex].tier));
            Widgets.Label(new Rect(x + 4f, row.y, Columns[2] - 8f, row.height), milestoneText.Truncate(Columns[2] - 8f));
            x += Columns[2];

            // Market value bonus (silver) from followers
            int bonus = Formulas.MarketValueBonusFor(followers);
            GUI.color = bonus > 0 ? Good : Muted;
            Widgets.Label(new Rect(x + 4f, row.y, Columns[3] - 8f, row.height), "Rimfluence_SilverAmount".Translate("+" + InfluencerUtility.FormatCount(bonus)));
            GUI.color = Color.white;
            x += Columns[3];

            // Progress toward next milestone
            Rect barRect = new Rect(x + 4f, row.y + 6f, Columns[4] - 12f, row.height - 12f);
            Widgets.FillableBar(barRect, (float)Formulas.ProgressToNextMilestone(followers));
            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            string progressText = milestoneIndex >= Tuning.Milestones.Length - 1
                ? (string)"Rimfluence_MaxMilestone".Translate()
                : InfluencerUtility.FormatCount(followers) + " / " + InfluencerUtility.FormatCount(Tuning.Milestones[milestoneIndex + 1].followers);
            Widgets.Label(barRect, progressText);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            x += Columns[4];

            // Silver this pawn earned for the colony
            Widgets.Label(new Rect(x + 4f, row.y, Columns[5] - 8f, row.height), "Rimfluence_SilverAmount".Translate(InfluencerUtility.FormatCount(comp?.silverEarned ?? 0)));
            x += Columns[5];

            // Live in-game market value, which includes the follower bonus
            Rect valueRect = new Rect(x + 4f, row.y, Columns[6] - 8f, row.height);
            Widgets.Label(valueRect, pawn.MarketValue.ToStringMoney());
            TooltipHandler.TipRegion(valueRect, "Rimfluence_MarketValueTip".Translate(InfluencerUtility.FormatCount(bonus)));

            Text.Anchor = TextAnchor.UpperLeft;
        }

        // ---- Schedule (Stream / Edit / Off per hour) ---------------------------------

        private static Color ColorFor(ScheduleActivity activity)
        {
            switch (activity)
            {
                case ScheduleActivity.Stream:
                    return StreamHourColor;
                case ScheduleActivity.Edit:
                    return EditHourColor;
                default:
                    return FreeHourColor;
            }
        }

        private static string BrushLabel(ScheduleActivity activity)
        {
            switch (activity)
            {
                case ScheduleActivity.Stream:
                    return "Rimfluence_BrushStream".Translate();
                case ScheduleActivity.Edit:
                    return "Rimfluence_BrushEdit".Translate();
                default:
                    return "Rimfluence_BrushOff".Translate();
            }
        }

        private void DrawSchedule(Rect rect)
        {
            List<Pawn> colonists = InfluencerUtility.AllColonists();

            Text.Font = GameFont.Tiny;
            GUI.color = Muted;
            string help = "Rimfluence_ScheduleHelp".Translate();
            float helpHeight = Text.CalcHeight(help, rect.width);
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, helpHeight), help);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            float y = rect.y + helpHeight + 4f;

            // Brushes
            float bx = rect.x;
            foreach (ScheduleActivity activity in new[] { ScheduleActivity.Stream, ScheduleActivity.Edit, ScheduleActivity.Off })
            {
                Rect brushRect = new Rect(bx, y, BrushWidth, 26f);
                Widgets.DrawBoxSolid(brushRect.ContractedBy(2f), ColorFor(activity));
                if (brush == activity)
                {
                    GUI.color = Gold;
                    Widgets.DrawBox(brushRect, 2);
                    GUI.color = Color.white;
                }
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(brushRect, BrushLabel(activity));
                Text.Anchor = TextAnchor.UpperLeft;
                Widgets.DrawHighlightIfMouseover(brushRect);
                if (Widgets.ButtonInvisible(brushRect))
                {
                    brush = activity;
                    SoundDefOf.Tick_High.PlayOneShotOnCamera();
                }
                bx += BrushWidth + 6f;
            }
            y += 30f;

            Text.Font = GameFont.Tiny;
            GUI.color = Muted;
            Text.Anchor = TextAnchor.LowerCenter;
            for (int h = 0; h < 24; h++)
            {
                Widgets.Label(new Rect(rect.x + ScheduleNameWidth + h * ScheduleCellWidth, y, ScheduleCellWidth, 18f), h.ToString());
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            y += 20f;
            Widgets.DrawLineHorizontal(rect.x, y, rect.width);

            Rect outRect = new Rect(rect.x, y + 2f, rect.width, rect.yMax - y - 2f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(colonists.Count * RowHeight, outRect.height - 1f));
            Widgets.BeginScrollView(outRect, ref scheduleScroll, viewRect);
            for (int i = 0; i < colonists.Count; i++)
            {
                DrawScheduleRow(new Rect(0f, i * RowHeight, viewRect.width, RowHeight), colonists[i], i);
            }
            if (colonists.Count == 0)
            {
                GUI.color = Muted;
                Widgets.Label(new Rect(4f, 4f, viewRect.width, 30f), "Rimfluence_TabNoColonists".Translate());
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
        }

        private static void DrawScheduleRow(Rect row, Pawn pawn, int index)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(row);
            }
            CompInfluencer comp = pawn.Influencer();
            if (comp == null)
            {
                return;
            }

            Text.Anchor = TextAnchor.MiddleLeft;
            Rect nameRect = new Rect(row.x + 4f, row.y, ScheduleNameWidth - 8f, row.height);
            Widgets.Label(nameRect, pawn.LabelShort.Truncate(nameRect.width));
            if (Widgets.ButtonInvisible(nameRect))
            {
                CameraJumper.TryJumpAndSelect(pawn);
            }
            TooltipHandler.TipRegion(nameRect, StationTip(pawn));
            Text.Anchor = TextAnchor.UpperLeft;

            int localHour = GenLocalDate.HourOfDay(pawn);
            bool mouseDown = Input.GetMouseButton(0);
            for (int h = 0; h < 24; h++)
            {
                Rect cell = new Rect(row.x + ScheduleNameWidth + h * ScheduleCellWidth, row.y + 5f, ScheduleCellWidth, row.height - 10f).ContractedBy(1f);
                ScheduleActivity current = comp.ActivityAt(h);
                Widgets.DrawBoxSolid(cell, ColorFor(current));
                if (h == localHour)
                {
                    GUI.color = Gold;
                    Widgets.DrawBox(cell);
                    GUI.color = Color.white;
                }
                if (!Mouse.IsOver(cell))
                {
                    continue;
                }
                Widgets.DrawBox(cell, 2);
                if (mouseDown && current != brush)
                {
                    comp.SetActivity(h, brush);
                    SoundDefOf.Designate_DragStandard_Changed_NoCam.PlayOneShotOnCamera();
                }
            }

            float x = row.x + ScheduleNameWidth + 24 * ScheduleCellWidth + 8f;
            Rect streamHours = new Rect(x, row.y, ScheduleHoursWidth, row.height);
            Rect editHours = new Rect(x + ScheduleHoursWidth, row.y, ScheduleHoursWidth, row.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = comp.streamHourMask == 0 ? Muted : StreamHourColor;
            Widgets.Label(streamHours, "Rimfluence_ScheduleHours".Translate(comp.StreamHoursPerDay.ToString()));
            GUI.color = comp.editHourMask == 0 ? Muted : EditHourColor;
            Widgets.Label(editHours, "Rimfluence_ScheduleHours".Translate(comp.EditHoursPerDay.ToString()));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            TooltipHandler.TipRegion(new Rect(x, row.y, ScheduleHoursWidth * 2f, row.height),
                "Rimfluence_ScheduleHoursTip".Translate(comp.StreamHoursPerDay.ToString(), comp.EditHoursPerDay.ToString()));
            x += ScheduleHoursWidth * 2f;

            Rect copyRect = new Rect(x, row.y + 4f, ScheduleButtonWidth - 4f, row.height - 8f);
            if (Widgets.ButtonText(copyRect, "Rimfluence_ScheduleCopy".Translate()))
            {
                copiedSchedule = (comp.streamHourMask, comp.editHourMask);
            }
            Rect pasteRect = new Rect(copyRect.xMax + 4f, copyRect.y, copyRect.width, copyRect.height);
            if (Widgets.ButtonText(pasteRect, "Rimfluence_SchedulePaste".Translate(), active: copiedSchedule != null) && copiedSchedule != null)
            {
                comp.streamHourMask = copiedSchedule.Value.stream;
                comp.editHourMask = copiedSchedule.Value.edit & ~copiedSchedule.Value.stream;
            }
            Rect clearRect = new Rect(pasteRect.xMax + 4f, copyRect.y, copyRect.width, copyRect.height);
            if (Widgets.ButtonText(clearRect, "Rimfluence_ScheduleClear".Translate(), active: comp.HasSchedule))
            {
                comp.ClearSchedule();
            }
        }

        // ---- Tickets -------------------------------------------------------------------

        private void DrawTickets(Rect rect, GameComponent_Rimfluence house)
        {
            Text.Font = GameFont.Tiny;
            GUI.color = Muted;
            string help = "Rimfluence_TicketsHelp".Translate(Tuning.TicketInboxMax.ToString());
            float helpHeight = Text.CalcHeight(help, rect.width);
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, helpHeight), help);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            float y = rect.y + helpHeight + 4f;

            Pawn leader = house.Leader;
            HouseTicket working = house.TicketInProgress;
            string status = TicketStatus(house);
            if (working != null)
            {
                status += "  " + "Rimfluence_TicketsWorking".Translate(leader.LabelShort, working.Label);
            }
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), status);
            y += 26f;

            string[] headers =
            {
                "Rimfluence_ColTicket".Translate(),
                leader != null ? (string)"Rimfluence_ColReward".Translate(leader.LabelShort) : (string)"Rimfluence_ColRewardNoLeader".Translate(),
                "Rimfluence_ColWork".Translate(),
                "Rimfluence_ColDue".Translate(),
                "",
                "",
            };
            Text.Font = GameFont.Tiny;
            GUI.color = Muted;
            float x = rect.x;
            for (int i = 0; i < headers.Length; i++)
            {
                Text.Anchor = TextAnchor.LowerLeft;
                Widgets.Label(new Rect(x + 4f, y, TicketColumns[i] - 4f, HeaderRowHeight - 6f), headers[i]);
                x += TicketColumns[i];
            }
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            y += HeaderRowHeight - 6f;
            Widgets.DrawLineHorizontal(rect.x, y, rect.width);

            List<HouseTicket> tickets = house.TicketsInOrder();
            List<TicketLogEntry> log = house.TicketLog.ToList();
            float listHeight = Mathf.Max(1, tickets.Count) * TicketRowHeight;
            float logHeight = log.Count == 0 ? 0f : 28f + log.Count * 22f;

            Rect outRect = new Rect(rect.x, y + 2f, rect.width, rect.yMax - y - 2f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(listHeight + logHeight, outRect.height - 1f));
            Widgets.BeginScrollView(outRect, ref ticketScroll, viewRect);
            for (int i = 0; i < tickets.Count; i++)
            {
                DrawTicketRow(new Rect(0f, i * TicketRowHeight, viewRect.width, TicketRowHeight), tickets[i], house, i, tickets[i] == working);
            }
            if (tickets.Count == 0)
            {
                GUI.color = Muted;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(4f, 0f, viewRect.width, TicketRowHeight), "Rimfluence_TicketsNone".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }
            if (log.Count > 0)
            {
                float ly = listHeight + 8f;
                Text.Font = GameFont.Tiny;
                GUI.color = Muted;
                Widgets.Label(new Rect(4f, ly, viewRect.width, 20f), "Rimfluence_TicketsRecent".Translate());
                ly += 20f;
                int now = Find.TickManager.TicksGame;
                foreach (TicketLogEntry entry in log)
                {
                    GUI.color = entry.good ? Good : Bad;
                    Widgets.Label(new Rect(4f, ly, 110f, 22f), "Rimfluence_TicketsAgo".Translate((now - entry.tick).ToStringTicksToPeriod()));
                    GUI.color = Color.white;
                    Widgets.Label(new Rect(118f, ly, viewRect.width - 118f, 22f), entry.text);
                    ly += 22f;
                }
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
        }

        private static void DrawTicketRow(Rect row, HouseTicket ticket, GameComponent_Rimfluence house, int index, bool inProgress)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(row);
            }
            Widgets.DrawHighlightIfMouseover(row);
            float x = row.x;
            Text.Anchor = TextAnchor.MiddleLeft;

            Rect labelRect = new Rect(x + 4f, row.y, TicketColumns[0] - 8f, row.height);
            string label = (ticket.pinned ? (string)"Rimfluence_TicketPinnedTag".Translate() + " " : "") + ticket.Label;
            GUI.color = ticket.IsThreat ? Bad : (index == 0 ? Gold : Color.white);
            Widgets.Label(labelRect, label.Truncate(labelRect.width));
            GUI.color = Color.white;
            TooltipHandler.TipRegion(labelRect, ticket.Description);
            x += TicketColumns[0];

            Rect rewardRect = new Rect(x + 4f, row.y, TicketColumns[1] - 8f, row.height);
            string reward = ticket.RewardText(house.Leader, house.Popularity);
            Widgets.Label(rewardRect, reward.Truncate(rewardRect.width));
            TooltipHandler.TipRegion(rewardRect, reward);
            x += TicketColumns[1];

            Widgets.Label(new Rect(x + 4f, row.y, TicketColumns[2] - 8f, row.height), ticket.Spec.workTicks.ToStringTicksToPeriod());
            x += TicketColumns[2];

            int left = ticket.TicksLeft;
            GUI.color = inProgress ? Good : (left < Tuning.TicksPerHour * 6 ? Bad : Color.white);
            string due = inProgress ? (string)"Rimfluence_TicketInProgress".Translate() : left.ToStringTicksToPeriod();
            Widgets.Label(new Rect(x + 4f, row.y, TicketColumns[3] - 8f, row.height), due);
            GUI.color = Color.white;
            x += TicketColumns[3];
            Text.Anchor = TextAnchor.UpperLeft;

            Rect pinRect = new Rect(x + 2f, row.y + 3f, TicketColumns[4] - 6f, row.height - 6f);
            if (Widgets.ButtonText(pinRect, ticket.pinned ? "Rimfluence_TicketUnpin".Translate() : "Rimfluence_TicketPin".Translate()))
            {
                house.SetPinned(ticket, !ticket.pinned);
            }
            TooltipHandler.TipRegion(pinRect, "Rimfluence_TicketPinTip".Translate());
            x += TicketColumns[4];

            Rect dismissRect = new Rect(x + 2f, row.y + 3f, TicketColumns[5] - 6f, row.height - 6f);
            if (Widgets.ButtonText(dismissRect, "Rimfluence_TicketDismiss".Translate(), active: !inProgress) && !inProgress)
            {
                house.Dismiss(ticket);
            }
            TooltipHandler.TipRegion(dismissRect, DismissTip(ticket, house));
        }

        private static string DismissTip(HouseTicket ticket, GameComponent_Rimfluence house)
        {
            switch (ticket.kind)
            {
                case TicketKind.Crisis:
                    return "Rimfluence_TicketDismissCrisisTip".Translate(InfluencerUtility.FormatCount(Formulas.CrisisPenalty(house.Popularity)));
                case TicketKind.Troll:
                    return "Rimfluence_TicketDismissTrollTip".Translate(ticket.subject?.LabelShort ?? "?", InfluencerUtility.FormatCount(ticket.TrollPenaltyNow));
                default:
                    return "Rimfluence_TicketDismissTip".Translate();
            }
        }

        private static string PawnTooltip(Pawn pawn, CompInfluencer comp)
        {
            if (comp == null)
            {
                return pawn.LabelCap;
            }
            string schedule;
            if (!comp.HasSchedule)
            {
                schedule = "Rimfluence_TipNoSchedule".Translate();
            }
            else
            {
                List<string> parts = new List<string>();
                if (comp.streamHourMask != 0)
                {
                    parts.Add("Rimfluence_TipSchedule".Translate(InfluencerUtility.ScheduleSummary(comp, ScheduleActivity.Stream), comp.StreamHoursPerDay.ToString()));
                }
                if (comp.editHourMask != 0)
                {
                    parts.Add("Rimfluence_TipEditSchedule".Translate(InfluencerUtility.ScheduleSummary(comp, ScheduleActivity.Edit), comp.EditHoursPerDay.ToString()));
                }
                schedule = string.Join("\n", parts);
            }
            schedule += "\n" + StationTip(pawn);
            if (pawn.CurJobDef == RimfluenceDefOf.Rimfluence_Stream)
            {
                schedule += "\n" + "Rimfluence_TipStreamingNow".Translate();
            }
            else if (pawn.CurJobDef == RimfluenceDefOf.Rimfluence_EditContent)
            {
                schedule += "\n" + "Rimfluence_TipEditingNow".Translate();
            }
            return "Rimfluence_TipPawn".Translate(
                pawn.LabelCap,
                comp.streamsCompleted.ToString(),
                comp.podcastsCompleted.ToString(),
                comp.ticketsHandled.ToString(),
                comp.editsCompleted.ToString(),
                schedule);
        }

        /// Which computer and editor desk this pawn uses.
        private static string StationTip(Pawn pawn)
        {
            Thing computer = StationOwnership.OwnedStation(pawn, RimfluenceDefOf.Rimfluence_StreamerComputer, null);
            Thing desk = StationOwnership.OwnedStation(pawn, RimfluenceDefOf.Rimfluence_EditorDesk, null);
            string computerLine = computer != null
                ? (string)"Rimfluence_TipOwnComputer".Translate(computer.Position.x.ToString(), computer.Position.z.ToString())
                : (string)"Rimfluence_TipSharedComputer".Translate();
            string deskLine = desk != null
                ? (string)"Rimfluence_TipOwnEditorDesk".Translate(desk.Position.x.ToString(), desk.Position.z.ToString())
                : (string)"Rimfluence_TipSharedEditorDesk".Translate();
            return computerLine + "\n" + deskLine;
        }

        private static string ScalingTooltip(Pawn pawn)
        {
            double beauty = InfluencerUtility.BeautyOf(pawn);
            double social = InfluencerUtility.SocialLevelOf(pawn);
            double followers = pawn.Influencer()?.followers ?? 0.0;
            return "Rimfluence_TipScaling".Translate(
                InfluencerUtility.FormatNumber(beauty, "0.#"),
                InfluencerUtility.FormatNumber(Formulas.BeautyFactor(beauty), "0.00"),
                InfluencerUtility.FormatNumber(Tuning.BeautyCap, "0"),
                InfluencerUtility.FormatNumber(social, "0"),
                InfluencerUtility.FormatNumber(Formulas.SocialFactor(social), "0.00"),
                InfluencerUtility.FormatCount(Formulas.StreamFollowerGain(beauty, social, followers)),
                Formulas.StreamSilver(followers).ToString());
        }
    }

    /// Read-only list of all 33 milestones.
    public class Window_MilestoneTable : Window
    {
        private Vector2 scroll;

        public override Vector2 InitialSize => new Vector2(560f, 640f);

        public Window_MilestoneTable()
        {
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "Rimfluence_MilestoneWindowTitle".Translate());
            Text.Font = GameFont.Small;
            float top = inRect.y + 40f;
            float[] cols = { 50f, 150f, 170f, 140f };
            string[] heads =
            {
                "#",
                "Rimfluence_ColFollowers".Translate(),
                "Rimfluence_ColTotalBonus".Translate(),
                "Rimfluence_ColTier".Translate(),
            };
            float x = inRect.x;
            GUI.color = new Color(0.72f, 0.72f, 0.72f);
            for (int i = 0; i < heads.Length; i++)
            {
                Widgets.Label(new Rect(x, top, cols[i], 24f), heads[i]);
                x += cols[i];
            }
            GUI.color = Color.white;
            top += 26f;

            const float rowH = 24f;
            Rect outRect = new Rect(inRect.x, top, inRect.width, inRect.yMax - top - 50f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Tuning.Milestones.Length * rowH);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < Tuning.Milestones.Length; i++)
            {
                Milestone m = Tuning.Milestones[i];
                Rect row = new Rect(0f, i * rowH, viewRect.width, rowH);
                if (i % 2 == 1)
                {
                    Widgets.DrawLightHighlight(row);
                }
                float cx = 0f;
                Widgets.Label(new Rect(cx, row.y, cols[0], rowH), (i + 1).ToString());
                cx += cols[0];
                Widgets.Label(new Rect(cx, row.y, cols[1], rowH), InfluencerUtility.FormatCount(m.followers));
                cx += cols[1];
                Widgets.Label(new Rect(cx, row.y, cols[2], rowH), "Rimfluence_SilverAmount".Translate("+" + InfluencerUtility.FormatCount(m.totalMarketValueBonus)));
                cx += cols[2];
                Widgets.Label(new Rect(cx, row.y, cols[3], rowH), InfluencerUtility.TierLabel(m.tier));
            }
            Widgets.EndScrollView();
        }
    }
}
