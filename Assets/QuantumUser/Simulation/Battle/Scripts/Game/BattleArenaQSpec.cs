//! @file BattleArenaQSpec.cs
//! <summary>
//! Contains @cref{Battle.QSimulation.Game,BattleArenaQSpec} class for defining <b>BattleArena</b> specification, meaning layout and other <b>Arena</b> settings.
//! </summary>
//!
//! @bigtext{Filled with data from @ref BattleArenaQSpec.asset "BattleArenaQSpec" data asset.}

// System usings
using System;

// Quantum usings
using Quantum;
using Photon.Deterministic;

namespace Battle.QSimulation.Game
{
    /// <summary>
    /// Defines <b>BattleArena</b> specification, meaning layout and other <b>Arena</b> settings,
    /// including <b>Arena</b> related <span class="col-struct"><see cref="Player"/></span> settings for each <b>{%Player Slot}</b>.
    /// </summary>
    ///
    /// See [{Player Slot}](#page-concepts-player-slots-teams) for more info.
    ///
    /// This class is used to define the data asset's structure, the data itself is not contained here.<br/>
    /// Can be used to make multiple %BattleArenaQSpec data assets for different arenas.<br/>
    /// @bigtext{Filled with data from @ref BattleArenaQSpec.asset "BattleArenaQSpec" data asset.}
    public class BattleArenaQSpec : AssetObject
    {
        /// <summary>
        /// Struct used for storing <b>Arena</b> related settings for a single <b>%Player</b>.
        /// </summary>
        [Serializable]
        public struct Player
        {
            /// <summary>
            /// Default spawn position of each <b>{Character}</b> of the <b>%Player</b>.
            /// </summary>
            ///
            /// See [{Player Character Entities}](#page-concepts-player-character-and-shield-entity) for more info.
            public BattleGridPosition[] DefaultCharacterSpawnPositions;
        }

        /// <summary>Width of the playable arena in world units.</summary>
        public FP WorldWidth;

        /// <summary>Height of the playable arena in world units.</summary>
        public FP WorldHeight;

        /// <summary>Number of columns in grid units.</summary>
        public int GridWidth;

        /// <summary>Number of rows in grid units.</summary>
        public int GridHeight;

        /// <summary>Vertical space reserved in the center area in grid units.</summary>
        public int MiddleAreaHeight;

        /// <summary>Height of the center area in grid units.</summary>
        public int SoulWallHeight;

        /// <summary><see cref="Quantum.BattleSoulWallTemplate">Templates defining SoulWall segments</see> for Team Alpha.</summary>
        public BattleSoulWallTemplate[] SoulWallTeamAlphaTemplates;

        /// <summary><see cref="Quantum.BattleSoulWallTemplate">Templates defining SoulWall segments</see> for Team Beta.</summary>
        public BattleSoulWallTemplate[] SoulWallTeamBetaTemplates;

        /// <summary><b>Arena</b> related <see cref="Player"/> settings for each <b>{%Player Slot}</b></summary>
        ///
        /// See [{Player Slot}](#page-concepts-player-slots-teams) for more info.
        public Player[] Players;
    }
}
