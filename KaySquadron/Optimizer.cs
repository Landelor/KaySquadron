using System;
using System.Collections.Generic;
using System.Linq;

namespace KaySquadron
{
    public class OptimizationResult
    {
        public List<SquadronMember> Team { get; set; } = new();

        /// <summary>The final squadron training total (banked + recommended) this result reaches.</summary>
        public Attributes BestTraining { get; set; }
        public int RequirementsMet { get; set; }
        public Attributes FinalStats { get; set; }

        /// <summary>Concrete Regimen Board courses to run, with counts, to reach BestTraining from
        /// whatever is already banked. Empty if no further training is needed.</summary>
        public List<CourseRecommendation> TrainingPlan { get; set; } = new();
        public int SessionsNeeded => TrainingPlan.Sum(c => c.Count);
    }

    public class Optimizer
    {
        private const int TrainingStep = 20;

        private readonly record struct VisitInfo(int Sessions, Attributes? Prev, TrainingCourse? Via);

        /// <param name="maxTrainingPoints">
        /// Total board-training points available at the squadron's current Rank
        /// (200 at Rank 1, 300 at Rank 2, 400 at Rank 3). See SquadronData.GetMaxTrainingPoints.
        /// </param>
        /// <param name="currentTraining">
        /// Training bonus already banked on the squadron (read via GcArmyManager, or zero if
        /// not yet imported).
        /// </param>
        /// <param name="courses">The Regimen Board's training courses (SquadronData.GetTrainingCourses()).</param>
        /// <param name="lockedTarget">
        /// A previously-chosen training-bonus allocation to keep aiming for, if still reachable
        /// and still at least as good. Without this, re-running Optimize from a live
        /// currentTraining that has drifted (even slightly, e.g. from the capped-reallocation
        /// mechanic cannibalizing one stat to fund another) can tip a near-tied choice between
        /// two mutually-exclusive targets (e.g. max-Mental-drop-Tactical vs max-Tactical-drop-
        /// Mental), producing an endless back-and-forth recommendation. Passing back the target
        /// from the previous call keeps the recommendation pointed at the SAME endpoint across
        /// calls - only the remaining path changes - until it's achieved, becomes unreachable, or
        /// a genuinely better (higher RequirementsMet) target appears.
        /// </param>
        /// <param name="affinity">
        /// Up to 3 manually-entered Mission Affinity classes/races (not stored in any readable
        /// game sheet). A squad member matching one has their Chemistry activation guaranteed
        /// and its percentage doubled - see <see cref="ApplyChemistry"/>.
        /// </param>
        /// <param name="pinnedTeam">
        /// When set to a concrete 4-member team (via the UI's Pin button), the search over
        /// candidate rosters is skipped entirely - only this exact team is evaluated, and its
        /// training plan is re-optimized against the current banked training every call. This
        /// keeps every future Optimize click aimed at the SAME team (not just the same training
        /// target) until the player unpins it, regardless of what the lowest-level-first search
        /// would otherwise have picked.
        /// </param>
        public List<OptimizationResult> Optimize(List<SquadronMember> allMembers, SquadronMission mission, int maxTrainingPoints, Attributes currentTraining, List<TrainingCourse> courses, Attributes? lockedTarget = null, List<AffinitySelection>? affinity = null, List<SquadronMember>? pinnedTeam = null)
        {
            affinity ??= new List<AffinitySelection>();
            var statCourses = courses
                .Where(c => AxisCount(c.Bonus) == 1 || AxisCount(c.Bonus) == 2)
                .ToList();

            // Guard against a stale/mismatched Squadron Rank selection: never let the search
            // ceiling fall below what's already banked (see the 1.4.1.0 fix).
            int cap = Math.Max(maxTrainingPoints, currentTraining.Total);

            // Explore every training state reachable from the banked total, in the minimum
            // number of sessions, via BFS over the 6 stat-affecting courses. This is the same
            // for every team (it only depends on currentTraining/cap/courses), so it's computed
            // once and reused, rather than per team.
            var reachable = ExploreReachableStates(currentTraining, statCourses, cap);

            // If the locked target is still reachable from here, each team prefers it over any
            // alternative that doesn't strictly beat it - see the <param name="lockedTarget"> note.
            bool lockReachable = lockedTarget.HasValue && reachable.ContainsKey(lockedTarget.Value);

            if (pinnedTeam != null && pinnedTeam.Count == 4)
            {
                var pinnedChosen = EvaluateTeams(pinnedTeam, mission, reachable, lockReachable, lockedTarget, affinity)
                    .OrderByDescending(r => r.RequirementsMet)
                    .ThenBy(r => Deficit(r.FinalStats, mission.RequiredAttributes))
                    .ThenBy(r => r.SessionsNeeded)
                    .FirstOrDefault();

                if (pinnedChosen == null) return new List<OptimizationResult>();

                pinnedChosen.TrainingPlan = ReconstructPlan(pinnedChosen.BestTraining, reachable);
                return new List<OptimizationResult> { pinnedChosen };
            }

            // We want a SINGLE recommendation that still reaches a perfect 3/3, but spends the
            // squadron's lowest-level members rather than always reaching for whichever roster
            // is "best" overall - lower-level members are the ones that need the mission XP to
            // catch up to the level cap, so burning a high-level member on a mission a lower one
            // could have cleared is wasted levelling potential. So: start the search with only
            // the lowest-level members in the candidate pool, check whether ANY 4-person team
            // drawn from just that pool can reach 3/3, and if not, grow the pool by exactly one
            // member (the next-lowest level) and try again. The first pool size that yields a
            // 3/3 team wins - we never consider a higher-level member unless every lower-level
            // one already in the pool genuinely couldn't get the job done without them.
            var sortedMembers = allMembers.OrderBy(m => m.Level).ToList();

            OptimizationResult? chosen = null;
            for (int poolSize = Math.Min(4, sortedMembers.Count); poolSize <= sortedMembers.Count; poolSize++)
            {
                var pool = sortedMembers.Take(poolSize).ToList();
                var poolResults = EvaluateTeams(pool, mission, reachable, lockReachable, lockedTarget, affinity)
                    .Where(r => r.RequirementsMet == 3)
                    .ToList();

                if (poolResults.Count > 0)
                {
                    // Among teams that already reach 3/3 with this pool, still prefer the
                    // overall lowest combined member level, then closeness/sessions as before.
                    chosen = poolResults
                        .OrderBy(r => r.Team.Sum(m => m.Level))
                        .ThenBy(r => Deficit(r.FinalStats, mission.RequiredAttributes))
                        .ThenBy(r => r.SessionsNeeded)
                        .First();
                    break;
                }
            }

            // No pool size (up to and including the full roster) could reach 3/3 - fall back to
            // the single overall-best team exactly as the optimizer used to pick, just trimmed
            // to one result instead of the old top-10 list.
            if (chosen == null)
            {
                chosen = EvaluateTeams(sortedMembers, mission, reachable, lockReachable, lockedTarget, affinity)
                    .OrderByDescending(r => r.RequirementsMet)
                    .ThenBy(r => Deficit(r.FinalStats, mission.RequiredAttributes))
                    .ThenBy(r => r.SessionsNeeded)
                    .FirstOrDefault();
            }

            if (chosen == null) return new List<OptimizationResult>();

            chosen.TrainingPlan = ReconstructPlan(chosen.BestTraining, reachable);
            return new List<OptimizationResult> { chosen };
        }

