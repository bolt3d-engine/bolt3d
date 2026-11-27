namespace Bolt.Scene;

public sealed partial class World
{
    /// <summary>The quad meshes every sprite of this world draws.</summary>
    internal SpriteQuad SpriteQuads { get; } = new();

    /// <summary>Creates a sprite (Blitz3D's <c>CreateSprite</c>, bbblitz3d.cpp <c>bbCreateSprite</c>) under
    /// <paramref name="parent"/>, or at the root: full bright, view mode free, no texture, white.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Sprite CreateSprite(Entity? parent = null)
    {
        CheckNewParent(parent);
        var sprite = new Sprite(this) { Effects = MaterialEffects.FullBright };
        sprite.AttachTo(parent);
        return sprite;
    }

    /// <summary>
    /// Blitz3D's <c>LoadSprite</c> (bbblitz3d.cpp <c>bbLoadSprite</c>): <paramref name="path"/> loaded as
    /// <c>LoadTexture</c> does, through <see cref="Textures"/> (its filters, matched against <paramref name="path"/> as
    /// given, and its cache), then <see cref="CreateSprite(WorldTexture, TextureFlags, Entity?)"/>. The sprite is the
    /// size of any sprite, whatever the texture's size. Null when the file is missing or cannot be read, as Blitz3D
    /// returns 0.
    /// </summary>
    /// <param name="path">The image file.</param>
    /// <param name="flags">The texture flags asked for (Blitz3D's default 1, colour); they also choose the blend.</param>
    /// <param name="parent">The parent, or null for the root.</param>
    /// <param name="powerOfTwo">As <see cref="TextureLoader.Load"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Sprite? LoadSprite(string path, TextureFlags flags = TextureFlags.Color, Entity? parent = null, bool powerOfTwo = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckNewParent(parent);
        if (path.Length == 0) return null;
        WorldTexture texture;
        try
        {
            texture = Textures.Load(path, Textures.Filter(path, flags), powerOfTwo);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                       or NotSupportedException or (ArgumentException and not ArgumentNullException))
        {
            return null;
        }
        try
        {
            return CreateSprite(texture, flags, parent);
        }
        finally
        {
            texture.Free();   // the sprite holds it, as bbLoadSprite's local Texture goes out of scope
        }
    }

    /// <summary>
    /// What <see cref="LoadSprite"/> makes once the texture is loaded (bbblitz3d.cpp <c>bbLoadSprite</c> after the load):
    /// a sprite under <paramref name="parent"/>, or at the root, with <paramref name="texture"/> (frame 0) in layer 0,
    /// full bright, and the blend chosen from the flags the program asked for, <paramref name="flags"/> (not those the
    /// texture has after filters): <see cref="TextureFlags.Masked"/> gives <see cref="MaterialBlend.Replace"/> (drawn
    /// opaque and alpha tested), otherwise <see cref="TextureFlags.Alpha"/>
    /// gives <see cref="MaterialBlend.Alpha"/>, otherwise <see cref="MaterialBlend.Add"/>. The sprite takes its own
    /// reference to the texture: free the handle when done with it.
    /// </summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed, or the texture is gone.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Sprite CreateSprite(WorldTexture texture, TextureFlags flags, Entity? parent = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        CheckNewParent(parent);
        var sprite = new Sprite(this);
        try
        {
            sprite.SetTexture(texture);
        }
        catch
        {
            sprite.Free();
            throw;
        }
        sprite.Effects = MaterialEffects.FullBright;
        if ((flags & TextureFlags.Masked) != 0) sprite.Blend = MaterialBlend.Replace;
        else if ((flags & TextureFlags.Alpha) != 0) sprite.Blend = MaterialBlend.Alpha;
        else sprite.Blend = MaterialBlend.Add;
        sprite.AttachTo(parent);
        return sprite;
    }
}
