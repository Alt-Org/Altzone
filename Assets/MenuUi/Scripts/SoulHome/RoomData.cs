using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Altzone.Scripts.Model.Poco.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace MenuUI.Scripts.SoulHome
{
    public enum RectPosition
    {
        Center,
        Top,
        Bottom
    }

    public class RoomData : MonoBehaviour
    {
        // How much wider (in percent) the front row of the floor and ceiling is than the back row, to give an illusion of depth.
        // Furniture is scaled by the same amount, see FurnitureSlot.maxDepthScale
        public const float SlotMaxGrowthPercentage = 30;

        [Header("Furniture Slot Data")]
        [SerializeField]
        private float _floorWidth = 50;
        [SerializeField]
        private float _floorDepth = 6;
        [SerializeField]
        private int _slotRows = 3;
        [SerializeField]
        private int _slotColumns = 8;
        [SerializeField]
        private int _defaultPenalty = 5;
        [SerializeField]
        private int _backSlotPenalty = 10;
        [SerializeField]
        private RectPosition _floorAnchorPosition = RectPosition.Top;
        [SerializeField]
        private GameObject _furnitureSlotPrefab;
        [SerializeField]
        private SoulHomeFurnitureReference _furnitureRefrence;
        [SerializeField]
        private SortingGroup _sortingGroup;

        [Header("Furniture Slot Points")]
        [SerializeField]
        private Transform _floorFurniturePoints;
        [SerializeField]
        private Transform _wallBackFurniturePoints;
        [SerializeField]
        private Transform _wallRightFurniturePoints;
        [SerializeField]
        private Transform _wallLeftFurniturePoints;
        [SerializeField]
        private Transform _ceilingFurniturePoints;

        [Header("Furniture Slot Bounds")]
        [SerializeField]
        private BoxCollider2D _floorBounds;
        [SerializeField]
        private BoxCollider2D _floorMaxBounds;
        [SerializeField]
        private BoxCollider2D _backWallBounds;
        [SerializeField]
        private BoxCollider2D _rightSideWallBounds;
        [SerializeField]
        private BoxCollider2D _rightSideWallMaxBounds;
        [SerializeField]
        private BoxCollider2D _leftSideWallBounds;
        [SerializeField]
        private BoxCollider2D _leftSideWallMaxBounds;
        [SerializeField]
        private BoxCollider2D _ceilingBounds;
        [SerializeField]
        private BoxCollider2D _ceilingMaxBounds;

        [Header("Room Sprites")]
        [SerializeField]
        private SpriteRenderer _roomSprite;
        [SerializeField]
        private SpriteRenderer _wallPaper;

        [Header("Static Objects")]
        [SerializeField]
        private Transform _ladder;

        private Room _roomInfo;
        private SoulHomeController _controller;
        private Transform _towerCamera;
        private GridNode[,] _grid;

        // The slots are generated into the room prefab with GenerateFurnitureSlots editor button,
        // so they don't have to be created when the room is loaded. Indexed [row, column] like FurnitureSlot.row and FurnitureSlot.column.
        // the side walls are built column by column, so in the hierarchy their slot is at GetChild(column).GetChild(row).
        [SerializeField, HideInInspector] private FurnitureSlotGrid _floorSlots;
        [SerializeField, HideInInspector] private FurnitureSlotGrid _backWallSlots;
        [SerializeField, HideInInspector] private FurnitureSlotGrid _rightWallSlots;
        [SerializeField, HideInInspector] private FurnitureSlotGrid _leftWallSlots;
        [SerializeField, HideInInspector] private FurnitureSlotGrid _ceilingSlots;
        // Local y of each floor row in _floorFurniturePoints
        [SerializeField, HideInInspector] private float[] _floorRowHeights;
        // The slot settings the slots were generated with
        [SerializeField, HideInInspector] private string _generatedSlotSettings;

        private List<FurnitureSlot> _currentSlotValidity;
        private List<Vector2Int> _walkableSlots = new();
        private bool _sleeping = false;

        public Room RoomInfo { get => _roomInfo;}
        public int SlotRows { get => _slotRows;}
        public int SlotColumns { get => _slotColumns;}
        public GridNode[,] Grid { get => _grid;}
        public List<Vector2Int> WalkableSlots { get => _walkableSlots;}
        public SoulHomeController Controller { get => _controller;}

        // Floor slot at [row, column]
        public FurnitureSlot GetFloorSlot(int row, int column) => _floorSlots[row, column];

        // The floor row whose height is closest to world position.
        public int GetFloorRowAt(Vector2 worldPosition)
        {
            // Compared in the floor's local space, so this stays right even if the room is moved.
            float y = _floorFurniturePoints.InverseTransformPoint(worldPosition).y;
            int closestRow = 0;
            float minDistance = float.MaxValue;
            for (int row = 0; row < _floorRowHeights.Length; row++)
            {
                float distance = Mathf.Abs(y - _floorRowHeights[row]);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    closestRow = row;
                }
            }
            return closestRow;
        }

        // The slot a furniture with this placement uses. Floor placements use the floor and ceiling placements the ceiling,
        // wall placements use the wall given by grid. Returns null for a wall placement without a wall grid.
        private FurnitureSlot GetSlot(FurniturePlacement place, FurnitureGrid grid, int row, int column)
        {
            FurnitureSlotGrid slots = place switch
            {
                FurniturePlacement.Floor or FurniturePlacement.FloorByWall or FurniturePlacement.FloorNonblock => _floorSlots,
                FurniturePlacement.Ceiling => _ceilingSlots,
                FurniturePlacement.Wall => grid switch
                {
                    FurnitureGrid.BackWall => _backWallSlots,
                    FurnitureGrid.RightWall => _rightWallSlots,
                    FurnitureGrid.LeftWall => _leftWallSlots,
                    _ => null
                },
                _ => null
            };
            return slots?[row, column];
        }

        /// <summary>
        /// Set by the <see cref="TowerController"/> when the room is far enough from the view.
        /// Tells the characters in the room to sleep or wake up.
        /// </summary>
        public bool Sleeping
        {
            get => _sleeping;
            set
            {
                if (_sleeping == value) return;
                _sleeping = value;
                foreach (Transform child in transform)
                {
                    if (child.TryGetComponent(out SoulHomeAvatarController avatar)) avatar.UpdateSleeping();
                }
            }
        }

        void Start()
        {
            //roomInfo = new Room();
            //_controller = GetComponentInParent<SoulHomeController>();
        }
        public void InitializeSoulHomeRoom(Room roomInfo, SoulHomeController controller, Camera towerCamera, bool topRoom)
        {
            _roomInfo = roomInfo;
            _controller = controller;
            _towerCamera = towerCamera.transform;
            _currentSlotValidity = new();
            InitializeRoom(topRoom);
        }

        public void InitializeRaidRoom(Room roomInfo)
        {
            _roomInfo = roomInfo;
            InitializeRoom(true);
        }

        private void InitializeRoom(bool topRoom)
        {
            _sortingGroup.sortingOrder = _roomInfo.id;
            _roomSprite.sortingOrder = 0;
            _wallPaper.sortingOrder = 1;

            // The slots should already be in the prefab, this is only a fallback so the room still works if they weren't generated.
            if (!FurnitureSlotsUpToDate)
            {
                Debug.LogWarning($"{name}: the furniture slots are missing or out of date, so they are created while loading. " +
                    "Generate them into the room prefab with the Generate Furniture Slots button in the RoomData inspector.", this);
                GenerateFurnitureSlots((prefab, parent) => Instantiate(prefab, parent), slotObject =>
                {
                    slotObject.SetActive(false);
                    Destroy(slotObject);
                });
            }

            //Check if ladder should be enabled
            if (!topRoom)
            {
                _ladder.gameObject.SetActive(true);
                _ladder.GetComponent<SortingGroup>().sortingOrder = 20;

                for (int r = 0; r < _backWallSlots.Rows; r++)
                {
                    _backWallSlots[r, 1].Ladder = true;
                    _backWallSlots[r, 2].Ladder = true;
                }
                _floorSlots[0, 1].Ladder = true;
                _floorSlots[0, 2].Ladder = true;
                _floorSlots[1, 1].Ladder = true;
                _floorSlots[1, 2].Ladder = true;
            }

            if (_roomInfo.Furnitures.Count > 0) InitialSetFurniture();

            UpdateGrid();
        }

        #region Furniture slot generation

        private int BackWallSlotRows => (int)Mathf.Floor(_backWallBounds.size.y / 2.5f);
        private int LeftWallSlotRows => (int)Mathf.Floor(_leftSideWallBounds.size.y / 2.5f);

        /// <summary>
        /// What FurnitureHandling.SetScale divides a slot's row by (as row / (divisor - 1)) to get the 0-1 fraction its furniture
        /// is scaled up by, up to SlotMaxGrowthPercentage. The grids don't all have _slotRows rows, so the value depends on the grid.
        /// On the floor and ceiling rows go from back to front, so this is the row count and the scaling follows the perspective.
        /// On the walls a row is a height level, so the furniture grows towards the bottom of the wall instead.
        /// </summary>
        public float GetDepthScaleDivisor(FurnitureGrid grid) => grid switch
        {
            FurnitureGrid.BackWall => _slotColumns,
            FurnitureGrid.RightWall => _slotRows,
            FurnitureGrid.LeftWall => LeftWallSlotRows,
            _ => _slotRows,
        };

        // True when the slot grids have the right size and were generated with the current slot settings
        public bool FurnitureSlotsUpToDate =>
            _floorSlots != null && _floorSlots.HasSize(_slotRows, _slotColumns) &&
            _backWallSlots != null && _backWallSlots.HasSize(BackWallSlotRows, _slotColumns) &&
            _rightWallSlots != null && _rightWallSlots.HasSize(BackWallSlotRows, _slotRows) &&
            _leftWallSlots != null && _leftWallSlots.HasSize(LeftWallSlotRows, _slotRows) &&
            _ceilingSlots != null && _ceilingSlots.HasSize(_slotRows, _slotColumns) &&
            _floorRowHeights != null && _floorRowHeights.Length == _slotRows &&
            _generatedSlotSettings == SlotSettings();

        /// <summary>
        /// Removes the old furniture slots and creates them again from the slot settings.
        /// The editor (RoomDataEditor) uses this to save the slots into the room prefab.
        /// Every slot gets a polygon collider whose edges match its neighbours.
        /// </summary>
        public void GenerateFurnitureSlots(Func<GameObject, Transform, GameObject> instantiate, Action<GameObject> destroy)
        {
            foreach (Transform points in new[] { _floorFurniturePoints, _wallBackFurniturePoints, _wallRightFurniturePoints, _wallLeftFurniturePoints, _ceilingFurniturePoints })
            {
                for (int i = points.childCount - 1; i >= 0; i--) destroy(points.GetChild(i).gameObject);
            }

            GenerateFloorSlots(instantiate);
            GenerateBackWallSlots(instantiate);
            _rightWallSlots = GenerateSideWallSlots(instantiate, true);
            _leftWallSlots = GenerateSideWallSlots(instantiate, false);
            // The ceiling slots are used from the back wall, so they're made after it.
            GenerateCeilingSlots(instantiate);

            _generatedSlotSettings = SlotSettings();
        }

        private void GenerateFloorSlots(Func<GameObject, Transform, GameObject> instantiate)
        {
            int rows = _slotRows;
            int columns = _slotColumns;
            float[] rowY = RowPositions(_floorDepth, rows, out float[] rowDepth);

            float SlotWidth(int row) => _floorWidth / columns * WidthGrowth(row, rows);
            float CenterX(int row, int column) => -_floorWidth * WidthGrowth(row, rows) / 2 + SlotWidth(row) * (0.5f + column);

            _floorRowHeights = rowY;
            _floorSlots = GenerateRowSlots(instantiate, _floorFurniturePoints, "FloorFurnitureSlot", FurnitureGrid.Floor,
                rowY, rowDepth, columns, CenterX, SlotWidth, rowY, rowDepth);
        }

        private void GenerateBackWallSlots(Func<GameObject, Transform, GameObject> instantiate)
        {
            float wallWidth = _backWallBounds.size.x;
            float wallHeight = _backWallBounds.size.y;
            int rows = BackWallSlotRows;
            int columns = _slotColumns;
            _wallBackFurniturePoints.transform.position = new(_backWallBounds.transform.position.x,
                                                               _backWallBounds.transform.position.y + _backWallBounds.size.y / 2);
            float[] rowY = RowPositions(wallHeight, rows, out float[] rowHeight);

            float SlotWidth(int row) => wallWidth / columns;
            float CenterX(int row, int column) => -wallWidth / 2 + SlotWidth(row) * (0.5f + column);

            _backWallSlots = GenerateRowSlots(instantiate, _wallBackFurniturePoints, "WallFurnitureSlot", FurnitureGrid.BackWall,
                rowY, rowHeight, columns, CenterX, SlotWidth, rowY, rowHeight);
        }

        private void GenerateCeilingSlots(Func<GameObject, Transform, GameObject> instantiate)
        {
            float ceilingWidth = _ceilingBounds.size.x;
            float ceilingHeight = _ceilingBounds.size.y;
            int rows = _slotRows;
            int columns = _slotColumns;
            float[] rowY = RowPositions(ceilingHeight, rows, out float[] rowDepth);

            float SlotWidth(int row) => ceilingWidth / columns * WidthGrowth(row, rows);
            float CenterX(int row, int column) => -ceilingWidth * WidthGrowth(row, rows) / 2 + _floorWidth * WidthGrowth(row, rows) / columns * (0.5f + column);

            // The ceiling can't be reached, so each ceiling row is picked from its own band of the back wall, starting from the top of the wall.
            float wallTop = _ceilingFurniturePoints.InverseTransformPoint(_wallBackFurniturePoints.position).y;
            float interactHeight = _backWallBounds.size.y / rows;
            float[] areaY = new float[rows];
            float[] areaHeight = new float[rows];
            for (int i = 0; i < rows; i++)
            {
                areaY[i] = wallTop - interactHeight * (i + 0.5f);
                areaHeight[i] = interactHeight;
            }

            // Ceiling slots use the floor grid
            _ceilingSlots = GenerateRowSlots(instantiate, _ceilingFurniturePoints, "CeilingFurnitureSlot", FurnitureGrid.Floor,
                rowY, rowDepth, columns, CenterX, SlotWidth, areaY, areaHeight);
        }

        /// <summary>
        /// Creates a grid of slots row by row. Slot (row, column) is placed at (centerX(row, column), rowY[row]) in the space of points.
        /// Its collider covers the band areaY[row] ± areaHeight[row] / 2, and at the top and bottom of the band its width and center
        /// are interpolated between the rows, so the collider is a trapezoid that shares its edges with the slots next to it.
        /// </summary>
        private FurnitureSlotGrid GenerateRowSlots(Func<GameObject, Transform, GameObject> instantiate, Transform points, string slotTag, FurnitureGrid grid,
            float[] rowY, float[] slotHeight, int columns, Func<int, int, float> centerX, Func<int, float> slotWidth, float[] areaY, float[] areaHeight)
        {
            int rows = rowY.Length;
            FurnitureSlotGrid slots = new(rows, columns);
            for (int row = 0; row < rows; row++)
            {
                Transform rowObject = CreateSlotGroup(points, row, new Vector3(0, rowY[row], 0));
                float top = areaY[row] + areaHeight[row] / 2;
                float bottom = areaY[row] - areaHeight[row] / 2;
                for (int column = 0; column < columns; column++)
                {
                    int slotColumn = column;
                    FurnitureSlot slot = CreateSlot(instantiate, rowObject, column, new Vector3(centerX(row, column), 0, 0), slotTag);

                    float topX = InterpolateRows(areaY, row, true, top, r => centerX(r, slotColumn));
                    float topWidth = InterpolateRows(areaY, row, true, top, slotWidth);
                    float bottomX = InterpolateRows(areaY, row, false, bottom, r => centerX(r, slotColumn));
                    float bottomWidth = InterpolateRows(areaY, row, false, bottom, slotWidth);
                    Vector2[] corners =
                    {
                        new(topX - topWidth / 2, top),
                        new(topX + topWidth / 2, top),
                        new(bottomX + bottomWidth / 2, bottom),
                        new(bottomX - bottomWidth / 2, bottom),
                    };

                    slot.InitializeSlot(this, row, column, grid, slotWidth(row), slotHeight[row], ToSlotSpace(slot, points, corners));
                    slots[row, column] = slot;
                }
            }
            return slots;
        }

        /// <summary>
        /// Creates the slots of a side wall column by column, the columns get taller towards the front of the room.
        /// The colliders' heights are interpolated between the columns, so the slots follow the perspective
        /// </summary>
        private FurnitureSlotGrid GenerateSideWallSlots(Func<GameObject, Transform, GameObject> instantiate, bool rightWall)
        {
            BoxCollider2D bounds = rightWall ? _rightSideWallBounds : _leftSideWallBounds;
            BoxCollider2D maxBounds = rightWall ? _rightSideWallMaxBounds : _leftSideWallMaxBounds;
            Transform points = rightWall ? _wallRightFurniturePoints : _wallLeftFurniturePoints;
            float wallWidth = bounds.size.x;
            float wallHeight = bounds.size.y;
            int rows = rightWall ? BackWallSlotRows : LeftWallSlotRows;
            int columns = _slotRows;
            // The right wall's columns go right from its inner edge and the left wall's go left.
            float direction = rightWall ? 1 : -1;
            points.position = new(bounds.transform.position.x - direction * bounds.size.x / 2,
                                  bounds.transform.position.y + bounds.size.y / 2);

            float columnWidth = wallWidth / columns;
            float[] columnX = new float[columns];
            float[] columnHeight = new float[columns];
            for (int i = 0; i < columns; i++)
            {
                columnX[i] = direction * columnWidth * (0.5f + i);
                columnHeight[i] = wallHeight + (maxBounds.size.y - wallHeight) / columns * (i + 0.5f);
            }

            string slotTag = rightWall ? "RightWallFurnitureSlot" : "LeftWallFurnitureSlot";
            FurnitureGrid grid = rightWall ? FurnitureGrid.RightWall : FurnitureGrid.LeftWall;
            FurnitureSlotGrid slots = new(rows, columns);
            for (int column = 0; column < columns; column++)
            {
                Transform columnObject = CreateSlotGroup(points, column, new Vector3(columnX[column], 0, 0));
                float inner = direction * columnWidth * column;
                float outer = direction * columnWidth * (column + 1);
                for (int row = 0; row < rows; row++)
                {
                    int slotRow = row;
                    float SlotHeight(int c) => columnHeight[c] / rows;
                    float CenterY(int c) => -SlotHeight(c) * (slotRow + 0.5f);

                    FurnitureSlot slot = CreateSlot(instantiate, columnObject, row, new Vector3(0, CenterY(column), 0), slotTag);

                    float innerY = InterpolateRows(columnX, column, true, inner, CenterY);
                    float innerHeight = InterpolateRows(columnX, column, true, inner, SlotHeight);
                    float outerY = InterpolateRows(columnX, column, false, outer, CenterY);
                    float outerHeight = InterpolateRows(columnX, column, false, outer, SlotHeight);
                    Vector2[] corners =
                    {
                        new(inner, innerY + innerHeight / 2),
                        new(outer, outerY + outerHeight / 2),
                        new(outer, outerY - outerHeight / 2),
                        new(inner, innerY - innerHeight / 2),
                    };

                    slot.InitializeSlot(this, row, column, grid, columnWidth, SlotHeight(column), ToSlotSpace(slot, points, corners));
                    slots[row, column] = slot;
                }
            }
            return slots;
        }

        /// <summary>
        /// Positions and heights of rows that start from y = 0 and go down, each row a little bigger
        /// </summary>
        private float[] RowPositions(float totalHeight, int count, out float[] rowHeights)
        {
            float[] positions = new float[count];
            rowHeights = new float[count];
            float prevBottom = 0;
            for (int i = 0; i < count; i++)
            {
                rowHeights[i] = totalHeight / count + (totalHeight / count) * (0.05f * (count / -2 + 0.5f + i));
                positions[i] = _floorAnchorPosition switch
                {
                    RectPosition.Center => (totalHeight / 2) - (totalHeight / count * (0.5f + i)),
                    RectPosition.Top => prevBottom - rowHeights[i] / 2,
                    _ => 0
                };
                prevBottom -= rowHeights[i];
            }
            return positions;
        }

        // How much wider the slots of a floor or ceiling row are than the back row, to give an illusion of depth.
        private static float WidthGrowth(int row, int rows) => 1 + SlotMaxGrowthPercentage * (rows > 1 ? (float)row / (rows - 1) : 0) / 100;

        /// <summary>
        /// The value of a row's (or column's) property at position, interpolated linearly between the centers of two neighbouring rows,
        /// or extrapolated past the first and last row. With towardsPrevious the row before index is used, otherwise the row after it.
        /// Neighbouring slots use the same pair of rows for their shared edge, so their colliders line up exactly.
        /// </summary>
        private static float InterpolateRows(float[] centers, int index, bool towardsPrevious, float position, Func<int, float> value)
        {
            if (centers.Length < 2) return value(index);
            int first = Mathf.Clamp(towardsPrevious ? index - 1 : index, 0, centers.Length - 2);
            float distance = centers[first + 1] - centers[first];
            if (Mathf.Approximately(distance, 0)) return value(index);
            return Mathf.LerpUnclamped(value(first), value(first + 1), (position - centers[first]) / distance);
        }

        private static Vector2[] ToSlotSpace(FurnitureSlot slot, Transform space, Vector2[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = slot.transform.InverseTransformPoint(space.TransformPoint(points[i]));
            }
            return points;
        }

        private static Transform CreateSlotGroup(Transform parent, int index, Vector3 localPosition)
        {
            Transform group = new GameObject((index + 1).ToString()).transform;
            group.SetParent(parent, false);
            group.localPosition = localPosition;
            return group;
        }

        private FurnitureSlot CreateSlot(Func<GameObject, Transform, GameObject> instantiate, Transform parent, int index, Vector3 localPosition, string slotTag)
        {
            GameObject slotObject = instantiate(_furnitureSlotPrefab, parent);
            slotObject.transform.localPosition = localPosition;
            slotObject.name = (index + 1).ToString();
            slotObject.tag = slotTag;
            return slotObject.GetComponent<FurnitureSlot>();
        }

        private string SlotSettings()
        {
            List<float> values = new()
            {
                _floorWidth, _floorDepth, _slotRows, _slotColumns, SlotMaxGrowthPercentage, (int)_floorAnchorPosition,
                _floorFurniturePoints.localPosition.x, _floorFurniturePoints.localPosition.y,
                _ceilingFurniturePoints.localPosition.x, _ceilingFurniturePoints.localPosition.y,
            };
            foreach (BoxCollider2D bounds in new[] { _backWallBounds, _rightSideWallBounds, _rightSideWallMaxBounds, _leftSideWallBounds, _leftSideWallMaxBounds, _ceilingBounds })
            {
                values.Add(bounds.size.x);
                values.Add(bounds.size.y);
                values.Add(bounds.transform.localPosition.x);
                values.Add(bounds.transform.localPosition.y);
            }
            return string.Join(";", values.ConvertAll(value => value.ToString("R", CultureInfo.InvariantCulture)));
        }

        #endregion

        public void UpdateGrid()
        {
            int columns = _slotColumns;
            int rows = _slotRows;
            if (_grid == null)
            {
                _grid = new GridNode[columns, rows];

                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        FurnitureSlot slot = _floorSlots[r, c];

                        //bool walkable = (slot.Furniture == null);
                        //_grid[c, r] = new GridNode(new Vector2Int(c, r), walkable);

                        if (_grid[c, r] == null)
                        {
                            _grid[c, r] = new GridNode(new Vector2Int(c, r), false, false);
                        }
                        GridNode node = _grid[c, r];
                        node.FurnitureSlot = slot;

                        _grid[c, r] = node;
                    }
                }
            }

            _walkableSlots.Clear();

            foreach (GridNode node in _grid)
            {
                node.IsFurniture = (node.FurnitureSlot.Furniture != null);
            }

            int gridWidth = _grid.GetLength(0);
            int gridHeight = _grid.GetLength(1);
            CalculatePenalties();

            // only add slots with no penalty to walkableslots
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    if (!_grid[x, y].IsFurniture && _grid[x, y].penalty == 0)
                    {
                        _walkableSlots.Add(new Vector2Int(x, y));
                    }
                }
            }
            // if there are none include the slots with penalties
            if (_walkableSlots.Count < 1)
            {
                for (int x = 0; x < gridWidth; x++)
                {
                    for (int y = 0; y < gridHeight; y++)
                    {
                        if (!_grid[x, y].IsFurniture)
                        {
                            _walkableSlots.Add(new Vector2Int(x, y));
                        }
                    }
                }
            }
        }

        // Add a penalty to tiles to the right or left of furniture, and double penalty if there is furniture to the left and the right,
        // and also add a penalty to the bottom-right corner + 1 node to the left, and bottom-left corner and 1 node from that to the right,
        // so the avatar only goes there if there is no other way (makes clipping with furniture less likely, and avatar only chooses to "slip"
        // through the corner of the furniture if there is absolutely no other way to the end position)
        private void CalculatePenalties()
        {
            foreach (GridNode node in _grid)
            {
                node.penalty = 0;
            }

            int gridWidth = _grid.GetLength(0);
            int gridHeight = _grid.GetLength(1);

            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    GridNode currentNode = _grid[x, y];
                    // skip cells that are not furniture
                    if (!currentNode.IsFurniture) continue;

                    bool isSameFurnitureAbove = (y > 0 &&
                                                 _grid[x, y - 1].IsFurniture &&
                                                 _grid[x, y - 1].FurnitureSlot.Furniture == currentNode.FurnitureSlot.Furniture);


                    if (y == 0)
                    {
                        currentNode.penalty = _backSlotPenalty;
                        currentNode.IsBackSlot = true;
                    }
                    else if (!_grid[x, y - 1].IsFurniture || !isSameFurnitureAbove)
                    {
                        currentNode.penalty = _backSlotPenalty;
                        currentNode.IsBackSlot = true;
                    }
                    else
                    {
                        currentNode.penalty = 800;
                        currentNode.IsBackSlot = false;
                    }


                    // apply penalty to the left and right to the furniture
                    ApplyPenalty(x - 1, y, _defaultPenalty);
                    ApplyPenalty(x + 1, y, _defaultPenalty);


                    // if there is no furniture below
                    if (y < gridHeight - 1 && !_grid[x, y + 1].IsFurniture)
                    {
                        // if there is no furniture to the left (meaning this is the bottom-left corner)
                        if (x > 0 && !_grid[x - 1, y].IsFurniture)
                        {
                            // The bottom-left corner
                            ApplyPenalty(x - 1, y + 1, _defaultPenalty);
                            // The cell above it
                            ApplyPenalty(x - 1, y, _defaultPenalty);
                            // The cell to the right of the bottom-left corner
                            ApplyPenalty(x, y + 1, _defaultPenalty * 2);
                        }
                        // if there is no furniture to the right (meaning this is the bottom-right corner)
                        if (x < gridWidth - 1 && !_grid[x + 1, y].IsFurniture)
                        {
                            // The bottom-right corner
                            ApplyPenalty(x + 1, y + 1, _defaultPenalty);
                            // The cell above it
                            ApplyPenalty(x + 1, y, _defaultPenalty);
                            // The cell to the left of the bottom-right corner
                            ApplyPenalty(x, y + 1, _defaultPenalty * 2);
                        }
                    }
                }
            }
        }

        // applies penalty if inside grid bounds
        public void ApplyPenalty(int x, int y, int amount)
        {
            int gridWidth = _grid.GetLength(0);
            int gridHeight = _grid.GetLength(1);

            if (x >= 0 && x < gridWidth && y >= 0 && y < gridHeight)
            {
                if (!_grid[x, y].IsFurniture)
                {
                    _grid[x, y].penalty += amount;
                }
            }
        }

        private void InitialSetFurniture()
        {
            foreach (Furniture furniture in _roomInfo.Furnitures)
            {
                int furnitureRow = furniture.Position.y;
                int furnitureColumn = furniture.Position.x;
                bool check = CheckFurniturePosition(furnitureRow, furnitureColumn, furniture.FurnitureGrid, furniture);
                if (check) SetFurniture(furnitureRow, furnitureColumn, furniture.FurnitureGrid, furniture);
            }
        }
        private bool CheckFurniturePosition(int row, int column, FurnitureGrid gridtoCheck, Furniture furniture)
        {
            Vector3Int furnitureSize = furniture.GetFurnitureSize();

            int startRow;
            int endColumn;

            if (furnitureSize.x == 0) return false;

            startRow = row - (furnitureSize.y - 1);
            endColumn = column + (furnitureSize.x - 1);

            if (furniture.Place is FurniturePlacement.Floor or FurniturePlacement.FloorNonblock or FurniturePlacement.Wall or FurniturePlacement.Ceiling)
            {
                if (gridtoCheck is FurnitureGrid.Floor or FurnitureGrid.Ceiling)
                {
                    if (startRow < 0 || endColumn >= _slotColumns) return false;
                }
                else if (gridtoCheck is FurnitureGrid.BackWall)
                {
                    if (startRow < 0 || endColumn >= _slotColumns) return false;
                }
                else if (gridtoCheck is FurnitureGrid.RightWall or FurnitureGrid.LeftWall)
                {
                    if (startRow < 0 || endColumn >= _slotRows) return false;
                }
                else return false;
            }
            else if (furniture.Place is FurniturePlacement.FloorByWall)
            {
                if (!furniture.IsRotated)
                {

                    if (startRow == 0)
                    {
                        if (column < 0 || endColumn >= _slotColumns) return false;
                    }
                    else return false;
                }
                else
                {

                    if (column == 0 || endColumn == _slotColumns -1)
                    {
                        if (startRow < 0 || row >= _slotRows) return false;
                    }
                    else return false;
                }
            }



            for (int i = startRow; i <= row; i++)
            {
                for (int j = column; j <= endColumn; j++)
                {
                    FurnitureSlot slot = GetSlot(furniture.Place, gridtoCheck, i, j);
                    if (slot == null) continue;

                    if (furniture.Place is FurniturePlacement.FloorNonblock)
                    {
                        if ((slot.TempFurnitureNonBlock != null && !slot.TempFurnitureNonBlock.Equals(furniture)) || slot.Ladder) return false;
                    }
                    else if (furniture.Place is FurniturePlacement.Ceiling)
                    {
                        if (slot.TempFurniture != null && !slot.TempFurniture.Equals(furniture)) return false;
                    }
                    else // Floor, FloorByWall and Wall
                    {
                        if ((slot.TempFurniture != null && !slot.TempFurniture.Equals(furniture)) || slot.Ladder) return false;
                    }
                }
            }
            return true;
        }

        private bool CheckFurniturePosition(int row, int column, FurnitureGrid gridtoCheck, FurnitureHandling furniture, Vector2 backupHit, bool useBackup)
        {
            bool? check = null;
            if (furniture.Furniture.Place is FurniturePlacement.FloorByWall)
            {
                Vector3Int furnitureSize = furniture.GetFurnitureSizeRotated();
                Vector3Int furnitureSizeCurrent = furniture.GetFurnitureSize();

                Vector2 checkPoint = backupHit + new Vector2((furniture.transform.localScale.x / 2) + ((furniture.transform.localScale.x * furnitureSize.x) / 2) * -1, 0);
                Ray ray2 = new(_towerCamera.position, (Vector3)checkPoint - _towerCamera.position);
                RaycastHit2D[] hitArray;
                hitArray = Physics2D.GetRayIntersectionAll(ray2, 1000);

                int rotatedRow = -1;
                int rotatedColumn = -1;
                //bool slotHit = false;
                foreach (RaycastHit2D hit in hitArray)
                {
                    if (hit.collider.TryGetComponent(out FurnitureSlot hitSlot))
                    {
                        rotatedRow = hitSlot.row;
                        rotatedColumn = hitSlot.column;
                        //slotHit = true;
                        break;
                    }
                }

                int startRow = rotatedRow - (furnitureSize.y - 1);
                int endColumn = rotatedColumn + (furnitureSize.x - 1);

                if (startRow == 0)
                {
                    if (rotatedColumn == 0 || endColumn == _slotColumns - 1) { }
                    else if (furniture.TempSpriteDirection is not FurnitureHandling.Direction.Front)
                    {
                        furniture.RotateFurniture(FurnitureHandling.Direction.Front);
                        row = rotatedRow;
                        column = rotatedColumn;
                    }
                }
                else if (rotatedColumn == 0)
                {
                    if (rotatedRow == 0) { }
                    else if (furniture.TempSpriteDirection is not FurnitureHandling.Direction.Left)
                    {
                        if (furniture.FurnitureSpriteLeft == null && (!furniture.SpriteCanBeFlipped || furniture.FurnitureSpriteRight == null)) check = false;
                        else
                        {
                            furniture.RotateFurniture(FurnitureHandling.Direction.Left);
                            row = rotatedRow;
                            column = rotatedColumn;
                        }
                    }
                }
                else if (endColumn == _slotColumns - 1)
                {
                    if (rotatedRow == 0) { }
                    else if (furniture.TempSpriteDirection is not FurnitureHandling.Direction.Right)
                    {
                        if (furniture.FurnitureSpriteRight == null && (!furniture.SpriteCanBeFlipped || furniture.FurnitureSpriteLeft == null)) check = false;
                        else
                        {
                            furniture.RotateFurniture(FurnitureHandling.Direction.Right);
                            row = rotatedRow;
                            column = rotatedColumn;
                        }
                    }
                }
            }

            if(gridtoCheck is FurnitureGrid.BackWall)
            {
                if (furniture.FurnitureSpriteFront == null && (!furniture.SpriteCanBeFlipped || furniture.FurnitureSpriteBack == null)) check = false;
                furniture.RotateFurniture(FurnitureHandling.Direction.Front);
            }
            else if (gridtoCheck is FurnitureGrid.RightWall)
            {
                if (furniture.FurnitureSpriteRight == null && (!furniture.SpriteCanBeFlipped || furniture.FurnitureSpriteLeft == null)) check = false;
                furniture.RotateFurniture(FurnitureHandling.Direction.Right);
            }
            else if (gridtoCheck is FurnitureGrid.LeftWall)
            {
                if (furniture.FurnitureSpriteLeft == null && (!furniture.SpriteCanBeFlipped || furniture.FurnitureSpriteRight == null)) check = false;
                furniture.RotateFurniture(FurnitureHandling.Direction.Left);
            }


            if(check == null) check = CheckFurniturePosition(row, column, gridtoCheck, furniture.Furniture);
            SetSlotValidity(row, column, gridtoCheck, furniture.Furniture, (bool)check);
            return (bool)check;
        }

        private void SetFurniture(int row, int column, FurnitureGrid grid, Furniture furniture)
        {
            Vector3Int furnitureSize = furniture.GetFurnitureSize();
            if (_controller != null)
            {
                FurnitureList list = _controller.FurnitureList;
                foreach (FurnitureListObject listObject in list.List)
                {
                    if (listObject.Name.Equals(furniture.Name))
                    {
                        foreach (Furniture furnitureInList in listObject.List)
                        {
                            if (furnitureInList.Id == furniture.Id)
                            {
                                furniture = furnitureInList;
                            }
                        }
                    }
                }
            }

            if (furnitureSize.x == 0) return;

            int startRow = row - (furnitureSize.y - 1);
            int endColumn = column + (furnitureSize.x - 1);

            for (int i = startRow; i <= row; i++)
            {
                for (int j = column; j <= endColumn; j++)
                {
                    // Ceiling furniture isn't set up here.
                    if (furniture.Place is FurniturePlacement.Ceiling) continue;
                    FurnitureSlot slot = GetSlot(furniture.Place, grid, i, j);
                    if (slot == null) continue;

                    if (furniture.Place is FurniturePlacement.FloorNonblock) slot.FurnitureNonBlock = furniture;
                    else slot.Furniture = furniture;
                }
            }
            if (furniture.Place is FurniturePlacement.Floor or FurniturePlacement.FloorByWall or FurniturePlacement.FloorNonblock)
            {
                FurnitureSlot slot = _floorSlots[row, column];
                GameObject furnitureObject = Instantiate(_furnitureRefrence.GetSoulHomeFurnitureObject(furniture.Name), slot.transform);
                FurnitureHandling handling = furnitureObject.GetComponent<FurnitureHandling>();
                handling.Furniture = furniture;
                handling.Position = new(column, row);
                handling.Slot = slot;
                handling.SetScale(row, grid, slot);
                handling.ResetFurniturePosition();
            }
            else if (furniture.Place is FurniturePlacement.Wall)
            {
                GameObject furnitureObject = Instantiate(_furnitureRefrence.GetSoulHomeFurnitureObject(furniture.Name), _backWallSlots[row, column].transform);
                FurnitureHandling handling = furnitureObject.GetComponent<FurnitureHandling>();
                handling.Furniture = furniture;
                handling.Position = new(column, row);
                FurnitureSlot slot = GetSlot(FurniturePlacement.Wall, grid, row, column);
                if (slot != null)
                {
                    handling.Slot = slot;
                    // The back wall scales by row, the side walls by column.
                    handling.SetScale(grid is FurnitureGrid.BackWall ? row : column, grid, slot);
                }
                handling.ResetFurniturePosition();
            }
        }
        public void MoveFurniture(int row, int column, FurnitureGrid grid, GameObject furniture, bool hover)
        {
            FurnitureHandling handling = furniture.GetComponent<FurnitureHandling>();
            FurniturePlacement place = handling.Furniture.Place;
            if (!hover) {
                Debug.Log("Set:"+row + ":" + column);
                Vector3Int furnitureSize = handling.GetFurnitureSize();
                Debug.Log("Set:" + furnitureSize.x + ":" + furnitureSize.y);
                int startRow;
                int endColumn;

                if (furnitureSize.x == 0) return;

                startRow = row - (furnitureSize.y - 1);
                endColumn = column + (furnitureSize.x - 1);

                for (int i = startRow; i <= row; i++)
                {
                    for (int j = column; j <= endColumn; j++)
                    {
                        FurnitureSlot slot = GetSlot(place, grid, i, j);
                        if (slot == null) continue;
                        if (place is FurniturePlacement.FloorNonblock) slot.TempFurnitureNonBlock = handling.Furniture;
                        else slot.TempFurniture = handling.Furniture;
                    }
                }
                FurnitureSlot tempSlot = handling.TempSlot;
                if (tempSlot != null)
                {

                    int prevRow = tempSlot.row;
                    int prevColumn = tempSlot.column;
                    if (place is FurniturePlacement.Floor or FurniturePlacement.FloorByWall or FurniturePlacement.Wall or FurniturePlacement.Ceiling)
                    {
                        if (tempSlot.TempRotated != handling.IsRotated)
                        furnitureSize = handling.GetFurnitureSizeRotated();
                    }
                    else if (place is FurniturePlacement.FloorNonblock)
                    {
                        if (tempSlot.TempRotatedNonBlock != handling.IsRotated)
                            furnitureSize = handling.GetFurnitureSizeRotated();
                    }


                    startRow = prevRow - (furnitureSize.y - 1);
                    endColumn = prevColumn + (furnitureSize.x - 1);
                    Debug.Log("StartRow:" + startRow + ", EndColumn:" + endColumn);
                    for (int i = startRow; i <= prevRow; i++)
                    {
                        for (int j = prevColumn; j <= endColumn; j++)
                        {
                            // A wall furniture is cleared from the wall it was on before.
                            FurnitureSlot slot = GetSlot(place, tempSlot.furnitureGrid, i, j);
                            if (slot == null) continue;
                            if (place is FurniturePlacement.FloorNonblock) slot.TempFurnitureNonBlock = null;
                            else slot.TempFurniture = null;
                        }
                    }
                }
                FurnitureSlot newTempSlot = GetSlot(place, grid, row, column);
                if (newTempSlot != null) handling.TempSlot = newTempSlot;
            }
            FurnitureSlot targetSlot = GetSlot(place, grid, row, column);
            if (targetSlot == null) return;

            furniture.transform.SetParent(targetSlot.transform);
            // Furniture on the left wall is positioned the other way around.
            handling.ResetFurniturePosition(place is FurniturePlacement.Wall && grid is FurnitureGrid.LeftWall);
            // Side wall furniture scales by column, everything else by row.
            bool sideWall = place is FurniturePlacement.Wall && grid is FurnitureGrid.RightWall or FurnitureGrid.LeftWall;
            handling.SetScale(sideWall ? column : row, grid, targetSlot);
        }

        public bool HandleFurniturePosition(RaycastHit2D[] hitArray, GameObject furniture, bool hover, Vector2 backupHit, bool useBackup)
        {
            if (!furniture.TryGetComponent(out FurnitureHandling furnitureInfo)) return false;

            foreach (RaycastHit2D hit2 in hitArray)
            {
                if (hit2.collider != null)
                {
                    //Debug.Log(hit2 +": Collider found," +hit2.transform.tag);
                    if (hit2.collider.TryGetComponent(out FurnitureSlot hitSlot))
                    {
                        //Debug.Log(hit2 + ": Slot found, Room "+ hit2.collider.transform.parent.parent.parent.GetComponent<RoomData>().RoomInfo.Id+
                        //    ", Slot " + hit2.collider.GetComponent<FurnitureSlot>().row +":"+ hit2.collider.GetComponent<FurnitureSlot>().column);
                        GameObject slot = hit2.collider.gameObject;
                        FurnitureGrid gridToCheck = FurnitureGrid.None;
                        if (slot.CompareTag("FloorFurnitureSlot") && furnitureInfo.Furniture.Place is FurniturePlacement.Floor or FurniturePlacement.FloorByWall or FurniturePlacement.FloorNonblock)
                            {
                                gridToCheck = FurnitureGrid.Floor;
                            }
                        else if (slot.CompareTag("WallFurnitureSlot") && furnitureInfo.Furniture.Place is FurniturePlacement.Wall)
                            {
                            gridToCheck = FurnitureGrid.BackWall;
                        }
                        else if (slot.CompareTag("RightWallFurnitureSlot") && furnitureInfo.Furniture.Place is FurniturePlacement.Wall)
                        {
                            gridToCheck = FurnitureGrid.RightWall;
                        }
                        else if (slot.CompareTag("LeftWallFurnitureSlot") && furnitureInfo.Furniture.Place is FurniturePlacement.Wall)
                        {
                            gridToCheck = FurnitureGrid.LeftWall;
                        }
                        else if (slot.CompareTag("CeilingFurnitureSlot") && furnitureInfo.Furniture.Place is FurniturePlacement.Ceiling)
                        {
                            gridToCheck = FurnitureGrid.Ceiling;
                        }
                        if (gridToCheck is not FurnitureGrid.None)
                        {
                            bool check = CheckFurniturePosition(hitSlot.row, hitSlot.column, gridToCheck, furnitureInfo, backupHit, useBackup);
                            if (check)
                            {
                                MoveFurniture(hitSlot.row, hitSlot.column, gridToCheck, furniture, hover);
                                return true;
                            }
                        }
                        else
                        {
                            ClearValidity();
                        }
                    }
                    else
                    {
                        ClearValidity();
                    }
                }
            }
            if (!hover)
            {
                /*if (furniture.GetComponent<FurnitureHandling>().TempSlot != null)
                ResetPosition(furniture, true);
                else if (furniture.GetComponent<FurnitureHandling>().Slot == null)
                {
                    Destroy(furniture);
                    return false;
                }*/
            }
            return false;
        }
        public void FreeFurnitureSlots(FurnitureHandling furniture, FurnitureSlot slot)
        {
            Debug.Log("Free:"+slot.row+":"+slot.column);
            Vector3Int furnitureSize;

            if (furniture.Furniture.IsRotated)
                furnitureSize = furniture.GetFurnitureSizeRotated();
            else
                furnitureSize = furniture.GetFurnitureSize();

            if (furnitureSize.x == 0) return;

            if (slot != null)
            {
                int prevRow = slot.row;
                int prevColumn = slot.column;

                int startRow;
                int endColumn;
                if (furnitureSize.x == 0 || furniture == null) return;
                startRow = prevRow - (furnitureSize.y - 1);
                endColumn = prevColumn + (furnitureSize.x - 1);

                for (int i = startRow; i <= prevRow; i++)
                {
                    for (int j = prevColumn; j <= endColumn; j++)
                    {
                        FurnitureSlot freedSlot = GetSlot(furniture.Furniture.Place, slot.furnitureGrid, i, j);
                        if (freedSlot == null) continue;
                        if (furniture.Furniture.Place is FurniturePlacement.FloorNonblock) freedSlot.FurnitureNonBlock = null;
                        else freedSlot.Furniture = null;
                    }
                }
            }

        }

        private void SetSlotValidity(int row, int column, FurnitureGrid grid, Furniture furniture, bool check)
        {
            Vector3Int furnitureSize = furniture.GetFurnitureSize();

            int startRow;
            int endColumn;

            if (furnitureSize.x == 0) return;

            if (_currentSlotValidity.Count > 0) ClearValidity();

            startRow = row - (furnitureSize.y - 1);
            endColumn = column + (furnitureSize.x - 1);

            for (int i = startRow; i <= row; i++)
            {
                if (grid is FurnitureGrid.Floor or FurnitureGrid.Ceiling)
                {
                    if (i < 0 || i >= _slotRows)
                    {
                        continue;
                    }
                }
                else if (grid is FurnitureGrid.BackWall or FurnitureGrid.RightWall or FurnitureGrid.LeftWall)
                {
                    if (i < 0 || i >= _backWallSlots.Rows)
                    {
                        continue;
                    }
                }

                for (int j = column; j <= endColumn; j++)
                {
                    if (grid is FurnitureGrid.Floor or FurnitureGrid.BackWall or FurnitureGrid.Ceiling)
                    {
                        if (j < 0 || j >= _slotColumns)
                        {
                            continue;
                        }
                    }
                    else if (grid is FurnitureGrid.RightWall or FurnitureGrid.LeftWall)
                    {
                        if (j < 0 || j >= _slotRows)
                        {
                            continue;
                        }
                    }
                    // Ceiling slots don't show validity.
                    if (furniture.Place is FurniturePlacement.Ceiling) continue;
                    FurnitureSlot slot = GetSlot(furniture.Place, grid, i, j);
                    if (slot == null) continue;
                    slot.SetValidity(check);
                    _currentSlotValidity.Add(slot);
                }
            }
        }

        public void ClearValidity()
        {
            foreach (FurnitureSlot slot in _currentSlotValidity)
            {
                slot.ClearValidity();
            }
            _currentSlotValidity.Clear();
        }

        public FurnitureSlot GetFurnitureSlot(FurnitureGrid grid,int row, int column)
        {
            return grid switch
            {
                FurnitureGrid.Floor => _floorSlots[row, column],
                FurnitureGrid.BackWall => _backWallSlots[row, column],
                FurnitureGrid.RightWall => _rightWallSlots[row, column],
                FurnitureGrid.LeftWall => _leftWallSlots[row, column],
                FurnitureGrid.Ceiling => _ceilingSlots[row, column],
                _ => null,
            };
        }

        public void SetFurnitureSlots(FurnitureHandling furniture)
        {
            FurnitureSlot slot = furniture.Slot;
            Furniture furnitureObject = furniture.Furniture;

            Vector3Int furnitureSize = furniture.GetFurnitureSize();

            if (furnitureSize.x == 0) return;

            if (slot != null)
            {
                int prevRow = slot.row;
                int prevColumn = slot.column;

                int startRow;
                int endColumn;

                startRow = prevRow - (furnitureSize.y - 1);
                endColumn = prevColumn + (furnitureSize.x - 1);

                for (int i = startRow; i <= prevRow; i++)
                {
                    for (int j = prevColumn; j <= endColumn; j++)
                    {
                        FurnitureSlot setSlot = GetSlot(furniture.Furniture.Place, slot.furnitureGrid, i, j);
                        if (setSlot == null) continue;
                        if (furniture.Furniture.Place is FurniturePlacement.FloorNonblock) setSlot.FurnitureNonBlock = furnitureObject;
                        else setSlot.Furniture = furnitureObject;
                    }
                }
            }

        }
        public void ResetPosition(GameObject furniture, bool temp)
        {
            FurnitureHandling handling = furniture.GetComponent<FurnitureHandling>();
            FurnitureSlot previousSlot = temp ? handling.TempSlot : handling.Slot;
            FurnitureSlot parentSlot = GetSlot(handling.Furniture.Place, previousSlot.furnitureGrid, previousSlot.row, previousSlot.column);
            if (parentSlot != null) furniture.transform.SetParent(parentSlot.transform);
            handling.SetScale();
        }
    }
}
