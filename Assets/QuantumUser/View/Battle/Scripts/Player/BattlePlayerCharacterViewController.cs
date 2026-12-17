//! @file BattlePlayerCharacterViewController.cs
//! <summary>
//! Contains @cref{Battle.View.Player,BattlePlayerCharacterViewController} class which handles player character view logic.
//! </summary>

// System usings
using System;
using System.Collections;
using System.Runtime.CompilerServices;

// Unity usings
using UnityEngine;

// Quantum usings
using Quantum;

// Battle QSimulation usings
using Battle.QSimulation;
using Battle.QSimulation.Game;
using Battle.QSimulation.Player;

// Battle View usings
using Battle.View.Game;

namespace Battle.View.Player
{
    /// <summary>
    /// <span class="brief-h">%Player character's <a href="https://doc-api.photonengine.com/en/quantum/current/class_quantum_1_1_quantum_entity_view_component.html">QuantumEntityViewComponent@u-exlink</a>.</span><br/>
    /// Handles player character view logic.
    /// </summary>
    ///
    /// See [{PlayerCharacterViewController}](#page-concepts-player-character-view-controller) for more info.<br/>
    /// See [{Player Overview}](#page-concepts-player-overview) for more info.<br/>
    /// See [{Player View Code Overview}](#page-concepts-player-view-overview) for more info.
    public unsafe class BattlePlayerCharacterViewController : QuantumEntityViewComponent
    {
        /// <summary>
        /// Struct that holds a map for the player's spritesheet and handles getting a sprite from the spritesheet.
        /// </summary>
        ///
        /// See [{BattleSpriteSheetMap}](#page-concepts-battle-sprite-sheet-sprite-sheet-map) for more info.
        public struct SpriteSheetMap : IBattleSpriteSheetMap
        {
            /// <summary>
            /// Constant that defines the exact sprite count of the spritesheet.
            /// </summary>
            public const int Count = 64;

            /// <summary>
            /// Constant that defines the index of the first bottom hand sprite in the spritesheet.
            /// </summary>
            public const int HandSpriteStartBottom = 16;

            /// <summary>
            /// Constant that defines the index of the first top hand sprite in the spritesheet.
            /// </summary>
            public const int HandSpriteStartTop = 24;

            /// <summary>
            /// Constant that defines the index of the first shield sprite in the spritesheet.
            /// </summary>
            public const int ShieldSpriteStart = 32;

            /// <summary>
            /// Constant that defines the number of shields in the spritesheet.
            /// </summary>
            public const int ShieldCount = 4;

            /// <summary>
            /// Constant that defines the number of shield states in the spritesheet.
            /// </summary>
            public const int ShieldStateCount = 2;

            /// <summary>
            /// Enum that maps a Sprite name to its index on the player's spritesheet.
            /// </summary>
            public enum Enum
            {
                /// <summary>Index: 00</summary>
                CharacterBase = 0,

                /// <summary>Index: 01</summary>
                HandsNoShield = 1,

                /// <summary>Index: 02</summary>
                HandsScared = 2,

                /// <summary>Index: 07</summary>
                Shadow = 7,

                /// <summary>Index: 08</summary>
                Head1 = 8,

                /// <summary>Index: 09</summary>
                Head2 = 9,

                /// <summary>Index: 10</summary>
                Head3 = 10,

                /// <summary>Index: 11</summary>
                Head4 = 11,

                /// <summary>Index: 12</summary>
                Body1 = 12,

                /// <summary>Index: 13</summary>
                Body2 = 13,

                /// <summary>Index: 14</summary>
                Body3 = 14,

                /// <summary>Index: 15</summary>
                Body4 = 15,

                /// <summary>Index: 16</summary>
                HandsShieldUp1 = 16,

                /// <summary>Index: 17</summary>
                HandsShieldUp2 = 17,

                /// <summary>Index: 18</summary>
                HandsShieldUp3 = 18,

                /// <summary>Index: 19</summary>
                HandsShieldUp4 = 19,

                /// <summary>Index: 20</summary>
                FeetStanding = 20,

                /// <summary>Index: 21</summary>
                FeetRunning1 = 21,

                /// <summary>Index: 22</summary>
                FeetRunning2 = 22,

                /// <summary>Index: 24</summary>
                HandsShieldDown1 = 24,

                /// <summary>Index: 25</summary>
                HandsShieldDown2 = 25,

                /// <summary>Index: 26</summary>
                HandsShieldDown3 = 26,

                /// <summary>Index: 27</summary>
                HandsShieldDown4 = 27,

                /// <summary>Index: 32</summary>
                ShieldUp1 = 32,

                /// <summary>Index: 33</summary>
                ShieldUp2 = 33,

                /// <summary>Index: 34</summary>
                ShieldUp3 = 34,

                /// <summary>Index: 35</summary>
                ShieldUp4 = 35,

                /// <summary>Index: 36</summary>
                SpecialElementUp1 = 36,

                /// <summary>Index: 37</summary>
                SpecialElementUp2 = 37,

