using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>A picture: part of a texture (all of it when <paramref name="source"/> is null). Its natural size is
    /// the source rectangle's size in GUI units, and it is drawn at that size from the left of its place. The class is
    /// kept for the theme; images take no theme keys yet.</summary>
    public void Image(Texture texture, Rect? source = null, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        if (frame == null)
            throw NotBegun();
        var part = source ?? new Rect(0, 0, texture.Width, texture.Height);
        var size = new Vector2(MathF.Abs(part.Width), MathF.Abs(part.Height));
        var rect = Place(size);
        painter.Image(texture, part, new Rect(rect.X, rect.Y, size.X, size.Y), 0);
    }

    /// <summary>An animated picture: one of the frames of a texture, the frame at
    /// <c>floor(time * fps) mod frames.Count</c> with the time of <see cref="GuiInput.Time"/>. It is laid out and
    /// drawn as <see cref="Image"/> with that frame.</summary>
    public void AnimImage(Texture texture, IReadOnlyList<Rect> frames, float fps, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0)
            throw new ArgumentException("An anim image needs at least one frame.", nameof(frames));
        Image(texture, frames[FrameAt(input.Time, fps, frames.Count)], cls);
    }
}
