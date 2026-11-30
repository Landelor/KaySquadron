using System;

namespace KaySquadron
{
    public struct Attributes : IEquatable<Attributes>
    {
        public int Physical;
        public int Mental;
        public int Tactical;

        public Attributes(int p, int m, int t)
        {
            Physical = p;
            Mental = m;
            Tactical = t;
        }

        public static Attributes operator +(Attributes a, Attributes b) 
            => new Attributes(a.Physical + b.Physical, a.Mental + b.Mental, a.Tactical + b.Tactical);

        public static Attributes operator -(Attributes a, Attributes b) 
            => new Attributes(a.Physical - b.Physical, a.Mental - b.Mental, a.Tactical - b.Tactical);

        public int Total => Physical + Mental + Tactical;

        public bool Meets(Attributes requirement) 
            => Physical >= requirement.Physical && Mental >= requirement.Mental && Tactical >= requirement.Tactical;

        public int RequirementsMetCount(Attributes requirement)
        {
            int count = 0;
            if (Physical >= requirement.Physical) count++;
            if (Mental >= requirement.Mental) count++;
            if (Tactical >= requirement.Tactical) count++;
            return count;
        }

        public bool Equals(Attributes other) 
            => Physical == other.Physical && Mental == other.Mental && Tactical == other.Tactical;

        public override bool Equals(object? obj) => obj is Attributes other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Physical, Mental, Tactical);

        /// <summary>Reads one axis by a <see cref="ChemistryStat"/> enum value, for applying a
        /// Chemistry bonus to whichever stat its effect targets without a big switch at every
        /// call site.</summary>
        public int GetAxis(ChemistryStat stat) => stat switch
        {
            ChemistryStat.Physical => Physical,
            ChemistryStat.Mental => Mental,
            ChemistryStat.Tactical => Tactical,
            _ => 0
        };

        /// <summary>Returns a copy with `amount` added to the given axis (no-op for
        /// <see cref="ChemistryStat.None"/>).</summary>
        public Attributes WithAxisAdded(ChemistryStat stat, int amount) => stat switch
        {
            ChemistryStat.Physical => new Attributes(Physical + amount, Mental, Tactical),
            ChemistryStat.Mental => new Attributes(Physical, Mental + amount, Tactical),
            ChemistryStat.Tactical => new Attributes(Physical, Mental, Tactical + amount),
            _ => this
        };
    }

    /// <summary>Which raw attribute (if any) a Chemistry effect boosts. Mirrors the 3
    /// stat-affecting GcArmyExpeditionTrait rows (the other 20 rows are EXP/trigger-rate/reward-
    /// chance effects that don't touch Physical/Mental/Tactical and are irrelevant to the
    /// mission-requirement optimizer).</summary>
    public enum ChemistryStat
    {
        None = 0,
        Physical = 1,
        Mental = 2,
        Tactical = 3
    }

    public class SquadronMember
    {
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; }
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public Attributes BaseAttributes { get; set; }

        /// <summary>RowId of the Race sheet (1=Hyur, 2=Elezen, 3=Lalafell, 4=Miqo'te,
        /// 5=Roegadyn, 6=Au Ra; squadron recruits predate Hrothgar/Viera so Chemistry
        /// conditions never reference them). 0 = unknown/not yet imported.</summary>
        public int Race { get; set; }

        /// <summary>RowId of GcArmyExpeditionTrait - the recruit's currently ACTIVE Chemistry
        /// effect (0 = none assigned). See <see cref="SquadronData.GetChemistryEffect"/>.</summary>
        public int ChemistryTraitId { get; set; }

        /// <summary>RowId of GcArmyExpeditionTraitCond - the condition that must hold for the
        /// Chemistry above to activate (0 = none). See
        /// <see cref="SquadronData.ChemistryConditionMet"/>.</summary>
        public int ChemistryCondId { get; set; }

        /// <summary>The Chemistry's percentage magnitude. The specific tier (one of a handful of
        /// fixed values per effect type, e.g. 10/15/20% for a self stat boost) isn't readable
        /// from game memory yet - FFXIVClientStructs has no mapped field for it - so this
        /// defaults to the lowest tier on import and the player can correct it to match what the
        /// native Chemistry tooltip shows in-game. See <see cref="SquadronData.GetChemistryTierOptions"/>.</summary>
        public int ChemistryPercent { get; set; }
    }

    /// <summary>A manual Mission Affinity entry (up to 3 per mission): a class or a race that, if
    /// matched by a squad member on this mission, guarantees that member's Chemistry activates
    /// (bypassing its normal condition) and doubles its percentage bonus. Not stored in any
    /// static game sheet - FFXIVClientStructs has no mapped field for it either, so unlike
    /// everything else this plugin reads live, it's manual input (same as ffxivsquadron.com).</summary>
    public class AffinitySelection
    {
        /// <summary>True if <see cref="Id"/> is a SquadronData.SquadronClass value; false if it's
        /// a Race sheet RowId.</summary>
        public bool IsClass { get; set; }
        public int Id { get; set; }
    }

    public class SquadronMission
    {
        public uint Id { get; set; }
        public string Name { get; set; } = string.Empty;

        /// <summary>The unprefixed mission name as shown in the native game UI (used to match
        /// against AgentGcArmyExpedition's live selection; Name adds a "[Lvl X]" prefix for
        /// display in our own dropdown).</summary>
        public string RawName { get; set; } = string.Empty;
        public int LevelRequirement { get; set; }
        public Attributes RequiredAttributes { get; set; }
        public bool IsFlagged { get; set; }
        public bool IsPriority { get; set; }
    }

    /// <summary>
    /// A single Regimen Board training course (GcArmyTraining sheet row). Each course adds a
    /// FIXED bonus when run (+40 to one stat, or +20/+20 to two) - training is not a freely
    /// distributable pool, it's picking one of these per session (up to 3 sessions/day).
    /// </summary>
    public readonly struct TrainingCourse
    {
        public string Name { get; }
        public Attributes Bonus { get; }

        public TrainingCourse(string name, Attributes bonus)
        {
            Name = name;
            Bonus = bonus;
        }
    }

    /// <summary>How many times a given training course should be run to reach a target.</summary>
    public class CourseRecommendation
    {
        public TrainingCourse Course { get; set; }
        public int Count { get; set; }
    }
}