                /// <summary>Index: 38</summary>
                SpecialElementUp3 = 38,

                /// <summary>Index: 39</summary>
                SpecialElementUp4 = 39,

                /// <summary>Index: 40</summary>
                ShieldDown1 = 40,

                /// <summary>Index: 41</summary>
                ShieldDown2 = 41,

                /// <summary>Index: 42</summary>
                ShieldDown3 = 42,

                /// <summary>Index: 43</summary>
                ShieldDown4 = 43,

                /// <summary>Index: 44</summary>
                SpecialElementDown1 = 44,

                /// <summary>Index: 45</summary>
                SpecialElementDown2 = 45,

                /// <summary>Index: 46</summary>
                SpecialElementDown3 = 46,

                /// <summary>Index: 47</summary>
                SpecialElementDown4 = 47,

                /// <summary>Index: 48</summary>
                HeadJoy = 48,

                /// <summary>Index: 49</summary>
                HeadSadness = 49,

                /// <summary>Index: 50</summary>
                HeadPlayful = 50,

                /// <summary>Index: 51</summary>
                HeadAgression = 51,

                /// <summary>Index: 52</summary>
                HeadLove = 52,

                /// <summary>Index: 56</summary>
                CharacterShieldBroken = 56,

                /// <summary>Index: 57</summary>
                CharacterDefenseless = 57,

                /// <summary>Index: 58</summary>
                CharacterDeath1 = 58,

                /// <summary>Index: 59</summary>
                CharacterDeath2 = 59,

                /// <summary>Index: 60</summary>
                CharacterDeadOnTheGround = 60
            }

            /// <summary>
            /// Converts int to %SpriteSheetMap
            /// </summary>
            ///
            /// <param name="index">Int to be converted</param>
            ///
            /// <returns>EnumValue of the given index.</returns>
            public static SpriteSheetMap FromInt(int index) => new() { EnumValue = (Enum)index };

            /// <summary>
            /// Implicit conversion from PlayerSpriteSheetMap to Enum.
            /// </summary>
            ///
            /// <param name="playerSpriteSheetMap">PlayerSpriteSheetMap thats being converted.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static implicit operator Enum(SpriteSheetMap playerSpriteSheetMap) => playerSpriteSheetMap.EnumValue;

            /// <summary>
            /// Implicit conversion from Enum to PlayerSpriteSheetMap.
            /// </summary>
            ///
            /// <param name="enumValue">Enum thats being converted.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static implicit operator SpriteSheetMap(Enum enumValue) => new() {EnumValue = enumValue };

            /// <summary>
            /// Validates that the given <paramref name="spriteSheet"/> has the expected Sprite <see cref="Count"/>.
            /// </summary>
            ///
            /// Wrapper for @cref{Battle.View,IBattleSpriteSheetMap.ValidateCount}.
            ///
            /// <param name="spriteSheet">Spritesheet that is being validated.</param>
            ///
            /// <returns>True if the spritesheet has the correct number of sprites.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool Validate(BattleSpriteSheet spriteSheet) => IBattleSpriteSheetMap.ValidateCount(Count, spriteSheet.Count);

            /// <summary>
            /// Helper Enum for conversions.
            /// </summary>
            public Enum EnumValue;

            /// <summary>
            /// Method for getting the index of the correct sprite in a %BattleSpriteSheet.
            /// </summary>
            ///
            /// <returns>The index of the sprite.</returns>
            public readonly int GetIndex() => (int)EnumValue;
        }

        //! @anchor BattlePlayerCharacterViewController-SerializeFields
        //! @name SerializeField variables
        //! <a href="https://docs.unity3d.com/2022.3/Documentation/ScriptReference/SerializeField.html">SerializeFields@u-exlink</a> are serialized variables exposed to the Unity editor.
        //! @{
        #region SerializeFields

        //{ editor

#if UNITY_EDITOR
        /// <summary>[SerializeField] Used to disable the automatic sprite setting in the editor. @note Only for use in the Unity Editor.</summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Header("Editor")]
        [Tooltip("Disables the automatic sprite setting\nOnly for use in the Unity Editor")]
        [SerializeField] private bool _autoSpriteDisable;
#endif

        //} editor

        //{ references

        /// <summary>[SerializeField] Reference to an override character class view controller.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        ///
        /// See [{PlayerCharacterClassViewControllers}](#page-concepts-player-view-character-class-controller) for more info.
        [Header("References")]
        [Tooltip("Reference to an override character class view controller")]
        [SerializeField] private BattlePlayerCharacterClassBaseViewController _classViewControllerOverride;

        /// <summary>[SerializeField] Reference to an override class test view controller.</summary>
        /// @ref BattlePlayerCharacterViewController-SerializeFields
        [Tooltip("Reference to an override class test view controller")]
        [SerializeField] private BattlePlayerCharacterClassBaseViewController _classViewControllerTestOverride;

