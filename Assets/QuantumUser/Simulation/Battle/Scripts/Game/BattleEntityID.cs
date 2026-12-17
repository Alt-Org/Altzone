//! @file BattleEntityID.cs
//! <summary>
//! Contains @cref{Quantum,BattleEntityID} partial struct that adds constants and static fields to the %Quantum struct.
//! </summary>

namespace Quantum
{
    // Adds constants and static fields
    // Main struct definition in BattleManagedEntity.qtn
    // Main struct documentation in qtn-BattleManagedEntity.dox
    public partial struct BattleEntityID
    {
        /// <summary>
        /// Integer value of <see cref="None"/> <b>{ID}</b>
        /// </summary>
        ///
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        public const int NoneValue = 0;

        /// <summary>
        /// <b>{None Entity ID}</b>
        /// (<see cref="Int"/> = <see cref="NoneValue"/>)
        /// </summary>
        ///
        /// See [{None Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        public static BattleEntityID None { get => new() { Int = NoneValue }; }
    }
}
