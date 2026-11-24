using System.Runtime.CompilerServices;
using Sprache;

namespace Bolt.Blitz;

/// <summary>A parsed construct whose expression is built later, once names can be resolved.</summary>
internal sealed class Deferred : IPositionAware<Deferred>
{
    readonly Func<Context, Typed> build;
    readonly string file = "";
    readonly int line;
    readonly int column;

    public Deferred(string text, Func<Context, Typed> build, Declaration? declaration = null, IReadOnlyList<Deferred>? children = null)
    {
        Text = text;
        this.build = build;
        Declaration = declaration;
        Children = children ?? [];
    }

    Deferred(Deferred source, string file, int line, int column)
    {
        Text = source.Text;
        build = source.build;
        Declaration = source.Declaration;
        Children = source.Children;
        this.file = file;
        this.line = line;
        this.column = column;
    }

    /// <summary>S-expression form of the construct, names lower-cased.</summary>
    public string Text { get; }

    public SourcePosition Position => new(file, line, column);

    public Declaration? Declaration { get; }

    /// <summary>The statements nested in this one (loop, If and Select bodies), so declarations inside blocks can be found before building.</summary>
    public IReadOnlyList<Deferred> Children { get; }

    /// <summary>Runs the builder, which returns the typed code of the construct; exceptions pass through unchanged. Builders recurse into the constructs they contain, so when too
    /// little stack is left this throws a compile error at this construct instead of overflowing the stack.</summary>
    public Typed Build(Context context)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new BlitzCompileException(Children.Count > 0 ? "Statements nested too deeply" : "Expression too complex", Position);
        return build(context);
    }

    public Deferred SetPos(Position startPos, int length) => new(this, file, startPos.Line, startPos.Column);

    internal Deferred WithFile(string newFile) => new(this, newFile, line, column);
}

internal abstract record Declaration;

/// <param name="Position">Where the parameter is written (its type tag is checked there).</param>
/// <param name="VectorSize">For a Blitz array parameter (<c>p[3]</c>), its size expression.</param>
internal sealed record ParameterDeclaration(string Name, TypeTag Tag, Deferred? Default, SourcePosition Position = default, Deferred? VectorSize = null);

internal sealed record FunctionDeclaration(string Name, TypeTag Tag, IReadOnlyList<ParameterDeclaration> Parameters, IReadOnlyList<Deferred> Body, SourcePosition Position = default) : Declaration;

/// <param name="Position">Where the field is written (its type tag is checked there).</param>
/// <param name="Value">The value written after '=' (<c>Field a = 5</c>): compiled, then ignored, as in Blitz3D.</param>
internal sealed record FieldDeclaration(string Name, TypeTag Tag, Deferred? VectorSize, SourcePosition Position = default, Deferred? Value = null);

internal sealed record TypeDeclaration(string Name, IReadOnlyList<FieldDeclaration> Fields) : Declaration;

internal sealed record DimDeclaration(string Name, TypeTag Tag, int Rank) : Declaration;

internal sealed record LabelDeclaration(string Name) : Declaration;

internal sealed record ConstDeclaration(string Name, TypeTag Tag, Deferred Value) : Declaration;

/// <param name="VectorSize">For a Blitz array global (<c>Global v[3]</c>), its size expression.</param>
internal sealed record GlobalDeclaration(string Name, TypeTag Tag, Deferred? VectorSize = null) : Declaration;

internal sealed record DataDeclaration(IReadOnlyList<Deferred> Values) : Declaration;

internal sealed record IncludeDeclaration(string Path) : Declaration;
