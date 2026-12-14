namespace Bolt.Blitz;

/// <summary>The line between the two halves of Bolt.Blitz. The compiling half (parsing aside: binding, expression trees,
/// the classes emitted for a program's storage, the command registry's reflection) needs run-time code generation and
/// carries <c>[RequiresDynamicCode]</c> and <c>[RequiresUnreferencedCode]</c> with <see cref="Message"/>; the runtime half,
/// which printed C# calls, carries neither, and the AOT analysers (<c>IsAotCompatible</c>) keep it so (docs/engine.md,
/// "The compiling half and the runtime half").</summary>
static class CompilingHalf
{
    public const string Message = "Compiling a Blitz program needs run-time code generation; exported apps use printed C#.";
}
