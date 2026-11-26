namespace Bolt.SideBySide;

/// <summary>One scene of the page: its name, the Blitz source that drew it, the three pictures as BMP file bytes
/// (24-bit, as Blitz3D's SaveBuffer and Bolt write them; null when there is none) and an optional note.</summary>
public sealed record SceneRow(string Name, string Source, byte[]? Blitz3D, byte[]? BoltVertex, byte[]? BoltPixel, string? Note);
