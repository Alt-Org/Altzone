//! @file BattlePlayerData.cs
//! <summary>
//! Contains @cref{Quantum,BattlePlayerData} partial struct that adds constants, static methods and
//! @cref{Quantum,BattlePlayerData.Ref} struct to the %Quantum component.<br/>
//! The @cref{Quantum,BattlePlayerData.Ref} struct acts as a reference and wrapper to the @cref{Quantum,BattlePlayerData} struct.
//! </summary>

// System usings
using System.Diagnostics;
using System.Runtime.CompilerServices;

// QSimulation usings
using Battle.QSimulation;
using Battle.QSimulation.Game;
using Battle.QSimulation.Player;

namespace Quantum
{
    // Adds constants and static methods
    // Defines an inner Ref type
    // Main struct definition in BattlePlayerData.qtn
    // Main struct documentation in qtn-BattlePlayerData.dox
    public unsafe partial struct BattlePlayerData
    {
        /// <summary>
        /// A reference and wrapper to the <see cref="BattlePlayerData">BattlePlayerData</see> struct that directly
        /// exposes <b>Gameplay Level</b> data and grants access to the <b>Low Level</b> data if needed.
        /// </summary>
        ///
        /// See [{Player Data}](#page-concepts-player-data) for more info.
        public struct Ref
        {
            //! @anchor BattlePlayerDataRef-Attributes
            //! @name Immutable Attributes
            //! Immutable "attribute" data accessed but not meant to be modified by gameplay logic.<br/>
            //!
            //! See [{Player Data}](#page-concepts-player-data) for more info.
            //!
            //! @{
            #region Attributes

            /// <summary><b>PlayerRef</b> used to identify the <b>%Player</b> in <b>%Quantum</b>.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public PlayerRef PRef
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.PRef; }

            /// <summary>Which <b>{PlayerSlot}</b> the <b>%Player</b> is in.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.<br/>
            /// See [{Player Slots}](#page-concepts-player-slots-teams) for more info.
            public BattlePlayerSlot Slot
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.Slot; }

