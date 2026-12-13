

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Altzone.Scripts.Model.Poco.Game;
using Altzone.Scripts.Model.Poco.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D.Animation;

namespace MenuUI.Scripts.SoulHome
{
    public enum AvatarStatus
    {
        Idle,
        Wander,
        ClimbLadder,
        Interact
    }

    public class SoulHomeAvatarController : MonoBehaviour, ISoulHomeObjectClick
    {
        [Tooltip("Time between decisions is random between these, so the decisions of all characters are spread out.")]
        [SerializeField] private float _minDecisionTime = 5f;
        [SerializeField] private float _maxDecisionTime = 10f;
        [Header("Decision Weights")]
        [SerializeField] private float _stayWeight = 30f;
        [SerializeField] private float _walkWeight = 50f;
        [SerializeField] private float _changeRoomWeight = 20f;
        [Space]
        [SerializeField] private float _speed = 5;
        [SerializeField]
        private SortingGroup _sortingGroup;
        [SerializeField]
        private Animator _animator;
        [SerializeField]
        private AnimationClip _idleAnimation;
        [SerializeField]
        private AnimationClip _walkAnimation;
        [SerializeField]
        private AnimationClip _climbAnimation;
        [SerializeField]
        private List<AvatarAnimation> _interactAnimation;

#pragma warning disable CS0414 // Only read in the editor.
        [Tooltip("Draws the character's state in the Scene view.")]
        [SerializeField] private bool _drawDebug = true;
#pragma warning restore CS0414

        private List<AvatarAnimation> _validatedInteractAnimation;

        private CharacterClassType _class = CharacterClassType.None;

        private static readonly Vector2Int LadderGridPosition = new(2, 1);

        private RoomData _roomData;
        private List<Vector2> _travelPoints = new();

        private string _playerId;
        private ClanPlayerFetcher _playerFetcher;

        private AvatarRig _rig;
        private SpriteResolver _lHandResolver;
        private SpriteResolver _rHandResolver;
        private string _lHandLabel;
        private string _rHandLabel;

        private bool _sleeping = false;
        // Set in Start. Waking up before it would start the idle before the character is set up, see Sleeping.
        private bool _started = false;

        private RoomData _moveRoom; // The room the character is changing to, null when it stays in its room or has already climbed.
        private Vector2Int _moveTarget; // Where the whole move ends, in _moveRoom if that is set.
        // A sleeping character stays where the stage started and finishes the stage at the end time.
        private float _stageStartTime;
        private float _stageEndTime;
        private float _disabledTime;

        private GridNode[,] _grid => _roomData.Grid;
        // Where the character is, or where the current walk ends.
        private Vector2Int _currentGridPosition;
        private int _gridWidth => _roomData.Grid.GetLength(0);
        private int _gridHeight => _roomData.Grid.GetLength(1);
        private List<Vector2> _rawPath;
        private bool hasInitialized = false;

        private List<Vector2> _smoothPath = new();

        public AvatarStatus Status { get; private set; } = AvatarStatus.Idle;
        public float NextDecisionTime { get; private set; }
        private bool IsMoving => Status is AvatarStatus.Wander or AvatarStatus.ClimbLadder;

        /// <summary>
        /// The rig with the animator and sprites is turned off, but this object stays active and the character keeps idling
        /// and moving the same way as when it's awake. Its moves are only timed, the path is calculated if it wakes up during one.
        /// </summary>
        public bool Sleeping
        {
            get => _sleeping;
            private set
            {
                if (_sleeping == value) return;
                _sleeping = value;
                if (value)
                {
                    StopAllCoroutines();
                    if (Status is AvatarStatus.Interact) StartIdle();
                    else if (IsMoving) StartStageTimer(); // The rest of the stage, from where the character is now.
                    _animator.gameObject.SetActive(false);
                }
                else
                {
                    _animator.gameObject.SetActive(true);
                    // A character spawned this frame hasn't run Start yet, Start begins its idle itself.
                    // While the Soulhome window is closed, OnEnable wakes it up instead.
                    if (_started && isActiveAndEnabled) WakeUp();
                }
            }
        }

