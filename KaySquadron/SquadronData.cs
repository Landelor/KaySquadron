using System;
using System.Collections.Generic;
using System.Linq;

namespace KaySquadron
{
    public static class SquadronData
    {
        public enum SquadronClass
        {
            Gladiator = 1,
            Pugilist = 2,
            Marauder = 3,
            Lancer = 4,
            Archer = 5,
            Conjurer = 6,
            Thaumaturge = 7,
            Arcanist = 26,
            Rogue = 29
        }

        /// <summary>Race sheet RowIds for the 6 races Chemistry conditions can reference.
        /// Squadron recruits predate Hrothgar/Viera (added well after the squadron system), so
        /// no GcArmyExpeditionTraitCond row mentions them.</summary>
        public enum SquadronRace
        {
            Hyur = 1,
            Elezen = 2,
            Lalafell = 3,
            Miqote = 4,
            Roegadyn = 5,
            AuRa = 6
        }

        /// <summary>One recruit's Chemistry effect, decoded from its GcArmyExpeditionTrait RowId.
        /// <see cref="IsStatEffect"/> is false for the 20 EXP/trigger-rate/reward-chance rows,
        /// which don't touch Physical/Mental/Tactical and are irrelevant to mission-requirement
        /// math (they're still readable/displayable, just never applied by the Optimizer).</summary>
        public readonly record struct ChemistryEffect(ChemistryStat Stat, bool AppliesToWholeSquadron, bool IsStatEffect);

        /// <summary>
        /// Decodes a GcArmyExpeditionTrait RowId into what it actually boosts. Rows 1-3 boost the
        /// recruit's own Physical/Mental/Tactical; rows 4-6 boost that stat for ALL 4 deployed
        /// members, not just the recruit with the Chemistry. Rows 7+ (EXP, chemistry trigger
        /// rate, reward drop chances) don't affect mission-requirement stats at all.
        /// Confirmed against the live GcArmyExpeditionTrait sheet text (rows read directly from
        /// the game's own data, not a guess):
        ///   1 "physical ability is increased by %"                       -> self, Physical
        ///   2 "mental ability is increased by %"                         -> self, Mental
        ///   3 "tactical ability is increased by %"                       -> self, Tactical
        ///   4 "physical ability for all squadron members is increased.." -> whole squad, Physical
        ///   5 "mental ability for all squadron members is increased..."  -> whole squad, Mental
        ///   6 "tactical ability for all squadron members is increased.." -> whole squad, Tactical
        ///   7-23: EXP / chemistry trigger rate / reward drop chance - no stat effect
        /// </summary>
        public static ChemistryEffect GetChemistryEffect(int traitId) => traitId switch
        {
            1 => new ChemistryEffect(ChemistryStat.Physical, false, true),
            2 => new ChemistryEffect(ChemistryStat.Mental, false, true),
            3 => new ChemistryEffect(ChemistryStat.Tactical, false, true),
            4 => new ChemistryEffect(ChemistryStat.Physical, true, true),
            5 => new ChemistryEffect(ChemistryStat.Mental, true, true),
            6 => new ChemistryEffect(ChemistryStat.Tactical, true, true),
            _ => new ChemistryEffect(ChemistryStat.None, false, false)
        };

        /// <summary>
        /// The fixed set of percentage tiers a given Chemistry effect can roll, read directly
        /// from the GcArmyExpeditionTrait sheet's 5 value columns (deduplicated). The specific
        /// tier an individual recruit actually has isn't stored in any FFXIVClientStructs-mapped
        /// memory field yet, so this is only used to pick a conservative default (the lowest
        /// tier) and to populate a dropdown the player can correct against the in-game tooltip.
        /// </summary>
        public static int[] GetChemistryTierOptions(int traitId) => traitId switch
        {
            1 or 2 or 3 => new[] { 10, 15, 20 },
            4 or 5 or 6 => new[] { 3, 5 },
            7 => new[] { 10, 20, 30 },
            8 => new[] { 5, 10, 15 },
            9 => new[] { 10, 20, 30, 40, 50 },
            >= 10 and <= 23 => new[] { 10, 20, 30, 40, 50 },
            _ => Array.Empty<int>()
        };