            /// <summary>Which <b>{Team}</b> the <b>%Player</b> is on.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.<br/>
            /// See [{Player Teams}](#page-concepts-player-slots-teams) for more info.
            public BattleTeamNumber Team
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.Team; }

            /// <summary>Whether the <b>%Player</b> is a bot or not.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public bool IsBot
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.IsBot; }

            /// <summary>Whether the <b>%Player</b> has abandoned the game or not.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public bool IsAbandoned
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.IsAbandoned; }

            /// <summary>The <b>%Player's</b> current <b>{PlayState}</b>.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.<br/>
            /// See [{Player PlayState}](#page-concepts-player-playstate) for more info.
            public BattlePlayerPlayState PlayState
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.PlayState; }

            /// <summary>The <b>{Character Number}</b> of the <b>%Player's</b> currently <b>{Selected Character}</b>.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-Attributes "Immutable Attributes"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.<br/>
            /// See [{Player Character Number}](#page-concepts-player-character-entity-character-number) for more info.<br/>
            /// See [{Selected Character}](#page-concepts-player-character-entity-selected-character) for more info.
            public int SelectedCharacterNumber
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => Low_Level.SelectedCharacterNumber; }

            #endregion Attributes
            //! @}

            //! @anchor BattlePlayerDataRef-State
            //! @name Mutable State
            //! Mutable "state" data accessed and modified as needed by gameplay logic.<br/>
            //!
            //! See [{Player Data}](#page-concepts-player-data) for more info.
            //!
            //! @{
            #region State

            /// <summary>Whether character swapping is allowed or not.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-State "Mutable State"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public ref QBoolean StateAllowCharacterSwapping
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref Low_Level.StateAllowCharacterSwapping; }

            /// <summary>Whether the <b>%Player</b> has given up or not.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-State "Mutable State"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public ref QBoolean StatePlayerGiveUp
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref Low_Level.StatePlayerGiveUp; }

            /// <summary><b>%Player's</b> respawn timer.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-State "Mutable State"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public ref FrameTimer StateRespawnTimer
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref Low_Level.StateRespawnTimer; }

            #endregion State
            //! @}

            //! @anchor BattlePlayerDataRef-LowLevel
            //! @name Low Level
            //! Low level access.<br/>
            //! @note Only meant for use by "low level" code.<br/>
            //!
            //! See [{Player Data}](#page-concepts-player-data) for more info.
            //!
            //! @{
            #region Low Level

            /// <summary>Low level access. @note Only meant for use by "low level" code.</summary>
            ///
            /// Part of @ref BattlePlayerDataRef-LowLevel "Low Level"
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            public ref BattlePlayerData Low_Level
            { [MethodImpl(MethodImplOptions.AggressiveInlining)] get => ref _playerManagerData->PlayerArray[_index]; }

            #endregion Low Level
            //! @}

            /// <summary>
            /// Constructor for <see cref="BattlePlayerData.Ref"/>.
            /// </summary>
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info<br/>
            /// See @ref BattlePlayerManager-PlayerIndex "{Player Index}" for more info.
            ///
            /// <param name="playerManagerData">Pointer to <see cref="BattlePlayerManagerDataQSingleton"/> which contains <b>{%Player Data}</b>.</param>
            /// <param name="index">The <b>{%Player Index}</b> of the <b>{%Player Data}.</b></param>
            public Ref(BattlePlayerManagerDataQSingleton* playerManagerData, int index)
            {
                _playerManagerData = playerManagerData;
                _index = index;
            }

            /// <summary>
            /// Sets <b>{%Player PlayState}</b> to <see cref="BattlePlayerPlayState.OutOfPlayRespawning">OutOfPlayRespawning</see>.
            /// </summary>
            ///
            /// See [{Player PlayState}](#page-concepts-player-playstate) for more info.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetOutOfPlayRespawning()
            {
                if (!PlayState.IsOutOfPlay())
                {
                    s_debugLogger.Error("Can not set player that is not OutOfPlay as OutOfPlayRespawning");
                    return;
                }
                Low_Level.PlayState = BattlePlayerPlayState.OutOfPlayRespawning;
            }

            /// <summary>
            /// Sets <b>{%Player PlayState}</b> to <see cref="BattlePlayerPlayState.OutOfPlayFinal">OutOfPlayFinal</see>.
            /// </summary>
            ///
            /// See [{Player PlayState}](#page-concepts-player-playstate) for more info.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetOutOfPlayFinal()
            {
                if (!PlayState.IsOutOfPlay())
                {
                    s_debugLogger.Error("Can not set player that is not OutOfPlay as OutOfPlayFinal");
                    return;
                }
                Low_Level.PlayState = BattlePlayerPlayState.OutOfPlayFinal;
            }

            /// <summary>
            /// Private internal pointer to <see cref="BattlePlayerManagerDataQSingleton"/>,
            /// which contains the underlying <b>{%Player Data}</b>.
            /// </summary>
            ///
            /// See [{Player Data}](#page-concepts-player-data) for more info.
            private BattlePlayerManagerDataQSingleton* _playerManagerData;

            /// <summary>
            /// The <b>{%Player Index}</b> of the underlying <b>{%Player Data}</b>.
            /// </summary>
            ///
            /// See @ref BattlePlayerManager-PlayerIndex "{Player Index}" for more info.<br/>
            /// See [{Player Data}](#page-concepts-player-data) for more info
            private int _index;
        }

        //! @anchor BattlePlayerData-Constants
        //! @name Constants
        //! @{

        /// <summary>
        /// Constant that defines a <b>{Character Number}</b> for <b>no {Selected Character}</b>.
        /// </summary>
        ///
        /// See [{Character Number}](#page-concepts-player-character-entity-character-number) for more info.<br/>
        /// See [{Selected Character}](#page-concepts-player-character-entity-selected-character) for more info.
        public const int NoSelectedCharacter = -1;

        /// <summary>
        /// Constant that defines a <b>{Shield Number}</b> for <b>no {Attached Shield}</b>.
        /// </summary>
        ///
        /// See [{Shield Number}](#page-concepts-player-character-entity-shield-number) for more info.<br/>
        /// See [{Attached Shield}](#page-concepts-player-character-entity-shield-attach) for more info.
        public const int NoAttachedShield = -1;

        //! @}

        #region Public Static Methods

        /// <summary>
        /// Checks if a given <b>{Character Number}</b> is valid.
        /// </summary>
        ///
        /// See [{Player Character Number}](#page-concepts-player-character-entity-character-number) for more info.
        ///
        /// <param name="characterNumber">The character number to verify.</param>
        ///
        /// <returns>True if the given character number is valid, false if it is not.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValidCharacterNumber(int characterNumber)
        {
            return characterNumber >= 0 && characterNumber < BattlePlayerManager.PlayerCharacterCount;
        }

        /// <summary>
        /// Asserts that the given <b>{Character Number}</b> is valid.
        /// </summary>
        ///
        /// See [{Player Character Number}](#page-concepts-player-character-entity-character-number) for more info.<br/>
        /// See @ref BattleDebugLogger-LogMethodsDoc "{Error Message Source}" for more info.
        ///
        /// <param name="source">Specifies the <b>{Source}</b> of the assert <b>Error Message</b>.</param>
        /// <param name="characterNumber"><b>{Character Number}</b> to be asserted.</param>
        [Conditional("UNITY_EDITOR")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void DevAssertIsValidCharacterNumber(string source, int characterNumber)
        {
            BattleDebugLogger.DevAssertFormat(source, IsValidCharacterNumber(characterNumber), "Invalid characterNumber = {0}", characterNumber);
        }

        /// <summary>
        /// Checks if a given <b>{Shield Number}</b> is valid.
        /// </summary>
        ///
        /// See [{Shield Number}](#page-concepts-player-character-entity-shield-number) for more info.<br/>
        /// See [{PlayerHandle}](#page-concepts-player-simulation-management-playerhandle) for more info.
        ///
        /// <param name="playerHandle"><b>{PlayerHandle}</b> of the <b>%Player</b> who owns the shield.</param>
        /// <param name="shieldNumber">The character number to verify.</param>
        ///
        /// <returns>True if the given shield number is valid, false if it is not.</returns>
        public static bool IsValidShieldNumber(BattlePlayerHandle playerHandle, int shieldNumber)
        {
            return shieldNumber >= 0 && shieldNumber < playerHandle.LoadedCharacterData->ShieldCount;
        }

        /// <summary>
        /// Asserts that the given <b>{Shield Number}</b> is valid.
        /// </summary>
        ///
        /// See [{Shield Number}](#page-concepts-player-character-entity-shield-number) for more info.<br/>
        /// See @ref BattleDebugLogger-LogMethodsDoc "{Error Message Source}" for more info.<br/>
        /// See [{PlayerHandle}](#page-concepts-player-simulation-management-playerhandle) for more info.
        ///
        /// <param name="source">Specifies the <b>{Source}</b> of the assert <b>Error Message</b>.</param>
        /// <param name="playerHandle"><b>{PlayerHandle}</b> of the <b>%Player</b> who owns the shield.</param>
        /// <param name="shieldNumber"><b>{Shield Number}</b> to be asserted.</param>
        [Conditional("UNITY_EDITOR")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void DevAssertIsValidShieldNumber(string source, BattlePlayerHandle playerHandle, int shieldNumber)
        {
            BattleDebugLogger.DevAssertFormat(
                source,
                IsValidShieldNumber(playerHandle, shieldNumber),
                "Invalid shieldNumber {0} for character number {1}",
                shieldNumber,
                playerHandle.LoadedCharacterData->Number
            );
        }

        #endregion Public Static Methods

        /// <summary>This classes BattleDebugLogger instance.</summary>
        private static BattleDebugLogger s_debugLogger;
    }
}