        /// <summary>
        /// Sleeps or wakes up with the room, see <see cref="RoomData.Sleeping"/>.
        /// On a ladder the character is awake if either of the rooms is, so it's seen climbing in and out of the awake rooms.
        /// </summary>
        public void UpdateSleeping()
        {
            bool climbing = Status is AvatarStatus.ClimbLadder;
            Sleeping = _roomData.Sleeping && (!climbing || _moveRoom.Sleeping);
        }

        void Start()
        {
            _started = true;
            //_animator.keepAnimatorStateOnDisable = true;
            _animator.writeDefaultValuesOnDisable = true;

            if (!hasInitialized) return;

            // Found in InitializeAvatar.
            if (_rig == null)
            {
                UnityEngine.Debug.LogError("Failed to get AvatarRig");
                return;
            }

            _lHandResolver = _rig.Resolvers[AvatarPart.L_Hand];
            _rHandResolver = _rig.Resolvers[AvatarPart.R_Hand];
            _lHandLabel = _lHandResolver.GetLabel();
            _rHandLabel = _rHandResolver.GetLabel();
            _validatedInteractAnimation = ValidateAnimations(_interactAnimation);
            PlayIdle();
        }
        private void Update()
        {
            if (!hasInitialized) return;

            // The room being climbed to doesn't tell this character when it goes to sleep or wakes up.
            if (Status is AvatarStatus.ClimbLadder) UpdateSleeping();

            if (IsMoving)
            {
                // MoveRoutine does this for the characters that are awake.
                if (_sleeping && Time.time >= _stageEndTime) FinishStage();
            }
            else if (Status is AvatarStatus.Idle && Time.time >= NextDecisionTime) Decide();
        }

        // Also called when the Soulhome window is opened again.
        private void OnEnable()
        {
            if (!hasInitialized) return;

            // Nothing happened while the window was closed, so the characters continue from where they were.
            float closedTime = Time.time - _disabledTime;
            NextDecisionTime += closedTime;
            _stageStartTime += closedTime;
            _stageEndTime += closedTime;

            if (!_sleeping) StartCoroutine(WakeUpNextFrame());
        }

        // The animator is in a child object, which may not be enabled yet in OnEnable and wouldn't play anything.
        private IEnumerator WakeUpNextFrame()
        {
            yield return null;
            WakeUp();
        }

        // Continues from where it was left, e.g. in the middle of a walk or climbing a ladder.
        private void WakeUp()
        {
            if (_grid == null)
            {
                _roomData.UpdateGrid();
            }

            if (IsMoving)
            {
                StartCoroutine(MoveRoutine());
                return;
            }

            UpdateSortingOrder(_currentGridPosition.y);
            PlayIdle();
        }

        /// <summary>Called by <see cref="SoulHomeLoad"/> right after the character is created.</summary>
        /// <param name="data">The player whose character this is.</param>
        /// <param name="playerFetcher">Sends the local player's avatar again when it's edited, so this character can update its look.</param>
        public void InitializeAvatar(PlayerData data, ClanPlayerFetcher playerFetcher)
        {
            _class = (CharacterClassType)BaseCharacter.GetClass(data.SelectedCharacterId);
            _playerId = data.Id;

            _rig = GetComponentInChildren<AvatarRig>(true);
            if (_rig != null) _rig.ApplyAvatarToRig(data);

            _playerFetcher = playerFetcher;
            if (_playerFetcher != null) _playerFetcher.OnLocalAvatarUpdated += OnLocalAvatarUpdated;

            // Done here instead of Start, so the room is set before the first decision.
            if (!transform.parent.CompareTag("Room")) return;
            SetRoom(transform.parent.GetComponent<RoomData>());
            SetAvatar(_roomData);
            UpdateSleeping();
            hasInitialized = true;
            // The first decisions are spread over the whole interval so the characters don't all decide at once.
            NextDecisionTime = Time.time + Random.Range(0f, _maxDecisionTime);
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _disabledTime = Time.time;
            if (Status is AvatarStatus.Interact) SetIdle();
            // An awake character has already moved to where it is, so the stage continues from there.
            if (!_sleeping) _stageStartTime = Time.time;
        }

