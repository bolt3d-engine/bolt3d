using System.Text;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Custom types and objects. Every expected output was printed by real Blitz3D 1.98 (run them with BOLT_ORACLE=1
/// to check again; the oracle runs Blitz3D's release build), and the compile errors were confirmed on it. Runtime errors
/// are Bolt's: Blitz3D's release build crashes on a field of Null or of a deleted object, and Bolt raises the debug build's
/// "Object does not exist" (basic.cpp _bbNullObjEx) at the statement's line.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class TypeTests
{
    static void Same(string source, string expected) => Assert.Equal(expected, BlitzRun.Output(source));

    static void Fails(string source, string message, bool debug = true)
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug).Run());
        Assert.Equal(message, e.Message);
    }

    static void CompileError(string source, string text, int line, int column = 0)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(line, e.Position.Line);
        if (column > 0) Assert.Equal(column, e.Position.Column);
    }

    const string Each = "For e.T = Each T : Write e\\x + \" \" : Next : Print \"\"";

    // ----- lists -----

    [Fact]
    public void Creation_order_insert_first_last_after_before()
    {
        const string source = """
            Type T
            Field x
            End Type
            a.T = New T : a\x = 1
            b.T = New T : b\x = 2
            c.T = New T : c\x = 3
            For e.T = Each T : Write e\x : Next : Print ""
            Insert c Before a
            For e.T = Each T : Write e\x : Next : Print ""
            Insert c After b
            For e.T = Each T : Write e\x : Next : Print ""
            Insert a Before a
            Insert a After a
            For e.T = Each T : Write e\x : Next : Print ""
            Print (After Last T = Null)
            Print (Before First T = Null)
            f.T = First T : l.T = Last T : n.T = After a : m.T = Before c
            Print f\x + " " + l\x + " " + n\x + " " + m\x
            """;
        Same(source, "123\n312\n123\n123\n1\n1\n1 3 2 2\n");
    }

    [Fact]
    public void First_and_last_of_an_empty_list_are_null_and_two_types_keep_separate_lists()
    {
        const string source = """
            Type T
            Field x
            End Type
            Type U
            Field y
            End Type
            Print (First T = Null) + " " + (Last U = Null)
            p.T = New T : p\x = 1 : u.U = New U : u\y = 2 : p2.T = New T : p2\x = 3
            n = 0 : For a.T = Each T : n = n + 1 : Next
            m = 0 : For b.U = Each U : m = m + 1 : Next
            Print n + " " + m
            Delete Each T
            Print (First U = u) + " " + (First T = Null)
            """;
        Same(source, "1 1\n2 1\n1 1\n");
    }

    [Fact]
    public void After_and_before_a_deleted_object_find_its_live_neighbours()
    {
        const string source = """
            Type T
            Field x
            End Type
            For i = 1 To 3 : p.T = New T : p\x = i : Next
            p = First T : Delete p
            q.T = After p
            Print q\x
            p = Last T : Delete p
            q = Before p
            Print q\x
            Print (After First T = Null)
            """;
        Same(source, "2\n2\n1\n");
    }

    // ----- Review Focus 2: deleting inside For Each -----

    const string Make = """
        Type T
        Field x
        End Type
        Function Make(n)
        For i = 1 To n : t.T = New T : t\x = i : Next
        End Function

        """;

    [Fact]
    public void Deleting_the_current_object_in_for_each_visits_every_object()
    {
        Same(Make + "Make(5) : n = 0\nFor e.T = Each T : n = n + 1 : Delete e : Next\nPrint n + \" \" + (First T = Null)", "5 1\n");
    }

    [Fact]
    public void Deleting_the_next_object_in_for_each_skips_it()
    {
        Same(Make + "Make(5) : n = 0\nFor e.T = Each T : n = n + 1 : If After e <> Null Then Delete After e\nNext\nPrint n\n" + Each,
            "3\n1 3 5 \n");
    }

    [Fact]
    public void Delete_each_in_for_each_ends_the_loop()
    {
        Same(Make + "Make(5) : n = 0\nFor e.T = Each T : n = n + 1 : Delete Each T : Next\nPrint n + \" \" + (First T = Null)", "1 1\n");
    }

    [Fact]
    public void Objects_created_in_for_each_are_visited()
    {
        Same(Make + "Make(3) : n = 0\nFor e.T = Each T : n = n + 1 : If n < 6 Then t.T = New T : t\\x = 10 + n\nNext\nPrint n\n" + Each,
            "8\n1 2 3 11 12 13 14 15 \n");
    }

    [Fact]
    public void An_object_created_after_deleting_the_last_one_in_for_each_is_visited()
    {
        // The deleted current object stays in the list while the loop variable holds it (basic.cpp reference counts).
        Same(Make + "Make(3) : n = 0\nFor e.T = Each T : n = n + 1 : If e\\x = 3 And n < 4 Then Delete e : t.T = New T : t\\x = 9\nNext\nPrint n\n" + Each,
            "4\n1 2 9 \n");
        Same(Make + "Make(3) : n = 0\nFor e.T = Each T : n = n + 1 : If n = 1 Then Delete Each T : t.T = New T : t\\x = 7\nNext\nPrint n\n" + Each,
            "2\n7 \n");
    }

    [Fact]
    public void Nested_for_each_over_one_type()
    {
        Same(Make + """
            Make(3) : s$ = ""
            For a.T = Each T : For b.T = Each T : s = s + a\x + b\x + " " : Next : Next
            Print s
            s = ""
            For a.T = Each T : For b.T = Each T : If b\x = 2 Then Delete b
            Next : s = s + a\x + " " : Next
            Print s
            """, "11 12 13 21 22 23 31 32 33 \n1 3 \n");
    }

    [Fact]
    public void A_for_each_variable_may_be_an_array_element()
    {
        Same("""
            Type T
            Field x
            End Type
            Dim arr.T(2)
            arr(0) = New T : arr(0)\x = 5
            For arr(1) = Each T : Write arr(1)\x : Next : Print ""
            Print (arr(1) = Null)
            """, "5\n1\n");
    }

    [Fact]
    public void Many_news_and_deletes_without_a_for_each()
    {
        // How much a deleted object keeps alive is measured in Runtime/BlitzObjectListTests.
        Same(Make + """
            For i = 1 To 20000
            p.T = New T : p\x = i
            Delete p
            Next
            Make(2)
            n = 0 : For e.T = Each T : n = n + 1 : Next
            Print n
            """, "2\n");
    }

    // ----- Delete, Null, equality -----

    [Fact]
    public void A_deleted_object_equals_null_and_delete_twice_or_of_null_does_nothing()
    {
        const string source = """
            Type T
            Field x
            End Type
            a.T = New T : b.T = New T : b\x = 2
            d.T = a
            Delete a
            Print (a = Null) + " " + (d = Null) + " " + (a = d) + " " + (a <> b) + " " + (b = b)
            Delete a
            Delete d
            Delete Null
            For e.T = Each T : Write e\x : Next : Print ""
            c.T = New T
            Delete b : Delete c
            Print (b = c)
            """;
        Same(source, "1 1 1 1 1\n2\n1\n");
    }

    [Fact]
    public void Field_of_null_or_of_a_deleted_object_fails_with_the_line()
    {
        const string type = "Type T\nField x, v[2]\nEnd Type\n";
        Fails(type + "p.T = Null\nPrint 1\nPrint p\\x", "m.bb(6): Object does not exist");
        Fails(type + "p.T = New T\nq.T = p\nDelete p\nq\\x = 3", "m.bb(7): Object does not exist");
        Fails(type + "p.T = New T\nDelete p\nPrint p\\v[1]", "m.bb(6): Object does not exist", debug: false);
        Fails(type + "p.T = Null\nq.T = After p", "m.bb(5): Object does not exist");
        Fails(type + "p.T = Null\nPrint 1\nq.T = Before p", "m.bb(6): Object does not exist");
        Fails(type + "p.T = Null\nq.T = After p", "m.bb(5): Object does not exist", debug: false);
        // The loop variable set to Null in the body: the step at Next has nothing to go on from.
        Fails(type + "p.T = New T\nFor e.T = Each T\ne = Null\nNext", "m.bb(7): Object does not exist");
        Fails(type + "p.T = Null\nq.T = New T\nInsert p Before q", "m.bb(6): Object does not exist");
        Fails(type + "p.T = Null\nq.T = New T\nInsert q After p", "m.bb(6): Object does not exist");
    }

    [Fact]
    public void Str_of_an_object_lists_its_fields()
    {
        const string source = """
            Type T
            Field x, f#, s$, o.T, v[2], n$[1]
            End Type
            Type E
            End Type
            a.T = New T : a\x = 1
            b.T = New T : b\x = 2
            Print Str(a)
            a\s = "hi" : a\o = b : a\f = 2.5
            Print Str(a)
            a\o = a
            Print Str(a)
            p.E = New E
            Print Str(p)
            Delete p
            Print Str(p) + Str(Null)
            """;
        Same(source, "[1,0.0,\"\",[NULL],???,???]\n[1,2.5,\"hi\",[2,0.0,\"\",[NULL],???,???],???,???]\n[1,2.5,\"hi\",[ROOT],???,???]\n[]\n[NULL][NULL]\n");
    }

    // ----- fields -----

    [Fact]
    public void Field_defaults_and_conversions_on_store()
    {
        const string source = """
            Type T
            Field x, f#, s$, o.T, v[2], n$[1]
            End Type
            a.T = New T
            Print a\f + "|" + a\s + "|" + (a\o = Null) + "|" + a\v[2] + "|" + a\n[1] + "|"
            a\x = 2.5 : a\f = "1.5" : a\s = 7
            Print a\x + " " + a\f + " " + a\s
            a\x = 3.5 : Print a\x
            """;
        Same(source, "0.0||1|0||\n2 1.5 7\n4\n");
    }

    [Fact]
    public void Linked_fields_three_levels_and_a_type_declared_later()
    {
        const string source = """
            x.A = New A : x\b = New B : x\b\c = New C
            x\b\c\n = 3.5
            Print x\b\c\n
            x\b\k[1] = x
            Print x\b\k[1]\b\c\n
            Print Str(x)
            Type A
            Field b.B
            End Type
            Type B
            Field c.C, k.A[2]
            End Type
            Type C
            Field n$
            End Type
            """;
        Same(source, "3.5\n3.5\n[[[\"3.5\"],???]]\n");
    }

    [Fact]
    public void A_linked_list_of_one_type()
    {
        const string source = """
            Type Node
            Field v, nxt.Node
            End Type
            head.Node = Null
            For i = 1 To 4 : n.Node = New Node : n\v = i : n\nxt = head : head = n : Next
            p.Node = head
            While p <> Null : Write p\v : p = p\nxt : Wend
            Print ""
            """;
        Same(source, "4321\n");
    }

    [Fact]
    public void Vector_fields_and_their_bounds()
    {
        const string source = """
            Type T
            Field v[2], s$[1], kids.T[3]
            End Type
            p.T = New T : q.T = New T
            p\v[0] = 5 : p\v[2] = 7 : p\s[1] = "z" : p\kids[3] = q
            q\v[1] = 9
            Print p\v[0] + p\v[2] + p\s[1] + " " + p\kids[3]\v[1] + " " + q\v[0] + (p\kids[0] = Null)
            """;
        Same(source, "12z 9 01\n");
        CompileError("Type T\nField v[2]\nEnd Type\np.T = New T\nPrint p\\v[3]", "Blitz array subscript out of range", 5);
        Fails("Type T\nField v[2]\nEnd Type\np.T = New T\ni = 3\nPrint p\\v[i]", "m.bb(6): Blitz array index out of bounds");
        Fails("Type T\nField v[2]\nEnd Type\np.T = New T\ni = -1\np\\v[i] = 1", "m.bb(6): Array index out of bounds", debug: false);
    }

    [Fact]
    public void Each_new_object_has_its_own_vector_fields()
    {
        Same("Type T\nField v[1]\nEnd Type\na.T = New T : b.T = New T\na\\v[1] = 3\nPrint b\\v[1] + \" \" + a\\v[1]", "0 3\n");
    }

    // ----- Handle and Object -----

    [Fact]
    public void Handle_and_object_round_trip()
    {
        const string source = """
            Type T
            Field x
            End Type
            Type U
            Field x
            End Type
            a.T = New T : b.T = New T : q.U = New U
            Print Handle(a) + " " + Handle(b) + " " + Handle(a) + " " + Handle(Null)
            h = Handle(a)
            Print (Object.T(h) = a) + " " + (Object.T(0) = Null) + " " + (Object.T(99) = Null) + " " + (Object.U(h) = Null)
            Print Handle(q)
            Delete a
            Print (Object.T(h) = Null) + " " + Handle(a)
            r.T = New T
            Print Handle(r)
            """;
        Same(source, "1 2 1 0\n1 1 1 1\n3\n1 0\n4\n");
    }

    [Fact]
    public void Handles_start_again_on_a_new_run_and_are_not_file_handles()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bolt-a8-{Guid.NewGuid():N}.txt");
        try
        {
            var first = new TestHost();
            BlitzProgram.LoadFromText("m.bb", $"Type T\nField x\nEnd Type\nf = WriteFile(\"{path}\")\np.T = New T\nPrint f + \" \" + (Object.T(f) = Null)\nPrint Handle(p)\nCloseFile f",
                new BlitzRunOptions { Host = first }).Run();
            Assert.Equal("1 1\n1\n", first.Output.ToString());
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
        var host = new TestHost();
        var again = BlitzProgram.LoadFromText("m.bb", "Type T\nField x\nEnd Type\nn = 0 : For e.T = Each T : n = n + 1 : Next\np.T = New T\nPrint Handle(p) + \" \" + n",
            new BlitzRunOptions { Host = host });
        again.Run();
        again.Run();
        Assert.Equal("1 0\n1 0\n", host.Output.ToString());
    }

    // ----- functions, globals, arrays -----

    [Fact]
    public void Objects_as_parameters_results_globals_and_locals()
    {
        const string source = """
            Type T
            Field x
            End Type
            Function Mk.T(v)
            t.T = New T : t\x = v : Return t
            End Function
            Function Get(p.T)
            If p = Null Then Return -1
            Return p\x
            End Function
            Function Nothing.T()
            End Function
            Print Get(Mk(4)) + " " + Get(Null) + " " + (Nothing() = Null)
            Function Del(p.T)
            Delete p
            End Function
            q.T = Mk(5) : Del(q) : Print (q = Null)
            Global g.T = Mk(8)
            Print g\x
            Function Walk()
            For p.T = Each T : Write p\x + " " : Next : Print ""
            End Function
            Walk()
            """;
        Same(source, "4 -1 1\n1\n8\n4 8 \n");
    }

    [Fact]
    public void A_global_used_by_a_function_before_its_type_is_declared()
    {
        Same("Global g.T = New T\ng\\x = 3\nType T\nField x\nEnd Type\nF()\nFunction F()\nPrint g\\x\nEnd Function", "3\n");
    }

    [Fact]
    public void Arrays_and_blitz_arrays_of_objects()
    {
        const string source = """
            Type T
            Field x
            End Type
            Local v.T[2]
            v[1] = New T
            v[1]\x = 4
            Print v[1]\x + " " + (v[0] = Null)
            Dim a.T(3)
            a(2) = New T : a(2)\x = 6
            Print a(2)\x + " " + (a(1) = Null)
            Global w.T[1]
            w[0] = a(2)
            Print w[0]\x
            """;
        Same(source, "4 1\n6 1\n6\n");
    }

    [Fact]
    public void Types_declared_in_an_included_file()
    {
        var host = new TestHost();
        BlitzProgram.LoadFromText("m.bb", "p.T = New T : p\\x = 3\nInclude \"t.bb\"\nPrint p\\x + Str(p)",
            new BlitzRunOptions { Host = host }, path => path == "t.bb" ? "Type T\nField x\nEnd Type" : null).Run();
        Assert.Equal("3[3]\n", host.Output.ToString());
    }

    // ----- order of evaluation (release build of Blitz3D; debug mode adds only one-child tiles around fields) -----

    [Fact]
    public void Evaluation_order_around_fields()
    {
        const string source = """
            Type T
            Field x, s$, o.T, v[3]
            End Type
            Global p.T = New T, q.T = New T
            p\x = 1 : q\x = 100
            Function F()
            p\x = p\x + 10
            Return 1000
            End Function
            Function H(a, b, c)
            p\x = p\x + 10
            Return 1000
            End Function
            Function Swap()
            p = q
            Return 1000
            End Function
            Function S$()
            p = q
            Return "v"
            End Function
            Function Ob.T()
            p = q
            Return q
            End Function
            Print p\x + F()
            Print F() + p\x
            Print p\x - F()
            Print F() - p\x
            Print p\x * H(1, 2, 3)
            Print H(1, 2, 3) * p\x
            Print p\x + H(1, 2, 3)
            Print (p\x = F())
            Print (F() = p\x)
            r.T = p
            p\x = Swap()
            Print r\x + " " + q\x
            p = r
            p\s = S()
            Print "[" + r\s + "][" + q\s + "]"
            p = r
            p\o = Ob()
            Print (r\o = q) + " " + (q\o = q)
            p = r
            p\v[Swap() - 999] = 5
            Print r\v[1] + " " + q\v[1]
            p = r
            p\v[1] = Swap()
            Print r\v[1] + " " + q\v[1]
            p = r
            p\x = 0
            Print p\v[F() - 999] + " " + p\x
            """;
        Same(source, "1001\n1021\n-979\n959\n51000\n61000\n1071\n0\n0\n91 1000\n[v][]\n1 0\n0 5\n0 1000\n0 10\n");
        Assert.Equal("1001\n1021\n-979\n959\n51000\n61000\n1071\n0\n0\n91 1000\n[v][]\n1 0\n0 5\n0 1000\n0 10\n",
            BlitzRun.Output(source, debug: false));
    }

    [Fact]
    public void Int_of_an_object_is_not_zero_and_of_null_is_zero()
    {
        Same("Type T\nField x\nEnd Type\np.T = New T\nPrint (Int(p) <> 0) + \" \" + (Float(p) <> 0)", "1 1\n");
        Assert.Equal("0\n", BlitzRun.Output("Type T\nField x\nEnd Type\np.T = Null\nPrint Int(p)"));
        // Unique per object in a run, kept after Delete (Blitz3D's pointer), the same when asked again.
        Same("""
            Type T
            Field x
            End Type
            a.T = New T : b.T = New T : c.T = a
            ia = Int(a) : ib = Int(b)
            Delete a
            Print (ia <> ib) + " " + (Int(c) = ia) + " " + (Int(b) = ib) + " " + (Int(a) <> 0)
            """, "1 1 1 1\n");
    }

    // ----- review repros: Insert next to deleted objects, walks inside For Each -----

    [Fact]
    public void Insert_next_to_a_deleted_object()
    {
        Same("""
            Type T
            Field x
            End Type
            For i = 1 To 3 : p.T = New T : p\x = i : Next
            p = First T : Delete p
            q.T = First T
            Insert q Before p
            For e.T = Each T : Write e\x : Next : Print ""
            r.T = After p
            Print r\x
            Insert q After p
            For e.T = Each T : Write e\x : Next : Print ""
            """, "23\n3\n23\n");
        Same("""
            Type T
            Field x
            End Type
            For i = 1 To 4 : p.T = New T : p\x = i : Next
            a.T = First T : b.T = After a : c.T = After b
            Delete b
            Insert c After a
            d.T = After b
            Print d\x
            Insert c Before b
            d = After b
            Print d\x
            d = Before b
            Print d\x
            x.T = Last T
            Insert b After x
            d = Before b
            Print d\x
            d = After a
            Print d\x
            For e.T = Each T : Write e\x : Next : Print ""
            """, "4\n4\n3\n4\n3\n134\n");
    }

    [Fact]
    public void Walks_inside_for_each_do_not_lose_the_deleted_current_object()
    {
        Same("""
            Type T
            Field x
            End Type
            For i = 1 To 3 : p.T = New T : p\x = i : Next
            n = 0
            For e.T = Each T
            n = n + 1 : Write e\x
            If e\x = 3 And n < 4 Then Delete e : l.T = Last T : t.T = New T : t\x = 9
            Next
            Print " " + n
            n = 0
            For e.T = Each T
            n = n + 1 : Write e\x
            If e\x = 9 And n < 4 Then Delete e : For f.T = Each T : Next : t.T = New T : t\x = 8
            Next
            Print " " + n
            """, "1239 4\n1298 4\n");
    }

    // ----- a field written with '= value' (parser.cpp parseVarDecl; found with pxGUI) -----
    // Not in the manual (it documents 'Field variable'), but accepted by Blitz3D 1.98 with a fixed result, so accepted here
    // too (lenient: accepted as in Blitz3D). Blitz3D compiles the value as an expression of the main program, cast to the
    // field's type, where it checks the Types (prognode.cpp: after the constants, before the functions and the main
    // program's statements), and never runs it: a new object's fields are 0, "" and 0.0 all the same.

    [Fact]
    public void A_field_value_is_compiled_but_ignored()
    {
        Same("""
            Type G
            Field a% = 5
            Field b$ = "hi"
            Field c# = 1.5
            Field d = 2 + 3, e = 7
            Field f = 1, h, i$ = "x"
            End Type
            g.G = New G
            Print g\a + " [" + g\b + "] " + g\c + " " + g\d + " " + g\e + " " + g\f + " " + g\h + " [" + g\i + "]"
            """, "0 [] 0.0 0 0 0 0 []\n");
        // Converted to the field's type (as a constant would be: "text" to an int is no error), and a command call is
        // compiled, not run.
        Same("Type G\nField a% = \"text\"\nField s$ = 3\nField f# = \"1.5\"\nField r = Rand(3)\nEnd Type\ng.G = New G\nPrint g\\a + \" [\" + g\\s + \"] \" + g\\f + \" \" + g\\r",
            "0 [] 0.0 0\n");
        // A constant declared anywhere may be used; Null and an object of the field's type are allowed.
        Same("Type G\nField a = c * 2\nEnd Type\nConst c = 5\ng.G = New G\nPrint g\\a", "0\n");
        Same("Type T\nField x\nEnd Type\nType G\nField p.T = Null\nField q.T = New T\nField f.G = First G\nEnd Type\ng.G = New G\nPrint (g\\p = Null)\nn = 0 : For t.T = Each T : n = n + 1 : Next : Print n",
            "1\n0\n");
    }

    [Fact]
    public void A_name_in_a_field_value_is_a_local_of_the_main_program_declared_before_its_statements()
    {
        // An unknown name declares a main-program int local, so the program's own uses of it see that local.
        Same("Type G\nField a = zz\nEnd Type\ng.G = New G\nPrint g\\a\nzz = 4\nPrint zz", "0\n4\n");
        SameCompileError("Type G\nField a = zz\nEnd Type\nzz$ = \"x\"\nPrint zz", "Variable type mismatch", 4, 1);
        // Even a Global written above the Type comes too late: the Types are checked before any statement.
        SameCompileError("Global k = 2\nType G\nField a = k\nEnd Type\nPrint k", "Duplicate variable name", 1, 1);
    }

    [Theory]
    // The errors of the value are reported at the field's name.
    [InlineData("Type G\nField a = f()\nEnd Type\nFunction f()\nReturn 3\nEnd Function", "Function 'f' not found", 2, 7)]
    [InlineData("Type T\nField x\nEnd Type\nType G\nField p.T = 5\nEnd Type", "Illegal type conversion", 5, 7)]
    [InlineData("Type T\nField x\nEnd Type\nType G\nField a = New T\nEnd Type", "Illegal type conversion", 5, 7)]
    [InlineData("Type G\nField a = (1 / 0)\nEnd Type", "Division by zero", 2, 7)]
    [InlineData("Type G\nField a = arr(1)\nEnd Type\nDim arr(3)", "Function 'arr' not found", 2, 7)]
    [InlineData("Dim arr(3)\nType G\nField a = arr(1)\nEnd Type", "Array not found", 3, 7)]
    // A Blitz array field takes no value, and the value is required after '='.
    [InlineData("Type G\nField v[3] = 1\nEnd Type", "Expecting 'Field' or 'End Type'", 2, 12)]
    [InlineData("Type G\nField a =\nEnd Type", "Expecting expression", 2, 10)]
    [InlineData("Type G\nField a = 1 +\nEnd Type", "Expecting expression", 2, 14)]
    public void Field_value_compile_errors(string source, string text, int line, int column) => SameCompileError(source, text, line, column);

    /// <summary>The compile error, and with BOLT_ORACLE=1 the same text and position from real Blitz3D.</summary>
    static void SameCompileError(string source, string text, int line, int column)
    {
        CompileError(source, text, line, column);
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1") return;
        var e = Assert.Throws<Bolt.Blitz.Oracle.OracleException>(() => Bolt.Blitz.Oracle.Blitz3DOracle.Run(source));
        Assert.EndsWith($":{line}:{column}:{line}:{column}:{text}", e.Message);
    }

    // ----- compile errors (texts and positions from Blitz3D 1.98) -----

    [Theory]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\nIf p Then Print 1", "Illegal type conversion", 5)]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\nPrint p", "Illegal type conversion", 5)]
    [InlineData("Type T\nField x\nField x\nEnd Type", "Duplicate variable name", 3)]
    [InlineData("Type T\nField v[2]\nField v[3]\nEnd Type", "Duplicate identifier", 3)]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\nPrint p\\y", "Type field not found", 5)]
    [InlineData("p.U = New U", "Type \"u\" not found", 1)]
    [InlineData("Local p.Q", "Type \"q\" not found", 1)]
    [InlineData("Type T\nField x\nEnd Type\nType U\nField x\nEnd Type\np.T = New T\nq.U = New U\nInsert p Before q", "Objects types are differnt", 9)]
    [InlineData("Type T\nField x\nEnd Type\nx = 1\nPrint x\\y", "Variable must be a Type", 5)]
    [InlineData("Type T\nField x\nEnd Type\nType U\nField x\nEnd Type\np.T = New U", "Illegal type conversion", 7)]
    [InlineData("Type T\nField x\nEnd Type\nPrint After Null", "'After' cannot be used on 'Null'", 4)]
    [InlineData("Type T\nField x\nEnd Type\nPrint Before Null", "'Before' cannot be used with 'Null'", 4)]
    [InlineData("Type T\nField x\nEnd Type\nFor p.T = Each U\nNext", "Type name not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\nFor p = Each T\nNext", "Index variable is not a NewType", 4)]
    [InlineData("Type T\nField x\nEnd Type\nDelete Each U", "Specified name is not a NewType name", 4)]
    [InlineData("Type T\nField x\nEnd Type\nx = 1\nDelete x", "Can't delete non-Newtype", 5)]
    [InlineData("Type T\nField x\nEnd Type\nPrint First U", "custom type name name not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\nPrint Last U", "custom type name not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\np = New U", "custom type name not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\nPrint Handle(5)", "'ObjectHandle' must be used with an object", 4)]
    [InlineData("Type T\nField x\nEnd Type\nPrint Object.U(5)", "custom type name not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\nPrint p < p", "Illegal operator for custom type objects", 5)]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\np = 5", "Illegal type conversion", 5)]
    [InlineData("Type T\nField x\nEnd Type\np.T = New T\nPrint p + 1", "Arithmetic operator cannot be applied to custom type objects", 5)]
    [InlineData("Type T\nField x\nEnd Type\nType T\nField y\nEnd Type", "Duplicate identifier", 4)]
    [InlineData("Type T\nField x\nEnd Type\nFunction Get(p.T = Null)\nEnd Function", "Expression must be constant", 4)]
    [InlineData("Type T\nField x\nEnd Type\nFunction Mk.T()\nEnd Function\nPrint Mk()\\x", "Expecting end-of-file", 6)]
    [InlineData("Type T\nField x\nEnd Type\nConst c.T = Null", "Type \"t\" not found", 4)]
    [InlineData("Type T\nField x\nEnd Type\nConst c.T = 3", "Type \"t\" not found", 4)]
    public void Compile_errors(string source, string text, int line) => CompileError(source, text, line);

    [Fact]
    public void Names_shared_by_a_type_a_global_and_a_function()
    {
        Same("Type T\nField x\nEnd Type\nGlobal T = 3\nPrint T", "3\n");
        Same("Type T\nField x\nEnd Type\nFunction T()\nReturn 4\nEnd Function\nPrint T()", "4\n");
    }

    [Fact]
    public void A_type_with_no_fields()
    {
        Same("Type T\nEnd Type\np.T = New T\nPrint (p <> Null)", "1\n");
    }

    // ----- randomised differential test (compared with Blitz3D when BOLT_ORACLE=1) -----

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 60).Select(seed => new object[] { seed });

    /// <summary>Random programs of New, Delete, Delete Each, Insert, First/Last/After/Before into slots and For Each loops
    /// (also nested, deleting the current, the next or the last object and creating objects), printing every object's id
    /// in list order and every slot after each operation. Without the oracle they still run, with the list's invariants
    /// checked after every change.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public void Random_list_programs_agree_with_blitz3d(int seed)
    {
        var source = ListProgram.Generate(seed);
        var previous = BlitzObjects.SelfCheck;
        BlitzObjects.SelfCheck = true;
        try { Assert.NotEmpty(BlitzRun.Output(source)); }
        finally { BlitzObjects.SelfCheck = previous; }
    }

    /// <summary>The generator of <see cref="Random_list_programs_agree_with_blitz3d"/>. It never reads a field of, or
    /// calls After/Before on, Null (release Blitz3D would crash); a deleted object is fine there (Blitz3D keeps it while a
    /// slot holds it), so the guards test Int(slot) &lt;&gt; 0, which is true for a deleted object.</summary>
    internal static class ListProgram
    {
        static readonly string[] TSlots = ["s0", "s1", "s2", "a(0)", "a(1)"];
        static readonly string[] USlots = ["u0", "u1"];

        public static string Generate(int seed)
        {
            var random = new Random(seed);
            var g = new Generator(random, random.Next(3) == 0);
            var target = random.Next(30, 81);
            var body = new StringBuilder();
            while (g.Count < target) g.Operation(body, 0, []);
            var s = new StringBuilder();
            s.AppendLine("Type T\nField id, link.T\nEnd Type\nType U\nField id, link.U\nEnd Type");
            s.AppendLine("Global nid = 1, s0.T, s1.T, s2.T, u0.U, u1.U");
            s.AppendLine("Dim a.T(1)");
            // One Print per dump: the oracle's Write is slow, and a dump of many Writes could reach its timeout.
            s.AppendLine("Function Dump(op)");
            s.AppendLine("o$ = op + \": \"");
            s.AppendLine("For d.T = Each T : o = o + d\\id + \" \" : Next");
            foreach (var slot in TSlots) s.AppendLine($"If {slot} = Null Then o = o + \"|-\" Else o = o + \"|\" + {slot}\\id");
            if (g.TwoTypes)
            {
                s.AppendLine("o = o + \" # \"");
                s.AppendLine("For du.U = Each U : o = o + du\\id + \" \" : Next");
                foreach (var slot in USlots) s.AppendLine($"If {slot} = Null Then o = o + \"|-\" Else o = o + \"|\" + {slot}\\id");
            }
            s.AppendLine("Print o");
            s.AppendLine("End Function");
            s.Append(body);
            s.AppendLine("Dump(0)");
            return s.ToString();
        }

        sealed class Generator(Random random, bool twoTypes)
        {
            public bool TwoTypes => twoTypes;
            public int Count;

            string Pick(string[] items) => items[random.Next(items.Length)];

            /// <summary>One operation and the dump after it. <paramref name="loops"/>: the loop variable of each type
            /// whose For Each is running here.</summary>
            public void Operation(StringBuilder s, int depth, Dictionary<string, string> loops)
            {
                Count++;
                s.AppendLine($"; op {Count}");
                var type = twoTypes && random.Next(3) == 0 ? "U" : "T";
                var slots = type == "T" ? TSlots : USlots;
                string x = Pick(slots), y = Pick(slots);
                loops.TryGetValue(type, out var e);
                var kind = random.Next(e is null ? 14 : 20);
                var z = Pick(slots);
                switch (kind)
                {
                    case 0 or 1 or 2:
                        s.AppendLine($"{x} = New {type} : {x}\\id = nid : nid = nid + 1");
                        break;
                    case 3 or 4:
                        s.AppendLine($"Delete {x}");
                        break;
                    case 5:
                        if (random.Next(3) == 0) s.AppendLine($"Delete Each {type}");
                        else s.AppendLine($"Delete {(random.Next(2) == 0 ? "First" : "Last")} {type}");
                        break;
                    case 6 or 7:
                        s.AppendLine($"If Int({x}) <> 0 And Int({y}) <> 0 Then Insert {x} {(random.Next(2) == 0 ? "Before" : "After")} {y}");
                        break;
                    case 8:
                        s.AppendLine($"{x} = {(random.Next(2) == 0 ? "First" : "Last")} {type}");
                        break;
                    case 9 or 10:
                        s.AppendLine($"If Int({y}) <> 0 Then {x} = {(random.Next(2) == 0 ? "After" : "Before")} {y}");
                        break;
                    case 11 when depth < 2:
                        Loop(s, depth, loops, type);
                        return;
                    case 11:
                        s.AppendLine($"{x} = New {type} : {x}\\id = nid : nid = nid + 1");
                        break;
                    case 12:
                        // A field may hold the only reference to a deleted object (Delete of its holder releases it).
                        s.AppendLine($"If {x} <> Null Then {x}\\link = {y}");
                        break;
                    case 13:
                        switch (random.Next(3))
                        {
                            case 0: s.AppendLine($"If {x} <> Null Then If Int({x}\\link) <> 0 Then {z} = {(random.Next(2) == 0 ? "After" : "Before")} {x}\\link"); break;
                            case 1: s.AppendLine($"If {x} <> Null Then Delete {x}\\link"); break;
                            default: s.AppendLine($"If {x} <> Null Then If Int({x}\\link) <> 0 And Int({y}) <> 0 Then Insert {y} {(random.Next(2) == 0 ? "Before" : "After")} {x}\\link"); break;
                        }
                        break;
                    case 14 or 15:
                        s.AppendLine($"Delete {e}");
                        break;
                    case 16:
                        s.AppendLine($"If After {e} <> Null Then Delete After {e}");
                        break;
                    case 17:
                        s.AppendLine($"If Int({y}) <> 0 Then Insert {e} {(random.Next(2) == 0 ? "Before" : "After")} {y}");
                        break;
                    case 18:
                        // The loop variable overwritten in the body: For Each goes on from what it holds then.
                        s.AppendLine($"If Int({y}) <> 0 Then {e} = {y}");
                        break;
                    default:
                        s.AppendLine($"{x} = {e}");
                        break;
                }
                s.AppendLine($"Dump({Count})");
            }

            void Loop(StringBuilder s, int depth, Dictionary<string, string> loops, string type)
            {
                var e = $"e{type}{depth}";
                var counter = $"c{type}{depth}";
                s.AppendLine($"{counter} = 0");
                s.AppendLine($"For {e}.{type} = Each {type}");
                s.AppendLine($"{counter} = {counter} + 1 : If {counter} > 6 Then Exit");
                var inner = new Dictionary<string, string>(loops) { [type] = e };
                var n = random.Next(1, 3);
                for (var k = 0; k < n; k++) Operation(s, depth + 1, inner);
                s.AppendLine("Next");
                s.AppendLine($"Dump({Count})");
            }
        }
    }
}
