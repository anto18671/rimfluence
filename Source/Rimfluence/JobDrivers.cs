using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace Rimfluence
{
    /// Walk to the station's interaction cell (which rotates with the building),
    /// work there for a fixed time, then complete exactly once.
    public abstract class JobDriver_StationWork : JobDriver
    {
        private bool workCompleted;

        protected Thing Station => job.GetTarget(TargetIndex.A).Thing;

        protected abstract int WorkTicks { get; }

        protected abstract SkillDef WorkSkill { get; }

        protected abstract float XpPerTick { get; }

        protected virtual bool RequiresPower => false;

        protected virtual void OnWorkStarted()
        {
        }

        protected abstract void OnWorkCompleted();

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Station, job, 1, -1, null, errorOnFailed)
                && pawn.ReserveSittableOrSpot(Station.InteractionCell, job, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            if (RequiresPower)
            {
                this.FailOn(() => !InfluencerUtility.IsPowered(Station));
            }
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);

            Toil work = ToilMaker.MakeToil("RimfluenceStationWork");
            work.initAction = OnWorkStarted;
            work.tickIntervalAction = delta =>
            {
                pawn.skills?.Learn(WorkSkill, XpPerTick * delta);
                pawn.GainComfortFromCellIfPossible(delta, chairsOnly: true);
            };
            work.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
            work.defaultCompleteMode = ToilCompleteMode.Delay;
            work.defaultDuration = WorkTicks;
            work.WithProgressBarToilDelay(TargetIndex.A);
            work.activeSkill = () => WorkSkill;
            yield return work;

            Toil finish = ToilMaker.MakeToil("RimfluenceStationFinish");
            finish.initAction = () =>
            {
                if (workCompleted)
                {
                    return;
                }
                workCompleted = true;
                OnWorkCompleted();
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref workCompleted, "rimfluenceWorkCompleted", false);
        }
    }

    public class JobDriver_Stream : JobDriver_StationWork
    {
        /// Audience when the stream began; the payout is based on this, not on
        /// the (larger) audience at the end. Saved, so a reload keeps it.
        private double followersAtStart = -1.0;

        protected override int WorkTicks => Tuning.StreamDurationTicks;
        protected override SkillDef WorkSkill => SkillDefOf.Social;
        protected override float XpPerTick => Tuning.StreamSocialXpPerTick;
        protected override bool RequiresPower => true;

        protected override void OnWorkStarted()
        {
            if (followersAtStart < 0.0)
            {
                followersAtStart = pawn.Influencer()?.followers ?? 0.0;
            }
        }

        protected override void OnWorkCompleted()
        {
            double start = followersAtStart >= 0.0 ? followersAtStart : (pawn.Influencer()?.followers ?? 0.0);
            InfluencerUtility.CompleteStream(pawn, Station, start);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref followersAtStart, "rimfluenceFollowersAtStart", -1.0);
        }
    }

    /// The house leader works one ticket from the inbox at a manager desk. The
    /// ticket is picked when the job starts (pinned first, then soonest to
    /// expire) and saved with the job, so a reload finishes the same ticket.
    /// The job stops if the ticket is dismissed or the pawn stops being leader.
    public class JobDriver_HandleTicket : JobDriver_StationWork
    {
        private int ticketId;

        public int TicketId => ticketId;

        private HouseTicket Ticket => GameComponent_Rimfluence.Instance?.TicketById(ticketId);

        protected override int WorkTicks => Ticket?.Spec.workTicks ?? 1;
        protected override SkillDef WorkSkill => SkillDefOf.Social;
        protected override float XpPerTick => Tuning.TicketSocialXpPerTick;

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (ticketId == 0)
            {
                ticketId = GameComponent_Rimfluence.Instance?.NextTicket?.id ?? 0;
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(() =>
            {
                GameComponent_Rimfluence house = GameComponent_Rimfluence.Instance;
                return house == null || house.Leader != pawn || house.TicketById(ticketId) == null;
            });
            foreach (Toil toil in base.MakeNewToils())
            {
                yield return toil;
            }
        }

        protected override void OnWorkCompleted()
        {
            GameComponent_Rimfluence.Instance?.CompleteTicket(ticketId, pawn, Station);
        }

        public override string GetReport()
        {
            HouseTicket ticket = Ticket;
            return ticket == null ? base.GetReport() : (string)"Rimfluence_ReportTicket".Translate(ticket.Label);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref ticketId, "rimfluenceTicketId", 0);
        }
    }

    public class JobDriver_EditContent : JobDriver_StationWork
    {
        protected override int WorkTicks => Tuning.EditDurationTicks;
        protected override SkillDef WorkSkill => SkillDefOf.Artistic;
        protected override float XpPerTick => Tuning.EditArtisticXpPerTick;

        protected override void OnWorkCompleted()
        {
            GameComponent_Rimfluence.Instance?.ApplyEdit(pawn);
        }
    }

    /// Host (job Rimfluence_PodcastHost) or guest (job Rimfluence_PodcastGuest)
    /// at a podcast table. TargetA is the table, TargetB the participant's seat:
    /// a chair at the table, another chair in the room, or a spot on the floor.
    /// The driver only walks there and sits facing the table; GameComponent_Rimfluence
    /// counts progress while everyone is seated and pays out once, then all
    /// podcast jobs end as Succeeded.
    public class JobDriver_Podcast : JobDriver
    {
        private int sessionId;
        private bool seated;

        private bool IsHost => job.def == RimfluenceDefOf.Rimfluence_PodcastHost;
        private Thing Table => job.GetTarget(TargetIndex.A).Thing;
        private IntVec3 Seat => job.GetTarget(TargetIndex.B).Cell;

        private PodcastSession Session => GameComponent_Rimfluence.Instance?.SessionById(sessionId);

        public bool InPlace => seated && pawn.Position == Seat;

        public static bool IsInPlace(PodcastParticipant entry, PodcastSession session)
        {
            Pawn pawn = entry.pawn;
            JobDef role = entry.isHost ? RimfluenceDefOf.Rimfluence_PodcastHost : RimfluenceDefOf.Rimfluence_PodcastGuest;
            return pawn != null
                && pawn.Spawned
                && pawn.CurJobDef == role
                && pawn.jobs.curDriver is JobDriver_Podcast driver
                && driver.sessionId == session.id
                && driver.InPlace;
        }

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.ReserveSittableOrSpot(Seat, job, errorOnFailed);
        }

        public override void Notify_Starting()
        {
            base.Notify_Starting();
            if (sessionId == 0)
            {
                sessionId = GameComponent_Rimfluence.Instance?.ActiveSessionFor(pawn)?.id ?? 0;
            }
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() =>
            {
                PodcastSession s = Session;
                return s == null || s.state == PodcastState.Cancelled || !s.Involves(pawn);
            });
            AddFinishAction(condition =>
            {
                if (condition != JobCondition.Succeeded)
                {
                    GameComponent_Rimfluence.Instance?.Notify_ParticipantLeft(sessionId, pawn);
                }
            });

            yield return Toils_Goto.GotoCell(TargetIndex.B, PathEndMode.OnCell);

            Toil record = ToilMaker.MakeToil("RimfluenceRecordPodcast");
            record.initAction = () =>
            {
                seated = true;
                pawn.pather.StopDead();
            };
            record.tickAction = () =>
            {
                PodcastSession s = Session;
                if (s == null || s.state == PodcastState.Cancelled || !s.Involves(pawn))
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                if (s.state == PodcastState.Completed)
                {
                    EndJobWith(JobCondition.Succeeded);
                    return;
                }
                pawn.rotationTracker.FaceTarget(Table);
            };
            record.tickIntervalAction = delta =>
            {
                if (Session?.state == PodcastState.Recording)
                {
                    pawn.skills?.Learn(SkillDefOf.Social, Tuning.PodcastSocialXpPerTick * delta);
                }
                pawn.GainComfortFromCellIfPossible(delta, chairsOnly: true);
            };
            record.handlingFacing = true;
            record.socialMode = RandomSocialMode.Off;
            record.defaultCompleteMode = ToilCompleteMode.Never;
            record.activeSkill = () => SkillDefOf.Social;
            if (IsHost)
            {
                record.WithProgressBar(TargetIndex.A, () => Session?.Progress ?? 0f);
            }
            yield return record;
        }

        public override string GetReport()
        {
            PodcastSession s = Session;
            if (s == null)
            {
                return base.GetReport();
            }
            return IsHost
                ? "Rimfluence_ReportHosting".Translate(s.GuestCount.ToString())
                : "Rimfluence_ReportGuesting".Translate(s.Host?.LabelShort ?? "?");
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref sessionId, "rimfluenceSessionId", 0);
            Scribe_Values.Look(ref seated, "rimfluenceSeated", false);
        }
    }
}