        private void OnDestroy()
        {
            if (_playerFetcher != null) _playerFetcher.OnLocalAvatarUpdated -= OnLocalAvatarUpdated;
        }

        // Sent for every character, only the local player's characters change.
        private void OnLocalAvatarUpdated(PlayerData data)
        {
            if (data == null || data.Id != _playerId || _rig == null) return;

            _rig.ApplyAvatarToRig(data);
            // Otherwise the hands go back to the old ones after walking or climbing, see UseDefaultHands.
            if (_lHandResolver != null) _lHandLabel = _lHandResolver.GetLabel();
            if (_rHandResolver != null) _rHandLabel = _rHandResolver.GetLabel();
        }

        // Called from Update when NextDecisionTime has passed.
        public void Decide()
        {
            NextDecisionTime = Time.time + Random.Range(_minDecisionTime, _maxDecisionTime);
            if (!hasInitialized || Status != AvatarStatus.Idle) return;

            float roll = Random.Range(0f, _stayWeight + _walkWeight + _changeRoomWeight);
            if (roll < _stayWeight) return;

            RoomData targetRoom = roll < _stayWeight + _walkWeight ? _roomData : GetRoomToMoveTo();
            if (targetRoom == null) targetRoom = _roomData; //No room above or below, walk in this room instead.

            List<Vector2Int> slots = targetRoom.WalkableSlots;
            if (slots.Count == 0 && targetRoom == _roomData) return;
            Vector2Int target = slots.Count > 0 ? slots[Random.Range(0, slots.Count)] : LadderGridPosition;

            StartMove(targetRoom, target);
        }

        private void StartMove(RoomData targetRoom, Vector2Int target)
        {
            bool changeRoom = targetRoom != _roomData;
            _moveRoom = changeRoom ? targetRoom : null;
            _moveTarget = target;

            // A room change walks to the ladder first and continues to the target after climbing.
            StartStage(AvatarStatus.Wander, changeRoom ? LadderGridPosition : target);
            if (!_sleeping) StartCoroutine(MoveRoutine());
        }

        private void StartStage(AvatarStatus status, Vector2Int gridTarget)
        {
            Status = status;
            _currentGridPosition = gridTarget;
            StartStageTimer();
        }

        // Times the stage as a straight line at the normal speed, which is close enough when nobody sees it.
        // Going around furniture only makes the real path longer, so a character that wakes up always has some of it left.
        private void StartStageTimer()
        {
            _stageStartTime = Time.time;
            _stageEndTime = _stageStartTime + Vector2.Distance(transform.position, StageDestination) / _speed;
        }

        private Vector2 StageDestination => Status is AvatarStatus.ClimbLadder
            ? GridToWorld(_moveRoom, LadderGridPosition)
            : GridToWorld(_roomData, _currentGridPosition);

        // How far the character has gone since the stage started. Only more than zero when it wakes up in the middle of the stage.
        private float StageProgress => (Time.time - _stageStartTime) * _speed;

        // Moves the character to the end of the stage and starts the next one, or the idle if the whole move is done.
        // Called by MoveRoutine, or by Update when sleeping.
        private void FinishStage()
        {
            transform.position = StageDestination;

            if (Status is AvatarStatus.ClimbLadder)
            {
                SetRoom(_moveRoom);
                _moveRoom = null;
                StartStage(AvatarStatus.Wander, _moveTarget);
                UpdateSortingOrder(LadderGridPosition.y);
            }
            else
            {
                UpdateSortingOrder(_currentGridPosition.y);
                if (_moveRoom != null) StartStage(AvatarStatus.ClimbLadder, LadderGridPosition);
                else StartIdle();
            }

            // The character may have moved between a sleeping and an awake room.
            UpdateSleeping();
        }

        private void SetRoom(RoomData room)
        {
            if (transform.parent != room.transform) transform.SetParent(room.transform, true);
            _roomData = room;
        }

        // Finds a path inside the current room and sets it as the travel points. Returns false if there is no path.
        private bool SetPath(Vector2Int target)
        {
            //Stopwatch stopwatch = Stopwatch.StartNew();
            List<GridNode> nodePath = FindPath(WorldToGrid(transform.position), target);
            if (nodePath == null) return false;

            _rawPath = GetTravelPoints(nodePath);
            _smoothPath = SmoothPath(_rawPath);
            _travelPoints = _smoothPath;
            //_travelPoints = GetTravelPoints(nodePath);
            //stopwatch.Stop();
            //UnityEngine.Debug.Log($"calculating path took {stopwatch.Elapsed.TotalMilliseconds} milliseconds");
            return true;
        }

