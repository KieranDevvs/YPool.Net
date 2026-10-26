using System.Collections.Generic;
namespace YPool.Client.Toolkit;

/// <summary>
/// <c>y.utils.Sort</c>: a comparison plus a binary search and Java's own quicksort over a list. The quicksort is
/// not stable, and the order it leaves equal items in is part of the behaviour, so it is kept exactly.
/// </summary>
public abstract class Sort<T>
    where T : class
{
    /// <summary>
    /// Java <c>binarySearch</c>: the index of <paramref name="item"/> itself if the search meets it, otherwise
    /// the index at which it would be inserted.
    /// </summary>
    public int BinarySearch(List<T> items, T item)
    {
        var low = 0;
        var high = items.Count;

        if (items.Count == 0)
        {
            return 0;
        }

        while (low < high)
        {
            var middle = (low + high) / 2;
            var other = items[middle];

            if (ReferenceEquals(other, item))
            {
                return middle;
            }

            if (Compare(item, other) > 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    public abstract int Compare(T first, T second);

    public void QuickSort(List<T> items) => QuickSort(items, 0, items.Count - 1);

    public void QuickSort(List<T> items, int low, int high)
    {
        if (high <= low)
        {
            return;
        }

        var left = low;
        var right = high;
        var pivot = items[(low + high) / 2];

        while (left <= right)
        {
            while (left < high && Compare(pivot, items[left]) > 0)
            {
                left++;
            }

            while (right > low && Compare(pivot, items[right]) < 0)
            {
                right--;
            }

            if (left <= right)
            {
                (items[left], items[right]) = (items[right], items[left]);
                left++;
                right--;
            }
        }

        QuickSort(items, low, right);
        QuickSort(items, left, high);
    }
}
