namespace Bolt.Scene.Loading;

/// <summary>
/// bbblitz3d.cpp <c>collapseMesh</c>, what <c>LoadMesh</c> makes of a loaded tree: every model's mesh, children before
/// their parent (each child's subtree in turn, depth first), moved by that model's world transform (coordinates by the
/// transform, normals by its cofactor matrix, not normalized: meshmodel.cpp <c>transform</c>) and appended to one new
/// model with Blitz3D's merge (<see cref="MeshOps.AddMesh"/>: a surface joins the first surface that draws alike).
/// </summary>
internal static class MeshCollapse
{
    /// <summary>A new model under <paramref name="parent"/> holding <paramref name="tree"/>'s meshes; the tree is
    /// freed. When it fails nothing is left: the new model is freed too.</summary>
    public static Model Collapse(World world, Entity tree, Entity? parent)
    {
        try
        {
            var model = world.CreateModel(parent);
            try
            {
                Add(model, tree);
            }
            catch
            {
                model.Free();
                throw;
            }
            return model;
        }
        finally
        {
            tree.Free();
        }
    }

    static void Add(Model into, Entity e)
    {
        // Recursive, once per level, like entity operations (posing, invalidating, freeing). What keeps them safe is
        // the formats' depth caps, which refuse deeper files: .x 256 (XParser.MaxObjectDepth), .3ds 256
        // (Loader3ds.MaxDepth), .b3d 256 (LoaderB3d.MaxDepth).
        foreach (var child in e.Children)
            Add(into, child);
        if (e is Model m)
        {
            MeshOps.Transform(m.Mesh, m.WorldTform);
            MeshOps.Add(m.Mesh, into.Mesh);
        }
    }
}
