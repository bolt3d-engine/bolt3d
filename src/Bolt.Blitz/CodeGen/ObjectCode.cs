using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds the code of Blitz objects (exprnode.cpp NewNode .. ObjectHandleNode, varnode.cpp FieldVarNode,
/// stmtnode.cpp ForEachNode, DeleteNode, DeleteEachNode, InsertNode) over the runtime's <see cref="BlitzObjects"/>. Every
/// dereference (a field, After, Before, Insert, For Each's next step) checks for Null and, where Blitz3D's debug build
/// does, for a deleted object, raising "Object does not exist". The calls are runtime calls: each needs what its argument
/// sequence needs and has effects.</summary>
static class ObjectCode
{
    /// <summary>New, First or Last of the Type named <paramref name="typeName"/> (a missing one is NewNode's, FirstNode's
    /// and LastNode's own text).</summary>
    public static Typed ListOperation(Context c, string word, string typeName, SourcePosition at)
    {
        var type = c.ResolveType(typeName, at, word == "first" ? "custom type name name not found" : "custom type name not found");
        var tag = TypeTag.Object(type.Name);
        var cls = c.ClrType(tag);
        var list = c.Storage.TypeList(type);
        Ex code = word switch
        {
            "new" => Ex.Call(RuntimeMembers.ObjectGeneric("New", cls), list, c.Storage.NewObject(type)),
            "first" => Ex.Call(RuntimeMembers.ObjectGeneric("First", cls), list),
            _ => Ex.Call(RuntimeMembers.ObjectGeneric("Last", cls), list),
        };
        return new Typed(code, tag) { Need = 1, Effects = true };
    }

    /// <summary>ObjectCastNode: <c>Object.T handle</c>, the object with that handle if it is a T, else Null.</summary>
    public static Typed FromHandle(Context c, string typeName, Typed handle, SourcePosition at)
    {
        var h = Conversions.To(handle, TypeTag.Int, at, c);
        var type = c.ResolveType(typeName, at, "custom type name not found");
        var tag = TypeTag.Object(type.Name);
        var (need, _) = EvaluationOrder.Order([h, new Typed(Ex.Constant(0), TypeTag.Int)]);
        return new Typed(Ex.Call(RuntimeMembers.ObjectGeneric("FromHandle", c.ClrType(tag)), c.Storage.TypeList(type), h.Expression), tag)
            { Need = need, Effects = true };
    }

    /// <summary>ObjectHandleNode: the object's handle, 0 for Null or a deleted object.</summary>
    public static Typed Handle(Typed obj, SourcePosition at)
    {
        if (obj.Type.Kind != BlitzKind.Object) throw new BlitzCompileException("'ObjectHandle' must be used with an object", at);
        return new Typed(Ex.Call(RuntimeMembers.ObjectHandle, obj.Expression), TypeTag.Int) { Need = obj.Need, Effects = true };
    }

    /// <summary>AfterNode, BeforeNode: the next or previous live object (a deleted one has neighbours too), or Null.</summary>
    public static Typed Neighbour(Context c, string word, Typed obj, SourcePosition at)
    {
        var after = word == "after";
        if (BlitzType.IsNull(obj.Type))
            throw new BlitzCompileException(after ? "'After' cannot be used on 'Null'" : "'Before' cannot be used with 'Null'", at);
        if (obj.Type.Kind != BlitzKind.Object)
            throw new BlitzCompileException(after ? "'After' must be used with a custom type object" : "'Before' must be used with a custom type object", at);
        var method = RuntimeMembers.ObjectGeneric(after ? "After" : "Before", c.ClrType(obj.Type));
        return new Typed(Ex.Call(method, obj.Expression), obj.Type) { Need = obj.Need, Effects = true };
    }

    /// <summary>FieldVarNode: a field of the object, readable and (through <see cref="Typed.Store"/>) writable. The object
    /// is checked first (Null or deleted: "Object does not exist"). A field read needs what the object expression needs
    /// and has effects (<see cref="EvaluationOrder"/>).</summary>
    public static Typed Field(Context c, Typed obj, string name, SourcePosition at)
    {
        if (obj.Type is not { Kind: BlitzKind.Object, TypeName: { } typeName }) throw new BlitzCompileException("Variable must be a Type", at);
        var type = c.ResolveType(typeName, at);
        var field = Context.ResolveField(type, name, at);
        var live = Ex.Call(RuntimeMembers.ObjectGeneric("Live", c.ClrType(obj.Type)), obj.Expression);
        var access = c.Storage.ObjectField(live, type, field);
        var need = obj.Need;
        return new Typed(access, field.Tag) { Need = need, Effects = true, Store = value => Store(c, access, field.Tag, need, obj.Effects, value) };
    }

    /// <summary>VarNode::store into a field: the value (already converted) and the field's address in Blitz3D's order
    /// (<see cref="EvaluationOrder.ValueFirst"/>). The CLR evaluates the object, then the value; when the value must come
    /// first and either can be observed, the value is stored in a temporary first.</summary>
    static Typed Store(Context c, Ex access, TypeTag type, int need, bool objectEffects, Typed value)
    {
        var v = value.Expression;
        if (EvaluationOrder.ValueFirst(type.Kind, value.Need, need) && v is not ConstantExpression && (value.Effects || objectEffects))
        {
            var stored = c.Temporary(v.Type);
            return Typed.Statement(Ex.Block(typeof(void), Ex.Assign(stored, v), Ex.Assign(access, stored)));
        }
        return Typed.Statement(Ex.Assign(access, v));
    }

    /// <summary>DeleteNode: Null or an already deleted object does nothing.</summary>
    public static Typed Delete(Typed obj, SourcePosition at)
    {
        if (obj.Type.Kind != BlitzKind.Object) throw new BlitzCompileException("Can't delete non-Newtype", at);
        return Typed.Statement(Ex.Call(RuntimeMembers.ObjectDelete, obj.Expression));
    }

    /// <summary>DeleteEachNode.</summary>
    public static Typed DeleteEach(Context c, string typeName, SourcePosition at)
    {
        var type = c.ResolveType(typeName, at, "Specified name is not a NewType name");
        return Typed.Statement(Ex.Call(RuntimeMembers.ObjectDeleteEach, c.Storage.TypeList(type)));
    }

    /// <summary>InsertNode: both objects of one Type, evaluated in Blitz3D's argument order; Null is "Object does not
    /// exist", an object inserted next to itself stays.</summary>
    public static Typed Insert(Context c, Typed a, Typed b, bool before, SourcePosition at)
    {
        if (a.Type.Kind != BlitzKind.Object || b.Type.Kind != BlitzKind.Object) throw new BlitzCompileException("Illegal expression type", at);
        if (a.Type != b.Type) throw new BlitzCompileException("Objects types are differnt", at); // sic, stmtnode.cpp
        var (first, values, _) = EvaluationOrder.Arguments([a, b], c.Temporary);
        Ex call = Ex.Call(RuntimeMembers.ObjectInsert, values[0], values[1], Ex.Constant(before));
        return Typed.Statement(first.Count == 0 ? call : Ex.Block(typeof(void), first.Append(call)));
    }

    /// <summary>ForEachNode::semant and translate: var = First; if Null goto exit; loop: body; [Next's id]; var = the live
    /// object after var (a deleted current object still leads on); if not Null goto loop; exit. The variable may be any
    /// object variable of the Type (an array element or a field too).</summary>
    public static Typed ForEach(Context c, Typed variable, string typeName, Func<Context, (Ex Body, LabelTarget Exit)> body,
        Func<Typed, Typed, Typed> assign, SourcePosition at, SourcePosition next)
    {
        if (variable.Type.Kind != BlitzKind.Object || BlitzType.IsNull(variable.Type))
            throw new BlitzCompileException("Index variable is not a NewType", at);
        var type = c.ResolveType(typeName, at, "Type name not found");
        var tag = TypeTag.Object(type.Name);
        if (tag != variable.Type) throw new BlitzCompileException("Type mismatch", at);
        var (code, exit) = body(c);

        var cls = c.ClrType(tag);
        var current = c.Temporary(cls);
        var first = Ex.Call(RuntimeMembers.ObjectGeneric("First", cls), c.Storage.TypeList(type));
        var after = Ex.Call(RuntimeMembers.ObjectGeneric("EachNext", cls), variable.Expression);
        Ex Store() => assign(variable, new Typed(current, tag)).Expression;
        var loop = Ex.Label("each");
        return Typed.Statement(Ex.Block(typeof(void),
            Ex.Assign(current, first),
            Store(),
            Ex.IfThen(Ex.ReferenceEqual(current, Ex.Constant(null, cls)), Ex.Goto(exit)),
            Ex.Label(loop),
            code,
            c.StatementAt(next),
            Ex.Assign(current, after),
            Store(),
            Ex.IfThen(Ex.ReferenceNotEqual(current, Ex.Constant(null, cls)), Ex.Goto(loop)),
            Ex.Label(exit)));
    }
}