        /// <summary>Evaluates every 4-member combination drawn from `candidates` and returns one
        /// OptimizationResult per team (TrainingPlan left empty - only filled in for whichever
        /// single result Optimize ultimately picks). Factored out of Optimize so the same
        /// per-team logic (Chemistry, locked-target preference, tie-breaking) can be run
        /// repeatedly against progressively larger candidate pools without duplicating it.</summary>
        private static List<OptimizationResult> EvaluateTeams(List<SquadronMember> candidates, SquadronMission mission, Dictionary<Attributes, VisitInfo> reachable, bool lockReachable, Attributes? lockedTarget, List<AffinitySelection> affinity)
        {
            var results = new List<OptimizationResult>();
            if (candidates.Count < 4) return results;

            var combinations = GetCombinations(candidates, 4);

            foreach (var team in combinations)
            {
                var teamList = team.ToList();
                var baseStats = new Attributes(0, 0, 0);
                foreach (var member in teamList)
                {
                    baseStats += member.BaseAttributes;
                }

                // Squadron Chemistry: a team's effective stats aren't just the sum of each
                // member's own base attributes - an active Chemistry can add a % of a member's
                // own stat (or everyone's) on top, conditional on who else is on THIS team (see
                // the training-loop bug report: this is what was missing and made supposedly
                // "impossible" missions look unreachable when the right roster needed no
                // training at all).
                baseStats += ApplyChemistry(teamList, mission, affinity);

                // Compute the best "fresh" candidate for this team, exactly as before, using
                // Deficit (a pure function of the candidate state and the mission) to break ties
                // instead of session-count from the live currentTraining.
                OptimizationResult? freshBest = null;
                int bestSessions = int.MaxValue;
                int bestDeficit = int.MaxValue;

                foreach (var pair in reachable)
                {
                    var state = pair.Key;
                    var info = pair.Value;
                    var finalStats = baseStats + state;
                    int met = finalStats.RequirementsMetCount(mission.RequiredAttributes);
                    int deficit = Deficit(finalStats, mission.RequiredAttributes);

                    // Tie-break on RequirementsMet by closeness to the mission (lowest total
                    // shortfall on the stat(s) still unmet), NOT by fewest sessions from the
                    // live currentTraining. Session-count is a function of wherever the
                    // squadron's real banked total happens to sit right now, which drifts as
                    // training actually happens; picking the "cheapest from here" target made
                    // the recommendation chase whichever extreme (all-Mental vs all-Tactical)
                    // was momentarily closer, flip-flopping between two mutually-exclusive
                    // 2-of-3 solutions every time the live state crossed the midpoint between
                    // them (confirmed: see the training-loop bug report). Deficit is a pure
                    // function of the candidate state and the mission, so the chosen target
                    // stays the same regardless of where currentTraining currently sits.
                    if (freshBest == null
                        || met > freshBest.RequirementsMet
                        || (met == freshBest.RequirementsMet && deficit < bestDeficit)
                        || (met == freshBest.RequirementsMet && deficit == bestDeficit && info.Sessions < bestSessions))
                    {
                        freshBest = new OptimizationResult
                        {
                            Team = team.ToList(),
                            BestTraining = state,
                            RequirementsMet = met,
                            FinalStats = finalStats
                        };
                        bestSessions = info.Sessions;
                        bestDeficit = deficit;
                    }
                }

                // Prefer the lock over the fresh pick unless the fresh pick is a STRICT
                // improvement for THIS team - either a higher RequirementsMet, OR a strictly
                // LOWER deficit at the same RequirementsMet. The latter half used to be missing:
                // the lock compared RequirementsMet only, so once latched onto a target it could
                // never move to a strictly closer one (lower deficit, same met-count) as training
                // actually got banked - it just kept re-recommending the SAME stale target
                // forever, even reconstructing a plan that nets the team WORSE on an unmet stat
                // (confirmed: team stuck recommending Basic Training: Mental on repeat while its
                // Physical deficit only grew, even though a reachable state existed at the same
                // met-count with far lower total deficit). A true tie (equal met AND equal
                // deficit) still keeps the lock, which is what actually prevents the original
                // flip-flopping bug between two mutually-exclusive solutions - "Better" is
                // evaluated per-team (not globally) since RequirementsMet for a given state
                // depends on that team's own base stats.
                OptimizationResult? bestForThisTeam = freshBest;
                if (lockReachable)
                {
                    var lockedState = lockedTarget!.Value;
                    var lockedFinal = baseStats + lockedState;
                    int lockedMet = lockedFinal.RequirementsMetCount(mission.RequiredAttributes);
                    int lockedDeficit = Deficit(lockedFinal, mission.RequiredAttributes);
                    bool freshIsStrictlyBetter = freshBest != null
                        && (freshBest.RequirementsMet > lockedMet
                            || (freshBest.RequirementsMet == lockedMet && bestDeficit < lockedDeficit));
                    if (!freshIsStrictlyBetter)
                    {
                        bestForThisTeam = new OptimizationResult
                        {
                            Team = team.ToList(),
                            BestTraining = lockedState,
                            RequirementsMet = lockedMet,
                            FinalStats = lockedFinal
                        };
                    }
                }

                if (bestForThisTeam != null)
                {
                    results.Add(bestForThisTeam);
                }
            }

            return results;
        }

