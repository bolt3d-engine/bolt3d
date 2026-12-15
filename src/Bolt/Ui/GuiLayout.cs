using System.Numerics;

namespace Bolt.Ui;

/// <summary>One open block of the GUI (a panel, row, column, grid or scroll region) and its cursor: where the next control goes. All
/// values are in GUI units. Disposing it closes the block.</summary>
internal sealed class GuiLayout : IDisposable
{
    internal enum Kind { Panel, Column, Row, Grid, Scroll }

    readonly Gui gui;
    Kind kind;
    float x0, y0, width, spacing;
    int columns, count;
    float cursorX, cursorY, rowHeight;

    public GuiLayout(Gui gui) => this.gui = gui;

    /// <summary>The block's name in error messages: a panel's id path, or the kind of block within it.</summary>
    public string Name { get; private set; } = "";

    /// <summary>The panel's id, or null for the other blocks.</summary>
    public string? PanelId { get; private set; }

    /// <summary>A panel's or a scroll region's rectangle; for the other blocks it is known when they close.</summary>
    public Rect Panel { get; private set; }

    public bool IsPanel => kind == Kind.Panel;

    public bool IsScroll => kind == Kind.Scroll;

    /// <summary>A scroll region's state, or null for the other blocks.</summary>
    public Gui.ScrollState? Scroll { get; private set; }

    /// <summary>A scroll region's id, or null for the other blocks.</summary>
    public string? ScrollId { get; private set; }

    /// <summary>A scroll region's class, or null.</summary>
    public string? Class { get; private set; }

    /// <summary>Opens a panel at a rectangle, its content laid out as a column inside the padding.</summary>
    public void StartPanel(string name, string id, Rect rect, float padding, float spacing)
    {
        Name = name;
        PanelId = id;
        Panel = rect;
        Scroll = null;
        ScrollId = null;
        Class = null;
        Start(Kind.Panel, rect.X + padding, rect.Y + padding, MathF.Max(0, rect.Width - 2 * padding), spacing, 1);
    }

    /// <summary>Opens a column, row or grid at a position with the width it may take.</summary>
    public void StartBlock(Kind kind, string name, float x, float y, float width, float spacing, int columns = 1)
    {
        Name = name;
        PanelId = null;
        Panel = default;
        Scroll = null;
        ScrollId = null;
        Class = null;
        Start(kind, x, y, width, spacing, columns);
    }

    /// <summary>Opens a scroll region at a rectangle; its content is laid out as a column of a width, from the
    /// region's top moved up by the scroll offset.</summary>
    public void StartScroll(string name, string id, string? cls, Rect region, float contentWidth, float spacing,
        Gui.ScrollState state)
    {
        Name = name;
        PanelId = null;
        Panel = region;
        Scroll = state;
        ScrollId = id;
        Class = cls;
        Start(Kind.Scroll, region.X, region.Y - state.Offset, contentWidth, spacing, 1);
    }

    void Start(Kind kind, float x, float y, float width, float spacing, int columns)
    {
        this.kind = kind;
        x0 = x;
        y0 = y;
        this.width = width;
        this.spacing = spacing;
        this.columns = Math.Max(1, columns);
        count = 0;
        cursorX = x;
        cursorY = y;
        rowHeight = 0;
    }

    float CellWidth => MathF.Max(0, (width - (columns - 1) * spacing) / columns);

    /// <summary>Where the next control would go and the width it may take, without placing anything.</summary>
    public (float X, float Y, float Width) Slot()
    {
        switch (kind)
        {
            case Kind.Row:
            {
                float x = count > 0 ? cursorX + spacing : cursorX;
                return (x, y0, MathF.Max(0, x0 + width - x));
            }
            case Kind.Grid:
            {
                int column = count % columns;
                float y = column == 0 && count > 0 ? cursorY + rowHeight + spacing : cursorY;
                return (x0 + column * (CellWidth + spacing), y, CellWidth);
            }
            default:
                return (x0, count > 0 ? cursorY + spacing : cursorY, width);
        }
    }

    /// <summary>Places a control of a natural size at the cursor and moves the cursor on. In a column (and a panel)
    /// the control takes the full width; in a row its natural width; in a grid its cell's width.</summary>
    public Rect Place(Vector2 natural)
    {
        var (x, y, slotWidth) = Slot();
        float h = MathF.Max(0, natural.Y);
        Rect rect;
        switch (kind)
        {
            case Kind.Row:
                rect = new Rect(x, y, MathF.Max(0, natural.X), h);
                cursorX = rect.Right;
                rowHeight = MathF.Max(rowHeight, h);
                break;
            case Kind.Grid:
                if (count % columns == 0 && count > 0)
                {
                    cursorY = y;
                    rowHeight = 0;
                }
                rect = new Rect(x, y, slotWidth, h);
                rowHeight = MathF.Max(rowHeight, h);
                break;
            default:
                rect = new Rect(x, y, slotWidth, h);
                cursorY = rect.Bottom;
                break;
        }
        count++;
        return rect;
    }

    /// <summary>The block's rectangle from what was placed in it: a row is as wide as its controls, a column, grid or
    /// scroll region's content as wide as it may be; each is as tall as its content.</summary>
    public Rect Used() => kind switch
    {
        Kind.Panel => Panel,
        Kind.Row => new Rect(x0, y0, cursorX - x0, rowHeight),
        Kind.Grid => new Rect(x0, y0, width, count == 0 ? 0 : cursorY + rowHeight - y0),
        _ => new Rect(x0, y0, width, cursorY - y0),
    };

    /// <summary>Closes the block. Blocks close innermost first.</summary>
    public void Dispose() => gui.Close(this);
}