        /// <summary>[SerializeField] Reference to a struct that holds the character's spritesheet.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        ///
        /// See [{BattleSpriteSheet}](#page-concepts-battle-sprite-sheet-sprite-sheet) for more info.
        [Tooltip("Reference to a struct that holds the character's spritesheet")]
        [SerializeField] private BattleSpriteSheet _spriteSheet;

        /// <summary>[SerializeField] Array of character <a href="https://docs.unity3d.com/2022.3/Documentation/ScriptReference/GameObject.html">GameObjects@u-exlink</a>.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Tooltip("Array of character GameObjects")]
        [SerializeField] private GameObject[] _characterGameObjects;

        /// <summary>[SerializeField] Reference to the particle system that plays when character gets hit.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Tooltip("Reference to the particle system that plays when character gets hit")]
        [SerializeField] private ParticleSystem _particleSystem;

        //} references

        //{ settings

        /// <summary>[SerializeField] The amount of stun flashes.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Header("Settings")]
        [Tooltip("The amount of stun flashes")]
        [SerializeField] private int _stunFlashAmount;

        /// <summary>[SerializeField] The duration in seconds of a single breathing animation cycle.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Tooltip("The duration in seconds of a single breathing animation cycle")]
        [SerializeField] private float _animationBreathingIntervalSec;

        /// <summary>[SerializeField] The size multiplier for the breathing animation.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Tooltip("The size multiplier for the breathing animation")]
        [SerializeField] private float _animationBreathingSizeMultiplier;

        /// <summary>[SerializeField] The duration in seconds of a single running animation cycle.</summary>
        /// Part of @ref BattlePlayerCharacterViewController-SerializeFields "SerializeFields"
        [Tooltip("The duration in seconds of a single running animation cycle")]
        [SerializeField] private float _animationRunningIntervalSec;

        //} settings

        #endregion SerializeFields
        //! @}

        #region Public

        /// <summary>Public getter for <em>@ref _spriteSheet</em>.</summary>
        ///
        /// See [{BattleSpriteSheet}](#page-concepts-battle-sprite-sheet-sprite-sheet) for more info.
        public BattleSpriteSheet SpriteSheet => _spriteSheet;

        //! @anchor BattlePlayerCharacterViewController-Public-SpriteControlMethods
        //! @name Public Sprite Control Methods
        //! Methods for controlling sprites.
        //! @{
        #region Public - Sprite Control Methods

        /// <summary>
        /// changes the sprite to the base sprite which contains the whole character in it's base state, bypassing the individual body part system.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        public void SetBaseSprite()
        {
            _bodypartSpriteRenderers[SpriteRendererHeadIndex]   .sprite = null;
            _bodypartSpriteRenderers[SpriteRendererBodyIndex]   .sprite = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.CharacterBase);
            _bodypartSpriteRenderers[SpriteRendererHandsIndex]  .sprite = null;
            _bodypartSpriteRenderers[SpriteRendererFeetIndex]   .sprite = null;
            _bodypartSpriteRenderers[SpriteRendererShadowIndex] .sprite = null;
        }