        // Goes through the rest of the move, starting from the current stage.
        private IEnumerator MoveRoutine()
        {
            while (IsMoving)
            {
                if (Status is AvatarStatus.ClimbLadder)
                {
                    yield return ClimbLadder();
                }
                else if (SetPath(_currentGridPosition))
                {
                    SkipPath(StageProgress);
                    yield return FollowPath();
                }
                else // No path, so the move ends here.
                {
                    _moveRoom = null;
                    _currentGridPosition = WorldToGrid(transform.position);
                    StartIdle();
                    yield break;
                }

                FinishStage();
                // Went into a room that's sleeping. Update continues the move from here.
                if (_sleeping) yield break;
            }
        }

        // Moves the character along the travel points without walking, to where it would be after this distance.
        private void SkipPath(float distance)
        {
            while (distance > 0 && _travelPoints.Count > 0)
            {
                float pointDistance = Vector2.Distance(transform.position, _travelPoints[0]);
                transform.position = Vector2.MoveTowards(transform.position, _travelPoints[0], distance);
                if (distance < pointDistance) return;

                distance -= pointDistance;
                _travelPoints.RemoveAt(0);
            }
        }

        private IEnumerator FollowPath()
        {
            while (_travelPoints.Count > 0)
            {
                Vector2 targetPos = _travelPoints[0];

                if (targetPos.x < transform.position.x)
                {
                    transform.rotation = Quaternion.Euler(0, 180, 0);
                }
                else
                {
                    transform.rotation = Quaternion.Euler(Vector3.zero);
                }

                if (!_animator.GetCurrentAnimatorStateInfo(0).IsName(_walkAnimation.name))
                {
                    _animator.Play(_walkAnimation.name);
                    UseDefaultHands(true);
                }

                while (Vector2.Distance(transform.position, targetPos) > 0.05f)
                {
                    transform.position = Vector2.MoveTowards(
                        transform.position,
                        targetPos,
                        _speed * Time.deltaTime);

                    // offset is needed because when walking close to gridnode edge the closest grid node changes every step
                    float offset = _grid[0, 0].FurnitureSlot.height * 0.4f;
                    // Only the row is needed here, so it is looked up by height instead of with WorldToGrid.
                    UpdateSortingOrder(_roomData.GetFloorRowAt(new(transform.position.x, transform.position.y - offset)));

                    yield return null;
                }

                transform.position = targetPos;
                _travelPoints.RemoveAt(0);
            }
            UseDefaultHands(false);
        }

        private IEnumerator ClimbLadder()
        {
            Vector2 targetWorldPosition = StageDestination;

            bool movingDown = targetWorldPosition.y < transform.position.y;

            if (movingDown) _sortingGroup.sortingOrder = -1;

            transform.position = Vector2.MoveTowards(transform.position, targetWorldPosition, StageProgress);

            _animator.Play(_climbAnimation.name);
            UseDefaultHands(true);
            yield return null;

            while (Vector2.Distance(transform.position, targetWorldPosition) > 0.05f)
            {
                transform.position = Vector2.MoveTowards(transform.position, targetWorldPosition, _speed * Time.deltaTime);

                yield return null;
            }

            UseDefaultHands(false);
        }

        // Returns a random room directly above or below, or null if there are none.
        private RoomData GetRoomToMoveTo()
        {
            Transform roomPosition = _roomData.transform.parent;
            Transform roomPositions = roomPosition.parent;
            int index = roomPosition.GetSiblingIndex();

            RoomData upperRoom = GetRoomAt(roomPositions, index - 1);
            RoomData lowerRoom = GetRoomAt(roomPositions, index + 1);

            if (upperRoom != null && lowerRoom != null) return Random.value > 0.5f ? upperRoom : lowerRoom;
            return upperRoom != null ? upperRoom : lowerRoom;
        }

