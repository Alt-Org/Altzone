using System;
using UnityEngine;

namespace MenuUI.Scripts.SoulHome
{
    /// <summary>
    /// A grid of FurnitureSlot indexed [row, column] that Unity can serialize, so the slots made by
    /// RoomData.GenerateFurnitureSlots can be saved into the room prefab.
    /// </summary>
    [Serializable]
    public class FurnitureSlotGrid
    {
        [SerializeField] private int _rows;
        [SerializeField] private int _columns;
        [SerializeField] private FurnitureSlot[] _slots;

        public FurnitureSlotGrid(int rows, int columns)
        {
            _rows = rows;
            _columns = columns;
            _slots = new FurnitureSlot[rows * columns];
        }

        public int Rows => _rows;
        public int Columns => _columns;

        public FurnitureSlot this[int row, int column]
        {
            get => _slots[Index(row, column)];
            set => _slots[Index(row, column)] = value;
        }

        // True when the grid has this size and every slot in it exists
        public bool IsComplete(int rows, int columns)
        {
            if (_slots == null || _rows != rows || _columns != columns || _slots.Length != rows * columns) return false;
            foreach (FurnitureSlot slot in _slots)
            {
                if (slot == null) return false;
            }
            return true;
        }

        private int Index(int row, int column)
        {
            if (row < 0 || row >= _rows || column < 0 || column >= _columns)
                throw new IndexOutOfRangeException($"Slot [{row}, {column}] is outside the {_rows}x{_columns} grid.");
            return row * _columns + column;
        }
    }
}