        /// <summary>
        /// Changes the sprite of every body part to their default sprites.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        public void SetDefaultBodyPartSprites()
        {
            _bodypartSpriteRenderers[SpriteRendererHeadIndex].sprite   = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.Head1);
            _bodypartSpriteRenderers[SpriteRendererBodyIndex].sprite   = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.Body1);
            _bodypartSpriteRenderers[SpriteRendererHandsIndex].sprite  = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.HandsNoShield);
            _bodypartSpriteRenderers[SpriteRendererFeetIndex].sprite   = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.FeetStanding);
            _bodypartSpriteRenderers[SpriteRendererShadowIndex].sprite = _spriteSheet.GetSprite<SpriteSheetMap>(SpriteSheetMap.Enum.Shadow);
        }

        /// <summary>
        /// Changes the sprite for the head gameobject based on given <paramref name="sprite"/>.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        ///
        /// See [{BattleSpriteSheetMap}](#page-concepts-battle-sprite-sheet-sprite-sheet-map) for more info.
        ///
        /// <param name="sprite">MapValue of the desired head sprite.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetHeadSprite(SpriteSheetMap sprite)
        {
            BattleDebugLogger.DevAssertFormat(nameof(BattlePlayerCharacterViewController),
                sprite.EnumValue is
                    SpriteSheetMap.Enum.Head1 or
                    SpriteSheetMap.Enum.Head2 or
                    SpriteSheetMap.Enum.Head3 or
                    SpriteSheetMap.Enum.Head4 or
                    SpriteSheetMap.Enum.HeadJoy or
                    SpriteSheetMap.Enum.HeadSadness or
                    SpriteSheetMap.Enum.HeadPlayful or
                    SpriteSheetMap.Enum.HeadAgression or
                    SpriteSheetMap.Enum.HeadLove,
                "{0} Sprite is not a head sprite", sprite
            );
            _bodypartSpriteRenderers[0].sprite = _spriteSheet.GetSprite(sprite);
        }

        /// <summary>
        /// Changes the sprite for the body gameobject based on given <paramref name="sprite"/>.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        ///
        /// See [{BattleSpriteSheetMap}](#page-concepts-battle-sprite-sheet-sprite-sheet-map) for more info.
        ///
        /// <param name="sprite">MapValue of the desired body sprite.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetBodySprite(SpriteSheetMap sprite)
        {
            BattleDebugLogger.DevAssertFormat(nameof(BattlePlayerCharacterViewController),
                sprite.EnumValue is
                    SpriteSheetMap.Enum.Body1 or
                    SpriteSheetMap.Enum.Body2 or
                    SpriteSheetMap.Enum.Body3 or
                    SpriteSheetMap.Enum.Body4,
                "{0} Sprite is not a body sprite", sprite
            );
            _bodypartSpriteRenderers[1].sprite = _spriteSheet.GetSprite(sprite);
        }

        /// <summary>
        /// Changes the sprite for the hand gameobject based on given <paramref name="sprite"/>.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        ///
        /// See [{BattleSpriteSheetMap}](#page-concepts-battle-sprite-sheet-sprite-sheet-map) for more info.
        ///
        /// <param name="sprite">MapValue of the desired hand sprite.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetHandSprite(SpriteSheetMap sprite)
        {
            BattleDebugLogger.DevAssertFormat(nameof(BattlePlayerCharacterViewController),
                sprite.EnumValue is
                    SpriteSheetMap.Enum.HandsNoShield or
                    SpriteSheetMap.Enum.HandsScared or
                    SpriteSheetMap.Enum.HandsShieldDown1 or
                    SpriteSheetMap.Enum.HandsShieldDown2 or
                    SpriteSheetMap.Enum.HandsShieldDown3 or
                    SpriteSheetMap.Enum.HandsShieldDown4 or
                    SpriteSheetMap.Enum.HandsShieldUp1 or
                    SpriteSheetMap.Enum.HandsShieldUp2 or
                    SpriteSheetMap.Enum.HandsShieldUp3 or
                    SpriteSheetMap.Enum.HandsShieldUp4,
                "{0} Sprite is not a hand sprite", sprite
            );
            _bodypartSpriteRenderers[2].sprite = _spriteSheet.GetSprite(sprite);
        }

        /// <summary>
        /// Changes the sprite for the feet gameobject based on given <paramref name="sprite"/>.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-SpriteControlMethods "Sprite Control Methods"
        ///
        /// See [{BattleSpriteSheetMap}](#page-concepts-battle-sprite-sheet-sprite-sheet-map) for more info.
        ///
        /// <param name="sprite">MapValue of the desired feet sprite.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetFeetSprite(SpriteSheetMap sprite)
        {
            BattleDebugLogger.DevAssertFormat(nameof(BattlePlayerCharacterViewController),
                sprite.EnumValue is
                    SpriteSheetMap.Enum.FeetStanding or
                    SpriteSheetMap.Enum.FeetRunning1 or
                    SpriteSheetMap.Enum.FeetRunning2,
                "{0} Sprite is not a feet sprite", sprite
            );
            _bodypartSpriteRenderers[3].sprite = _spriteSheet.GetSprite(sprite);
        }

        #endregion Public - Sprite Control Methods
        //! @}

        //! @anchor BattlePlayerCharacterViewController-Public-GameflowMethods
        //! @name Public Gameflow Methods
        //! @{
        #region Public - Gameflow Methods

        /// <summary>
        /// Public method that is called when entity is activated upon its creation.<br/>
        /// Calls <see cref="PreInitSetup"></see> and subscribes to <see cref="Quantum.EventBattlePlayerCharacterViewInit">EventBattlePlayerCharacterViewInit</see> event with a lambda, which
        /// sets the player character model scale and active <a href="https://docs.unity3d.com/2022.3/Documentation/ScriptReference/GameObject.html">GameObjects@u-exlink</a>.<br/>
        /// Handles subscribing to QuantumEvents and registering to %BattleViewRegistry.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-GameflowMethods "Public Gameflow Methods"
        ///
        /// <param name="_">Current simulation frame.</param>
        public override void OnActivate(Frame _) { PreInitSetup(); QuantumEvent.Subscribe(this, (EventBattlePlayerCharacterViewInit e) =>
        {
            if (EntityRef != e.ERef) return;

            bool isTestMode = BattleParameters.GetIsTestMode(_);

            //{ initialize visuals

            float scale = (float)e.ModelScale;
            transform.localScale = new Vector3(scale, scale, scale);

            _normalScale = transform.localScale;

            _teamNumber = BattlePlayerManager.GetPlayerData(_, e.Slot).Team;

            if (_teamNumber == BattleGameViewController.LocalPlayerTeam)
            {
                GameObject characterGameObject = _characterGameObjects[0];
                characterGameObject.SetActive(true);
                _bodypartSpriteRenderers[SpriteRendererHeadIndex]   = characterGameObject.transform.Find("Head").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererBodyIndex]   = characterGameObject.transform.Find("Body").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererHandsIndex]  = characterGameObject.transform.Find("Hands").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererFeetIndex]   = characterGameObject.transform.Find("Feet").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererShadowIndex] = characterGameObject.transform.Find("Shadow").GetComponent<SpriteRenderer>();
            }
            else
            {
                GameObject characterGameObject = _characterGameObjects[1];
                characterGameObject.SetActive(true);
                //_heart.SetActive(false);
                _bodypartSpriteRenderers[SpriteRendererHeadIndex]   = characterGameObject.transform.Find("Head").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererBodyIndex]   = characterGameObject.transform.Find("Body").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererHandsIndex]  = characterGameObject.transform.Find("Hands").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererFeetIndex]   = characterGameObject.transform.Find("Feet").GetComponent<SpriteRenderer>();
                _bodypartSpriteRenderers[SpriteRendererShadowIndex] = characterGameObject.transform.Find("Shadow").GetComponent<SpriteRenderer>();
            }

            SetDefaultBodyPartSprites();

            _particleSystem.gameObject.transform.localScale *= scale;

            //} initialize visuals

            //{ initialize class view controller

            BattlePlayerCharacterClassBaseViewController pickedClass = null;
            BattlePlayerCharacterClassBaseViewController notPickedClass = null;
            bool classPicked = false;

            switch (BattlePlayerClassManager.PickClass(_classViewControllerOverride, _classViewControllerTestOverride, isTestMode))
            {
                case BattlePlayerClassManager.ClassOption.UseClass:
                    pickedClass = _classViewControllerOverride;
                    notPickedClass = _classViewControllerTestOverride;
                    classPicked = true;
                    break;

                case BattlePlayerClassManager.ClassOption.UseTestClass:
                    pickedClass = _classViewControllerTestOverride;
                    notPickedClass = _classViewControllerOverride;
                    classPicked = true;
                    break;

                case BattlePlayerClassManager.ClassOption.UseNone:
                    Destroy(_classViewControllerOverride);
                    Destroy(_classViewControllerTestOverride);
                    break;
            }

            if (classPicked)
            {
                if (pickedClass.Class == e.CharacterClass)
                {
                    Destroy(_classViewController);
                    _classViewController = pickedClass;
                }
                else
                {
                    _debugLogger.ErrorFormat("Class view controller mismatch! Expected {0}, got {1}", e.CharacterClass, pickedClass.Class);
                    Destroy(pickedClass);
                }
                Destroy(notPickedClass);
            }

            _classViewController.OnViewInit(this, e.ERef, e.Slot, e.CharacterId);

            //} initialize class view controller

            // initialize shield view controller reference array
            _playerShieldViewControllers = new BattlePlayerShieldViewController[e.ShieldCount];

            // register character view controller
            BattleViewRegistry.Register(EntityRef, this);

            // subscribe to quantum events
            QuantumEvent.Subscribe<EventBattlePlayStateUpdate>(this, QEventOnPlayStateUpdate);
            QuantumEvent.Subscribe<EventBattleCharacterHit>(this, QEventOnCharacterHit);
            QuantumEvent.Subscribe<EventBattleShieldHit>(this, QEventOnShieldHit);
            QuantumEvent.Subscribe<EventBattleShieldChangeState>(this, QEventBattleShieldChangeState);
        });}

        /// <summary>
        /// Public method that is called when the view should update.<br/>
        /// Calls <see cref="UpdateAnimation">UpdateAnimation</see> to play the breathing and running animations.<br/
        /// Calls <see cref="UpdateModelPositionAdjustment">UpdateModelPositionAdjustment</see> to adjust the player character model's position.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-GameflowMethods "Public Gameflow Methods"
        public override void OnUpdateView()
        {
            if (_playState == BattleEntityPlayState.OutOfPlay) return;
            BattlePlayerHandle playerHandle = BattlePlayerHandle.Create(PredictedFrame, EntityRef);

            UpdateAnimation(playerHandle.LoadedCharacterData);

            Vector3 viewPosition = playerHandle.LoadedCharacterData->ViewPosition.ToUnityVector3();

            UpdateModelPositionAdjustment(&viewPosition);

            _classViewController.OnUpdateView();
        }

        /// <summary>
        /// Binds the <paramref name="shieldViewController"/>
        /// to the <see cref="_playerShieldViewControllers">_playerShieldViewControllers</see> array based on <paramref name="shieldNumber"/>
        /// during startup to be able to use it later.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Public-GameflowMethods "Public Gameflow Methods"
        ///
        /// <param name="shieldViewController">Pointer to a shield view controller associated with the character.</param>
        /// <param name="shieldNumber">ShieldNumber of the shield being bound.</param>
        public void BindShield(BattlePlayerShieldViewController shieldViewController, int shieldNumber)
        {
            _playerShieldViewControllers[shieldNumber] = shieldViewController;
        }

        #endregion Public - Gameflow Methods
        //! @}

        #endregion Public

        #region Private

        //! @name Constant Private SpriteRenderer Index Attributes
        //! @{

        /// <summary>Constant for the head sprite renderer's index.</summary>
        private const int SpriteRendererHeadIndex = 0;
        /// <summary>Constant for the body sprite renderer's index.</summary>
        private const int SpriteRendererBodyIndex = 1;
        /// <summary>Constant for the hands sprite renderer's index.</summary>
        private const int SpriteRendererHandsIndex = 2;
        /// <summary>Constant for the feet sprite renderer's index.</summary>
        private const int SpriteRendererFeetIndex = 3;
        /// <summary>Constant for the shadow sprite renderer's index.</summary>
        private const int SpriteRendererShadowIndex = 4;

        //! @}

        /// <summary>Enum used to define player animation states.</summary>
        private enum AnimationState
        {
            /// <summary>
            /// %Player is idle, playing the idle breathing animation.<br/>
            /// Condition: player is not moving.
            /// </summary>
            Idle,
            /// <summary>
            /// %Player is running, playing the running animation.<br/>
            /// Condition: player is moving.
            /// </summary>
            Running,
            /// <summary>
            /// %Player is stunned, playing the stun animation.<br/>
            /// Condition: player is stunned.<br/>
            /// Blocking: blocks other states until
            /// in <see cref="Battle.View.Player.BattlePlayerCharacterViewController.AnimationState.StunEnd">StunEnd</see>
            /// state.
            /// </summary>
            Stun,
            /// <summary>
            /// %Player is no longer stunned, transitioning to the next state.<br/>
            /// Condition: player is no longer
            /// in <see cref="Battle.View.Player.BattlePlayerCharacterViewController.AnimationState.Stun">Stun</see>
            /// state.
            /// </summary>
            StunEnd
        }

        /// <summary>This classes %BattleDebugLogger instance.</summary>
        private BattleDebugLogger _debugLogger;

        /// <summary>%Boolean that tells whether the %Quantum Entity this ViewController is attached to is in play.</summary>
        ///
        /// See [{PlayState}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.
        private BattleEntityPlayState _playState;

        /// <summary>Is shield attached.</summary>
        ///
        /// See [{Attached/Detached Shield}](#page-concepts-player-character-entity-shield-attach) for more info.
        private bool _shieldAttached;

        /// <summary>Reference to the active character class view controller.</summary>
        ///
        /// See [{PlayerCharacterClassViewControllers}](#page-concepts-player-view-character-class-controller) for more info.
        private BattlePlayerCharacterClassBaseViewController _classViewController;

        /// <summary>Array that holds the SpriteRenderer components of each body part gameobject.</summary>
        private readonly SpriteRenderer[] _bodypartSpriteRenderers = new SpriteRenderer[5];

        /// <summary>Reference to the currently running <see cref="StunCoroutine">StunCoroutine</see>.</summary>
        private Coroutine _stunCoroutine = null;

        /// <summary>Array that holds references to the shield view controllers associated with this character view controller.</summary>
        ///
        /// See [{PlayerShieldViewController}](#page-concepts-player-shield-view-controller) for more info.
        private BattlePlayerShieldViewController[] _playerShieldViewControllers;

        /// <summary>Team number of this character.</summary>
        ///
        /// See [{Player Teams}](#page-concepts-player-slots-teams) for more info.
        private BattleTeamNumber _teamNumber;

        /// <summary>Current animation state.</summary>
        private AnimationState _animationState;

        /// <summary>Timer used for animations.</summary>
        private float _animationTimer;

        /// <summary>Normal scale of the gameobject.</summary>
        private Vector3 _normalScale;

        //! @anchor BattlePlayerCharacterViewController-Private-GameflowMethods
        //! @name Private Gameflow Methods
        //! @{
        #region Private Gameflow Methods

        /// <summary>
        /// Handles setup that needs to happen before <see cref="Quantum.EventBattlePlayerCharacterViewInit">EventBattlePlayerCharacterViewInit</see> event is received.<br/>
        /// Currently this is needed for initializing character's class as none.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Private-GameflowMethods "Private Gameflow Methods"
        private void PreInitSetup()
        {
            _debugLogger = BattleDebugLogger.Create<BattlePlayerCharacterViewController>();

            _classViewController = gameObject.AddComponent<BattlePlayerCharacterClassNoneViewController>();
        }

        #endregion Private Gameflow Methods
        //! @}

        //! @anchor BattlePlayerCharacterViewController-Private-QuantumEventHandlers
        //! @name Private QuantumEvent Handlers
        //! Methods for handling QuantumEvents.
        //! @{
        #region Private QuantumEvent Handlers

        /// <summary>
        /// Handler method for <see cref="Quantum.EventBattlePlayStateUpdate">EventBattlePlayStateUpdate</see> QuantumEvent.<br/>
        /// Updates the <see cref="_playState">_isInPlay</see> bool.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Private-QuantumEventHandlers "Private QuantumEvent Handlers"
        ///
        /// See [{PlayState}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.
        ///
        /// <param name="e">The event data.</param>
        private void QEventOnPlayStateUpdate(EventBattlePlayStateUpdate e)
        {
            if (e.ERef != EntityRef) return;
            _playState = e.PlayState;

            _classViewController.OnPlayStateUpdate(e);
        }

        /// <summary>
        /// Handler method for <see cref="Quantum.EventBattleCharacterHit">EventBattleCharacterHit</see> QuantumEvent.<br/>
        /// Starts <see cref="BattlePlayerCharacterViewController.StunCoroutine">StunCoroutine</see>.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Private-QuantumEventHandlers "Private QuantumEvent Handlers"
        ///
        /// <param name="e">The event data.</param>
        private void QEventOnCharacterHit(EventBattleCharacterHit e)
        {
            if (EntityRef != e.ERef) return;

            if (_stunCoroutine != null)
            {
                StopCoroutine(_stunCoroutine);
            }

            _stunCoroutine = StartCoroutine(StunCoroutine((float)e.StunDurationSec, e.ProjectileEmotion, e.Team, e.ShieldNumber));

            _classViewController.OnCharacterHit(e);

            foreach (BattlePlayerShieldViewController shield in _playerShieldViewControllers)
            {
                shield.OnCharacterHit(e);
            }
        }

        /// <summary>
        /// Forwards the <see cref="Quantum.EventBattleShieldHit">EventBattleShieldHit</see> QuantumEvent to every shield view controller bound to this character view controller.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Private-QuantumEventHandlers "Private QuantumEvent Handlers"
        ///
        /// <param name="e">The event data that is forwarded.</param>
        private void QEventOnShieldHit(EventBattleShieldHit e)
        {
            foreach (BattlePlayerShieldViewController shield in _playerShieldViewControllers)
            {
                if (shield.EntityRef != e.ERef) return;
                shield.OnShieldHit(e);
            }
        }

        /// <summary>
        /// Handler method for <see cref="Quantum.EventBattleShieldChangeState">EventBattleShieldChangeState</see> QuantumEvent.
        /// </summary>
        ///
        /// Part of @ref BattlePlayerCharacterViewController-Private-QuantumEventHandlers "Private QuantumEvent Handlers"
        ///
        /// <param name="e">The event data.</param>
        private void QEventBattleShieldChangeState(EventBattleShieldChangeState e)
        {
            if (EntityRef != e.ERef) return;

            _shieldAttached = e.ShieldAttached;

            if (_shieldAttached)
            {
                SetHandOnShieldSprite(e.Team, e.ShieldNumber);
            }
            else
            {
                SetHandSprite(SpriteSheetMap.Enum.HandsNoShield);
            }
        }

        #endregion Private QuantumEvent Handlers
        //! @}

        //! @name Other Private Methods
        //! @{

        /// <summary>
        /// Private method for playing the breathing and running animations.
        /// </summary>
        ///
        /// Animations are tracked using @cref{Battle.View.Player.BattlePlayerCharacterViewController,AnimationState}.
        ///
        /// <param name="playerData">Pointer to the player's data component.</param>
        private void UpdateAnimation(BattlePlayerCharacterDataQComponent* playerData)
        {
            Vector2 movementVector = playerData->ViewMovementVector.ToUnityVector2();

            if (_animationState == AnimationState.Stun) goto Exit;

            if (movementVector == Vector2.zero)
            {
                // idle state

                float t = AnimationStep(_animationBreathingIntervalSec, reset: _animationState != AnimationState.Idle);

                float sizeMultiplier = 1f + (_animationBreathingSizeMultiplier - 1f) * (MathF.Sin((t + 0.75f) * (MathF.PI * 2.0f)) + 1f) * 0.5f;
                transform.localScale = (_normalScale * sizeMultiplier);

                _animationState = AnimationState.Idle;
            }
            else
            {
                // running state

                float t = AnimationStep(_animationRunningIntervalSec, reset: _animationState != AnimationState.Running);

                SpriteSheetMap sprite = (int)(t * 2f) == 0 ? SpriteSheetMap.Enum.FeetRunning1 : SpriteSheetMap.Enum.FeetRunning2;
                SetFeetSprite(sprite);

                _animationState = AnimationState.Running;
            }

        Exit:
            if (_animationState != AnimationState.Idle) transform.localScale = _normalScale;
            if (_animationState != AnimationState.Running) SetFeetSprite(SpriteSheetMap.Enum.FeetStanding);
        }

        /// <summary>
        /// Private helper method for adjusting the player character model's position based on <paramref name="position"/>.
        /// </summary>
        ///
        /// <param name="position">Target position.</param>
        private void UpdateModelPositionAdjustment(Vector3* position)
        {
            const float adjustmentDistance = 0.25f;
            Vector3 distanceToTargetPosition = *position - transform.position;
            if (distanceToTargetPosition.sqrMagnitude < adjustmentDistance * adjustmentDistance)
            {
                transform.position = *position;
            }
            else
            {
                transform.localPosition = Vector3.zero;
            }
        }

        /// <summary>
        /// Coroutine which plays the stun flash animation.
        /// </summary>
        ///
        /// Animations are tracked using @cref{Battle.View.Player.BattlePlayerCharacterViewController,AnimationState}.
        ///
        /// <param name="stunDurationSec">Duration of the stun.</param>
        /// <param name="emotion">Emotion state during the stun.</param>
        /// <param name="teamNumber">Team number of the player.</param>
        /// <param name="shieldNumber">Number of the shield.</param>
        ///
        /// <returns>Coroutine IEnumerator.</returns>
        private IEnumerator StunCoroutine(float stunDurationSec, BattleEmotionState emotion, BattleTeamNumber teamNumber, int shieldNumber)
        {
            //{ set stun sprites

            _animationState = AnimationState.Stun;

            SpriteSheetMap sprite = emotion switch
            {
                BattleEmotionState.Joy        => SpriteSheetMap.Enum.HeadJoy,
                BattleEmotionState.Sadness    => SpriteSheetMap.Enum.HeadSadness,
                BattleEmotionState.Playful    => SpriteSheetMap.Enum.HeadPlayful,
                BattleEmotionState.Aggression => SpriteSheetMap.Enum.HeadAgression,
                BattleEmotionState.Love       => SpriteSheetMap.Enum.HeadLove,

                _ => throw new NotImplementedException()
            };

            _particleSystem.Play();

            SetHeadSprite(sprite);

            SetHandSprite(SpriteSheetMap.Enum.HandsScared);

            _bodypartSpriteRenderers[SpriteRendererFeetIndex].enabled = false;
            _bodypartSpriteRenderers[SpriteRendererBodyIndex].enabled = false;

            if (_shieldAttached)
            {
                _playerShieldViewControllers[shieldNumber].SetShieldNoSprite();
            }

            //} set stun sprites

            //{ stun flash

            Color tempColor;
            float singleFlashDuration = stunDurationSec / (_stunFlashAmount * 2);
            for (int i = 0; i < _stunFlashAmount; i++)
            {
                foreach (SpriteRenderer spriteRenderer in _bodypartSpriteRenderers)
                {
                    tempColor = spriteRenderer.color;
                    tempColor.a = 0;
                    spriteRenderer.color = tempColor;
                }

                yield return new WaitForSeconds(singleFlashDuration);

                foreach (SpriteRenderer spriteRenderer in _bodypartSpriteRenderers)
                {
                    tempColor = spriteRenderer.color;
                    tempColor.a = 1;
                    spriteRenderer.color = tempColor;
                }

                yield return new WaitForSeconds(singleFlashDuration);
            }

            //} stun flash

            //{ reset sprites

            SetHeadSprite(SpriteSheetMap.Enum.Head1);

            if (_shieldAttached)
            {
                SetHandOnShieldSprite(teamNumber, shieldNumber);
                BattlePlayerShieldViewController.ShieldSide shieldSide = BattleGameViewController.LocalPlayerTeam == teamNumber ? BattlePlayerShieldViewController.ShieldSide.Top : BattlePlayerShieldViewController.ShieldSide.Bottom;
                _playerShieldViewControllers[shieldNumber].SetShieldSprite(shieldNumber, shieldSide);
            }
            else
            {
                SetHandSprite(SpriteSheetMap.Enum.HandsNoShield);
            }

            _bodypartSpriteRenderers[SpriteRendererFeetIndex].enabled = true;
            _bodypartSpriteRenderers[SpriteRendererBodyIndex].enabled = true;

            //} reset sprites

            _animationState = AnimationState.StunEnd;
        }

        /// <summary>
        /// Private helper method for setting the hand sprite based on <paramref name="shieldNumber"/> and <paramref name="team"/>.
        /// </summary>
        ///
        /// <param name="team">TeamNumber of the player whose hand sprite is being set.</param>
        /// <param name="shieldNumber">ShieldNumber of the current shield.</param>
        private void SetHandOnShieldSprite(BattleTeamNumber team, int shieldNumber)
        {
            int startIndex = team == BattleGameViewController.LocalPlayerTeam ? SpriteSheetMap.HandSpriteStartBottom : SpriteSheetMap.HandSpriteStartTop;

            int index = startIndex + shieldNumber;

            SetHandSprite(SpriteSheetMap.FromInt(index));
        }

        /// <summary>
        /// Private helper method for playing looping animations.<br/>
        /// Called every animation step.
        /// </summary>
        ///
        /// Advances the @cref{Battle.View.Player.BattlePlayerCharacterViewController,_animationTimer}
        /// and calculates the current normalized time of the looping animation based on @a interval,
        /// ranging from 0 to 1 and resetting to 0 after each completed cycle.<br/>
        ///
        /// The animation loop can be force @a reset,
        /// which is recommended when changing animations.
        ///
        /// <param name="interval">The interval in seconds of the current looping animation.</param>
        /// <param name="reset">Whether to force reset the animation loop or not.</param>
        ///
        /// <returns>Normalized looped animation time.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float AnimationStep(float interval, bool reset)
        {
            _animationTimer = reset ? 0 : (_animationTimer + Time.deltaTime) % interval;
            return _animationTimer / interval;
        }

        //! @}

        #endregion Private
    }
}
