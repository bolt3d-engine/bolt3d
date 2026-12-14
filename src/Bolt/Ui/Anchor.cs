namespace Bolt.Ui;

/// <summary>The point of the screen a panel's position is measured from. On the right and bottom anchors, x and y
/// measure inward from the right and bottom edges; on the middle ones, they move the panel from the centre.</summary>
public enum Anchor
{
    TopLeft,
    Top,
    TopRight,
    Left,
    Center,
    Right,
    BottomLeft,
    Bottom,
    BottomRight,
}