        /// <summary>Sum of the shortfall below requirement on each axis that still falls short
        /// (0 for axes already met). Used as a stable secondary ranking key when several
        /// reachable states tie on RequirementsMet: it's a pure function of the candidate's
        /// final stats and the mission, so - unlike ranking ties by session-count from the live
        /// currentTraining - it doesn't flip depending on exactly where the squadron's real
        /// banked training happens to sit when you hit Optimize.</summary>
        private static int Deficit(Attributes finalStats, Attributes required)
            => Math.Max(0, required.Physical - finalStats.Physical)
             + Math.Max(0, required.Mental - finalStats.Mental)
             + Math.Max(0, required.Tactical - finalStats.Tactical);

        private static int AxisCount(Attributes bonus)
            => (bonus.Physical > 0 ? 1 : 0) + (bonus.Mental > 0 ? 1 : 0) + (bonus.Tactical > 0 ? 1 : 0);

        /// <summary>
        /// Sums every active, condition-satisfied stat Chemistry on this specific 4-person team
        /// into a single bonus to add on top of the plain sum of base attributes. Chemistry is
        /// genuinely team-dependent (most conditions are "accompanying a &lt;race/class&gt;" or a
        /// composition rule), so this has to be recomputed per candidate team rather than once
        /// per recruit - the same member can have their Chemistry active on one team and inactive
        /// on another.
        ///
        /// A Mission Affinity match (<see cref="SquadronData.MatchesAffinity"/>) waives the
        /// condition entirely (guaranteed activation) and doubles the percentage, per the
        /// documented game mechanic. Reward-type Chemistries (gil/materia/EXP/etc, see
        /// <see cref="SquadronData.GetChemistryEffect"/>) are skipped - they don't affect mission
        /// requirement stats.
        /// </summary>
        private static Attributes ApplyChemistry(List<SquadronMember> team, SquadronMission mission, List<AffinitySelection> affinity)
        {
            var bonus = new Attributes(0, 0, 0);
            foreach (var member in team)
            {
                if (member.ChemistryTraitId <= 0 || member.ChemistryPercent <= 0) continue;

                var effect = SquadronData.GetChemistryEffect(member.ChemistryTraitId);
                if (!effect.IsStatEffect) continue;

                bool affinityMatch = SquadronData.MatchesAffinity(member, affinity);
                bool active = affinityMatch || SquadronData.ChemistryConditionMet(member, team, mission.LevelRequirement);
                if (!active) continue;

                int percent = affinityMatch ? member.ChemistryPercent * 2 : member.ChemistryPercent;
                var targets = effect.AppliesToWholeSquadron ? team : new List<SquadronMember> { member };
                foreach (var target in targets)
                {
                    int amount = (int)Math.Round(target.BaseAttributes.GetAxis(effect.Stat) * percent / 100.0);
                    bonus = bonus.WithAxisAdded(effect.Stat, amount);
                }
            }
            return bonus;
        }