        // Room positions above the clan's room count are left empty, and so are the rooms that haven't been created yet (see SoulHomeLoad.UpdateRoomLoading).
        private RoomData GetRoomAt(Transform roomPositions, int index)
        {
            if (index < 0 || index >= roomPositions.childCount) return null;
            Transform roomPosition = roomPositions.GetChild(index);
            return roomPosition.childCount > 0 ? roomPosition.GetChild(0).GetComponent<RoomData>() : null;
        }

        private void StartIdle()
        {
            SetIdle();
            PlayIdle();
        }

        // The time to the next decision starts here, so a long walk doesn't use it up.
        private void SetIdle()
        {
            Status = AvatarStatus.Idle;
            NextDecisionTime = Time.time + Random.Range(_minDecisionTime, _maxDecisionTime);
        }

        private void PlayIdle()
        {
            if (_sleeping) return; // The rig is off, WakeUp plays the idle.
            _animator.Play(_idleAnimation.name);
            UseDefaultHands(false);
        }

        private void UpdateSortingOrder(int gridRow)
        {
            _sortingGroup.sortingOrder = 6 + (gridRow * 100);
        }

        #region pathfinding

        private Vector2 GridToWorld(Vector2Int gridPosition) => GridToWorld(_roomData, gridPosition);

        private static Vector2 GridToWorld(RoomData room, Vector2Int gridPosition)
        {
            Vector3 slotPosition = room.GetFloorSlot(gridPosition.y, gridPosition.x).transform.position;

            return new Vector2(slotPosition.x, slotPosition.y);
        }

        //finds the closest grid position from the actual avatar position
        private Vector2Int WorldToGrid(Vector2 worldPos)
        {
            Vector2Int closest = Vector2Int.zero;
            float minDistance = float.MaxValue;

            for (int y = 0; y < _roomData.SlotRows; y++)
            {
                for (int x = 0;  x < _roomData.SlotColumns; x++)
                {
                    Vector2 slotPos = GridToWorld(new Vector2Int(x, y));
                    float distance = Vector2.Distance(worldPos, slotPos);
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        closest = new Vector2Int(x, y);
                    }
                }
            }
            return closest;
        }

        private List<Vector2> GetTravelPoints(List<GridNode> path)
        {
            List<Vector2> worldPath = new();

            foreach (GridNode node in path)
            {
                Vector2 worldPosition = GridToWorld(node.GridPosition);
                worldPath.Add(worldPosition);
            }
            return worldPath;
        }

        private List<GridNode> GetNeighbors(GridNode currentNode)
        {
            List<GridNode> neighbors = new();

            Vector2Int[] directions =
            {
                new Vector2Int(0, 1),  // Up
                new Vector2Int(0, -1), // Down
                new Vector2Int(1, 0),  // Right
                new Vector2Int(-1, 0), // Left

                new Vector2Int(1, 1),  // Top Right
                new Vector2Int(-1, 1), // Top Left
                new Vector2Int(1, -1), // Bottom Right
                new Vector2Int(-1, -1),// Bottom Left
            };

            foreach (Vector2Int direction in directions)
            {
                int checkX = currentNode.GridPosition.x + direction.x;
                int checkY = currentNode.GridPosition.y + direction.y;

                // check if neighbor is inside grid
                if (checkX >= 0 && checkX < _roomData.SlotColumns &&
                    checkY >= 0 && checkY < _roomData.SlotRows)
                {
                    neighbors.Add(_grid[checkX, checkY]);
                }
            }

            return neighbors;
        }

        private float GetDistance(GridNode a, GridNode b)
        {
            int distanceX = Mathf.Abs(a.GridPosition.x - b.GridPosition.x);
            int distanceY = Mathf.Abs(a.GridPosition.y - b.GridPosition.y);

            // Diagonal nodes are 1.41 times farther, otherwise diagonal movement is preferred
            //if (distanceX > distanceY)
            //    return 1.41f * distanceY + 1.0f * (distanceX - distanceY);
            //return 1.41f * distanceX + 1.0f * (distanceY - distanceX);

            return Mathf.Max(distanceX, distanceY);
        }

