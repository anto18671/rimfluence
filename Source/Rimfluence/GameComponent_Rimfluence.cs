using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// The influencer house: shared popularity, the editor's temporary mood
    /// bonus, the appointed leader (independent of Ideology roles), the ticket
    /// inbox the leader works through, podcast sessions and lifetime totals.
    /// Saved with the game.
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

        private List<HouseTicket> tickets = new List<HouseTicket>();
        private int nextTicketId = 1;
        private List<TicketLogEntry> ticketLog = new List<TicketLogEntry>();

        private int lastPodcastCompletedTick = -1;
        private int nextSessionId = 1;
        private List<PodcastSession> sessions = new List<PodcastSession>();

        private string lastEpisodeHost;
        private int lastEpisodeGuestCount;
        private int lastEpisodeSilver;

        private int totalSilverEarned;
        private int totalStreams;
        private int totalPodcasts;
        private int totalTickets;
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
        public int TotalSilverEarned => totalSilverEarned;
        public int TotalStreams => totalStreams;
        public int TotalPodcasts => totalPodcasts;
        public int TotalTickets => totalTickets;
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

        // ---- Ticket inbox ------------------------------------------------------

        /// Handling order: pinned tickets first, then the one expiring soonest.
        public List<HouseTicket> TicketsInOrder()
        {
            return tickets.OrderBy(t => t.pinned ? 0 : 1).ThenBy(t => t.expiresTick).ThenBy(t => t.id).ToList();
        }

        public int TicketCount => tickets.Count;

        public IEnumerable<TicketLogEntry> TicketLog => ticketLog;

        /// The ticket the leader handles next, or null when the inbox is empty.
        public HouseTicket NextTicket
        {
            get
            {
                HouseTicket best = null;
                foreach (HouseTicket t in tickets)
                {
                    if (best == null
                        || (t.pinned && !best.pinned)
                        || (t.pinned == best.pinned && (t.expiresTick < best.expiresTick || (t.expiresTick == best.expiresTick && t.id < best.id))))
                    {
                        best = t;
                    }
                }
                return best;
            }
        }

        public HouseTicket TicketById(int id)
        {
            if (id <= 0)
            {
                return null;
            }
            foreach (HouseTicket t in tickets)
            {
                if (t.id == id)
                {
                    return t;
                }
            }
            return null;
        }

        /// The ticket the leader is working on right now, if any.
        public HouseTicket TicketInProgress => leader?.jobs?.curDriver is JobDriver_HandleTicket driver ? TicketById(driver.TicketId) : null;

        public bool IsBeingHandled(HouseTicket ticket) => ticket != null && TicketInProgress == ticket;

        /// Tickets arrive only while there is someone to handle them.
        public bool ReceivesTickets => leader != null && AnyManagerDesk();

        public static bool AnyManagerDesk()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Thing t in map.listerThings.ThingsOfDef(RimfluenceDefOf.Rimfluence_ManagerDesk))
                {
                    if (t.Faction == Faction.OfPlayer)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// Null if this pawn can handle tickets at a manager desk now, otherwise
        /// a lower-case reason (shown in the right-click menu).
        public string TicketWorkProblem(Pawn pawn)
        {
            if (leader == null)
            {
                return "Rimfluence_TicketNeedLeader".Translate();
            }
            if (pawn != leader)
            {
                return "Rimfluence_TicketLeaderOnly".Translate(leader.LabelShort);
            }
            if (NextTicket == null)
            {
                return "Rimfluence_TicketNoneOpen".Translate();
            }
            return null;
        }

        public void SetPinned(HouseTicket ticket, bool pinned)
        {
            if (ticket != null)
            {
                ticket.pinned = pinned;
            }
        }

        /// Player rejects a ticket. Dismissing a threat (PR crisis, troll
        /// campaign) counts as ignoring it.
        public void Dismiss(HouseTicket ticket)
        {
            if (ticket == null || !tickets.Contains(ticket))
            {
                return;
            }
            if (ticket.IsThreat)
            {
                Expire(ticket);
                return;
            }
            tickets.Remove(ticket);
            AddLog("Rimfluence_TicketLogDismissed".Translate(ticket.Label), good: false);
        }

        /// Puts a new ticket in the inbox, without any message. Null if a collab
        /// or troll campaign has nobody to be about.
        private HouseTicket CreateTicket(TicketKind kind, Pawn subject)
        {
            bool needsSubject = Formulas.TicketNeedsSubject(kind);
            if (needsSubject && subject == null)
            {
                subject = kind == TicketKind.Troll ? PickTrollTarget() : PickCollabSubject();
                if (subject == null)
                {
                    return null;
                }
            }
            HouseTicket ticket = new HouseTicket
            {
                id = nextTicketId++,
                kind = kind,
                createdTick = Now,
                expiresTick = Now + Formulas.SpecFor(kind).deadlineTicks,
                subject = needsSubject ? subject : null,
            };
            tickets.Add(ticket);
            return ticket;
        }

        public HouseTicket AddTicket(TicketKind kind, Pawn subject = null)
        {
            HouseTicket ticket = CreateTicket(kind, subject);
            if (ticket == null)
            {
                return null;
            }
            string due = ticket.TicksLeft.ToStringTicksToPeriod();
            switch (kind)
            {
                case TicketKind.Crisis:
                    Messages.Message(
                        "Rimfluence_TicketCrisisArrived".Translate(due, InfluencerUtility.FormatCount(Formulas.CrisisPenalty(popularity))),
                        MessageTypeDefOf.NegativeEvent);
                    break;
                case TicketKind.Troll:
                    Messages.Message(
                        "Rimfluence_TicketTrollArrived".Translate(ticket.subject.LabelShort, due, InfluencerUtility.FormatCount(ticket.TrollPenaltyNow)),
                        new LookTargets(ticket.subject), MessageTypeDefOf.NegativeEvent);
                    break;
                default:
                    Messages.Message("Rimfluence_TicketArrived".Translate(ticket.Label, due), MessageTypeDefOf.SilentInput, historical: false);
                    break;
            }
            return ticket;
        }

        /// Collab requests go to colonists, more often to those with bigger audiences.
        private static Pawn PickCollabSubject()
        {
            List<Pawn> colonists = InfluencerUtility.AllColonists();
            if (colonists.Count == 0)
            {
                return null;
            }
            return colonists.RandomElementByWeight(p => 25f + (float)Math.Sqrt(Math.Max(0.0, p.Influencer()?.followers ?? 0.0)));
        }

        /// Trolls only go after colonists who have an audience to lose, more
        /// often the bigger ones. Null when nobody has followers yet.
        private static Pawn PickTrollTarget()
        {
            List<Pawn> targets = InfluencerUtility.AllColonists().FindAll(p => (p.Influencer()?.followers ?? 0.0) >= 1.0);
            if (targets.Count == 0)
            {
                return null;
            }
            return targets.RandomElementByWeight(p => (float)Math.Sqrt(p.Influencer().followers));
        }

        private void TryReceiveTicket()
        {
            if (tickets.Count >= Tuning.TicketInboxMax || !ReceivesTickets)
            {
                return;
            }
            if (!Rand.MTBEventOccurs((float)Tuning.TicketMeanDaysBetween, Tuning.TicksPerDay, Tuning.TicketCheckIntervalTicks))
            {
                return;
            }
            bool hasInfluencers = InfluencerUtility.AllColonists().Count > 0;
            AddTicket(Formulas.PickTicketKind(Rand.Value, popularity, hasInfluencers));
        }

        private void TickTickets()
        {
            for (int i = tickets.Count - 1; i >= 0; i--)
            {
                HouseTicket t = tickets[i];
                if (t.SubjectGone)
                {
                    tickets.RemoveAt(i);
                    AddLog("Rimfluence_TicketLogWithdrawn".Translate(t.Label), good: false);
                }
                else if (t.expiresTick <= Now && !IsBeingHandled(t))
                {
                    Expire(t);
                }
            }
            TryReceiveTicket();
        }

        private void Expire(HouseTicket ticket)
        {
            tickets.Remove(ticket);
            if (ticket.kind == TicketKind.Crisis)
            {
                double loss = Formulas.CrisisPenalty(popularity);
                popularity = Math.Max(0.0, popularity - loss);
                AddLog("Rimfluence_TicketLogCrisisIgnored".Translate(InfluencerUtility.FormatCount(loss)), good: false);
                Messages.Message("Rimfluence_TicketCrisisIgnored".Translate(InfluencerUtility.FormatCount(loss), InfluencerUtility.FormatMood(TotalMood)), MessageTypeDefOf.NegativeEvent);
                return;
            }
            if (ticket.kind == TicketKind.Troll && !ticket.SubjectGone)
            {
                Pawn target = ticket.subject;
                string lost = InfluencerUtility.FormatCount(InfluencerUtility.RemoveFollowers(target, ticket.TrollPenaltyNow));
                AddLog("Rimfluence_TicketLogTrollIgnored".Translate(target.LabelShort, lost), good: false);
                Messages.Message("Rimfluence_TicketTrollIgnored".Translate(target.LabelShort, lost), new LookTargets(target), MessageTypeDefOf.NegativeEvent);
                return;
            }
            AddLog("Rimfluence_TicketLogExpired".Translate(ticket.Label), good: false);
            Messages.Message("Rimfluence_TicketExpired".Translate(ticket.Label), MessageTypeDefOf.SilentInput, historical: false);
        }

        private void AddLog(string text, bool good)
        {
            ticketLog.Insert(0, new TicketLogEntry { tick = Now, text = text, good = good });
            while (ticketLog.Count > Tuning.TicketLogLength)
            {
                ticketLog.RemoveAt(ticketLog.Count - 1);
            }
        }

        /// The single payout point for a ticket, called once per completed
        /// "Handle ticket" job. The ticket leaves the inbox before anything is
        /// paid, so a save made afterwards can never pay it again.
        public void CompleteTicket(int ticketId, Pawn handler, Thing desk)
        {
            HouseTicket ticket = TicketById(ticketId);
            if (ticket == null)
            {
                return;
            }
            tickets.Remove(ticket);

            double social = InfluencerUtility.SocialLevelOf(handler);
            double gain = Formulas.TicketPopularityGain(ticket.kind, social);
            string gainText = InfluencerUtility.FormatNumber(gain, "0");
            string result;
            switch (ticket.kind)
            {
                case TicketKind.Sponsorship:
                {
                    int silver = Formulas.SponsorshipSilver(popularity, social);
                    PayTicketSilver(silver, handler, desk);
                    result = "Rimfluence_RewardSilver".Translate(silver.ToString(), gainText);
                    break;
                }
                case TicketKind.Merch:
                {
                    int silver = Formulas.MerchSilver(InfluencerUtility.CombinedFollowers(), social);
                    PayTicketSilver(silver, handler, desk);
                    result = "Rimfluence_RewardSilver".Translate(silver.ToString(), gainText);
                    break;
                }
                case TicketKind.Collab:
                {
                    Pawn subject = ticket.subject;
                    double followers = subject == null || ticket.SubjectGone ? 0.0 : InfluencerUtility.CollabGainPreview(subject);
                    if (followers > 0.0)
                    {
                        InfluencerUtility.AddFollowers(subject, followers);
                    }
                    result = "Rimfluence_RewardCollab".Translate(InfluencerUtility.FormatCount(followers), subject?.LabelShort ?? "?", gainText);
                    break;
                }
                case TicketKind.Shoutout:
                {
                    // Every gain is worked out before any is added, so the
                    // order of colonists never changes anyone's share.
                    List<Pawn> colonists = InfluencerUtility.AllColonists();
                    List<double> gains = colonists.Select(p => InfluencerUtility.ShoutoutGainPreview(p)).ToList();
                    for (int i = 0; i < colonists.Count; i++)
                    {
                        InfluencerUtility.AddFollowers(colonists[i], gains[i]);
                    }
                    result = "Rimfluence_RewardShoutout".Translate(InfluencerUtility.FormatCount(gains.Sum()), colonists.Count.ToString(), gainText);
                    break;
                }
                case TicketKind.MediaTraining:
                    handler.skills?.Learn(SkillDefOf.Social, Tuning.MediaTrainingSocialXp);
                    result = "Rimfluence_RewardMediaTraining".Translate(InfluencerUtility.FormatCount(Tuning.MediaTrainingSocialXp), handler.LabelShort, gainText);
                    break;
                default:
                    result = "Rimfluence_RewardPopularity".Translate(gainText);
                    break;
            }
            popularity += gain;
            totalTickets++;
            CompInfluencer comp = handler.Influencer();
            if (comp != null)
            {
                comp.ticketsHandled++;
            }
            AddLog("Rimfluence_TicketLogDone".Translate(ticket.Label, result), good: true);
            Messages.Message(
                "Rimfluence_TicketDone".Translate(handler.LabelShort, ticket.Label, result, InfluencerUtility.FormatMood(TotalMood)),
                new LookTargets(handler), MessageTypeDefOf.PositiveEvent, historical: false);
        }

        /// Silver from a ticket goes on the floor at the desk's chair spot and
        /// counts as earned by the leader who handled it.
        private void PayTicketSilver(int silver, Pawn handler, Thing desk)
        {
            totalSilverEarned += silver;
            CompInfluencer handlerComp = handler.Influencer();
            if (handlerComp != null)
            {
                handlerComp.silverEarned += silver;
            }
            IntVec3 spot = desk != null && desk.Spawned ? desk.InteractionCell : handler.Position;
            InfluencerUtility.SpawnSilver(silver, spot, desk?.MapHeld ?? handler.MapHeld);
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
                StationOwnership.RemoveInvalidOwners();
            }
            if (Now % Tuning.TicketCheckIntervalTicks == 0)
            {
                TickTickets();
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
            Scribe_Collections.Look(ref tickets, "tickets", LookMode.Deep);
            Scribe_Values.Look(ref nextTicketId, "nextTicketId", 1);
            Scribe_Collections.Look(ref ticketLog, "ticketLog", LookMode.Deep);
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
            Scribe_Values.Look(ref totalTickets, "totalTickets", 0);
            Scribe_Values.Look(ref totalEdits, "totalEdits", 0);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (sessions == null)
                {
                    sessions = new List<PodcastSession>();
                }
                sessions.RemoveAll(s => s == null);
                if (tickets == null)
                {
                    tickets = new List<HouseTicket>();
                }
                tickets.RemoveAll(t => t == null);
                if (ticketLog == null)
                {
                    ticketLog = new List<TicketLogEntry>();
                }
                ticketLog.RemoveAll(e => e == null);
            }
        }

        // ---- Dev-mode helpers (used by DebugActions_Rimfluence / SelfCheck) ----

        public void Debug_SetPopularity(double value)
        {
            popularity = Math.Max(0.0, value);
        }

        /// Used by the self-check: makes a pawn leader without a message.
        public void Debug_SetLeaderSilently(Pawn pawn)
        {
            leader = pawn;
        }

        /// Used by the self-check: adds a test ticket without a message.
        public HouseTicket Debug_AddTicketSilently(TicketKind kind)
        {
            return CreateTicket(kind, null);
        }

        /// Used by the self-check: removes a test ticket without logging it.
        public void Debug_RemoveTicket(HouseTicket ticket)
        {
            tickets.Remove(ticket);
        }

        public void Debug_RestoreTicket(HouseTicket ticket)
        {
            if (ticket != null && !tickets.Contains(ticket))
            {
                tickets.Add(ticket);
            }
        }

        /// Used by the self-check: sets the real inbox aside so the checks see
        /// only their own test tickets.
        public List<HouseTicket> Debug_TakeAllTickets()
        {
            List<HouseTicket> taken = new List<HouseTicket>(tickets);
            tickets.Clear();
            return taken;
        }

        public void Debug_PutBackTickets(List<HouseTicket> taken)
        {
            foreach (HouseTicket t in taken)
            {
                Debug_RestoreTicket(t);
            }
        }

        public void Debug_ExpireAllTickets()
        {
            foreach (HouseTicket t in tickets)
            {
                t.expiresTick = Now;
            }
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
