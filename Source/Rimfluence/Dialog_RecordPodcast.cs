using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Rimfluence
{
    /// The podcast "ritual": pick a streamer computer, a host and a different
    /// guest, preview the result, then send both pawns to record together.
    public class Dialog_RecordPodcast : Window
    {
        private const float LabelWidth = 150f;
        private const float RowHeight = 32f;

        private readonly Map map;
        private Thing venue;
        private Pawn host;
        private Pawn guest;

        public override Vector2 InitialSize => new Vector2(640f, 500f);

        public Dialog_RecordPodcast(Map map, Thing preselectedVenue = null)
        {
            this.map = map;
            venue = preselectedVenue ?? Venues().FirstOrDefault();
            List<Pawn> candidates = Candidates();
            host = candidates.FirstOrDefault();
            guest = candidates.FirstOrDefault(p => p != host);
            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        private IEnumerable<Thing> Venues()
        {
            if (map == null)
            {
                return Enumerable.Empty<Thing>();
            }
            return map.listerThings.ThingsOfDef(RimfluenceDefOf.Rimfluence_StreamerComputer).Where(t => t.Faction == Faction.OfPlayer);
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

        public override void DoWindowContents(Rect inRect)
        {
            GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
            if (house == null)
            {
                Close();
                return;
            }
            if (venue != null && (venue.Destroyed || !venue.Spawned))
            {
                venue = Venues().FirstOrDefault();
            }

            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 36f), "Rimfluence_PodcastDialogTitle".Translate());
            y += 40f;
            Text.Font = GameFont.Small;

            string intro = "Rimfluence_PodcastDialogIntro".Translate(
                Tuning.PodcastDurationTicks.ToStringTicksToPeriod(),
                Tuning.PodcastCooldownTicks.ToStringTicksToPeriod());
            float introHeight = Text.CalcHeight(intro, inRect.width);
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, introHeight), intro);
            GUI.color = Color.white;
            y += introHeight + 10f;

            // Venue
            DrawRowLabel(inRect, y, "Rimfluence_PodcastVenue".Translate());
            string venueLabel = venue == null ? (string)"Rimfluence_PodcastNoVenueShort".Translate() : venue.LabelCap + " (" + venue.Position.x + ", " + venue.Position.z + ")";
            if (Widgets.ButtonText(RowButtonRect(inRect, y), venueLabel))
            {
                List<FloatMenuOption> options = Venues()
                    .Select(v => new FloatMenuOption(v.LabelCap + " (" + v.Position.x + ", " + v.Position.z + ")", () => venue = v))
                    .ToList();
                if (options.Count > 0)
                {
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            }
            y += RowHeight + 4f;

            // Host and guest
            IntVec3 guestSeat = IntVec3.Invalid;
            if (venue != null)
            {
                InfluencerUtility.TryFindGuestCell(venue, out guestSeat);
            }
            DrawRowLabel(inRect, y, "Rimfluence_PodcastHost".Translate());
            if (Widgets.ButtonText(RowButtonRect(inRect, y), PawnButtonLabel(host)))
            {
                OpenPawnMenu(true, guestSeat);
            }
            y += RowHeight + 4f;

            DrawRowLabel(inRect, y, "Rimfluence_PodcastGuest".Translate());
            Rect guestButton = RowButtonRect(inRect, y);
            guestButton.width -= 90f;
            if (Widgets.ButtonText(guestButton, PawnButtonLabel(guest)))
            {
                OpenPawnMenu(false, guestSeat);
            }
            if (Widgets.ButtonText(new Rect(guestButton.xMax + 6f, y, 84f, RowHeight - 2f), "Rimfluence_PodcastSwap".Translate()))
            {
                (host, guest) = (guest, host);
            }
            y += RowHeight + 12f;

            // Preview
            Widgets.DrawLineHorizontal(inRect.x, y, inRect.width);
            y += 8f;
            if (host != null && guest != null && host != guest)
            {
                double hf = host.Influencer()?.followers ?? 0.0;
                double gf = guest.Influencer()?.followers ?? 0.0;
                double hostPod = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(host), InfluencerUtility.SocialLevelOf(host), hf, gf);
                double guestPod = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(guest), InfluencerUtility.SocialLevelOf(guest), gf, hf);
                double hostSolo = Formulas.StreamFollowerGain(InfluencerUtility.BeautyOf(host), InfluencerUtility.SocialLevelOf(host), hf);
                double guestSolo = Formulas.StreamFollowerGain(InfluencerUtility.BeautyOf(guest), InfluencerUtility.SocialLevelOf(guest), gf);
                int silver = Formulas.PodcastSilver(hf, gf);

                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "Rimfluence_PodcastPreviewHeader".Translate());
                y += 26f;
                PreviewLine(inRect, ref y, "Rimfluence_PodcastPreviewPawn".Translate(host.LabelShort, InfluencerUtility.FormatCount(hostPod), InfluencerUtility.FormatCount(hostSolo)));
                PreviewLine(inRect, ref y, "Rimfluence_PodcastPreviewPawn".Translate(guest.LabelShort, InfluencerUtility.FormatCount(guestPod), InfluencerUtility.FormatCount(guestSolo)));
                PreviewLine(inRect, ref y, "Rimfluence_PodcastPreviewSilver".Translate(silver.ToString(), Formulas.StreamSilver(hf).ToString(), Formulas.StreamSilver(gf).ToString()));
            }
            y += 6f;

            string problem = house.CanStartPodcast(host, guest, venue)?.CapitalizeFirst();
            if (problem != null)
            {
                GUI.color = ColorLibrary.RedReadable;
                float h = Text.CalcHeight(problem, inRect.width);
                Widgets.Label(new Rect(inRect.x, y, inRect.width, h), problem);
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
                else if (house.TryStartPodcast(host, guest, venue, out string reason))
                {
                    Close();
                }
                else
                {
                    Messages.Message(reason.CapitalizeFirst(), MessageTypeDefOf.RejectInput, historical: false);
                }
            }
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

        private static void PreviewLine(Rect inRect, ref float y, string text)
        {
            float h = Text.CalcHeight(text, inRect.width - 12f);
            Widgets.Label(new Rect(inRect.x + 12f, y, inRect.width - 12f, h), text);
            y += h + 2f;
        }

        private static string PawnButtonLabel(Pawn pawn)
        {
            if (pawn == null)
            {
                return "Rimfluence_PodcastChoose".Translate();
            }
            return pawn.LabelShort + " (" + "Rimfluence_FollowersShort".Translate(InfluencerUtility.FormatCount(pawn.Influencer()?.followers ?? 0.0)) + ")";
        }

        private void OpenPawnMenu(bool choosingHost, IntVec3 guestSeat)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            foreach (Pawn p in Candidates())
            {
                Pawn other = choosingHost ? guest : host;
                if (p == other)
                {
                    continue;
                }
                string problem = null;
                if (venue != null)
                {
                    IntVec3 seat = choosingHost ? venue.InteractionCell : guestSeat;
                    if (seat.IsValid)
                    {
                        problem = GameComponent_Rimfluence.ParticipantProblem(p, venue, seat);
                    }
                }
                string label = PawnButtonLabel(p);
                if (problem != null)
                {
                    options.Add(new FloatMenuOption(label + ": " + problem.CapitalizeFirst(), null));
                }
                else
                {
                    Pawn chosen = p;
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        if (choosingHost)
                        {
                            host = chosen;
                        }
                        else
                        {
                            guest = chosen;
                        }
                    }));
                }
            }
            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("Rimfluence_PodcastNoCandidates".Translate(), null));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
