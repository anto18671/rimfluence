using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// The influencer house: shared popularity, the editor's temporary mood
    /// bonus, the appointed leader (independent of Ideology roles), podcast
    /// sessions and lifetime totals. Saved with the game.
    public class GameComponent_Rimfluence : GameComponent
    {
        /// Live lookup rather than a cached field: loading a save replaces the
        /// component instance, so a cached reference could point at a stale one.
        public static GameComponent_Rimfluence Instance => Current.Game?.GetComponent<GameComponent_Rimfluence>();

        private double popularity;
        private Pawn leader;

        private double editMood;
        private int editExpiresTick = -1;
        private string lastEditorName;

        private double lastPromotionGain;
        private string lastPromoterName;

        private int lastPodcastCompletedTick = -1;
        private int nextSessionId = 1;
        private List<PodcastSession> sessions = new List<PodcastSession>();

        private string lastEpisodeHost;
        private int lastEpisodeGuestCount;
        private int lastEpisodeSilver;

        private int totalSilverEarned;
        private int totalStreams;
        private int totalPodcasts;
        private int totalPromotions;
        private int totalEdits;

        public GameComponent_Rimfluence(Game game)
        {
        }

        // ---- Read-only views for UI, thoughts and work givers ----------------

        private static int Now => Find.TickManager.TicksGame;

        public double Popularity => popularity;
        public Pawn Leader => leader;
        public bool HasLeader => leader != null;
        public double PopularityMood => Formulas.PopularityMood(popularity);
        public bool EditActive => editMood > 0.0 && editExpiresTick > Now;
        public double EditMood => EditActive ? editMood : 0.0;
        public int EditTicksLeft => EditActive ? editExpiresTick - Now : 0;
        public string LastEditorName => lastEditorName;
        public double TotalMood => PopularityMood + EditMood;
        public double LastPromotionGain => lastPromotionGain;
        public string LastPromoterName => lastPromoterName;
        public int TotalSilverEarned => totalSilverEarned;
        public int TotalStreams => totalStreams;
        public int TotalPodcasts => totalPodcasts;
        public int TotalPromotions => totalPromotions;
        public int TotalEdits => totalEdits;

        public int PodcastCooldownTicksLeft
        {
            get
            {
                if (lastPodcastCompletedTick < 0)
                {
                    return 0;
                }
                return Math.Max(0, lastPodcastCompletedTick + Tuning.PodcastCooldownTicks - Now);
            }
        }

        public IEnumerable<PodcastSession> Sessions => sessions;

        public PodcastSession ActiveSession
        {
            get
            {
                foreach (PodcastSession s in sessions)
                {
                    if (s.IsActive)
                    {
                        return s;
                    }
                }
                return null;
            }
        }

        public bool HasLastEpisode => lastEpisodeHost != null;
        public string LastEpisodeHost => lastEpisodeHost;
        public int LastEpisodeGuestCount => lastEpisodeGuestCount;
        public int LastEpisodeSilver => lastEpisodeSilver;

        public PodcastSession SessionById(int id)
        {
            if (id <= 0)
            {
                return null;
            }
            foreach (PodcastSession s in sessions)
            {
                if (s.id == id)
                {
                    return s;
                }
            }
            return null;
        }

        public PodcastSession ActiveSessionFor(Pawn pawn)
        {
            foreach (PodcastSession s in sessions)
            {
                if (s.IsActive && s.Involves(pawn))
                {
                    return s;
                }
            }
            return null;
        }

        public PodcastSession ActiveSessionAt(Thing table)
        {
            foreach (PodcastSession s in sessions)
            {
                if (s.IsActive && s.table == table)
                {
                    return s;
                }
            }
            return null;
        }

        // ---- Leader ------------------------------------------------------------

        public void SetLeader(Pawn pawn)
        {
            if (pawn == leader)
            {
                return;
            }
            Pawn previous = leader;
            leader = pawn;
            if (pawn != null)
            {
                Messages.Message("Rimfluence_LeaderAppointed".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, historical: false);
            }
            else if (previous != null)
            {
                Messages.Message("Rimfluence_LeaderRemoved".Translate(previous.LabelShort), MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }

        private void ValidateLeader()
        {
            if (leader == null)
            {
                return;
            }
            if (leader.Dead || leader.Discarded || leader.Faction != Faction.OfPlayer)
            {
                string name = leader.LabelShort;
                leader = null;
                Messages.Message("Rimfluence_LeaderLost".Translate(name), MessageTypeDefOf.NegativeEvent);
            }
        }

        // ---- Desk jobs ---------------------------------------------------------

        /// Called exactly once per completed "Promote the house" job.
        public double Promote(Pawn promoter)
        {
            double gain = Formulas.PromotionGain(InfluencerUtility.SocialLevelOf(promoter), HasLeader);
            popularity += gain;
            lastPromotionGain = gain;
            lastPromoterName = promoter.LabelShort;
            totalPromotions++;
            CompInfluencer comp = promoter.Influencer();
            if (comp != null)
            {
                comp.promotionsCompleted++;
            }
            Messages.Message(
                "Rimfluence_PromotionDone".Translate(promoter.LabelShort, InfluencerUtility.FormatNumber(gain, "0.0"), InfluencerUtility.FormatCount(popularity), InfluencerUtility.FormatMood(TotalMood)),
                new LookTargets(promoter), MessageTypeDefOf.SilentInput);
            return gain;
        }

        /// Called exactly once per completed "Edit content" job.
        public double ApplyEdit(Pawn editor)
        {
            double mood = Formulas.EditMoodBonus(InfluencerUtility.ArtisticLevelOf(editor));
            editMood = mood;
            editExpiresTick = Now + Tuning.EditBonusDurationTicks;
            lastEditorName = editor.LabelShort;
            totalEdits++;
            CompInfluencer comp = editor.Influencer();
            if (comp != null)
            {
                comp.editsCompleted++;
            }
            Messages.Message(
                "Rimfluence_EditDone".Translate(editor.LabelShort, InfluencerUtility.FormatMood(mood), Tuning.EditBonusDurationTicks.ToStringTicksToPeriod(), InfluencerUtility.FormatMood(TotalMood)),
                new LookTargets(editor), MessageTypeDefOf.PositiveEvent);
            return mood;
        }

        public void Notify_StreamCompleted(int silver)
        {
            totalStreams++;
            totalSilverEarned += silver;
        }

        // ---- Podcasts ----------------------------------------------------------

        private static List<Pawn> Lineup(Pawn host, List<Pawn> guests)
        {
            List<Pawn> all = new List<Pawn> { host };
            all.AddRange(guests);
            return all;
        }

        /// Returns null if this podcast can be recorded, or a player-facing
        /// (lower-case) reason why not.
        public string CanStartPodcast(Pawn host, List<Pawn> guests, Thing table)
        {
            if (!PodcastSeating.IsPodcastTable(table) || !table.Spawned || table.Destroyed)
            {
                return "Rimfluence_PodcastNoTable".Translate();
            }
            if (host == null)
            {
                return "Rimfluence_PodcastChooseHost".Translate();
            }
            if (guests == null || guests.Count < Tuning.PodcastMinGuests)
            {
                return "Rimfluence_PodcastChooseGuests".Translate();
            }
            if (guests.Contains(host))
            {
                return "Rimfluence_PodcastSamePawn".Translate();
            }
            if (ActiveSession != null)
            {
                return "Rimfluence_PodcastAlreadyActive".Translate();
            }
            int cooldown = PodcastCooldownTicksLeft;
            if (cooldown > 0)
            {
                return "Rimfluence_PodcastCooldown".Translate(cooldown.ToStringTicksToPeriod());
            }
            if (!PodcastSeating.RoomOk(table, out _))
            {
                return "Rimfluence_PodcastNotInRoom".Translate();
            }
            List<Pawn> all = Lineup(host, guests);
            foreach (Pawn p in all)
            {
                string problem = ParticipantProblem(p, table);
                if (problem != null)
                {
                    return problem;
                }
            }
            return PodcastSeating.TryAssignSeats(table, all, out _, out string seatProblem) ? null : seatProblem;
        }

        public static string ParticipantProblem(Pawn pawn, Thing table)
        {
            if (pawn.Dead || !pawn.Spawned)
            {
                return "Rimfluence_PawnUnavailable".Translate(pawn.LabelShort);
            }
            if (pawn.Map != table.Map)
            {
                return "Rimfluence_PawnOtherMap".Translate(pawn.LabelShort);
            }
            if (pawn.Downed)
            {
                return "Rimfluence_PawnDowned".Translate(pawn.LabelShort);
            }
            if (pawn.InMentalState)
            {
                return "Rimfluence_PawnMentalState".Translate(pawn.LabelShort);
            }
            if (pawn.Drafted)
            {
                return "Rimfluence_PawnDrafted".Translate(pawn.LabelShort);
            }
            if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
            {
                return "Rimfluence_PawnCannotTalk".Translate(pawn.LabelShort);
            }
            if (!pawn.CanReach(table, PathEndMode.Touch, Danger.Deadly))
            {
                return "Rimfluence_PawnCannotReach".Translate(pawn.LabelShort);
            }
            return null;
        }

        public bool TryStartPodcast(Pawn host, List<Pawn> guests, Thing table, out string failReason)
        {
            failReason = CanStartPodcast(host, guests, table);
            if (failReason != null)
            {
                return false;
            }
            List<Pawn> all = Lineup(host, guests);
            PodcastSeating.TryAssignSeats(table, all, out List<IntVec3> seats, out _);

            PodcastSession session = new PodcastSession
            {
                id = nextSessionId++,
                table = table,
                state = PodcastState.Gathering,
                createdTick = Now,
            };
            for (int i = 0; i < all.Count; i++)
            {
                session.participants.Add(new PodcastParticipant { pawn = all[i], seat = seats[i], isHost = i == 0 });
            }
            sessions.Add(session);

            // Guests first, host last; any failure cancels the whole episode.
            List<(Pawn pawn, Job job)> issued = new List<(Pawn, Job)>();
            foreach (PodcastParticipant entry in session.participants.OrderBy(p => p.isHost))
            {
                JobDef role = entry.isHost ? RimfluenceDefOf.Rimfluence_PodcastHost : RimfluenceDefOf.Rimfluence_PodcastGuest;
                Job job = JobMaker.MakeJob(role, table, entry.seat);
                if (!entry.pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc))
                {
                    failReason = "Rimfluence_PodcastCouldNotOrder".Translate();
                    Cancel(session, failReason, silent: true);
                    foreach ((Pawn pawn, Job given) in issued)
                    {
                        pawn.jobs.EndCurrentOrQueuedJob(given, JobCondition.InterruptForced);
                    }
                    return false;
                }
                issued.Add((entry.pawn, job));
            }
            Messages.Message("Rimfluence_PodcastScheduled".Translate(host.LabelShort, guests.Count.ToString()), new LookTargets(table), MessageTypeDefOf.NeutralEvent, historical: false);
            return true;
        }

        /// A participant's podcast job ended without the episode finishing.
        /// The host leaving cancels the episode; a guest leaving just drops them.
        public void Notify_ParticipantLeft(int sessionId, Pawn pawn)
        {
            PodcastSession session = SessionById(sessionId);
            PodcastParticipant entry = session?.EntryFor(pawn);
            if (session == null || !session.IsActive || entry == null)
            {
                return;
            }
            if (entry.isHost)
            {
                Cancel(session, "Rimfluence_PodcastCancelLeft".Translate(pawn.LabelShort));
            }
            else
            {
                // The guest's job is already ending, so it must not be ended again here.
                DropGuest(session, entry, "Rimfluence_PodcastGuestLeft".Translate(pawn.LabelShort), endJob: false);
            }
        }

        private void DropGuest(PodcastSession session, PodcastParticipant entry, string message, bool endJob = true)
        {
            session.participants.Remove(entry);
            Pawn pawn = entry.pawn;
            if (endJob && pawn != null && pawn.Spawned && pawn.CurJobDef == RimfluenceDefOf.Rimfluence_PodcastGuest)
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            if (session.GuestCount == 0)
            {
                Cancel(session, "Rimfluence_PodcastCancelNoGuests".Translate());
                return;
            }
            Messages.Message(message, new LookTargets(session.table), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        public void Cancel(PodcastSession session, string reason, bool silent = false)
        {
            if (!session.IsActive)
            {
                return;
            }
            session.state = PodcastState.Cancelled;
            session.finishedTick = Now;
            session.cancelReason = reason;
            if (!silent)
            {
                Messages.Message("Rimfluence_PodcastCancelled".Translate(reason), new LookTargets(session.table), MessageTypeDefOf.NegativeEvent);
            }
        }

        private void BeginRecording(PodcastSession session)
        {
            session.state = PodcastState.Recording;
            session.recordingStartedTick = Now;
            foreach (PodcastParticipant p in session.participants)
            {
                p.followersAtStart = p.pawn.Influencer()?.followers ?? 0.0;
            }
        }

        /// The single payout point for a podcast. The state flips to Completed
        /// before anything is paid, and only unfinished sessions are saved, so a
        /// reload can never pay the same episode twice.
        private void CompletePodcast(PodcastSession session)
        {
            if (session.state != PodcastState.Recording)
            {
                return;
            }
            session.state = PodcastState.Completed;
            session.finishedTick = Now;
            lastPodcastCompletedTick = Now;

            List<PodcastParticipant> lineup = session.participants.OrderByDescending(p => p.isHost).ToList();
            double[] starts = lineup.Select(p => Math.Max(0.0, p.followersAtStart)).ToArray();
            double total = starts.Sum();
            int silver = Formulas.PodcastSilver(starts);
            session.silverPaid = silver;

            int share = silver / lineup.Count;
            int remainder = silver - share * lineup.Count;
            List<string> gains = new List<string>();
            for (int i = 0; i < lineup.Count; i++)
            {
                PodcastParticipant p = lineup[i];
                p.gain = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(p.pawn), InfluencerUtility.SocialLevelOf(p.pawn), starts[i], total - starts[i]);
                InfluencerUtility.AddFollowers(p.pawn, p.gain);
                CompInfluencer comp = p.pawn.Influencer();
                if (comp != null)
                {
                    comp.podcastsCompleted++;
                    comp.silverEarned += share + (p.isHost ? remainder : 0);
                }
                gains.Add(p.pawn.LabelShort + " +" + InfluencerUtility.FormatCount(p.gain));
            }

            totalPodcasts++;
            totalSilverEarned += silver;
            lastEpisodeHost = session.Host?.LabelShort ?? "?";
            lastEpisodeGuestCount = session.GuestCount;
            lastEpisodeSilver = silver;
            InfluencerUtility.SpawnSilver(silver, session.table.Position, session.table.Map);

            Messages.Message(
                "Rimfluence_PodcastFinished".Translate(session.GuestCount.ToString(), silver.ToString(), string.Join(", ", gains)),
                new LookTargets(session.table), MessageTypeDefOf.PositiveEvent);
        }

        /// Returns a cancel reason if the whole session can no longer continue.
        private string SessionProblem(PodcastSession s)
        {
            if (s.table == null || s.table.Destroyed || !s.table.Spawned)
            {
                return "Rimfluence_PodcastCancelTable".Translate();
            }
            Pawn host = s.Host;
            if (host == null || PawnGone(s, host, RimfluenceDefOf.Rimfluence_PodcastHost))
            {
                return "Rimfluence_PodcastCancelLeft".Translate(host?.LabelShort ?? "?");
            }
            return null;
        }

        private bool PawnGone(PodcastSession s, Pawn pawn, JobDef role)
        {
            if (pawn.Dead || pawn.Downed || pawn.MapHeld != s.table.Map)
            {
                return true;
            }
            // Ordered jobs can sit in the queue for a moment; after that, every
            // participant must still be doing their podcast job.
            return Now - s.createdTick > 300 && !HasJob(pawn, role);
        }

        private static bool HasJob(Pawn pawn, JobDef def)
        {
            if (pawn.CurJobDef == def)
            {
                return true;
            }
            foreach (QueuedJob queued in pawn.jobs.jobQueue)
            {
                if (queued.job.def == def)
                {
                    return true;
                }
            }
            return false;
        }

        private void TickSessions()
        {
            int now = Now;
            for (int i = sessions.Count - 1; i >= 0; i--)
            {
                PodcastSession s = sessions[i];
                if (s.IsFinished)
                {
                    if (now - s.finishedTick > Tuning.FinishedSessionKeepTicks)
                    {
                        sessions.RemoveAt(i);
                    }
                    continue;
                }
                string problem = SessionProblem(s);
                if (problem != null)
                {
                    Cancel(s, problem);
                    continue;
                }
                foreach (PodcastParticipant guest in s.Guests.ToList())
                {
                    if (guest.pawn == null || PawnGone(s, guest.pawn, RimfluenceDefOf.Rimfluence_PodcastGuest))
                    {
                        DropGuest(s, guest, "Rimfluence_PodcastGuestLeft".Translate(guest.pawn?.LabelShort ?? "?"));
                        if (!s.IsActive)
                        {
                            break;
                        }
                    }
                }
                if (!s.IsActive)
                {
                    continue;
                }

                bool everyoneSeated = s.participants.All(p => JobDriver_Podcast.IsInPlace(p, s));
                if (everyoneSeated)
                {
                    if (s.state == PodcastState.Gathering)
                    {
                        BeginRecording(s);
                    }
                    s.progressTicks++;
                    if (s.progressTicks >= Tuning.PodcastDurationTicks)
                    {
                        CompletePodcast(s);
                    }
                }
                else if (s.state == PodcastState.Gathering && now - s.createdTick > Tuning.PodcastGatherTimeoutTicks)
                {
                    // Start without latecomers if the host and at least one guest made it.
                    List<PodcastParticipant> late = s.participants.Where(p => !JobDriver_Podcast.IsInPlace(p, s)).ToList();
                    if (late.Any(p => p.isHost) || late.Count >= s.participants.Count - 1)
                    {
                        Cancel(s, "Rimfluence_PodcastCancelTimeout".Translate());
                        continue;
                    }
                    foreach (PodcastParticipant p in late)
                    {
                        DropGuest(s, p, "Rimfluence_PodcastGuestLate".Translate(p.pawn?.LabelShort ?? "?"));
                    }
                }
            }
        }

        // ---- Tick / save -------------------------------------------------------

        public override void GameComponentTick()
        {
            if (sessions.Count > 0)
            {
                TickSessions();
            }
            if (Now % Tuning.PopularityDecayIntervalTicks == 0)
            {
                popularity = Formulas.PopularityAfterDecay(popularity, Tuning.PopularityDecayIntervalTicks);
                ValidateLeader();
                StreamerComputerOwnership.RemoveInvalidOwners();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref popularity, "popularity", 0.0);
            Scribe_References.Look(ref leader, "leader");
            Scribe_Values.Look(ref editMood, "editMood", 0.0);
            Scribe_Values.Look(ref editExpiresTick, "editExpiresTick", -1);
            Scribe_Values.Look(ref lastEditorName, "lastEditorName");
            Scribe_Values.Look(ref lastPromotionGain, "lastPromotionGain", 0.0);
            Scribe_Values.Look(ref lastPromoterName, "lastPromoterName");
            Scribe_Values.Look(ref lastPodcastCompletedTick, "lastPodcastCompletedTick", -1);
            Scribe_Values.Look(ref nextSessionId, "nextSessionId", 1);
            // Only unfinished episodes are saved. A finished episode has already
            // paid (or was cancelled), so dropping it can never cause a second
            // payout, and it avoids saving references to pawns that may be gone.
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                List<PodcastSession> active = sessions.FindAll(s => s.IsActive);
                Scribe_Collections.Look(ref active, "podcastSessions", LookMode.Deep);
            }
            else
            {
                Scribe_Collections.Look(ref sessions, "podcastSessions", LookMode.Deep);
            }
            Scribe_Values.Look(ref lastEpisodeHost, "lastEpisodeHost");
            Scribe_Values.Look(ref lastEpisodeGuestCount, "lastEpisodeGuestCount", 0);
            Scribe_Values.Look(ref lastEpisodeSilver, "lastEpisodeSilver", 0);
            Scribe_Values.Look(ref totalSilverEarned, "totalSilverEarned", 0);
            Scribe_Values.Look(ref totalStreams, "totalStreams", 0);
            Scribe_Values.Look(ref totalPodcasts, "totalPodcasts", 0);
            Scribe_Values.Look(ref totalPromotions, "totalPromotions", 0);
            Scribe_Values.Look(ref totalEdits, "totalEdits", 0);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (sessions == null)
                {
                    sessions = new List<PodcastSession>();
                }
                sessions.RemoveAll(s => s == null);
            }
        }

        // ---- Dev-mode helpers (used by DebugActions_Rimfluence / SelfCheck) ----

        public void Debug_SetPopularity(double value)
        {
            popularity = Math.Max(0.0, value);
        }

        public void Debug_ResetPodcastCooldown()
        {
            lastPodcastCompletedTick = -1;
        }

        public void Debug_FinishRecordingSoon()
        {
            PodcastSession s = ActiveSession;
            if (s != null && s.state == PodcastState.Recording)
            {
                s.progressTicks = Math.Max(s.progressTicks, Tuning.PodcastDurationTicks - 60);
            }
        }
    }
}
