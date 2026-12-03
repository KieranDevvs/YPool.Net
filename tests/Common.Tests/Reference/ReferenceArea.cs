namespace YPool.Common.Tests.Reference;

/// <summary>
/// A rectangle of the table (<c>FixedRectangle</c>, or <c>YRectangle</c> in whole pixels): the right and bottom edges
/// are outside it.
/// </summary>
public readonly record struct ReferenceArea(double Left, double Top, double Width, double Height)
{
    public bool Contains(double x, double y) => x >= Left && x - Left < Width && y >= Top && y - Top < Height;
}
