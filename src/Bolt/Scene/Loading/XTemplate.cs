using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>One dimension of an array member: a constant size, or the name of an earlier member holding it.</summary>
internal readonly record struct XDimension(int Size, string? Member)
{
    public override string ToString() => Member ?? Size.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A template member: its type (a primitive keyword in capitals, such as <c>DWORD</c>, or a template name),
/// its name ("" when the declaration gave none) and its array dimensions (none for a single value).</summary>
internal sealed record XMember(string Type, string Name, IReadOnlyList<XDimension> Dimensions)
{
    public bool IsArray => Dimensions.Count > 0;
}

/// <summary>
/// A <c>.x</c> template: name, GUID, members in declaration order, and which child objects it takes: none (closed),
/// any (<see cref="IsOpen"/>, <c>[...]</c>) or the templates in <see cref="Restrictions"/>. The parser does not
/// enforce the restrictions (DirectX's tolerance is what matters for real files).
/// </summary>
internal sealed class XTemplate
{
    public XTemplate(string name, Guid guid, IReadOnlyList<XMember> members, bool isOpen, IReadOnlyList<string> restrictions)
    {
        Name = name;
        Guid = guid;
        Members = members;
        IsOpen = isOpen;
        Restrictions = restrictions;
    }

    public string Name { get; }
    public Guid Guid { get; }
    public IReadOnlyList<XMember> Members { get; }
    public bool IsOpen { get; }
    public IReadOnlyList<string> Restrictions { get; }

    /// <summary>The primitive types, by keyword. Integer kinds are read as integers, FLOAT and DOUBLE as floats,
    /// the string kinds as strings.</summary>
    internal static readonly IReadOnlyDictionary<string, XValueKind> Primitives =
        new Dictionary<string, XValueKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["WORD"] = XValueKind.Integer, ["DWORD"] = XValueKind.Integer, ["SWORD"] = XValueKind.Integer,
            ["SDWORD"] = XValueKind.Integer, ["CHAR"] = XValueKind.Integer, ["UCHAR"] = XValueKind.Integer,
            ["BYTE"] = XValueKind.Integer, ["ULONGLONG"] = XValueKind.Integer,
            ["FLOAT"] = XValueKind.Float, ["DOUBLE"] = XValueKind.Float,
            ["STRING"] = XValueKind.String, ["CSTRING"] = XValueKind.String, ["UNICODE"] = XValueKind.String,
            ["LPSTR"] = XValueKind.String,
        };

    /// <summary>The declaration as text, for comparing templates: <c>Name &lt;GUID&gt; TYPE name; array TYPE
    /// name[dim]; [...]</c>.</summary>
    public string Describe()
    {
        var text = new StringBuilder($"{Name} <{Guid.ToString("D").ToUpperInvariant()}>");
        foreach (var m in Members)
        {
            text.Append(m.IsArray ? " array " : " ").Append(m.Type).Append(' ').Append(m.Name);
            foreach (var d in m.Dimensions)
                text.Append('[').Append(d).Append(']');
            text.Append(';');
        }
        if (IsOpen)
            text.Append(" [...]");
        else if (Restrictions.Count > 0)
            text.Append(" [").Append(string.Join(", ", Restrictions)).Append(']');
        return text.ToString();
    }

    /// <summary>The templates DirectX registered for every file (<c>D3DRM_XTEMPLATES</c> of rmxftmpl.h, which
    /// loader_x.cpp registers before reading), by name. The members and GUIDs agree with the declarations that
    /// exporters copied into corpus files (checked by a test). Skinning templates (XSkinMeshHeader,
    /// VertexDuplicationIndices, SkinWeights) were not part of the set: files using them declare them.</summary>
    public static IReadOnlyDictionary<string, XTemplate> BuiltIn { get; } = ParseBuiltIn();

    static IReadOnlyDictionary<string, XTemplate> ParseBuiltIn()
    {
        var parser = new XParser(new XTextTokenizer(Encoding.ASCII.GetBytes(BuiltInText), 0), new Dictionary<string, XTemplate>());
        parser.Run();
        return parser.Declared.ToDictionary(t => t.Name, StringComparer.Ordinal);
    }

    const string BuiltInText = """
        template Header { <3D82AB43-62DA-11cf-AB39-0020AF71E433> WORD major; WORD minor; DWORD flags; }
        template Vector { <3D82AB5E-62DA-11cf-AB39-0020AF71E433> FLOAT x; FLOAT y; FLOAT z; }
        template Coords2d { <F6F23F44-7686-11cf-8F52-0040333594A3> FLOAT u; FLOAT v; }
        template Matrix4x4 { <F6F23F45-7686-11cf-8F52-0040333594A3> array FLOAT matrix[16]; }
        template ColorRGBA { <35FF44E0-6C7C-11cf-8F52-0040333594A3> FLOAT red; FLOAT green; FLOAT blue; FLOAT alpha; }
        template ColorRGB { <D3E16E81-7835-11cf-8F52-0040333594A3> FLOAT red; FLOAT green; FLOAT blue; }
        template IndexedColor { <1630B820-7842-11cf-8F52-0040333594A3> DWORD index; ColorRGBA indexColor; }
        template Boolean { <4885AE61-78E8-11cf-8F52-0040333594A3> WORD truefalse; }
        template Boolean2d { <4885AE63-78E8-11cf-8F52-0040333594A3> Boolean u; Boolean v; }
        template MaterialWrap { <4885AE60-78E8-11cf-8F52-0040333594A3> Boolean u; Boolean v; }
        template TextureFilename { <A42790E1-7810-11cf-8F52-0040333594A3> STRING filename; }
        template Material {
          <3D82AB4D-62DA-11cf-AB39-0020AF71E433>
          ColorRGBA faceColor; FLOAT power; ColorRGB specularColor; ColorRGB emissiveColor; [...]
        }
        template MeshFace {
          <3D82AB5F-62DA-11cf-AB39-0020AF71E433>
          DWORD nFaceVertexIndices; array DWORD faceVertexIndices[nFaceVertexIndices];
        }
        template MeshFaceWraps { <4885AE62-78E8-11cf-8F52-0040333594A3> DWORD nFaceWrapValues; Boolean2d faceWrapValues; }
        template MeshTextureCoords {
          <F6F23F40-7686-11cf-8F52-0040333594A3>
          DWORD nTextureCoords; array Coords2d textureCoords[nTextureCoords];
        }
        template MeshMaterialList {
          <F6F23F42-7686-11cf-8F52-0040333594A3>
          DWORD nMaterials; DWORD nFaceIndexes; array DWORD faceIndexes[nFaceIndexes]; [Material]
        }
        template MeshNormals {
          <F6F23F43-7686-11cf-8F52-0040333594A3>
          DWORD nNormals; array Vector normals[nNormals]; DWORD nFaceNormals; array MeshFace faceNormals[nFaceNormals];
        }
        template MeshVertexColors {
          <1630B821-7842-11cf-8F52-0040333594A3>
          DWORD nVertexColors; array IndexedColor vertexColors[nVertexColors];
        }
        template Mesh {
          <3D82AB44-62DA-11cf-AB39-0020AF71E433>
          DWORD nVertices; array Vector vertices[nVertices]; DWORD nFaces; array MeshFace faces[nFaces]; [...]
        }
        template FrameTransformMatrix { <F6F23F41-7686-11cf-8F52-0040333594A3> Matrix4x4 frameMatrix; }
        template Frame { <3D82AB46-62DA-11cf-AB39-0020AF71E433> [...] }
        template FloatKeys { <10DD46A9-775B-11cf-8F52-0040333594A3> DWORD nValues; array FLOAT values[nValues]; }
        template TimedFloatKeys { <F406B180-7B3B-11cf-8F52-0040333594A3> DWORD time; FloatKeys tfkeys; }
        template AnimationKey {
          <10DD46A8-775B-11cf-8F52-0040333594A3>
          DWORD keyType; DWORD nKeys; array TimedFloatKeys keys[nKeys];
        }
        template AnimationOptions { <E2BF56C0-840F-11cf-8F52-0040333594A3> DWORD openclosed; DWORD positionquality; }
        template Animation { <3D82AB4F-62DA-11cf-AB39-0020AF71E433> [...] }
        template AnimationSet { <3D82AB50-62DA-11cf-AB39-0020AF71E433> [Animation] }
        template InlineData { <3A23EEA0-94B1-11d0-AB39-0020AF71E433> [BINARY] }
        template Url { <3A23EEA1-94B1-11d0-AB39-0020AF71E433> DWORD nUrls; array STRING urls[nUrls]; }
        template ProgressiveMesh { <8A63C360-997D-11d0-941C-0080C80CFA7B> [Url, InlineData] }
        template Guid { <A42790E0-7810-11cf-8F52-0040333594A3> DWORD data1; WORD data2; WORD data3; array UCHAR data4[8]; }
        template StringProperty { <7F0F21E0-BFE1-11d1-82C0-00A0C9697271> STRING key; STRING value; }
        template PropertyBag { <7F0F21E1-BFE1-11d1-82C0-00A0C9697271> [StringProperty] }
        template ExternalVisual { <98116AA0-BDBA-11d1-82C0-00A0C9697271> Guid guidExternalVisual; [...] }
        template RightHanded { <7F5D5EA0-D53A-11d1-82C0-00A0C9697271> DWORD bRightHanded; }
        """;
}
