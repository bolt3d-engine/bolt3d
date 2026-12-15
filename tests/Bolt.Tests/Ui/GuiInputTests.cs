using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>The GUI's input: typed text is only what was typed since the window's last input step, and font names are
/// resolved against the file system once.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiInputTests
{
    static GuiInput Read(Keyboard keyboard) => GuiInput.From(keyboard, new Mouse(), [], 0, null, null);

    [Fact]
    public void Text_typed_while_the_gui_is_not_run_is_not_delivered_later()
    {
        using var t = new GuiTesting();
        var keyboard = new Keyboard();
        string typed = "";

        keyboard.Type('a');
        t.Run(g => typed = g.Input.Typed, Read(keyboard));
        Assert.Equal("a", typed);

        // Three input steps without the GUI: what is typed in them is the game's.
        for (int i = 0; i < 3; i++)
        {
            keyboard.Advance();
            keyboard.Type('w');
            keyboard.Type('d');
        }
        keyboard.Advance();
        keyboard.Type('x');
        t.Run(g => typed = g.Input.Typed, Read(keyboard));
        Assert.Equal("x", typed);

        // A step with nothing typed delivers nothing; reading twice in one step reads the same text.
        keyboard.Advance();
        Assert.Equal("", Read(keyboard).Typed);
        keyboard.Type('y');
        Assert.Equal("y", Read(keyboard).Typed);
        Assert.Equal("y", Read(keyboard).Typed);
    }

    [Fact]
    public void A_font_file_name_is_looked_up_on_disk_once()
    {
        string folder = Directory.CreateTempSubdirectory("gui-font-").FullName;
        try
        {
            using var t = new GuiTesting();
            t.Gui.Theme = Theme.Load(WriteTheme(folder));
            int before = GuiFonts.FileLookups;
            t.Run(g =>
            {
                g.Label("One");
                g.Label("Two");
            });
            t.Run(g => g.Label("Three"));
            Assert.Equal(1, GuiFonts.FileLookups - before);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    static string WriteTheme(string folder)
    {
        string path = Path.Combine(folder, "theme.txt");
        File.WriteAllText(path, "label.font = NoSuchFontAnywhere 16\n");
        return path;
    }
}