        /// <summary>English description of a GcArmyExpeditionTrait row, for display only (not
        /// localized - this is reference text read straight from the game's own sheet, not a
        /// user-facing Loc string, since translating 23 effect + 26 condition strings was out of
        /// scope for this feature's first pass).</summary>
        public static string GetChemistryEffectDescription(int traitId) => traitId switch
        {
            1 => "Physical ability +%",
            2 => "Mental ability +%",
            3 => "Tactical ability +%",
            4 => "Physical ability (whole squadron) +%",
            5 => "Mental ability (whole squadron) +%",
            6 => "Tactical ability (whole squadron) +%",
            7 => "EXP earned +%",
            8 => "EXP earned (whole squadron) +%",
            9 => "Chemistry trigger rate +%",
            10 => "Chance: Contemporary Warfare: Defense",
            11 => "Chance: Contemporary Warfare: Magicks",
            12 => "Chance: Contemporary Warfare: Offense",
            13 => "Chance: bonus gil",
            14 => "Chance: bonus company seals",
            15 => "Chance: bonus MGP",
            16 => "Chance: tank-specific materia",
            17 => "Chance: physical DPS-specific materia",
            18 => "Chance: DoM-specific materia",
            19 => "Chance: DoL-specific materia",
            20 => "Chance: DoH-specific materia",
            21 => "Chance: crystal clusters",
            22 => "Chance: gatherers' scrips",
            23 => "Chance: crafters' scrips",
            _ => "None"
        };

        /// <summary>English description of a GcArmyExpeditionTraitCond row. See
        /// <see cref="GetChemistryEffectDescription"/> for why this isn't localized.</summary>
        public static string GetChemistryConditionDescription(int condId) => condId switch
        {
            1 => "When an active squadron member",
            2 => "When at or above the mission's recommended level",
            3 => "When above level 50",
            4 => "When accompanying a Hyur",
            5 => "When accompanying an Elezen",
            6 => "When accompanying a Miqo'te",
            7 => "When accompanying a Lalafell",
            8 => "When accompanying a Roegadyn",
            9 => "When accompanying an Au Ra",
            10 => "When accompanying a gladiator",
            11 => "When accompanying a marauder",
            12 => "When accompanying an archer",
            13 => "When accompanying a lancer",
            14 => "When accompanying a rogue",
            15 => "When accompanying a pugilist",
            16 => "When accompanying a conjurer",
            17 => "When accompanying a thaumaturge",
            18 => "When accompanying an arcanist",
            19 => "When accompanying someone of the same race",
            20 => "When not accompanying someone of the same race",
            21 => "When accompanying someone of the same class",
            22 => "When not accompanying someone of the same class",
            23 => "When all squadron members are of a different race",
            24 => "When all squadron members are of a different class",
            25 => "With 3 or more members of the same race",
            26 => "With 3 or more members of the same class",
            _ => "None"
        };

        private static readonly Dictionary<int, SquadronRace> ConditionRace = new()
        {
            [4] = SquadronRace.Hyur,
            [5] = SquadronRace.Elezen,
            [6] = SquadronRace.Miqote,
            [7] = SquadronRace.Lalafell,
            [8] = SquadronRace.Roegadyn,
            [9] = SquadronRace.AuRa,
        };

        private static readonly Dictionary<int, SquadronClass> ConditionClass = new()
        {
            [10] = SquadronClass.Gladiator,
            [11] = SquadronClass.Marauder,
            [12] = SquadronClass.Archer,
            [13] = SquadronClass.Lancer,
            [14] = SquadronClass.Rogue,
            [15] = SquadronClass.Pugilist,
            [16] = SquadronClass.Conjurer,
            [17] = SquadronClass.Thaumaturge,
            [18] = SquadronClass.Arcanist,
        };

        /// <summary>
        /// Evaluates whether `member`'s Chemistry condition holds for this specific 4-person
        /// team (the other 3 members matter for every race/class-composition condition, which is
        /// why Chemistry has to be evaluated per-team in the Optimizer rather than once per
        /// recruit). `missionLevel` approximates "the duty's recommended level" (condition 2) -
        /// there's no separate recommended-level concept tracked for squadron missions, so the
        /// mission's own level requirement is used.
        /// </summary>
        public static bool ChemistryConditionMet(SquadronMember member, List<SquadronMember> team, int missionLevel)
        {
            int condId = member.ChemistryCondId;
            var others = team.Where(m => m != member).ToList();

            if (condId == 1) return true; // "when an active squadron member" - true whenever deployed
            if (condId == 2) return member.Level >= missionLevel;
            if (condId == 3) return member.Level > 50;

            if (ConditionRace.TryGetValue(condId, out var race))
                return others.Any(m => m.Race == (int)race);
            if (ConditionClass.TryGetValue(condId, out var cls))
                return others.Any(m => m.ClassId == (int)cls);

            return condId switch
            {
                19 => others.Any(m => m.Race == member.Race),
                20 => others.All(m => m.Race != member.Race),
                21 => others.Any(m => m.ClassId == member.ClassId),
                22 => others.All(m => m.ClassId != member.ClassId),
                23 => team.Select(m => m.Race).Distinct().Count() == team.Count,
                24 => team.Select(m => m.ClassId).Distinct().Count() == team.Count,
                25 => team.Count(m => m.Race == member.Race) >= 3,
                26 => team.Count(m => m.ClassId == member.ClassId) >= 3,
                _ => false
            };
        }

