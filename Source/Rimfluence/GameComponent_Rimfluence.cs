using System;
using System.Collections.Generic;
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
        private string lastEpisodeGuest;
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
        public string LastEpisodeGuest => lastEpisodeGuest;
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

        public PodcastSession ActiveSessionAt(Thing venue)
        {
            foreach (PodcastSession s in sessions)
            {
                if (s.IsActive && s.venue == venue)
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

        /// Returns null if a podcast can be recorded with these participants, or
        /// a player-facing reason why not.
        public string CanStartPodcast(Pawn host, Pawn guest, Thing venue)
        {
            if (venue == null || !venue.Spawned || venue.Destroyed)
            {
                return "Rimfluence_PodcastNoVenue".Translate();
            }
            if (host == null || guest == null)
            {
                return "Rimfluence_PodcastChoosePawns".Translate();
            }
            if (host == guest)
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
            if (!InfluencerUtility.IsPowered(venue))
            {
                return "Rimfluence_NoPower".Translate();
            }
            // An assigned computer hosts podcasts only with its owner taking part.
            Pawn owner = StreamerComputerOwnership.OwnerOf(venue);
            if (owner != null && owner != host && owner != guest)
            {
                return "Rimfluence_PodcastVenueAssigned".Translate(owner.LabelShort);
            }
            if (!InfluencerUtility.TryFindGuestCell(venue, out IntVec3 guestCell))
            {
                return "Rimfluence_PodcastNoGuestSeat".Translate();
            }
            string participantProblem = ParticipantProblem(host, venue, venue.InteractionCell) ?? ParticipantProblem(guest, venue, guestCell);
            if (participantProblem != null)
            {
                return participantProblem;
            }
            // Someone else streaming here blocks the episode; the host or guest
            // streaming here is fine (their podcast job replaces the stream).
            Pawn user = venue.Map.reservationManager.FirstRespectedReserver(venue, host);
            if (user != null && user != host && user != guest)
            {
                return "Rimfluence_PodcastVenueInUse".Translate(user.LabelShort);
            }
            return null;
        }

        public static string ParticipantProblem(Pawn pawn, Thing venue, IntVec3 seat)
        {
            if (pawn.Dead || !pawn.Spawned)
            {
                return "Rimfluence_PawnUnavailable".Translate(pawn.LabelShort);
            }
            if (pawn.Map != venue.Map)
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
            if (!pawn.CanReach(seat, PathEndMode.OnCell, Danger.Deadly))
            {
                return "Rimfluence_PawnCannotReach".Translate(pawn.LabelShort);
            }
            return null;
        }

        public bool TryStartPodcast(Pawn host, Pawn guest, Thing venue, out string failReason)
        {
            failReason = CanStartPodcast(host, guest, venue);
            if (failReason != null)
            {
                return false;
            }
            InfluencerUtility.TryFindGuestCell(venue, out IntVec3 guestCell);

            PodcastSession session = new PodcastSession
            {
                id = nextSessionId++,
                host = host,
                guest = guest,
                venue = venue,
                guestCell = guestCell,
                state = PodcastState.Gathering,
                createdTick = Now,
            };
            sessions.Add(session);

            // Guest first: if the guest was streaming at this computer, ending that
            // job frees the computer before the host reserves it.
            Job guestJob = JobMaker.MakeJob(RimfluenceDefOf.Rimfluence_PodcastGuest, venue, guestCell);
            Job hostJob = JobMaker.MakeJob(RimfluenceDefOf.Rimfluence_PodcastHost, venue, venue.InteractionCell);
            bool guestOk = guest.jobs.TryTakeOrderedJob(guestJob, JobTag.Misc);
            bool hostOk = guestOk && host.jobs.TryTakeOrderedJob(hostJob, JobTag.Misc);
            if (!hostOk || !guestOk)
            {
                failReason = "Rimfluence_PodcastCouldNotOrder".Translate();
                Cancel(session, failReason, silent: true);
                if (guestOk)
                {
                    guest.jobs.EndCurrentOrQueuedJob(guestJob, JobCondition.InterruptForced);
                }
                return false;
            }
            Messages.Message("Rimfluence_PodcastScheduled".Translate(host.LabelShort, guest.LabelShort), new LookTargets(venue), MessageTypeDefOf.NeutralEvent, historical: false);
            return true;
        }

        public void Notify_ParticipantLeft(int sessionId, Pawn pawn)
        {
            PodcastSession session = SessionById(sessionId);
            if (session != null && session.IsActive)
            {
                Cancel(session, "Rimfluence_PodcastCancelLeft".Translate(pawn.LabelShort));
            }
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
                Messages.Message("Rimfluence_PodcastCancelled".Translate(reason), new LookTargets(session.venue), MessageTypeDefOf.NegativeEvent);
            }
        }

        private void BeginRecording(PodcastSession session)
        {
            session.state = PodcastState.Recording;
            session.recordingStartedTick = Now;
            session.hostFollowersAtStart = session.host.Influencer()?.followers ?? 0.0;
            session.guestFollowersAtStart = session.guest.Influencer()?.followers ?? 0.0;
        }

        /// The single payout point for a podcast. The state flips to Completed
        /// before anything is paid, and that state is saved, so a reload can
        /// never pay the same episode twice.
        private void CompletePodcast(PodcastSession session)
        {
            if (session.state != PodcastState.Recording)
            {
                return;
            }
            session.state = PodcastState.Completed;
            session.finishedTick = Now;
            lastPodcastCompletedTick = Now;

            Pawn host = session.host;
            Pawn guest = session.guest;
            double hostStart = session.hostFollowersAtStart;
            double guestStart = session.guestFollowersAtStart;

            int silver = Formulas.PodcastSilver(hostStart, guestStart);
            double hostGain = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(host), InfluencerUtility.SocialLevelOf(host), hostStart, guestStart);
            double guestGain = Formulas.PodcastFollowerGain(InfluencerUtility.BeautyOf(guest), InfluencerUtility.SocialLevelOf(guest), guestStart, hostStart);
            session.silverPaid = silver;
            session.hostGain = hostGain;
            session.guestGain = guestGain;

            InfluencerUtility.AddFollowers(host, hostGain);
            InfluencerUtility.AddFollowers(guest, guestGain);

            int hostShare = (silver + 1) / 2;
            CompInfluencer hostComp = host.Influencer();
            CompInfluencer guestComp = guest.Influencer();
            if (hostComp != null)
            {
                hostComp.podcastsCompleted++;
                hostComp.silverEarned += hostShare;
            }
            if (guestComp != null)
            {
                guestComp.podcastsCompleted++;
                guestComp.silverEarned += silver - hostShare;
            }
            totalPodcasts++;
            totalSilverEarned += silver;
            lastEpisodeHost = host.LabelShort;
            lastEpisodeGuest = guest.LabelShort;
            lastEpisodeSilver = silver;
            InfluencerUtility.SpawnSilver(silver, session.venue.InteractionCell, session.venue.Map);

            Messages.Message(
                "Rimfluence_PodcastFinished".Translate(host.LabelShort, guest.LabelShort, silver.ToString(), InfluencerUtility.FormatCount(hostGain), InfluencerUtility.FormatCount(guestGain)),
                new LookTargets(session.venue), MessageTypeDefOf.PositiveEvent);
        }

        /// Returns a cancel reason if the session can no longer continue.
        private string SessionProblem(PodcastSession s)
        {
            if (s.host == null || s.guest == null || s.venue == null)
            {
                return "Rimfluence_PodcastCancelMissing".Translate();
            }
            if (s.venue.Destroyed || !s.venue.Spawned)
            {
                return "Rimfluence_PodcastCancelVenue".Translate();
            }
            if (!InfluencerUtility.IsPowered(s.venue))
            {
                return "Rimfluence_NoPower".Translate();
            }
            foreach (Pawn p in new[] { s.host, s.guest })
            {
                if (p.Dead || p.Downed || p.MapHeld != s.venue.Map)
                {
                    return "Rimfluence_PodcastCancelLeft".Translate(p.LabelShort);
                }
            }
            // Ordered jobs can sit in the queue for a moment; after that, both
            // pawns must still be doing their podcast job.
            if (Now - s.createdTick > 300)
            {
                if (!HasJob(s.host, RimfluenceDefOf.Rimfluence_PodcastHost))
                {
                    return "Rimfluence_PodcastCancelLeft".Translate(s.host.LabelShort);
                }
                if (!HasJob(s.guest, RimfluenceDefOf.Rimfluence_PodcastGuest))
                {
                    return "Rimfluence_PodcastCancelLeft".Translate(s.guest.LabelShort);
                }
            }
            return null;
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
                bool hostReady = JobDriver_Podcast.IsInPlace(s.host, s, RimfluenceDefOf.Rimfluence_PodcastHost);
                bool guestReady = JobDriver_Podcast.IsInPlace(s.guest, s, RimfluenceDefOf.Rimfluence_PodcastGuest);
                if (hostReady && guestReady)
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
                    Cancel(s, "Rimfluence_PodcastCancelTimeout".Translate());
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
            Scribe_Values.Look(ref lastEpisodeGuest, "lastEpisodeGuest");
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
