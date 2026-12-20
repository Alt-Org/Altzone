using System.Collections;
using System.Collections.Generic;
using Altzone.Scripts.Model.Poco.Game;
using UnityEngine;

namespace MenuUI.Scripts.SoulHome
{
    public class FurnitureSlot : MonoBehaviour
    {
        // Everything serialized here is set when the slots are generated into the room prefab, see RoomData.GenerateFurnitureSlots.
        public int row;
        public int column;
        public FurnitureGrid furnitureGrid;
        [SerializeField] private RoomData _roomData;
        public float height;
        public float width;
        private Furniture furniture;
        private Furniture _furnitureNonBlock;
        private bool _rotated;
        private bool _rotatedNonBlock;
        private Furniture tempFurniture;
        private Furniture _tempFurnitureNonBlock;
        private bool _tempRotated;
        private bool _tempRotatedNonBlock;
        private bool _ladder = false;

        // The validity highlight is a mesh in the shape of the slot's collider, made the first time it's shown
        [SerializeField] private Material _validityMaterial;
        private MeshRenderer _validityRenderer;
        private Mesh _validityMesh;
        private Color[] _validityColors;
        private static readonly Color s_validColor = new(0, 1, 0, 0.3f);
        private static readonly Color s_invalidColor = new(1, 0, 0, 0.3f);

        public Furniture Furniture { get => furniture;
            set
            {
                furniture = value;
                if (value == null) _rotated = false;
                else _rotated = value.IsRotated;
                TempFurniture = value;
            }
        }
        public Furniture TempFurniture { get => tempFurniture;
            set
            {
                tempFurniture = value;
                if(value == null)_tempRotated = false;
                else _tempRotated = value.IsRotated;
            }
        }
        public Furniture FurnitureNonBlock { get => _furnitureNonBlock;
            set
            {
                _furnitureNonBlock = value;
                if (value == null) _rotatedNonBlock = false;
                else _rotatedNonBlock = value.IsRotated;
                TempFurnitureNonBlock = value;
            }
        }
        public Furniture TempFurnitureNonBlock { get => _tempFurnitureNonBlock;
            set
            {
                _tempFurnitureNonBlock = value;
                if (value == null) _tempRotatedNonBlock = false;
                else _tempRotatedNonBlock = value.IsRotated;
            }
        }
        public bool Rotated { get => _rotated;}
        public bool TempRotated { get => _tempRotated;}
        public bool RotatedNonBlock { get => _rotatedNonBlock; }
        public bool TempRotatedNonBlock { get => _tempRotatedNonBlock;}
        public bool Ladder { get => _ladder; set => _ladder = value; }
        public RoomData RoomData { get => _roomData;}
        // The room id is only known when the room is loaded, so it's read from the room instead of being stored in the slot.
        public int roomId => _roomData != null && _roomData.RoomInfo != null ? _roomData.RoomInfo.Id : -1;
        // The same for every slot of every room, see RoomData.SlotMaxGrowthPercentage.
        public float maxDepthScale => RoomData.SlotMaxGrowthPercentage;
        // What the slot's row is divided by in the furniture's depth scaling, see RoomData.GetDepthScaleDivisor.
        public float depthScaleDivisor => _roomData.GetDepthScaleDivisor(furnitureGrid);

        /// <summary>
        /// Sets up the slot when it's generated. colliderPoints is the slot's area in its own local space,
        /// neighbouring slots share their edges so the slots together have smooth edges.
        /// </summary>
        public void InitializeSlot(RoomData room, int row, int column, FurnitureGrid furnitureGrid, float width, float height, Vector2[] colliderPoints)
        {
            this.row = row;
            this.column = column;
            this.furnitureGrid = furnitureGrid;
            _roomData = room;
            this.width = width;
            this.height = height;
            // The slot prefab's collider is already enabled with one path and no offset, only the shape is set here.
            GetComponent<PolygonCollider2D>().SetPath(0, colliderPoints);
        }

        public void SetValidity(bool validity)
        {
            if (_validityRenderer == null) CreateValidityHighlight();
            System.Array.Fill(_validityColors, validity ? s_validColor : s_invalidColor);
            _validityMesh.colors = _validityColors;
            _validityRenderer.gameObject.SetActive(true);
        }
        public void ClearValidity()
        {
            if (_validityRenderer != null) _validityRenderer.gameObject.SetActive(false);
        }

        private void CreateValidityHighlight()
        {
            Vector2[] points = GetComponent<PolygonCollider2D>().GetPath(0);
            Vector3[] vertices = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++) vertices[i] = points[i];
            // The slot areas are convex, so a triangle fan from the first corner covers them.
            int[] triangles = new int[Mathf.Max(points.Length - 2, 0) * 3];
            for (int i = 0; i < points.Length - 2; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            _validityMesh = new Mesh { name = "ValidityHighlight", vertices = vertices, triangles = triangles };
            _validityColors = new Color[points.Length];

            GameObject highlight = new("ValidityHighlight");
            highlight.transform.SetParent(transform, false);
            highlight.AddComponent<MeshFilter>().sharedMesh = _validityMesh;
            _validityRenderer = highlight.AddComponent<MeshRenderer>();
            _validityRenderer.sharedMaterial = _validityMaterial;
            _validityRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _validityRenderer.receiveShadows = false;
            // Set here because the room id isn't known when the slot is generated.
            _validityRenderer.sortingOrder = roomId * 1000 + 901;
        }

        private void OnDestroy()
        {
            if (_validityMesh != null) Destroy(_validityMesh);
        }
    }
}
