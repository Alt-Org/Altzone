//! @file BattleEntityManager.cs
//! <summary>
//! Contains @cref{Battle.QSimulation.Game,BattleEntityManager} class which handles %Quantum entity management in the game.<br/>
//! Entities are registered, and can be retrieved and returned.
//! </summary>

// System usings
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Diagnostics;

// Quantum usings
using Quantum;
using Quantum.Collections;
using Photon.Deterministic;

namespace Battle.QSimulation.Game
{
    /// <summary>
    /// BattleEntityManager handles %Quantum entity management in the game.<br/>
    /// Entities are registered, and can be retrieved and returned.
    /// </summary>
    ///
    /// See [{EntityManager}](#page-concepts-entity-management-entity-manager) for more info.
    ///
    /// [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) are stored offscreen when [{OutOfPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate)
    /// and are assigned an [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for accessing them.<br/>
    /// Entities can be Retrieved using
    /// @clink{Get:Battle.QSimulation.Game.BattleEntityManager.Get(Frame, BattleEntityID)} to be used in the arena. [{InPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate)<br/>
    /// Entities can be Returned using
    /// @clink{Return:Battle.QSimulation.Game.BattleEntityManager.Return(Frame, BattleEntityID)}, teleporting them back offscreen. [{OutOfPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate)
    ///
    /// The @cref{Quantum,BattleEntityManagerDataQSingleton} struct is used internally to manage [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities).
    public static unsafe class BattleEntityManager
    {
        /// <summary>
        /// Public struct used as <b>Template</b> when <b>Making</b> <b>{Compound Entities]</b> with <see cref="BattleEntityManager"/>.
        /// </summary>
        ///
        /// See @cref{BattleEntityManager.MakeCompound}<br/>
        /// See @cref{BattleEntityManager.RegisterCompound(Frame\, CompoundEntityTemplate)}<br/>
        /// See @cref{BattleEntityManager.RegisterCompound(Frame\, CompoundEntityTemplate[])}
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.
        public struct CompoundEntityTemplate
        {
            /// <summary>Parent entity reference of the compound.</summary>
            public EntityRef ParentEntityRef;

            /// <summary>List containing entities that are linked to compound parent.</summary>
            public List<BattleEntityLink> LinkedEntities;

            /// <summary>
            /// Creates new compound template.<br/>
            /// Use <see cref="Link"/> to link other entities.
            /// </summary>
            ///
            /// <param name="parent">Parent entity reference of the compound.</param>
            ///
            /// <returns>New CompoundEntityTemplate.</returns>
            public static CompoundEntityTemplate Create(EntityRef parent)
            {
                return new CompoundEntityTemplate
                {
                    ParentEntityRef = parent,
                    LinkedEntities = new List<BattleEntityLink>()
                };
            }

            /// <summary>
            /// Creates new compound template with specified <paramref name="capacity"/>.<br/>
            /// Use <see cref="Link"/> to link other entities.
            /// </summary>
            ///
            /// <param name="parent">Parent entity reference of the compound.</param>
            /// <param name="capacity">Capacity used to create linked entities list.</param>
            ///
            /// <returns>New CompoundEntityTemplate.</returns>
            public static CompoundEntityTemplate Create(EntityRef parent, int capacity)
            {
                return new CompoundEntityTemplate
                {
                    ParentEntityRef = parent,
                    LinkedEntities = new List<BattleEntityLink>(capacity)
                };
            }

            /// <summary>
            /// Links entity to compound parent.
            /// </summary>
            ///
            /// <param name="entityRef">The entity reference to be linked.</param>
            /// <param name="offset">Linked entity's position relative to compound parent.</param>
            public void Link(EntityRef entityRef, FPVector2 offset)
            {
                LinkedEntities.Add(new BattleEntityLink
                {
                    ERef = entityRef,
                    Offset = offset
                });
            }
        }

        // Entities are stored offscreen stacked vertically, starting from the set entityOffscreenPositionOffset and going down.

        /// <summary>
        /// Initializes <see cref="Quantum.BattleEntityManagerDataQSingleton">BattleEntityManagerDataQSingleton's</see>.
        /// <see cref="Quantum.BattleEntityManagerDataQSingleton.RegisteredEntities">RegisteredEntities</see>,
        /// <see cref="Quantum.BattleEntityManagerDataQSingleton.EntityOffscreenPositionOffset">EntityOffscreenPositionOffset</see>
        /// and <see cref="Quantum.BattleEntityManagerDataQSingleton.EntitySpacing">EntitySpacing</see> fields.
        /// </summary>
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="entityOffscreenPositionOffset">The offscreen BattleGridPosition of the first registered entity.</param>
        /// <param name="entitySpacing">Amount of grid spaces between entity offscreen positions.</param>
        public static void Init(Frame f, BattleGridPosition entityOffscreenPositionOffset, int entitySpacing)
        {
            s_debugLogger = BattleDebugLogger.Create(typeof(BattleEntityManager));

            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);

