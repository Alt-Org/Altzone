# Battle Handle {#page-concepts-battle-handle}

The **%Battle Handle Pattern** is a way to handle a **Collection of Data**. At this moment, it is mainly used to handle **Entity** types through [{Entity Type Handles}](#page-concepts-battle-handle-entity-type-handle).  
Regardless of their type, **Handles** are not part of **%Quantum's** structure. **Handles** can be **Created** as needed,
but <span style = color:var(--warning-color-text);>**should not be stored across frames as it would break %Quantum's structure**</span>.

As stated before, **Handles** are **Collections of Data** that make sense to group together for ease of use, usually consisting of **References** to the **actual Data**.  
In code, a **Handle** is simply a **struct** that contains **Data/References** and can implement properties and methods for accessing and managing that **Data**.  
One type of method that should be implemented is one or more **static Create methods** for **Creating Handle instances**.  
Obviously, the **Create** methods take in arguments used for **Creating** the **instance**,
which in many cases are **Identifiers** that are used to **fetch Data** for the **Collection** during the **Creation process**.

C#
```cs
struct Battle(name)Handle
{
  public static Battle(name)Handle Create(/*arguments and/or identifiers*/)

  // Fields/Properties for the Data/References
  ...

  // Implementation for the properties and methods
  ...
}
```

<br/>

## Entity Type Handle {#page-concepts-battle-handle-entity-type-handle}

An **Entity Type Handle** is a [{Battle Handle}](#page-concepts-battle-handle), a collection of data for a specific **Type of Entity**
that is composed of an **%Quantum EntityRef** and pointers to **%Quantum Components** that the **Entity** uses.

Each **Entity Type Handle** usually has a [{Create method}](#page-concepts-battle-handle)
that takes an **EntityRef** as an [{Identifier}](#page-concepts-battle-handle) used to fetch the **Components**.

An **Entity Type Handle** can have a [{Handle Link Component}](#page-concepts-battle-handle-entity-type-handle-link-component),
allowing the use of any [{Linked/Associated}](#page-concepts-battle-handle-entity-type-handle-link-component) **Entities** as an argument for a [{Create method}](#page-concepts-battle-handle).  
The [{Handle Link Component}](#page-concepts-battle-handle-entity-type-handle-link-component) contains [{Identifiers}](#page-concepts-battle-handle)
that are used during the **Creation Process**.  
Each **Entity Type Handle** that has a [{Handle Link Component}](#page-concepts-battle-handle-entity-type-handle-link-component) should implement a **static CreateLink** method
for creating and adding it's respective [{Handle Link Component}](#page-concepts-battle-handle-entity-type-handle-link-component) to a given **Entity** that should be
[{Linked/Associated}](#page-concepts-battle-handle-entity-type-handle-link-component).

**Entity Type Handles** can also be extended to contain other data/references and
implement other properties and methods overlapping with the more general [{Battle Handle}](#page-concepts-battle-handle).

C#
```cs
struct Battle(Entity Type)Handle
{
  public static Battle(Entity Type)Handle Create(EntityRef entityRef)

  // Implemented if the Entity Type Handle has a {Handle Link Component}
  public static void CreateLink(Frame f, EntityRef entityRef, EntityRef linkEntityRef)

  // Fields/Properties for EntityRef, Component pointers and other Data/References
  ...

  // Implementation for other properties and methods
  ...
}

```

### Handle Link Component {#page-concepts-battle-handle-entity-type-handle-link-component}

Each **Entity Type** that has a [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle) can also have a **Link Component** associated with it.  
The **Link Component** can be attached to any **Entity** associated with it's respective **Entity Type**.  
**Link Components** contain [{Identifiers}](#page-concepts-battle-handle)
that are used during the respective [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle) **Creation Process**.  
The [{Identifiers}](#page-concepts-battle-handle) usually include an **EntityRef**, but there can be other [{Identifiers}](#page-concepts-battle-handle)
that are used to fetch other [{Data}](#page-concepts-battle-handle) that is associated with the **Entity Type**.  

In practice, this forms a **link/association** between some **Entity** and a specific **Entity Type**, and any other associated [{Data}](#page-concepts-battle-handle),  
which allows for the **Creation** of an [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle) for an **Entity Type** from any **Entity** that is associated with it.

<br/>

## ManagedEntityHandle (struct) {#page-concepts-battle-handle-managed-entity-handle}

The @cref{Battle.QSimulation.Game,BattleManagedEntityHandle} struct is a type of [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle)
used to handle [{Managed Entities}](#page-concepts-entity-management-managed-entities).  
The @cref{Battle.QSimulation.Game,BattleManagedEntityHandle} struct also contains the @cref{Battle.QSimulation.Game.BattleManagedEntityHandle,IComposite} interface
that is implemented by [{Managed Composite Type Handles}](#page-concepts-battle-handle-managed-composite-type-handle).

The @cref{Battle.QSimulation.Game,BattleManagedEntityHandle} struct and the @cref{Battle.QSimulation.Game,BattleManagedEntityHandle.IComposite} interface
are defined in @ref BattleEntityTypeHandle.cs.

<br/>

## Managed Composite Entity Type Handle {#page-concepts-battle-handle-managed-composite-type-handle}

A **Managed Composite Entity Type Handles** is an [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle)
for a more specific **Type of** [{Managed Entity}](#page-concepts-entity-management-managed-entities).  
A **Managed Composite Entity Type Handles** contains a [{Managed Entity Handle}](#page-concepts-battle-handle-managed-entity-handle)
instead of directly containing a **%Quantum EntityRef**, forming the **Composite**, and implements the @cref{Battle.QSimulation.Game,BattleManagedEntityHandle.IComposite} interface.

If a [{Managed Entity}](#page-concepts-entity-management-managed-entities) is [{Registered}](#page-concepts-entity-management-entity-manager-registered-entities),
it's corresponding **Managed Composite Entity Type Handle** should protect the **Transform Component**,
giving an error when there is a **possible attempt to modify the transform** when the [{Managed Entity}](#page-concepts-entity-management-managed-entities)
is [{OutOfPlay}](#page-concepts-entity-management-entity-manager-registered-entities-playstate).

**Managed Composite Entity Type Handles** can also be extended to contain other data/references and
implement other properties and methods overlapping with the more general [{Battle Handle}](#page-concepts-battle-handle).

C#
```cs
struct Battle(Entity Type)Handle : BattleManagedEntityHandle.IComposite
{
  public static Battle(Entity Type)Handle Create(EntityRef entityRef)

  // Should be implemented if the Entity Type Handle has a {Handle Link Component}
  public static void CreateLink(Frame f, EntityRef entityRef, EntityRef linkEntityRef)

  // Fields/Properties for ManagedEntityHandle, Component pointers and other Data/References
  ...

  //{ Transform Component access should be implemented with protection if the {Managed Entity} is {Registered}

  // pointer for mutable access with protection
  public Transform2D* TransformPtr
  {
    get
    {
        // assert that the {Managed Entity} is InPlay
        return _transformInternalPtr;
    }
  }

  // access to a copy, ensuring immutability
  public Transform2D TransformCopy => *_transformInternalPtr;

  // private internal storage for the transform pointer
  private Transform2D* _transformInternalPtr { get; set; }

  //} Transform Component access should be implemented with protection if the {Managed Entity} is {Registered}

  void BattleManagedEntityHandle.IComposite.FromManagedEntity(Frame f, BattleManagedEntityHandle managedEntity)

  // Implementation for other properties and methods
  ...
}

```

<br/>

---

<br/>

## Handle List {#page-concepts-battle-handle-list}

 - @cref{Battle.QSimulation.Game,BattleManagedEntityHandle}:
   [{Entity Type Handle}](#page-concepts-battle-handle-entity-type-handle),
   ([Special Case](#page-concepts-battle-handle-managed-entity-handle))  
   Handles [{Managed entities}](#page-concepts-entity-management-managed-entities).
 - @cref{Battle.QSimulation.Game,BattlePlayerHandle}:
   [{Managed Composite Type Handle}](#page-concepts-battle-handle-managed-composite-type-handle),
   ([Special Case](#page-concepts-player-simulation-management-playerhandle))  
   Handles players.
 - @cref{Battle.QSimulation.Game,BattlePlayerShieldHandle}:
   [{Managed Composite Type Handle}](#page-concepts-battle-handle-managed-composite-type-handle)  
   Handles player shields.
 - @cref{Battle.QSimulation.Game,BattleProjectileHandle}:
   [{Managed Composite Type Handle}](#page-concepts-battle-handle-managed-composite-type-handle)  
   Handles the projectile.
