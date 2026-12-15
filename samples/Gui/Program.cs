using Bolt;
using Bolt.Ui;   // the namespace; the class is Gui

// An options menu over a cleared frame. The options are kept in .prefs beside the program, so they come back next time.
using var window = new Window(1280, 720, "Gui");
var theme = Theme.Dark;
theme["button.danger.color"] = "#e5484d";
theme["label.title.text-color"] = "#ffd166";
var gui = new Gui(window) { Theme = theme };

var prefs = Preferences.Open(Path.Combine(AppContext.BaseDirectory, ".prefs"));
bool sound = prefs.GetBool("sound", true);
float volume = prefs.GetFloat("volume", 1f);
string name = prefs.Get("player.name", "Player 1");
bool showFps = prefs.GetBool("show-fps", false);

while (window.IsOpen)
{
    using var frame = window.BeginFrame(new Color(30, 60, 90));
    if (showFps) frame.DrawText($"FPS: {window.Fps}", new(10, 10), Color.Yellow);

    gui.Begin(frame);
    using (gui.Panel("options", 0, 0, 420, 360, Anchor.Center))
    {
        gui.Label("Options", "title");
        if (gui.CheckBox("Sound", ref sound)) prefs.Set("sound", sound);
        if (gui.Slider("Volume", ref volume, 0, 1)) prefs.Set("volume", volume);
        gui.Progress(sound ? volume : 0);
        if (gui.TextField("Name", ref name)) prefs.Set("player.name", name);
        if (gui.CheckBox("Show FPS", ref showFps)) prefs.Set("show-fps", showFps);
        using (gui.Row())
        {
            if (gui.Button("Reset"))
            {
                (sound, volume, name, showFps) = (true, 1f, "Player 1", false);
                prefs.Clear();
            }
            if (gui.Button("Quit", "danger")) window.Close();
        }
    }
    gui.End();

    // The gamepad's second button always counts; Escape counts only when no text field has the keys (while the name
    // field has them, Escape leaves the field instead).
    if (gui.Back) window.Close();
    prefs.SaveIfChanged();
}