            entityManagerData->RegisteredEntities = f.AllocateList<EntityRef>();

            entityManagerData->EntityOffscreenPositionOffset = entityOffscreenPositionOffset;
            entityManagerData->EntitySpacing = entitySpacing;
        }

        //! @anchor BattleEntityManager-RegisterMethods
        //! @name Register Methods
        //! Methods for [{Registering}](#page-concepts-entity-management-entity-manager-registered-entities) <b>%Quantum Entities</b>.
        //! @{
        #region Public Register Methods

        /// <summary>
        /// <b>{Registers}</b> given <paramref name="entityRef"/>
        /// to <see cref="Quantum.BattleEntityManagerDataQSingleton.RegisteredEntities">RegisteredEntities</see>.
        /// </summary>
        /// Part of @ref BattleEntityManager-RegisterMethods "Register Methods".
        ///
        /// Use @cref{Register(Frame\, EntityRef[])} to <b>{Register}</b> a <b>Group</b> of <b>Entities</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities), <b>{Registers}</b>, <b>{Register}</b> for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="entityRef"><b>Entity</b> to <b>{Register}</b>.</param>
        ///
        /// <returns><b>{Entity ID}</b> of the <b>{Registered Entity}</b>.</returns>
        public static BattleEntityID Register(Frame f, EntityRef entityRef)
        {
            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            QList<EntityRef> entityList = f.ResolveList(entityManagerData->RegisteredEntities);

            BattleEntityID id = AssignID(entityList);
            int listIndex = GetListIndex(id);

            MakeManagedEntity(f, entityRef);
            entityList.Add(entityRef);
            Return(f, entityManagerData, entityRef, listIndex);

            return id;
        }

        /// <summary>
        /// <b>{Registers}</b> given <b>{Group}</b> of <paramref name="entityRefs"/>
        /// to <see cref="Quantum.BattleEntityManagerDataQSingleton.RegisteredEntities">RegisteredEntities</see>.
        /// </summary>
        /// Part of @ref BattleEntityManager-RegisterMethods "Register Methods".
        ///
        /// Use @cref{Register(Frame\, EntityRef)} to <b>{Register}</b> a <b>single</b> <b>Entity</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities), <b>{Registers}</b>, <b>{Register}</b> for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group), <b>{Group}</b> for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="entityRefs">Array of <b>Entities</b> to <b>{Register}</b>.</param>
        ///
        /// <returns><b>{Entity ID}</b> of the <b>{Registered Entity}</b> <b>{Group}</b>.</returns>
        public static BattleEntityID Register(Frame f, EntityRef[] entityRefs)
        {
            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            QList<EntityRef> entityList = f.ResolveList(entityManagerData->RegisteredEntities);

            BattleEntityID id = AssignID(entityList);
            int listIndex = GetListIndex(id);

            for (int i = 0; i < entityRefs.Length; i++)
            {
                MakeManagedEntity(f, entityRefs[i]);
                entityList.Add(entityRefs[i]);
                Return(f, entityManagerData, entityRefs[i], listIndex);
                listIndex++;
            }

            return id;
        }

