using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rimfluence
{
    /// The podcast "ritual": pick a table, a host and any number of guests,
    /// preview the result, then send everyone to the table's room. They take
    /// chairs at the table first, then other chairs in the room, then stand.
    public class Dialog_RecordPodcast : Window
    {
        private const float LabelWidth = 150f;
        private const float RowHeight = 32f;
        private const float GuestRowHeight = 28f;
        private const float GuestListHeight = 196f;

        private static readonly Color Muted = new Color(0.72f, 0.72f, 0.72f);

        private readonly Map map;
        private Thing table;
        private Pawn host;
        private readonly List<Pawn> guests = new List<Pawn>();
        private Vector2 guestScroll;

        // The seat search and reach checks are too heavy to run every GUI event,
        // so their results are cached and refreshed on change or twice a second.
        private bool dirty = true;
        private float lastRefresh;
        private string cachedProblem;
        private int spotsAtTable;
        private int spotsInRoom;
        private int spotsStanding;
        private readonly Dictionary<Pawn, string> cachedPawnProblems = new Dictionary<Pawn, string>();

        public override Vector2 InitialSize => new Vector2(760f, 720f);

        public Dialog_RecordPodcast(Map map, Thing preselectedTable = null)
        {
            this.map = map;
            table = preselectedTable
                ?? Tables().FirstOrDefault(t => PodcastSeating.RoomOk(t, out _))
                ?? Tables().FirstOrDefault();
            List<Pawn> candidates = Candidates();
            host = candidates.FirstOrDefault();
            Pawn firstGuest = candidates.FirstOrDefault(p => p != host);
            if (firstGuest != null)
            {
                guests.Add(firstGuest);
            }
            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        private IEnumerable<Thing> Tables()
        {
            if (map == null)
            {
                return Enumerable.Empty<Thing>();
            }
            return map.listerBuildings.allBuildingsColonist.Where(b => PodcastSeating.IsPodcastTable(b)).Cast<Thing>();
        }

        private List<Pawn> Candidates()
        {
            if (map == null)
            {
                return new List<Pawn>();
            }
            List<Pawn> list = new List<Pawn>(map.mapPawns.FreeColonistsSpawned);
            list.SortBy(p => -(p.Influencer()?.followers ?? 0.0), p => p.LabelShort);
            return list;
        }

        private void RefreshIfNeeded(GameComponent_Rimfluence house)
        {
            if (!dirty && Time.realtimeSinceStartup - lastRefresh < 0.5f)
            {
                return;
            }
            dirty = false;
            lastRefresh = Time.realtimeSinceStartup;
            cachedProblem = house.CanStartPodcast(host, guests, table)?.CapitalizeFirst();
            spotsAtTable = spotsInRoom = spotsStanding = 0;
            if (table != null)
            {
                PodcastSeating.CountSpots(table, out spotsAtTable, out spotsInRoom, out spotsStanding);
            }
            cachedPawnProblems.Clear();
            foreach (Pawn p in Candidates())
            {
                cachedPawnProblems[p] = table == null ? null : GameComponent_Rimfluence.ParticipantProblem(p, table);
            }
        }

        private string PawnProblem(Pawn pawn)
        {
            return cachedPawnProblems.TryGetValue(pawn, out string problem) ? problem : null;
        }

        private static string TableLabel(Thing t)
        {
            string label = t.LabelCap + " (" + t.Position.x + ", " + t.Position.z + ")";
            return PodcastSeating.RoomOk(t, out _) ? label : label + " - " + "Rimfluence_PodcastNotInRoom".Translate();
        }

        public override void DoWindowContents(Rect inRect)
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null)
            {
                Close();
                return;
            }
            if (table != null && (table.Destroyed || !table.Spawned))
            {
                table = Tables().FirstOrDefault();
            }
            if (guests.RemoveAll(p => p == null || p == host || p.Dead || !p.Spawned) > 0)
            {
                dirty = true;
            }
            RefreshIfNeeded(house);

            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 36f), "Rimfluence_PodcastDialogTitle".Translate());
            y += 40f;
            Text.Font = GameFont.Small;

            string intro = "Rimfluence_PodcastDialogIntro".Translate(
                Tuning.PodcastDurationTicks.ToStringTicksToPeriod(),
                Tuning.PodcastCooldownTicks.ToStringTicksToPeriod());
            float introHeight = Text.CalcHeight(intro, inRect.width);
            GUI.color = Muted;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, introHeight), intro);
            GUI.color = Color.white;
            y += introHeight + 10f;

            // Table
            DrawRowLabel(inRect, y, "Rimfluence_PodcastTable".Translate());
            string tableLabel = table == null ? (string)"Rimfluence_PodcastNoTableShort".Translate() : TableLabel(table);
            if (Widgets.ButtonText(RowButtonRect(inRect, y), tableLabel))
            {
                List<FloatMenuOption> options = Tables().Select(t => new FloatMenuOption(TableLabel(t), () => { table = t; dirty = true; })).ToList();
                if (options.Count > 0)
                {
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            }
            y += RowHeight + 4f;

            // Host
            DrawRowLabel(inRect, y, "Rimfluence_PodcastHost".Translate());
            if (Widgets.ButtonText(RowButtonRect(inRect, y), PawnLabel(host)))
            {
                OpenHostMenu();
            }
            y += RowHeight + 8f;

            // Guests
            List<Pawn> lineup = new List<Pawn>();
            if (host != null)
            {
                lineup.Add(host);
            }
            lineup.AddRange(guests);
            double totalFollowers = lineup.Sum(p => p.Influencer()?.followers ?? 0.0);

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(inRect.x, y, inRect.width - 200f, 28f), "Rimfluence_PodcastGuestsHeader".Translate(guests.Count.ToString()));
            Text.Anchor = TextAnchor.UpperLeft;
            List<Pawn> candidates = Candidates().Where(p => p != host).ToList();
            if (Widgets.ButtonText(new Rect(inRect.xMax - 196f, y, 96f, 28f), "Rimfluence_PodcastAll".Translate()))
            {
                foreach (Pawn p in candidates)
                {
                    if (!guests.Contains(p) && PawnProblem(p) == null)
                    {
                        guests.Add(p);
                    }
                }
                dirty = true;
            }
            if (Widgets.ButtonText(new Rect(inRect.xMax - 96f, y, 96f, 28f), "Rimfluence_PodcastNone".Translate()))
            {
                guests.Clear();
                dirty = true;
            }
            y += 32f;

            Rect listOut = new Rect(inRect.x, y, inRect.width, GuestListHeight);
            Widgets.DrawMenuSection(listOut);
            Rect listView = new Rect(0f, 0f, listOut.width - 16f, Mathf.Max(candidates.Count * GuestRowHeight, GuestListHeight - 1f));
            Widgets.BeginScrollView(listOut, ref guestScroll, listView);
            for (int i = 0; i < candidates.Count; i++)
            {
                DrawGuestRow(new Rect(0f, i * GuestRowHeight, listView.width, GuestRowHeight), candidates[i], i, totalFollowers);
            }
            if (candidates.Count == 0)
            {
                GUI.color = Muted;
                Widgets.Label(new Rect(6f, 4f, listView.width, 24f), "Rimfluence_PodcastNoCandidates".Translate());
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
            y += GuestListHeight + 8f;

            // Summary
            if (table != null)
            {
                SummaryLine(inRect, ref y, "Rimfluence_PodcastSeats".Translate(spotsAtTable.ToString(), spotsInRoom.ToString(), spotsStanding.ToString()));
            }
            if (host != null && guests.Count > 0)
            {
                double hf = host.Influencer()?.followers ?? 0.0;
                SummaryLine(inRect, ref y, "Rimfluence_PodcastPreviewHost".Translate(
                    host.LabelShort,
                    InfluencerUtility.FormatCount(Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(host), InfluencerUtility.SocialLevelOf(host), hf, totalFollowers - hf)),
                    InfluencerUtility.FormatCount(Formulas.StreamFollowerGain(InfluencerUtility.BeautyOf(host), InfluencerUtility.SocialLevelOf(host), hf))));
                double[] audiences = lineup.Select(p => p.Influencer()?.followers ?? 0.0).ToArray();
                int soloTotal = audiences.Sum(f => Formulas.StreamSilver(f));
                SummaryLine(inRect, ref y, "Rimfluence_PodcastPreviewSilver".Translate(Formulas.PodcastSilver(audiences).ToString(), soloTotal.ToString(), lineup.Count.ToString()));
            }

            string problem = cachedProblem;
            if (problem != null)
            {
                GUI.color = ColorLibrary.RedReadable;
                SummaryLine(inRect, ref y, problem);
                GUI.color = Color.white;
            }

            // Buttons
            Rect cancelRect = new Rect(inRect.x, inRect.yMax - 38f, 160f, 38f);
            Rect startRect = new Rect(inRect.xMax - 200f, inRect.yMax - 38f, 200f, 38f);
            if (Widgets.ButtonText(cancelRect, "CancelButton".Translate()))
            {
                Close();
            }
            if (Widgets.ButtonText(startRect, "Rimfluence_PodcastStart".Translate(), active: problem == null))
            {
                if (problem != null)
                {
                    Messages.Message(problem, MessageTypeDefOf.RejectInput, historical: false);
                }
                else if (house.TryStartPodcast(host, new List<Pawn>(guests), table, out string reason))
                {
                    Close();
                }
                else
                {
                    Messages.Message(reason.CapitalizeFirst(), MessageTypeDefOf.RejectInput, historical: false);
                }
            }
        }

        private void DrawGuestRow(Rect row, Pawn pawn, int index, double totalFollowers)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawLightHighlight(row);
            }
            Widgets.DrawHighlightIfMouseover(row);
            bool selected = guests.Contains(pawn);
            string problem = PawnProblem(pawn);
            bool was = selected;
            Widgets.Checkbox(row.x + 4f, row.y + 2f, ref selected, 24f, disabled: problem != null && !selected);
            if (selected != was)
            {
                if (selected)
                {
                    guests.Add(pawn);
                }
                else
                {
                    guests.Remove(pawn);
                }
                dirty = true;
            }

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(row.x + 34f, row.y, 260f, row.height), PawnLabel(pawn).Truncate(260f));
            Rect detail = new Rect(row.x + 300f, row.y, row.width - 304f, row.height);
            if (problem != null)
            {
                GUI.color = ColorLibrary.RedReadable;
                Widgets.Label(detail, problem.CapitalizeFirst().Truncate(detail.width));
            }
            else if (selected)
            {
                double own = pawn.Influencer()?.followers ?? 0.0;
                double others = totalFollowers - own;
                double pod = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(pawn), InfluencerUtility.SocialLevelOf(pawn), own, others);
                double solo = Formulas.StreamFollowerGain(InfluencerUtility.BeautyOf(pawn), InfluencerUtility.SocialLevelOf(pawn), own);
                Widgets.Label(detail, "Rimfluence_PodcastPreviewGuest".Translate(InfluencerUtility.FormatCount(pod), InfluencerUtility.FormatCount(solo)));
            }
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void OpenHostMenu()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in Candidates())
            {
                if (p == host)
                {
                    continue;
                }
                string problem = PawnProblem(p);
                if (problem != null)
                {
                    options.Add(new FloatMenuOption(PawnLabel(p) + ": " + problem.CapitalizeFirst(), null));
                    continue;
                }
                Pawn chosen = p;
                options.Add(new FloatMenuOption(PawnLabel(p), () =>
                {
                    host = chosen;
                    guests.Remove(chosen);
                    dirty = true;
                }));
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("Rimfluence_PodcastNoCandidates".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void DrawRowLabel(Rect inRect, float y, string label)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(inRect.x, y, LabelWidth, RowHeight), label);
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static Rect RowButtonRect(Rect inRect, float y)
        {
            return new Rect(inRect.x + LabelWidth, y, inRect.width - LabelWidth, RowHeight - 2f);
        }

        private static void SummaryLine(Rect inRect, ref float y, string text)
        {
            float h = Text.CalcHeight(text, inRect.width);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, h), text);
            y += h + 2f;
        }

        private static string PawnLabel(Pawn pawn)
        {
            if (pawn == null)
            {
                return "Rimfluence_PodcastChoose".Translate();
            }
            return pawn.LabelShort + " (" + "Rimfluence_FollowersShort".Translate(InfluencerUtility.FormatCount(pawn.Influencer()?.followers ?? 0.0)) + ")";
        }
    }
}
