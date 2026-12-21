using System;
using System.Collections.Generic;

namespace PdfPixel.Memory;

/// <summary>
/// Values kept under keys up to a size, each with the bytes it holds. A value found is marked used; dropping sweeps the
/// values in turn, giving each one used since the last sweep passed it another round, so the values used longest ago go
/// first. A value acquired is never dropped until it is released as many times. The cache owns its values and disposes
/// those it drops.
/// </summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <typeparam name="TValue">The type of the values.</typeparam>
public sealed class PdfClockCache<TKey, TValue>
    where TKey : notnull
    where TValue : IDisposable
{
    private readonly Dictionary<TKey, int> _slotIndices = [];
    private readonly Stack<int> _freeSlots = [];
    private Slot[] _slots = [];
    private int _slotCount;
    private int _hand;

    /// <summary>
    /// Gets the bytes the values kept hold.
    /// </summary>
    public long Size { get; private set; }

    /// <summary>
    /// Gets the number of values kept.
    /// </summary>
    public int Count => _slotIndices.Count;

    /// <summary>
    /// Returns the value kept under <paramref name="key"/>, marked used, when there is one.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value kept, or the default when there is none.</param>
    public bool TryGetValue(TKey key, out TValue? value)
    {
        if (!_slotIndices.TryGetValue(key, out int slotIndex))
        {
            value = default;
            return false;
        }

        ref Slot slot = ref _slots[slotIndex];
        slot.Used = true;
        value = slot.Value;

        return true;
    }

    /// <summary>
    /// Returns the value kept under <paramref name="key"/>, marked used and acquired until <see cref="Release"/>, when
    /// there is one.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value kept, or the default when there is none.</param>
    public bool TryAcquire(TKey key, out TValue? value)
    {
        if (!_slotIndices.TryGetValue(key, out int slotIndex))
        {
            value = default;
            return false;
        }

        ref Slot slot = ref _slots[slotIndex];
        slot.Used = true;
        slot.AcquireCount++;
        value = slot.Value;

        return true;
    }

    /// <summary>
    /// Ends one acquisition of the value kept under <paramref name="key"/>, dropping it when none is left; a key the
    /// cache no longer keeps, after <see cref="Clear"/>, is ignored.
    /// </summary>
    /// <param name="key">The key.</param>
    public void Release(TKey key)
    {
        if (_slotIndices.TryGetValue(key, out int slotIndex))
        {
            ref Slot slot = ref _slots[slotIndex];
            slot.AcquireCount--;
        }
    }

    /// <summary>
    /// Keeps <paramref name="value"/>, holding <paramref name="size"/> bytes, under <paramref name="key"/>, marked used
    /// and, when <paramref name="acquire"/> is set, acquired until <see cref="Release"/>, first dropping the values used
    /// longest ago that keep it from fitting <paramref name="capacity"/> bytes; it is kept even when it alone exceeds the
    /// capacity. A value kept under the key before is disposed and its acquisitions carry over. The cache owns the value
    /// from now on.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="size">The bytes the value holds.</param>
    /// <param name="capacity">The bytes to keep at most, the value included.</param>
    /// <param name="acquire">Whether the value is acquired.</param>
    public void Set(TKey key, TValue value, long size, long capacity, bool acquire)
    {
        Trim(capacity - size);

        int acquireCount = acquire ? 1 : 0;

        if (_slotIndices.TryGetValue(key, out int slotIndex))
        {
            ref Slot slot = ref _slots[slotIndex];
            slot.Value.Dispose();
            Size -= slot.Size;
            acquireCount += slot.AcquireCount;
        }
        else
        {
            slotIndex = TakeFreeSlot();
            _slotIndices.Add(key, slotIndex);
        }

        _slots[slotIndex] = new Slot(key, value, size, acquireCount);
        Size += size;
    }

    /// <summary>
    /// Drops values, the ones used longest ago first, until those kept hold at most <paramref name="capacity"/> bytes or
    /// only acquired ones are left.
    /// </summary>
    private void Trim(long capacity)
    {
        int visitsLeft = 2 * _slotCount;

        while (Size > capacity && visitsLeft > 0)
        {
            if (_hand >= _slotCount)
            {
                _hand = 0;
            }

            ref Slot slot = ref _slots[_hand];

            if (!slot.IsOccupied || slot.AcquireCount > 0)
            {
                visitsLeft--;
            }
            else if (slot.Used)
            {
                slot.Used = false;
                visitsLeft--;
            }
            else
            {
                Drop(_hand);
                visitsLeft = 2 * _slotCount;
            }

            _hand++;
        }
    }

    /// <summary>
    /// Drops every value, acquired or not.
    /// </summary>
    public void Clear()
    {
        for (int slotIndex = 0; slotIndex < _slotCount; slotIndex++)
        {
            if (_slots[slotIndex].IsOccupied)
            {
                _slots[slotIndex].Value.Dispose();
            }
        }

        Array.Clear(_slots, 0, _slotCount);
        _slotIndices.Clear();
        _freeSlots.Clear();
        _slotCount = 0;
        _hand = 0;
        Size = 0;
    }

    private int TakeFreeSlot()
    {
        if (_freeSlots.Count > 0)
        {
            return _freeSlots.Pop();
        }

        if (_slotCount == _slots.Length)
        {
            Array.Resize(ref _slots, Math.Max(16, _slots.Length * 2));
        }

        _slotCount++;

        return _slotCount - 1;
    }

    private void Drop(int slotIndex)
    {
        ref Slot slot = ref _slots[slotIndex];
        slot.Value.Dispose();
        Size -= slot.Size;
        _slotIndices.Remove(slot.Key);
        slot = default;
        _freeSlots.Push(slotIndex);
    }

    private struct Slot
    {
        public Slot(TKey key, TValue value, long size, int acquireCount)
        {
            Key = key;
            Value = value;
            Size = size;
            AcquireCount = acquireCount;
            Used = true;
            IsOccupied = true;
        }

        public TKey Key { get; }

        public TValue Value { get; }

        public long Size { get; }

        public int AcquireCount { get; set; }

        public bool Used { get; set; }

        public bool IsOccupied { get; }
    }
}
