using System.Reflection;
using System.Text;
using Bolt.Blitz;

namespace Bolt.Export;

/// <summary>Prints a program's storage as C#: one class per Blitz Type, and the static fields of <c>P</c> with
/// <c>P.NewRun()</c>, which readies them for a run as <see cref="ProgramStorage.NewInstance"/> readies a new instance of
/// the emitted program class; and the debugger's tables of a program printed in debug mode. Fields have no initialisers,
/// so <c>P</c> has no static constructor: everything is set by <c>NewRun</c>, at the start of every run.
///
/// The emitted program class also holds one delegate per function; printed functions are static methods of <c>P</c>,
/// called by name (a tree reads a function's field only to invoke it, see <see cref="ExpressionPrinter"/>), so they get
/// no field.</summary>
internal sealed class StoragePrinter(Names names, StringBuilder output)
{
    const string Indent = "    ";

    readonly ExpressionPrinter values = new(names, output);

    ProgramStorage Storage => names.Storage ?? throw new InvalidOperationException("a program is printed with its storage");

    /// <summary>A sealed class per Blitz Type, deriving from <see cref="BlitzObject"/>, with a public field per Blitz field
    /// in declaration order, typed as the emitted class's field is, and the overrides that clear its reference fields
    /// (for Delete) and give its values (for Str) without reflection.</summary>
    public void TypeClasses()
    {
        foreach (var (emitted, type) in Storage.TypeOf)
        {
            var fields = type.Members.Select(member => (Member: member,
                Field: emitted.GetField(member.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                       ?? throw new InvalidOperationException($"field '{member.Name}' of '{type.Name}' not emitted"))).ToList();
            output.Append("public sealed class ").Append(names.TypeClass(type)).Append(" : global::Bolt.Blitz.BlitzObject").AppendLine();
            output.AppendLine("{");
            foreach (var (member, field) in fields)
                output.Append(Indent).Append("public ").Append(names.Type(field.FieldType)).Append(' ').Append(names.Field(member)).Append(';').AppendLine();
            output.AppendLine();
            output.Append(Indent).AppendLine("protected override bool ClearFields()");
            output.Append(Indent).AppendLine("{");
            foreach (var (member, field) in fields.Where(f => !f.Field.FieldType.IsValueType))
                output.Append(Indent).Append(Indent).Append(names.Field(member)).Append(" = null;").AppendLine();
            output.Append(Indent).Append(Indent).AppendLine("return true;");
            output.Append(Indent).AppendLine("}");
            output.AppendLine();
            // As ProgramStorage's ValuesByShape: a null that is not an object field (a Blitz array) gives "???", not "[NULL]".
            output.Append(Indent).Append("protected override object[] FieldValues() => new object[] { ");
            output.AppendJoin(", ", fields.Select(f =>
                f.Field.FieldType.IsValueType || typeof(BlitzObject).IsAssignableFrom(f.Field.FieldType)
                    ? names.Field(f.Member)
                    : $"(object){names.Field(f.Member)} ?? new object()"));
            output.AppendLine(" };");
            output.AppendLine("}");
            output.AppendLine();
        }
    }

    /// <summary>The static fields of <c>P</c>: each global, each Dim array's elements and scales, each Type's list and the
    /// Data reader, in the order of the emitted program class, none with an initialiser.</summary>
    public void Fields()
    {
        var storage = Storage;
        foreach (var (field, global) in storage.GlobalOf) Field(field.FieldType, names.Global(global));
        foreach (var (field, (array, scale)) in storage.ArrayOf) Field(field.FieldType, names.Array(array, scale));
        foreach (var (field, type) in storage.ListOf) Field(field.FieldType, names.List(type));
        Field(storage.DataField.FieldType, names.Data);
    }

    void Field(Type type, string name) =>
        output.Append(Indent).Append("public static ").Append(names.Type(type)).Append(' ').Append(Member(name)).Append(';').AppendLine();

    /// <summary><c>P.NewRun()</c>: every global 0, 0.0, "" or Null and every Blitz array global new elements, every Dim
    /// array empty with its scales 0, every Type's list new and empty, all sharing the run's new object handles, and a
    /// Data reader at the first of <paramref name="dataValues"/>.</summary>
    public void NewRun(object[] dataValues)
    {
        var storage = Storage;
        output.Append(Indent).AppendLine("public static void NewRun()");
        output.Append(Indent).AppendLine("{");
        var body = Indent + Indent;
        foreach (var (field, global) in storage.GlobalOf)
        {
            output.Append(body).Append(Member(names.Global(global))).Append(" = ");
            if (field.FieldType == typeof(string)) output.Append("\"\"");
            else if (global.Tag.Vector is { } vector)
                output.Append("B.NewArray<").Append(names.Type(field.FieldType.GetElementType()!)).Append(">(").Append(vector.Length).Append(')');
            else output.Append("default");
            output.AppendLine(";");
        }
        foreach (var (field, (array, scale)) in storage.ArrayOf)
        {
            output.Append(body).Append(Member(names.Array(array, scale))).Append(" = ");
            if (scale < 0) output.Append("new ").Append(names.Type(field.FieldType.GetElementType()!)).Append("[0]");
            else output.Append('0');
            output.AppendLine(";");
        }
        if (storage.ListOf.Count > 0)
        {
            output.Append(body).AppendLine("var handles = new global::Bolt.Blitz.BlitzObjectHandles();");
            foreach (var type in storage.ListOf.Values)
                output.Append(body).Append(Member(names.List(type))).AppendLine(" = new global::Bolt.Blitz.BlitzObjectList(handles);");
        }
        output.Append(body).Append(Member(names.Data)).Append(" = new global::Bolt.Blitz.BlitzData(new object[] {");
        for (var k = 0; k < dataValues.Length; k++)
        {
            output.Append(k % 16 == 0 ? "\n" + body + Indent : " ");
            output.Append(values.Literal(dataValues[k], dataValues[k].GetType())).Append(',');
        }
        output.Append(dataValues.Length > 0 ? "\n" + body : " ").AppendLine("});");
        output.Append(Indent).AppendLine("}");
    }

    /// <summary>What the debugger shows, as a <see cref="PrintedDebug"/>: the name of each scope, the parameters and locals
    /// of each, and the globals then the Dim arrays, each read from its field of <c>P</c>.</summary>
    public string DebugTables(DebugTables tables)
    {
        var storage = Storage;
        // The order of ProgramStorage.DebugGlobals: the globals as declared, then the Dim arrays' elements.
        var reads = storage.GlobalOf.Values.Select(names.Global)
            .Concat(storage.ArrayOf.Where(a => a.Value.Scale < 0).Select(a => names.Array(a.Value.Array, -1))).ToList();
        if (reads.Count != tables.Globals.Count)
            throw new InvalidOperationException($"the debugger shows {tables.Globals.Count} globals, the storage has {reads.Count}");
        const string local = "(string, global::Bolt.Blitz.TypeTag)";
        const string argument = Indent + Indent + Indent, element = argument + Indent;
        var text = new StringBuilder("new global::Bolt.Blitz.PrintedDebug(\n");
        text.Append(argument).Append("new string[] { ").AppendJoin(", ", tables.ScopeNames.Select(Text)).Append(" },\n");
        text.Append(argument).Append("new ").Append(local).Append("[][] {");
        foreach (var scope in tables.Locals)
            text.Append('\n').Append(element).Append("new ").Append(local).Append("[] { ")
                .AppendJoin(", ", scope.Select(l => $"({Text(l.Name)}, {Tag(l.Tag)})")).Append(" },");
        text.Append('\n').Append(argument).Append("},\n");
        text.Append(argument).Append("new (string, global::Bolt.Blitz.TypeTag, global::System.Func<object>)[] {");
        for (var k = 0; k < reads.Count; k++)
            text.Append('\n').Append(element).Append($"({Text(tables.Globals[k].Name)}, {Tag(tables.Globals[k].Tag)}, () => {reads[k]}),");
        text.Append('\n').Append(argument).Append('}');
        return text.Append(')').ToString();
    }

    string Text(string text) => values.Literal(text, typeof(string));

    /// <summary>A <see cref="TypeTag"/> as C# builds it.</summary>
    string Tag(TypeTag tag) => tag.Vector is { } vector
        ? $"global::Bolt.Blitz.TypeTag.VectorOf({Tag(vector.Element)}, {vector.Length})"
        : $"new global::Bolt.Blitz.TypeTag(global::Bolt.Blitz.BlitzKind.{tag.Kind}, {(tag.TypeName is null ? "null" : Text(tag.TypeName))})";

    /// <summary>The name a member of <c>P</c> is declared by: its name in printed code without <c>P.</c>.</summary>
    internal static string Member(string name) =>
        name.StartsWith("P.", StringComparison.Ordinal) ? name[2..] : throw new InvalidOperationException($"{name} is not a member of P");
}
