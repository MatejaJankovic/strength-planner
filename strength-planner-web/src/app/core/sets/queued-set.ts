import { SetLogDto, WorkoutSessionDto } from '../models/training.models';

export interface SetValues {
  weightKg: number;
  reps: number;
  /** Seconds held, or null for a set in repetitions. A set queued by an older version of the app has no such field. */
  seconds: number | null;
  rir: number;
  isFailure: boolean;
}

/** What the screen knows about a set at the moment it is logged. */
export interface NewQueuedSet extends SetValues {
  sessionId: string;
  planId: string;
  exerciseId: string;
  /** For naming the set where its workout is not on the screen. */
  dayLabel: string;
  exerciseName: string;
  /** The share of body mass the plan says this set carries; the server writes its own. */
  bodyweightLoadKg: number;
}

/** A set that is on the phone and not yet, or not yet in this shape, on the server. */
export interface QueuedSet extends NewQueuedSet {
  /** Chosen here and kept by the server, so a repeated send finds the set instead of adding another. */
  id: string;
  userId: string;
  /** Phone time in milliseconds; only its distance from now is sent. */
  loggedAt: number;
  /** Sets are sent in the order they were logged: the server numbers them as they arrive. */
  order: number;
  /** Grows with every change made on the phone, so an answer to an older version is told apart. */
  revision: number;
  /** A send was started, so the server may have the set even though no answer came. */
  attempted: boolean;
  /** The server answered that it has the set. */
  stored: boolean;
  /** Changed after a send was started: the server may hold an older version. */
  dirty: boolean;
  /** Deleted on the phone after a send was started; the server's copy is still to be removed. */
  deleted: boolean;
  status: 'pending' | 'rejected';
  /** Why the server refused it, in words for the lifter. */
  reason: string | null;
  /** Server errors in a row; after a few, the lifter is offered to throw the set away. */
  serverErrors: number;
}

/**
 * The workout as the lifter should see it: what the server has, with what waits on the phone laid over it. A set
 * waiting for an exercise the slot no longer holds is left off the card; it is listed with the waiting sets.
 */
export function mergeQueued(
  session: WorkoutSessionDto | null,
  queued: readonly QueuedSet[],
): WorkoutSessionDto | null {
  if (!session) {
    return null;
  }

  const waiting = queued.filter((set) => set.sessionId === session.id);
  if (waiting.length === 0) {
    return session;
  }

  return {
    ...session,
    exercisePlans: session.exercisePlans.map((plan) => {
      const forPlan = waiting
        .filter((set) => set.planId === plan.id && set.exerciseId === plan.exerciseId)
        .sort((first, second) => first.order - second.order);
      if (forPlan.length === 0) {
        return plan;
      }

      const logs: SetLogDto[] = [...plan.setLogs];
      for (const set of forPlan) {
        const index = logs.findIndex((log) => log.id === set.id);
        if (set.deleted && set.status === 'pending') {
          if (index >= 0) {
            logs.splice(index, 1);
          }
        } else if (index >= 0) {
          // The server has it; the phone's numbers count only while they are newer.
          if (set.dirty) {
            logs[index] = { ...logs[index], ...valuesOf(set) };
          }
        } else {
          logs.push({
            id: set.id,
            exercisePlanId: plan.id,
            setNumber: logs.reduce((highest, log) => Math.max(highest, log.setNumber), 0) + 1,
            ...valuesOf(set),
            bodyweightLoadKg: set.bodyweightLoadKg,
            performedAt: new Date(set.loggedAt).toISOString(),
          });
        }
      }

      return { ...plan, setLogs: logs };
    }),
  };
}

export function valuesOf(set: SetValues): SetValues {
  return {
    weightKg: set.weightKg,
    reps: set.reps,
    seconds: set.seconds ?? null,
    rir: set.rir,
    isFailure: set.isFailure,
  };
}