        private GridNode GetLowestFCostNode(List<GridNode> nodes)
        {
            GridNode best = nodes[0];

            foreach (GridNode node in nodes)
            {
                if (node.FCost < best.FCost ||
                    node.FCost == best.FCost && node.HCost < best.HCost)
                {
                    best = node;
                }
            }
            return best;
        }

        private List<GridNode> RetracePath(GridNode startNode, GridNode endNode)
        {
            List<GridNode> path = new();
            GridNode currentNode = endNode;

            while (currentNode != startNode)
            {
                path.Add(currentNode);
                currentNode = currentNode.Parent;
            }

            path.Reverse();

            return path;
        }

        public List<GridNode> FindPath(Vector2Int startPos, Vector2Int targetPos)
        {
            foreach (GridNode node in _grid)
            {
                node.Reset();
            }

            GridNode startNode = _grid[startPos.x, startPos.y];
            startNode.GCost = 0;
            startNode.HCost = GetDistance(startNode, _grid[targetPos.x, targetPos.y]);

            List<GridNode> openList = new List<GridNode>() { startNode };
            HashSet<GridNode> closedList = new();

            while (openList.Count > 0)
            {
                GridNode currentNode = GetLowestFCostNode(openList);

                openList.Remove(currentNode);
                closedList.Add(currentNode);

                if (currentNode.GridPosition == targetPos)
                {
                    return RetracePath(_grid[startPos.x, startPos.y], _grid[targetPos.x, targetPos.y]);
                }

                foreach(GridNode neighbor in GetNeighbors(currentNode))
                {
                    if (closedList.Contains(neighbor)) continue;

                    float newCostToNeightbor = currentNode.GCost + GetDistance(currentNode, neighbor) + neighbor.penalty;

                    if (newCostToNeightbor < neighbor.GCost)
                    {
                        neighbor.GCost = newCostToNeightbor;
                        neighbor.HCost = GetDistance(neighbor, _grid[targetPos.x, targetPos.y]);
                        neighbor.Parent = currentNode;

                        if (!openList.Contains(neighbor)) openList.Add(neighbor);
                    }
                }
            }
            // no available path
            return null;
        }

        // if there is a clear los between points, removes points in between, so the avatar won't zig-zag

        private List<Vector2> SmoothPath(List<Vector2> fullPath)
        {
            if (fullPath.Count < 1) return fullPath;

            List<Vector2> smoothedPath = new();
            Vector2 currentPoint = transform.position; // point where los is checked from
            smoothedPath.Add(currentPoint);

            for (int i = 0; i < fullPath.Count - 1; i++)
            {


                // If furniture blocks direct path to future point
                if (IsSmoothPathTooExpensive(currentPoint, fullPath[i + 1]))
                {
                    Vector2 blockedPoint = fullPath[i + 1];
                    // Check backwards from the blocked point
                    for (int j = i; j >= 0; j--)
                    {
                        if (IsSmoothPathTooExpensive(blockedPoint, fullPath[j]))
                        {
                            currentPoint = fullPath[j + 1];
                            break;
                        }
                        currentPoint = fullPath[j];
                    }

                    Vector2Int gridPos = WorldToGrid(currentPoint);
                    GridNode node = _grid[gridPos.x, gridPos.y];

                    if (node.IsBackSlot)
                    {
                        currentPoint.y += node.FurnitureSlot.height * 0.5f;
                    }
                    smoothedPath.Add(currentPoint);

                }
            }

            smoothedPath.Add(fullPath[fullPath.Count - 1]); //destination point
            return smoothedPath;
        }

        private bool IsSmoothPathTooExpensive(Vector2 start, Vector2 end)
        {
            Vector2Int gridStart = WorldToGrid(start);
            Vector2Int gridEnd = WorldToGrid(end);

            // check if every cell in a line between start and en is walkable
            foreach (Vector2Int cell in GetCellsOnLine(gridStart, gridEnd))
            {
                if (_grid[cell.x, cell.y].IsFurniture) return true;

                if (_grid[cell.x, cell.y].penalty > 0) return true;
            }

            return false;
        }