        /// <summary>
        /// Applies one Regimen Board session's effect, modeling the game's actual mechanic:
        /// the squadron's total bonus (P+M+T) can never exceed the rank cap. A course grants its
        /// full nominal bonus to its target stat(s) ONLY if the stat(s) it does NOT target hold
        /// enough combined value to fund the resulting excess; if they don't, the ENTIRE course
        /// is wasted - no change at all, not a partial effect, and it never dips into its own
        /// target stat(s) to make up the difference.
        ///
        /// Confirmed live: starting at 100/40/60 (cap 200), running Basic Training: Physical
        /// gives 140/20/40 (the 40-point cost split across Mental and Tactical, both of which
        /// had enough). Running Advanced Training: Physical & Tactical from THAT state produces
        /// literally no change at all - its only untouched stat, Mental, has just 20 banked but
        /// the course needs 40 to fund its +20/+20 gain, so it fails outright rather than only
        /// partially applying or encroaching on Physical/Tactical. Running the courses in the
        /// opposite order (Advanced first, then Basic) succeeds for both and reaches a higher
        /// total, since Advanced-first only ever needs to draw from Mental while it still has
        /// the full 40 to give.
        /// </summary>
        public static Attributes ApplyCourse(Attributes current, TrainingCourse course, int cap)
        {
            var afterGain = current + course.Bonus;
            int excess = Math.Max(0, afterGain.Total - cap);
            if (excess == 0) return afterGain;

            var untouchedAxes = new List<int>();
            if (course.Bonus.Physical == 0) untouchedAxes.Add(0);
            if (course.Bonus.Mental == 0) untouchedAxes.Add(1);
            if (course.Bonus.Tactical == 0) untouchedAxes.Add(2);

            int[] afterVals = { afterGain.Physical, afterGain.Mental, afterGain.Tactical };
            int availableInUntouched = untouchedAxes.Sum(a => afterVals[a]);

            // Not enough banked in the untouched stat(s) to fund this course's deduction -
            // the whole course is wasted, unchanged from `current`.
            if (availableInUntouched < excess) return current;

            return RemoveUnits(afterGain, untouchedAxes, excess / TrainingStep);
        }