        /// <summary>
        /// <b>Makes</b> and <b>{Registers}</b> given <b>{Compound Entity}</b> based on <paramref name="template"/>
        /// to <see cref="Quantum.BattleEntityManagerDataQSingleton.RegisteredEntities">RegisteredEntities</see>.
        /// </summary>
        /// Part of @ref BattleEntityManager-RegisterMethods "Register Methods".
        ///
        /// Use @cref{RegisterCompound(Frame\, CompoundEntityTemplate[])} to <b>Make</b> and <b>{Register}</b> a <b>Group</b> of <b>{Compound Entities}</b>.<br/>
        /// Use @cref{MakeCompound} method to <b>Make</b> a <b>non-{Registered}</b> <b>{Compound Entity}</b>.<br/>
        /// Use @cref{Register(Frame\, EntityRef)} to <b>{Register}</b> a <b>non-{Compound Entity}</b>.
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities), <b>{Registers}</b>, <b>{Register}</b>, <b>{Registered}</b> for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// Uses @cref{MakeManagedEntity} method to <b>Make</b> <b>{Compound Entities}</b>.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="template"><see cref="Battle.QSimulation.Game.BattleEntityManager.CompoundEntityTemplate">CompoundEntityTemplate</see> used to <b>Make</b> the <b>{Compound Entity}</b>.</param>
        ///
        /// <returns><b>{Entity ID}</b> of the <b>{Registered Entity}</b>.</returns>
        public static BattleEntityID RegisterCompound(Frame f, CompoundEntityTemplate template)
        {
            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            QList<EntityRef> entityList = f.ResolveList(entityManagerData->RegisteredEntities);

            BattleEntityID id = AssignID(entityList);
            int listIndex = GetListIndex(id);

            MakeManagedEntity(f, template, registered: true);
            entityList.Add(template.ParentEntityRef);
            Return(f, entityManagerData, template.ParentEntityRef, listIndex);

            return id;
        }

        /// <summary>
        /// <b>Makes</b> and <b>{Registers}</b> given <b>{Group}</b> of <b>{Compound Entities}</b> based on <paramref name="templates"/>
        /// to <see cref="Quantum.BattleEntityManagerDataQSingleton.RegisteredEntities">RegisteredEntities</see>
        /// </summary>
        /// Part of @ref BattleEntityManager-RegisterMethods "Register Methods".
        ///
        /// Use @cref{RegisterCompound(Frame\, CompoundEntityTemplate)} to <b>Make</b> and <b>{Register}</b> a <b>single</b> <b>{Compound Entity}</b>.<br/>
        /// Use @cref{MakeCompound} method to <b>Make</b> a <b>non-{Registered}</b> <b>{Compound Entity}</b>.<br/>
        /// Use @cref{Register(Frame\, EntityRef[])} to <b>{Register}</b> a <b>{Group}</b> of <b>non-{Compound Entities}</b>.
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities), <b>{Registers}</b>, <b>{Register}</b>, <b>{Registered}</b> for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group), <b>{Group}</b> for more info.
        ///
        /// Uses @cref{MakeManagedEntity} method to <b>Make</b> <b>{Compound Entities}</b>.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="templates">Array of <see cref="Battle.QSimulation.Game.BattleEntityManager.CompoundEntityTemplate">CompoundEntityTemplates</see> used to <b>Make</b> the <b>{Compound Entities}</b>.</param>
        ///
        /// <returns><b>{Entity ID}</b> of the <b>{Registered Entity}</b> <b>{Group}</b>.</returns>
        public static BattleEntityID RegisterCompound(Frame f, CompoundEntityTemplate[] templates)
        {
            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            QList<EntityRef> entityList = f.ResolveList(entityManagerData->RegisteredEntities);

            BattleEntityID id = AssignID(entityList);
            int listIndex = GetListIndex(id);

            for (int i = 0; i < templates.Length; i++)
            {
                CompoundEntityTemplate template = templates[i];

                MakeManagedEntity(f, template, registered: true);
                entityList.Add(template.ParentEntityRef);
                Return(f, entityManagerData, template.ParentEntityRef, listIndex);
                listIndex++;
            }

            return id;
        }

        #endregion Public Register Methods
        //! @}

        //! @anchor BattleEntityManager-GetMethods
        //! @name Get Methods
        //! Methods for <b>Accessing</b> [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities).
        //! @{
        #region Public Get Methods

        /// <summary>
        /// <b>Retrieves</b> <b>{Registered Entity}</b> matching given <paramref name="id"/>
        /// as <see cref="BattleManagedEntityHandle"/>.
        /// </summary>
        /// Part of @ref BattleEntityManager-GetMethods "Get Methods".
        ///
        /// Use @cref{Get(Frame\, BattleEntityID\, int)} to <b>Retrieve</b> an <b>Entity</b> <b>in</b> a <b>Group</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Retrieve</b>.</param>
        ///
        /// <returns><see cref="BattleManagedEntityHandle"/> for the <b>Retrieved</b> <b>Entity</b>.</returns>
        public static BattleManagedEntityHandle Get(Frame f, BattleEntityID id)
        {
            DevAssertValidEntityID(id, context: nameof(Get));

            QList<EntityRef> entityList = f.ResolveList(GetEntityManagerData(f)->RegisteredEntities);
            int listIndex = GetListIndex(id);

            return BattleManagedEntityHandle.Create(f, entityList[listIndex]);
        }

        /// <summary>
        /// <b>Retrieves</b> <b>{Registered Entity}</b> matching given <paramref name="id"/>
        /// as <typeparamref name="T"/> : <see cref="BattleManagedEntityHandle.IComposite"/>.
        /// </summary>
        /// Part of @ref BattleEntityManager-GetMethods "Get Methods".
        ///
        /// Use @cref{Get(Frame\, BattleEntityID\, int)} to <b>Retrieve</b> an <b>Entity</b> <b>in</b> a <b>Group</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Managed Composite Entity Type Handle}](#page-concepts-battle-handle-managed-composite-type-handle) for more info.
        ///
        /// <typeparam name="T">The <b>type</b> of <b>{Managed Composite Entity Type Handle}</b> that should be returned.</typeparam>
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Retrieve</b>.</param>
        ///
        /// <returns><b>{Managed Composite Entity Type Handle}</b> of <b>type</b> <typeparamref name="T"/> for the <b>Retrieved</b> <b>Entity</b>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Get<T>(Frame f, BattleEntityID id) where T : BattleManagedEntityHandle.IComposite, new()
        {
            return Get(f, id).To<T>(f);
        }

        /// <summary>
        /// <b>Retrieves</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> from the <b>{Group}</b> at <paramref name="offset"/>
        /// as <see cref="BattleManagedEntityHandle"/>.
        /// </summary>
        /// Part of @ref BattleEntityManager-GetMethods "Get Methods".
        ///
        /// Use @cref{Get(Frame\, BattleEntityID)} to <b>Retrieve</b> an <b>Entity</b> <b>not in</b> any <b>{Group}</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group), <b>{Group}</b> for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Retrieve</b>.</param>
        /// <param name="offset"><b>Offset</b> of the desired <b>Entity</b> within the <b>{Group}</b>.</param>
        ///
        /// <returns><see cref="BattleManagedEntityHandle"/> for the <b>Retrieved</b> <b>Entity</b>.</returns>
        public static BattleManagedEntityHandle Get(Frame f, BattleEntityID id, int offset)
        {
            DevAssertValidEntityID(id, context: nameof(Get));

            QList<EntityRef> entityList = f.ResolveList(GetEntityManagerData(f)->RegisteredEntities);
            int listIndex = GetListIndex(id, offset);

            return BattleManagedEntityHandle.Create(f, entityList[listIndex]);
        }

        /// <summary>
        /// <b>Retrieves</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> from the <b>{Group}</b> at <paramref name="offset"/>
        /// as <typeparamref name="T"/> : <see cref="BattleManagedEntityHandle.IComposite"/>.
        /// </summary>
        /// Part of @ref BattleEntityManager-GetMethods "Get Methods".
        ///
        /// Use @cref{Get(Frame\, BattleEntityID)} to <b>Retrieve</b> an <b>Entity</b> <b>not in</b> any <b>{Group}</b>.
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group), <b>{Group}</b> for more info.<br/>
        /// See [{Managed Composite Entity Type Handle}](#page-concepts-battle-handle-managed-composite-type-handle) for more info.
        ///
        /// <typeparam name="T">The <b>type</b> of <b>{Managed Composite Entity Type Handle}</b> that should be returned.</typeparam>
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Retrieve</b>.</param>
        /// <param name="offset"><b>Offset</b> of the desired <b>Entity</b> within the <b>{Group}</b>.</param>
        ///
        /// <returns><b>{Managed Composite Entity Type Handle}</b> of <b>type</b> <typeparamref name="T"/> for the <b>Retrieved</b> <b>Entity</b>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Get<T>(Frame f, BattleEntityID id, int offset) where T : BattleManagedEntityHandle.IComposite, new()
        {
            return Get(f, id, offset).To<T>(f);
        }

        #endregion Public Get Methods
        //! @}

        //! @anchor BattleEntityManager-UseReturnMethods
        //! @name Use/Return Methods
        //! Methods for <b>Using</b> and <b>Returning</b> [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities).
        //! @{
        #region Public Use/Return Methods

        /// <summary>
        /// <b>Marks</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> as being <b>{InPlay}</b>.
        /// </summary>
        /// Part of @ref BattleEntityManager-UseReturnMethods "Use/Return Methods".
        ///
        /// Use @cref{Use(Frame\, BattleEntityID\, int)} to <b>Use</b> an <b>Entity</b> <b>in</b> a <b>Group</b>.
        ///
        /// See [{InPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Mark</b> as being <b>{InPlay}</b>.</param>
        public static void Use(Frame f, BattleEntityID id)
        {
            DevAssertValidEntityID(id, context: nameof(Use));

            QList<EntityRef> entityList = f.ResolveList(GetEntityManagerData(f)->RegisteredEntities);
            int listIndex = GetListIndex(id);

            BattleManagedEntityQComponent* managedEntity = f.Unsafe.GetPointer<BattleManagedEntityQComponent>(entityList[listIndex]);

            managedEntity->RegisteredState = BattleEntityPlayState.InPlay;
            f.Events.BattlePlayStateUpdate(entityList[listIndex], managedEntity->RegisteredState);
        }

        /// <summary>
        /// <b>Marks</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> from the <b>{Group}</b> at <paramref name="offset"/> as being <b>{InPlay}</b>.
        /// </summary>
        /// Part of @ref BattleEntityManager-UseReturnMethods "Use/Return Methods".
        ///
        /// Use @cref{Use(Frame\, BattleEntityID)} to <b>Use</b> an <b>Entity</b> <b>not in</b> any <b>{Group}</b>.
        ///
        /// See [{InPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Mark</b> as being <b>{InPlay}</b>.</param>
        /// <param name="offset"><b>Offset</b> of the desired <b>Entity</b> within the <b>{Group}</b>.</param>
        public static void Use(Frame f, BattleEntityID id, int offset)
        {
            DevAssertValidEntityID(id, context: nameof(Use));

            QList<EntityRef> entityList = f.ResolveList(GetEntityManagerData(f)->RegisteredEntities);
            int listIndex = GetListIndex(id, offset);

            BattleManagedEntityQComponent* managedEntity = f.Unsafe.GetPointer<BattleManagedEntityQComponent>(entityList[listIndex]);

            managedEntity->RegisteredState = BattleEntityPlayState.InPlay;
            f.Events.BattlePlayStateUpdate(entityList[listIndex], managedEntity->RegisteredState);
        }

        /// <summary>
        /// <b>Returns</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> to being <b>{OutOfPlay}</b>.
        /// </summary>
        /// Part of @ref BattleEntityManager-UseReturnMethods "Use/Return Methods".
        ///
        /// Use @cref{Return(Frame\, BattleEntityID\, int)} to <b>Return</b> an <b>Entity</b> <b>in</b> a <b>Group</b>.
        ///
        /// See [{OutOfPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <b>Return</b> logic handled by private @clink{Return:BattleEntityManager.Return(Frame, BattleEntityManagerDataQSingleton*, EntityRef, int)} method.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Return</b>.</param>
        public static void Return(Frame f, BattleEntityID id)
        {
            DevAssertValidEntityID(id, context: nameof(Return));

            int listIndex = GetListIndex(id);

            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            EntityRef entityRef = f.ResolveList(entityManagerData->RegisteredEntities)[listIndex];

            Return(f, entityManagerData, entityRef, listIndex);
        }

        /// <summary>
        /// <b>Returns</b> <b>{Registered Entity}</b> matching given <paramref name="id"/> from the <b>{Group}</b> at <paramref name="offset"/> to being <b>{OutOfPlay}</b>.
        /// </summary>
        /// Part of @ref BattleEntityManager-UseReturnMethods "Use/Return Methods".
        ///
        /// Use @cref{Return(Frame\, BattleEntityID)} to <b>Return</b> an <b>Entity</b> <b>not in</b> any <b>{Group}</b>.
        ///
        /// See [{OutOfPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group), <b>{Group}</b> for more info.
        ///
        /// <b>Return</b> logic handled by private @clink{Return:BattleEntityManager.Return(Frame, BattleEntityManagerDataQSingleton*, EntityRef, int)} method.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="id"><b>{Entity ID}</b> of the <b>Entity</b> to <b>Return</b>.</param>
        /// <param name="offset"><b>Offset</b> of the desired <b>Entity</b> within the <b>{Group}</b>.</param>
        public static void Return(Frame f, BattleEntityID id, int offset)
        {
            DevAssertValidEntityID(id, context: nameof(Return));

            int listIndex = GetListIndex(id, offset);

            BattleEntityManagerDataQSingleton* entityManagerData = GetEntityManagerData(f);
            EntityRef entityRef = f.ResolveList(entityManagerData->RegisteredEntities)[listIndex];

            Return(f, entityManagerData, entityRef, listIndex);
        }

        #endregion Public Use/Return Methods
        //! @}

        //! @anchor BattleEntityManager-CompoundMethods
        //! @name Compound Methods
        //! Methods for [{Handling Compound Entities}](#page-concepts-entity-management-entity-manager-compound-entity-handling).
        //! @{
        #region Public Compound Methods

        /// <summary>
        /// Makes a compound entity based on <paramref name="template"/>.
        /// </summary>
        /// Part of @ref BattleEntityManager-CompoundMethods "Compound Methods".
        ///
        /// Use @cref{RegisterCompound(Frame\, CompoundEntityTemplate)} to make and register a single compound entity.<br/>
        /// Use @cref{RegisterCompound(Frame\, CompoundEntityTemplate[])} to make and register a group of compound entities.
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.
        ///
        /// @note
        /// Registered Compound Entities should only be made using
        /// @clink{RegisterCompound:Battle.QSimulation.Game.BattleEntityManager.RegisterCompound(Frame, Battle.QSimulation.Game.BattleEntityManager.CompoundEntityTemplate)} methods
        /// which marks the resulting [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) as a Compound allowing the EntityManager to handle it correctly.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="template">Compound entity template used to make the compound.</param>
        public static void MakeCompound(Frame f, CompoundEntityTemplate template) => MakeManagedEntity(f, template, registered: false);

        /// <summary>
        /// Moves a Compound Entity.
        /// </summary>
        /// Part of @ref BattleEntityManager-CompoundMethods "Compound Methods".
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="managedEntity">Reference to the parent entity.</param>
        /// <param name="position">New position.</param>
        /// <param name="rotation">New rotation-</param>
        public static void MoveCompound(Frame f, BattleManagedEntityHandle managedEntity, FPVector2 position, FP rotation)
        {
            managedEntity.DevAssertIsCompound(nameof(BattleEntityManager), "Can not " + nameof(MoveCompound));

            BattleDebugLogger.DevDebugCode(() => { if (managedEntity.IsRegistered)
            {
                managedEntity.DevAssertIsInPlay(nameof(BattleEntityManager), "Can not" + nameof(MoveCompound));
            }});

            Transform2D* parentTransform = f.Unsafe.GetPointer<Transform2D>(managedEntity);
            parentTransform->Position = position;
            parentTransform->Rotation = rotation;

            QList<BattleEntityLink> linkedEntities = managedEntity.CompoundGetLinkedEntities(f);

            for (int i = 0; i < linkedEntities.Count; i++)
            {
                EntityRef linkedEntity = linkedEntities[i].ERef;
                if (!f.Exists(linkedEntity)) continue;

                Transform2D* linkedTransform = f.Unsafe.GetPointer<Transform2D>(linkedEntity);
                linkedTransform->Position = CalculateWorldPosition(
                        parentTransform->Position,
                        parentTransform->Rotation,
                        linkedEntities[i].Offset
                    );
                linkedTransform->Rotation = parentTransform->Rotation;
            }
        }

        /// <summary>
        /// Teleports a Compound Entity.
        /// </summary>
        /// Part of @ref BattleEntityManager-CompoundMethods "Compound Methods".
        ///
        /// See [{Compound Entities}](#page-concepts-entity-management-managed-entities-compound) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="managedEntity">Reference to the parent entity.</param>
        /// <param name="position">New position.</param>
        /// <param name="rotation">New rotation.</param>
        public static void TeleportCompound(Frame f, BattleManagedEntityHandle managedEntity, FPVector2 position, FP rotation)
        {
            managedEntity.DevAssertIsCompound(nameof(BattleEntityManager), "Can not " + nameof(TeleportCompound));

            BattleDebugLogger.DevDebugCode(() => { if (managedEntity.IsRegistered)
            {
                managedEntity.DevAssertIsInPlay(nameof(BattleEntityManager), "Can not" + nameof(TeleportCompound));
            }});

            Transform2D* parentTransform = f.Unsafe.GetPointer<Transform2D>(managedEntity);
            parentTransform->Teleport(f, position, rotation);

            QList<BattleEntityLink> linkedEntities = managedEntity.CompoundGetLinkedEntities(f);

            for (int i = 0; i < linkedEntities.Count; i++)
            {
                EntityRef linkedEntity = linkedEntities[i].ERef;
                if (!f.Exists(linkedEntity)) continue;

                Transform2D* linkedTransform = f.Unsafe.GetPointer<Transform2D>(linkedEntity);
                linkedTransform->Teleport(
                    f,
                    CalculateWorldPosition(
                        parentTransform->Position,
                        parentTransform->Rotation,
                        linkedEntities[i].Offset
                    ),
                    parentTransform->Rotation
                );
            }
        }

        #endregion Public Compound Methods
        //! @}

        /// <summary>This classes BattleDebugLogger instance.</summary>
        private static BattleDebugLogger s_debugLogger;

        /// <summary>
        /// Private helper method for getting the BattleEntityManagerDataQSingleton from the %Quantum %Frame.
        /// </summary>
        ///
        /// See [{EntityManagerData}](#page-concepts-entity-management-entity-manager-data) for more info.
        ///
        /// <param name="f">Current simulation frame.</param>
        ///
        /// <returns>Pointer to the BattleEntityManagerData singleton.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static BattleEntityManagerDataQSingleton* GetEntityManagerData(Frame f)
        {
            if (!f.Unsafe.TryGetPointerSingleton(out BattleEntityManagerDataQSingleton* entityManagerData))
            {
                s_debugLogger.Error(f, "EntityManagerData singleton not found!");
            }

            return entityManagerData;
        }

        #region Private Id Methods

        /// <summary>
        /// Private helper method for assigning a new BattleEntityID to an entity that is to be registered.
        /// </summary>
        ///
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.
        ///
        /// <param name="entityList">List of registered entities.</param>
        ///
        /// <returns>The assigned BattleEntityID.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static BattleEntityID AssignID(QList<EntityRef> entityList)
        {
            return new() { Int = entityList.Count + 1 };
        }

        /// <summary>
        /// Private helper method for asserting that a <paramref name="id"/> is a valid non-None <see cref="BattleEntityID"/>
        /// </summary>
        ///
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// <param name="id">Entity ID asserted to be valid.</param>
        /// <param name="context">Context included in the assert error message to indicate where the assertion was called from.</param>
        [Conditional("UNITY_EDITOR")]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void DevAssertValidEntityID(BattleEntityID id, string context)
        {
            s_debugLogger.DevAssertFormat(id.Int != BattleEntityID.NoneValue, "Invalid ID, Can not {0} none EntityID", context);
        }

        /// <summary>
        /// Private helper method for retrieving registered entity's index, in the list of registered entities, based on <paramref name="id"/>.
        /// </summary>
        ///
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.
        ///
        /// <param name="id">Entity ID of the desired list index.</param>
        ///
        /// <returns>The list index associated with the <paramref name="id"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetListIndex(BattleEntityID id)
        {
            return id.Int - 1;
        }

        /// <summary>
        /// Private helper method for retrieving registered entity's index, in the list of registered entities, based on group <paramref name="id"/> with an <paramref name="offset"/>.
        /// </summary>
        ///
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.<br/>
        /// See [{Entity Group}](#page-concepts-entity-management-entity-manager-registered-entities-group) for more info.<br/>
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.
        ///
        /// <param name="id">Entity ID of the desired list index.</param>
        /// <param name="offset"><b>Offset</b> of the desired list index within the group.</param>
        ///
        /// <returns>The list index associated with the group <paramref name="id"/> at an <paramref name="offset"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetListIndex(BattleEntityID id, int offset)
        {
            return id.Int + offset - 1;
        }

        #endregion Private Id Methods

        #region Private Entity Methods

        /// <summary>
        /// Private helper method for making a given <paramref name="entityRef"/> to a managed entity of <b>type</b> registered.
        /// </summary>
        ///
        /// Use @cref{MakeManagedEntity(Frame\, CompoundEntityTemplate\, bool)} to make a managed entity of <b>type</b> compound or registered compound.
        ///
        /// See [{Managed Entities}](#page-concepts-entity-management-managed-entities) for more info.
        ///
        /// Used by<br/>
        /// @cref{Register(Frame\, EntityRef)}<br/>
        /// @cref{Register(Frame\, EntityRef[])}
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="entityRef">The entity to be made registered.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void MakeManagedEntity(Frame f, EntityRef entityRef)
        {
            BattleManagedEntityQComponent managedEntity = new();

            managedEntity.IsRegistered = true;
            managedEntity.RegisteredState = BattleEntityPlayState.InPlay;

            f.Add(entityRef, managedEntity);
        }

        /// <summary>
        /// Private helper method for making a managed entity of <b>type</b> compound or registered compound based on a compound <paramref name="template"/>.
        /// </summary>
        ///
        /// Use @cref{MakeManagedEntity(Frame\, EntityRef)} to make a managed entity of <b>type</b> registered.
        ///
        /// See [{Managed Entities}](#page-concepts-entity-management-managed-entities) for more info.
        ///
        /// Used by<br/>
        /// @cref{MakeCompound(Frame\, CompoundEntityTemplate)}<br/>
        /// @cref{RegisterCompound(Frame\, CompoundEntityTemplate)}<br/>
        /// @cref{RegisterCompound(Frame\, CompoundEntityTemplate[])}
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="template">Compound entity template used to make the compound.</param>
        /// <param name="registered">Whether the compound is registered.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void MakeManagedEntity(Frame f, CompoundEntityTemplate template, bool registered)
        {
            BattleManagedEntityQComponent managedEntity = new();

            if (registered)
            {
                managedEntity.IsRegistered = true;
                managedEntity.RegisteredState = BattleEntityPlayState.InPlay;
            }

            managedEntity.IsCompound = true;
            managedEntity.CompoundLinkedEntities = f.AllocateList<BattleEntityLink>(template.LinkedEntities.Count);
            QList<BattleEntityLink> entityList = f.ResolveList(managedEntity.CompoundLinkedEntities);

            foreach (BattleEntityLink entityRef in template.LinkedEntities)
            {
                entityList.Add(entityRef);
            }

            f.Add(template.ParentEntityRef, managedEntity);
        }

        /// <summary>
        /// Private method that handles entity return logic. Used by the public
        /// <see cref="BattleEntityManager.Return(Frame, BattleEntityID)">Return(Frame, BattleEntityID)</see>
        /// and <see cref="BattleEntityManager.Return(Frame, BattleEntityID, int)">Return(Frame, BattleEntityID, int)</see> methods.
        /// </summary>
        ///
        /// See [{Registered Entities}](#page-concepts-entity-management-entity-manager-registered-entities) for more info.<br/>
        /// See [{Entity ID}](#page-concepts-entity-management-entity-manager-registered-entities-id) for more info.
        ///
        /// Also used by the **Register** methods.<br/>
        /// @cref{Register(Frame\, EntityRef)}<br/>
        /// @cref{Register(Frame\, EntityRef[])}<br/>
        /// @cref{RegisterCompound(Frame\, CompoundEntityTemplate)}<br/>
        /// @cref{RegisterCompound(Frame\, CompoundEntityTemplate[])}
        ///
        /// <param name="f">Current simulation frame.</param>
        /// <param name="entityManagerData">Pointer to BattleEntityManagerData singleton.</param>
        /// <param name="entityRef">The entity to be returned.</param>
        /// <param name="listIndex">Internal list index associated with the entity being returned.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Return(Frame f, BattleEntityManagerDataQSingleton* entityManagerData, EntityRef entityRef, int listIndex)
        {
            BattleGridPosition entityGridPosition = entityManagerData->EntityOffscreenPositionOffset;
            entityGridPosition.Row -= listIndex * entityManagerData->EntitySpacing;

            FPVector2 entityGridToWorldPosition = BattleGridManager.GridPositionToWorldPosition(entityGridPosition);

            BattleManagedEntityHandle managedEntity = BattleManagedEntityHandle.Create(f, entityRef);

            if (managedEntity.IsCompound)
            {
                TeleportCompound(f, managedEntity, entityGridToWorldPosition, 0);
            }
            else
            {
                f.Unsafe.GetPointer<Transform2D>(entityRef)->Teleport(f, entityGridToWorldPosition);
            }

            f.Unsafe.GetPointer<BattleManagedEntityQComponent>(managedEntity)->RegisteredState = BattleEntityPlayState.OutOfPlay;
            f.Events.BattlePlayStateUpdate(entityRef, managedEntity.RegisteredState);
        }

        #endregion Private Entity Methods

        #region Private Util Methods

        /// <summary>
        /// Transforms relative <paramref name="offset"/> to world position based on <paramref name="parentPosition"/> and <paramref name="parentRotation"/>.
        /// </summary>
        ///
        /// <param name="parentPosition">Position of the parent.</param>
        /// <param name="parentRotation">Rotation of the parent.</param>
        /// <param name="offset">Relative offset.</param>
        ///
        /// <returns>The calculated world position.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static FPVector2 CalculateWorldPosition(FPVector2 parentPosition, FP parentRotation, FPVector2 offset)
        {
            return FPVector2.Rotate(offset, parentRotation) + parentPosition;
        }

        #endregion Private Util Methods
    }
}