        private IEnumerable<Vector2Int> GetCellsOnLine(Vector2Int start, Vector2Int end)
        {
            // Bresenham's line algorithm
            int x = start.x;
            int y = start.y;
            int dx = Mathf.Abs(end.x - start.x); // total horizontal distance
            int dy = Mathf.Abs(end.y - start.y); // total vertical disttance
            int sx = start.x < end.x ? 1 : -1;   // 1 if moving right, otherwise -1
            int sy = start.y < end.y ? 1 : -1;   // 1 if moving up, otherwise -1
            int err = dx - dy;

            while (true)
            {
                yield return new Vector2Int(x, y);
                if (x == end.x && y == end.y) break;
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x += sx; } //horizontal step
                if (e2 < dx) { err += dx; y += sy; } //vertical step
            }
        }

        #endregion

        public void SetAvatar(RoomData data)
        {
            int column;
            int row;
            while (true)
            {
                column = Random.Range(0, data.SlotColumns - 1);
                row = Random.Range(0, data.SlotRows - 1);

                if (data.GetFloorSlot(row, column).Furniture != null) continue;

                if (column + 1 < data.SlotColumns)
                {
                    if (data.GetFloorSlot(row, column + 1).Furniture == null) break;
                }
                if (column - 1 >= 0)
                {
                    if (data.GetFloorSlot(row, column - 1).Furniture == null)
                    {
                        column--;
                        break;
                    }
                }
            }
            FurnitureSlot slot = data.GetFloorSlot(row, column);
            _sortingGroup.sortingOrder = 6 + (slot.row) * 100;

            Vector2 position = slot.transform.position;

            float width = slot.width * 2;
            position.x += (width / 2) - slot.width / 2;
            position.y += -1 * (slot.height / 2);

            transform.position = position;
            _currentGridPosition = new Vector2Int(column, row);
            _travelPoints.Clear();
        }


        private IEnumerator InteractAnimation()
        {
            if (_validatedInteractAnimation.Count == 0)
            {
                Status = AvatarStatus.Idle;
                yield break;
            }

            int index = Random.Range(0, _validatedInteractAnimation.Count);
            AnimationClip selectedClip = _validatedInteractAnimation[index].Clip;

            _animator.Play(selectedClip.name);
            UseDefaultHands(true);
            yield return null;

            float duration = selectedClip.length;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            StartIdle();
        }
        private List<AvatarAnimation> ValidateAnimations(List<AvatarAnimation> animationToValidate)
        {
            List<AvatarAnimation> validatedAnimation = new();
            if (_class is CharacterClassType.None) _class = CharacterClassType.Trickster;
            foreach (AvatarAnimation animation in animationToValidate)
            {
                if (animation != null && animation.Clip != null)
                {
                    List<AnimationClip> clips = _animator.runtimeAnimatorController.animationClips.ToList();
                    if (!clips.Contains(animation.Clip)) continue;
                    if (animation.ValidClass == _class || animation.ValidClass is CharacterClassType.None) validatedAnimation.Add(animation);
                }
            }
            return validatedAnimation;
        }

        private void UseDefaultHands(bool useDefaultHands)
        {
            if (_lHandResolver == null || _rHandResolver == null)
            {
                return;
            }

            string category = _lHandResolver.GetCategory();
            if (useDefaultHands)
            {
                _lHandResolver.SetCategoryAndLabel(category, "0000000L");
                _rHandResolver.SetCategoryAndLabel(category, "0000000R");
            }
            else
            {
                _lHandResolver.SetCategoryAndLabel(category, _lHandLabel);
                _rHandResolver.SetCategoryAndLabel(category, _rHandLabel);
            }
        }

        public void HandleClick()
        {
            // Climbing and interacting can't be interrupted.
            if (_sleeping || Status is AvatarStatus.ClimbLadder or AvatarStatus.Interact
                || _validatedInteractAnimation == null || _validatedInteractAnimation.Count == 0)
            {
                return;
            }

            if (Status is AvatarStatus.Wander)
            {
                // Stops where it is and forgets the rest of the move.
                _moveRoom = null;
                _currentGridPosition = WorldToGrid(transform.position);
            }
            StopAllCoroutines();

            Status = AvatarStatus.Interact;
            StartCoroutine(InteractAnimation());
        }

        #if UNITY_EDITOR

        private static GUIStyle _debugLabelStyle;

        // Draws the character's state in the Scene view, also for the sleeping characters.
        private void OnDrawGizmos()
        {
            if (!_drawDebug || !hasInitialized || _roomData == null) return;

            string state;
            Color color;
            if (_sleeping) { state = $"Sleeping ({Status})"; color = Color.gray; }
            else
            {
                state = Status.ToString();
                color = Status switch
                {
                    AvatarStatus.Wander => Color.cyan,
                    AvatarStatus.ClimbLadder => Color.magenta,
                    AvatarStatus.Interact => Color.yellow,
                    _ => Color.green,
                };
            }

            Vector3 position = transform.position;
            Vector3 destination = StageDestination;
            // A sleeping character isn't really moved before the stage ends, so this is about where it would be.
            if (_sleeping && IsMoving) position = Vector2.MoveTowards(position, destination, StageProgress);

            Gizmos.color = color;
            Gizmos.DrawWireSphere(position, 0.5f);

            // Where the character is heading in this stage of the move.
            Gizmos.DrawWireCube(destination, new Vector3(0.6f, 0.6f, 0.1f));
            if (Vector3.Distance(position, destination) > 0.05f) Gizmos.DrawLine(position, destination);

            // Draw the Current Travel Path
            if (!_sleeping && _travelPoints != null && _travelPoints.Count > 0)
            {
                Gizmos.color = Color.cyan;
                Vector2 lastPoint = transform.position; // Start the line from avatar's current position

                foreach (Vector2 point in _travelPoints)
                {
                    // Draw line to the next node
                    Gizmos.DrawLine(lastPoint, point);
                    // Draw a small sphere at the node center
                    Gizmos.DrawSphere(point, 0.1f);
                    lastPoint = point;
                }
            }

            _debugLabelStyle ??= new GUIStyle(UnityEditor.EditorStyles.boldLabel);
            _debugLabelStyle.normal.textColor = color;
            string nextDecision = IsMoving ? "moving" : $"{Mathf.Max(0f, NextDecisionTime - Time.time):0.0}s";
            UnityEditor.Handles.Label(position + Vector3.up,
                $"{state}\nNext: {nextDecision}",
                _debugLabelStyle);
        }

        // The grid and penalties of the character's room, only for the selected character so the rooms don't fill up with numbers.
        private void OnDrawGizmosSelected()
        {
            if (_grid == null) return;

            //  Draw the Grid & Penalties
            for (int x = 0; x < _gridWidth; x++)
            {
                for (int y = 0; y < _gridHeight; y++)
                {
                    Vector2 worldPos = GridToWorld(new Vector2Int(x, y));
                    GridNode node = _grid[x, y];


                    if (node.penalty > 0)
                    {
                        // Yellow tint for penalties - gets darker as penalty increases
                        float alpha = Mathf.Clamp01(node.penalty / 30f);
                        Gizmos.color = new Color(1, 0.9f, 0, alpha * 0.4f);
                        if (node.IsBackSlot) Gizmos.color = new Color(1, 0, 0, alpha * 0.4f);
                        Gizmos.DrawCube(worldPos, new Vector3(0.8f, 0.8f, 0.1f));

                        // Draw the penalty number
                        UnityEditor.Handles.Label(worldPos, node.penalty.ToString());
                    }
                }
            }

            // Draw what smoothpath would be
            //if (_smoothPath != null && _smoothPath.Count > 0)
            //{
            //    Gizmos.color = Color.magenta;
            //    for (int i = 0; i < _smoothPath.Count - 1; i++)
            //    {
            //        Gizmos.DrawLine(_smoothPath[i], _smoothPath[i + 1]);
            //        Gizmos.DrawSphere(_smoothPath[i], 0.1f);
            //    }
            //}

            // Draw rawpath
            if (_rawPath != null && _rawPath.Count > 0)
            {
                Gizmos.color = Color.yellow;
                for (int i = 0; i < _rawPath.Count - 1; i++)
                {
                    Gizmos.DrawLine(_rawPath[i], _rawPath[i + 1]);
                    Gizmos.DrawSphere(_rawPath[i], 0.1f);
                }
            }
        }
        #endif
    }
}