        /// <summary>Removes `units` x 20 points total from the given axes, each unit taken from
        /// whichever eligible axis currently holds the most (floor-clamped at 0 per axis).</summary>
        private static Attributes RemoveUnits(Attributes stats, List<int> axes, int units)
        {
            int[] vals = { stats.Physical, stats.Mental, stats.Tactical };
            for (int u = 0; u < units; u++)
            {
                int best = -1, bestVal = 0;
                foreach (var axis in axes)
                {
                    if (vals[axis] > bestVal) { bestVal = vals[axis]; best = axis; }
                }
                if (best == -1) break; // nothing left to take from any eligible axis
                vals[best] -= TrainingStep;
            }
            return new Attributes(vals[0], vals[1], vals[2]);
        }

        private static Dictionary<Attributes, VisitInfo> ExploreReachableStates(Attributes start, List<TrainingCourse> courses, int cap)
        {
            var visited = new Dictionary<Attributes, VisitInfo> { [start] = new VisitInfo(0, null, null) };
            var queue = new Queue<Attributes>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                int sessions = visited[current].Sessions;

                foreach (var course in courses)
                {
                    var next = ApplyCourse(current, course, cap);
                    if (!visited.ContainsKey(next))
                    {
                        visited[next] = new VisitInfo(sessions + 1, current, course);
                        queue.Enqueue(next);
                    }
                }
            }

            return visited;
        }

        /// <summary>
        /// Walks the BFS path from `target` back to the banked start, then reverses it so the
        /// returned list is in the EXACT order the sessions must be run. Order is not cosmetic:
        /// once at the rank cap, a course only succeeds if its untouched stat(s) hold enough to
        /// fund it (see ApplyCourse) - running the same two courses in a different order can
        /// genuinely produce a worse (or completely different) result, confirmed live. Only
        /// directly-adjacent identical courses are merged into a single "xN" entry; anything
        /// non-adjacent stays as separate, order-preserving steps.
        /// </summary>
        private static List<CourseRecommendation> ReconstructPlan(Attributes target, Dictionary<Attributes, VisitInfo> reachable)
        {
            var steps = new List<TrainingCourse>();
            var cursor = target;

            while (reachable.TryGetValue(cursor, out var info) && info.Prev.HasValue && info.Via.HasValue)
            {
                steps.Add(info.Via.Value);
                cursor = info.Prev.Value;
            }

            steps.Reverse(); // was target->start, now start->target (the order to actually run them in)

            var plan = new List<CourseRecommendation>();
            foreach (var course in steps)
            {
                if (plan.Count > 0 && plan[^1].Course.Name == course.Name)
                {
                    plan[^1].Count++;
                }
                else
                {
                    plan.Add(new CourseRecommendation { Course = course, Count = 1 });
                }
            }

            return plan;
        }

        private static IEnumerable<IEnumerable<T>> GetCombinations<T>(IEnumerable<T> list, int length)
        {
            if (length == 1) return list.Select(t => new T[] { t });
            return GetCombinations(list, length - 1)
                .SelectMany(t => list.Where(e => !t.Contains(e)), (t1, t2) => t1.Concat(new T[] { t2 }));
        }
    }
}