        /// <summary>True if `member`'s class or race matches one of the mission's (manually
        /// entered) Affinity selections - which guarantees their Chemistry activates regardless
        /// of <see cref="ChemistryConditionMet"/> and doubles its percentage (see
        /// Optimizer.ApplyChemistry).</summary>
        public static bool MatchesAffinity(SquadronMember member, List<AffinitySelection> affinity)
            => affinity.Any(a => a.IsClass ? a.Id == member.ClassId : a.Id == member.Race);

        /// <summary>
        /// Each squad member's actual Physical/Mental/Tactical contribution, read live from the
        /// game's own per-class-per-level growth table (GcArmyMemberGrow.MemberParams[level]),
        /// matched to the member's class via its ClassJob link. This replaces an earlier
        /// screenshot-derived percentage estimate that didn't match real recruits closely enough
        /// to reliably find training plans. Falls back to that old estimate only if the sheet
        /// can't be read for some reason (should not normally happen).
        ///
        /// Index is the level itself, NOT level-1: index 0 is an unused placeholder (always
        /// zero), not "level 1". Verified live against 4 real level-16 members across 4
        /// different classes (Conjurer/Archer/Marauder/Pugilist) - all 4 matched index 16
        /// exactly, not index 15.
        /// </summary>
        public static Attributes GetBaseStats(SquadronClass job, int level)
        {
            try
            {
                var sheet = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.GcArmyMemberGrow>();
                if (sheet != null)
                {
                    foreach (var row in sheet)
                    {
                        if (row.ClassJob.RowId != (uint)job) continue;

                        // MemberParams has 60 slots (indices 0-59) and index == level, so a
                        // level-60 (max) member technically has no exact slot and falls back to
                        // the level-59 row - a known, minor edge case affecting only the single
                        // top level, where growth has already nearly flattened out anyway.
                        int index = Math.Clamp(level, 0, 59);
                        var p = row.MemberParams[index];
                        return new Attributes(p.Physical, p.Mental, p.Tactical);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Log.Error($"Failed to read live GcArmyMemberGrow stats, falling back to estimate: {ex}");
            }

            // Fallback estimate (screenshot-derived, not exact) - only reached if the live sheet
            // lookup above fails outright.
            int total = 96 + (level - 1) * 2;
            
            return job switch
            {
                SquadronClass.Gladiator or SquadronClass.Marauder => new Attributes((int)(total * 0.60), (int)(total * 0.15), (int)(total * 0.25)),
                SquadronClass.Conjurer => new Attributes((int)(total * 0.15), (int)(total * 0.66), (int)(total * 0.19)),
                SquadronClass.Archer or SquadronClass.Rogue or SquadronClass.Lancer => new Attributes((int)(total * 0.23), (int)(total * 0.15), (int)(total * 0.62)),
                SquadronClass.Thaumaturge or SquadronClass.Arcanist => new Attributes((int)(total * 0.15), (int)(total * 0.57), (int)(total * 0.28)),
                SquadronClass.Pugilist => new Attributes((int)(total * 0.50), (int)(total * 0.20), (int)(total * 0.30)),
                _ => new Attributes(total / 3, total / 3, total / 3)
            };
        }

        /// <summary>
        /// Total board-training points available at a given Squadron Rank.
        /// Rank 1 (Trainee, starting rank) = 200, Rank 2 = 300, Rank 3 (max) = 400.
        /// </summary>
        public static int GetMaxTrainingPoints(int squadronRank) => squadronRank switch
        {
            1 => 200,
            2 => 300,
            _ => 400,
        };

        /// <summary>
        /// The Regimen Board's 6 stat-affecting training courses (GcArmyTraining sheet rows
        /// 1-6), read live so names match the game's display language. Row 0 is empty and
        /// row 7 ("Comprehensive Training Course") grants 3000 XP but no stat change, so both
        /// are excluded here since they're irrelevant to stat-optimization math.
        /// </summary>
        public static List<TrainingCourse> GetTrainingCourses()
        {
            var list = new List<TrainingCourse>();

            try
            {
                var sheet = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.GcArmyTraining>();
                if (sheet != null)
                {
                    foreach (var row in sheet)
                    {
                        if (row.RowId == 0) continue; // empty placeholder row
                        if (row.PhysicalBonus == 0 && row.MentalBonus == 0 && row.TacticalBonus == 0) continue; // Comprehensive Training Course

                        string name = row.Name.ToString();
                        if (string.IsNullOrEmpty(name)) continue;

                        list.Add(new TrainingCourse(name, new Attributes(row.PhysicalBonus, row.MentalBonus, row.TacticalBonus)));
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Log.Error(Loc.T("ErrLuminaLoad", ex.Message));
            }

            // Fallback if the sheet fails to load - values confirmed against GcArmyTraining.
            if (list.Count == 0)
            {
                list.Add(new TrainingCourse("Basic Training: Physical", new Attributes(40, 0, 0)));
                list.Add(new TrainingCourse("Basic Training: Mental", new Attributes(0, 40, 0)));
                list.Add(new TrainingCourse("Basic Training: Tactical", new Attributes(0, 0, 40)));
                list.Add(new TrainingCourse("Advanced Training: Physical & Mental", new Attributes(20, 20, 0)));
                list.Add(new TrainingCourse("Advanced Training: Physical & Tactical", new Attributes(20, 0, 20)));
                list.Add(new TrainingCourse("Advanced Training: Mental & Tactical", new Attributes(0, 20, 20)));
            }

            return list;
        }

        public static List<SquadronMission> GetMissions()
        {
            var list = new List<SquadronMission>();

            try
            {
                var sheet = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.GcArmyExpedition>();
                
                if (sheet != null)
                {
                    foreach (var row in sheet)
                    {
                        if (row.RequiredLevel == 0) continue; // Skip empty rows

                        string name = "Mission " + row.RowId;
                        
                        // Try to get the real mission name
                        try 
                        {
                            string realName = row.Name.ToString();
                            if (!string.IsNullOrEmpty(realName))
                            {
                                name = realName;
                            }
                        } catch { }
                        
                        var tier = row.ExpeditionParams[GetExpeditionRequirementSlot(row.GcArmyExpeditionType.RowId)];
                        list.Add(new SquadronMission 
                        { 
                            Id = (uint)row.RowId, 
                            Name = Loc.T("MissionNamePrefix", row.RequiredLevel, name),
                            RawName = name,
                            LevelRequirement = (int)row.RequiredLevel, 
                            RequiredAttributes = new Attributes(
                                tier.RequiredPhysical, 
                                tier.RequiredMental, 
                                tier.RequiredTactical)
                        });
                    }
                }
            }
            catch (System.Exception ex)
            {
                Plugin.Log.Error(Loc.T("ErrLuminaLoad", ex.Message));
            }

            // Fallback if sheet fails or is empty
            if (list.Count == 0)
            {
                list.Add(new SquadronMission { Id = 1, Name = Loc.T("MissionNameFallback"), LevelRequirement = 1, RequiredAttributes = new Attributes(145, 140, 140) });
            }

            return list;
        }

        /// <summary>
        /// GcArmyExpedition.ExpeditionParams has 6 slots per mission that all sum to the same
        /// total difficulty but weight Physical/Mental/Tactical differently. The native UI
        /// shows only ONE of them.
        ///
        /// Earlier assumed to be a fixed constant (slot 2) after 2 Trainee-tier missions both
        /// confirmed that slot - WRONG, disproven live: a Routine-tier mission (Lvl 25 Border
        /// Patrol) confirmed slot 3 instead, not slot 2. The actual rule is keyed by the
        /// mission's GcArmyExpeditionType (Trainee=1/Routine=2/Priority=3):
        ///   Trainee Mission (type 1) -> slot 2  (confirmed live x2: Pest Eradication, Supply Wagon Escort)
        ///   Routine Mission (type 2) -> slot 3  (confirmed live x1: Border Patrol)
        ///   Priority Mission (type 3) -> slot 4 (NOT yet confirmed live - follows the type+1 pattern)
        /// If a Priority mission is ever reported mismatched, this is the first place to check.
        /// </summary>
        private static int GetExpeditionRequirementSlot(uint expeditionType) => Math.Clamp((int)expeditionType + 1, 0, 5);
    }
}
