using System;

namespace GwentRankSecretService;

internal readonly struct CardGridLayout
{
    public const float Gap = 6f;
    public const float CardAspect = 0.65625f;

    public readonly int Count;
    public readonly int Rows;
    public readonly int ColumnCount;
    public readonly int VisibleRowCount;
    public readonly float CellWidth;
    public readonly float CellHeight;
    public readonly float TotalWidth;
    public readonly float TotalHeight;
    public readonly float GridWidth;
    public readonly float GridHeight;
    public readonly float VerticalOffset;
    public readonly float MaxScroll;

    private CardGridLayout(
        int count,
        int rows,
        int columns,
        int visibleRows,
        float cellWidth,
        float cellHeight,
        float totalWidth,
        float totalHeight,
        float gridWidth,
        float gridHeight,
        float verticalOffset,
        float maxScroll)
    {
        Count = count;
        Rows = rows;
        ColumnCount = columns;
        VisibleRowCount = visibleRows;
        CellWidth = cellWidth;
        CellHeight = cellHeight;
        TotalWidth = totalWidth;
        TotalHeight = totalHeight;
        GridWidth = gridWidth;
        GridHeight = gridHeight;
        VerticalOffset = verticalOffset;
        MaxScroll = maxScroll;
    }

    public static CardGridLayout Calculate(int count, float gridWidth, float gridHeight)
    {
        return Calculate(count, gridWidth, gridHeight, 5, 5);
    }

    public static CardGridLayout Calculate(int count, float gridWidth, float gridHeight, int columns, int visibleRows)
    {
        // The viewport always shows five rows. Extra rows do not shrink the cards;
        // they are reached by scrolling the grid vertically.
        columns = Math.Max(1, columns);
        visibleRows = Math.Max(1, visibleRows);
        int rows = Math.Max(visibleRows, (count + columns - 1) / columns);
        float cellHeight = (gridHeight - (visibleRows - 1) * Gap) / visibleRows;
        float cellWidth = cellHeight * CardAspect;

        if (cellWidth * columns + (columns - 1) * Gap > gridWidth)
        {
            cellWidth = (gridWidth - (columns - 1) * Gap) / columns;
            cellHeight = cellWidth / CardAspect;
        }

        float totalWidth = columns * cellWidth + (columns - 1) * Gap;
        float totalHeight = rows * cellHeight + (rows - 1) * Gap;
        float maxScroll = Math.Max(0f, totalHeight - gridHeight);
        float verticalOffset = maxScroll > 0f ? 0f : Math.Max(0f, (gridHeight - totalHeight) * 0.5f);

        return new CardGridLayout(
            count,
            rows,
            columns,
            visibleRows,
            cellWidth,
            cellHeight,
            totalWidth,
            totalHeight,
            gridWidth,
            gridHeight,
            verticalOffset,
            maxScroll);
    }

    public void GetCardTopLeft(int index, float scrollOffset, out float x, out float y)
    {
        int column = index % ColumnCount;
        int row = index / ColumnCount;
        x = (GridWidth - TotalWidth) * 0.5f + column * (CellWidth + Gap);
        y = VerticalOffset + row * (CellHeight + Gap) - scrollOffset;
    }
}
