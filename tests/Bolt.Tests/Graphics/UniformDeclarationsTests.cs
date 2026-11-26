namespace Bolt.Tests.Graphics;

public class UniformDeclarationsTests
{
    [Theory]
    [InlineData("#if A\nuniform vec4 uList[4];\n#else\nuniform vec4 uList[8];\n#endif\n")]
    [InlineData("#if A\nuniform vec4 uList[8];\n#else\nuniform vec4 uList[4];\n#endif\n")]
    [InlineData("#define SMALL 2\n#define BIG 8\n#if A\nuniform vec4 uList[BIG];\n#else\nuniform vec4 uList[SMALL];\n#endif\n")]
    public void An_array_declared_with_different_sizes_keeps_the_largest(string source)
    {
        var sizes = UniformDeclarations.ArraySizes(source);
        Assert.Equal(8, sizes["uList"]);
        Assert.Equal(8, UniformDeclarations.DeclaredLength(sizes, "uList"));
    }

    [Fact]
    public void An_array_declared_in_two_sources_keeps_the_largest()
    {
        var sizes = UniformDeclarations.ArraySizes("uniform float uK[8];", "uniform float uK[3];");
        Assert.Equal(8, sizes["uK"]);
        Assert.Equal(5, UniformDeclarations.DeclaredLength(sizes, "uK[3]"));
    }
}
