namespace Bolt.Ui;

/// <summary>What a text field keeps between frames: the caret, the other end of the selection, how far the text is
/// scrolled, and when the caret's blink started. Positions are character indexes of the value; the editing methods
/// change the value they are given and keep the indexes within it.</summary>
internal sealed class TextEditState
{
    /// <summary>The caret: the index of the character it is before.</summary>
    public int Caret;

    /// <summary>The other end of the selection; equal to <see cref="Caret"/> when nothing is selected.</summary>
    public int Anchor;

    /// <summary>How far the text is scrolled to the left, in GUI units.</summary>
    public float Scroll;

    /// <summary>The input time the caret last moved; it shows for half a second from then, then blinks.</summary>
    public double BlinkFrom;

    /// <summary>The editing key held down to repeat (Left, Right, Backspace or Delete), or null.</summary>
    public Key? RepeatKey;

    /// <summary>The input time the held <see cref="RepeatKey"/> next acts again.</summary>
    public double RepeatAt;

    /// <summary>True when some text is selected.</summary>
    public bool HasSelection => Caret != Anchor;

    /// <summary>The start of the selection.</summary>
    public int SelectionStart => Math.Min(Caret, Anchor);

    /// <summary>The end of the selection.</summary>
    public int SelectionEnd => Math.Max(Caret, Anchor);

    /// <summary>Keeps the caret and the selection within a text of a length.</summary>
    public void Clamp(int length)
    {
        Caret = Math.Clamp(Caret, 0, length);
        Anchor = Math.Clamp(Anchor, 0, length);
    }

    /// <summary>Moves the caret to an index. With <paramref name="extend"/> the selection grows or shrinks to it;
    /// without, nothing stays selected.</summary>
    public void MoveTo(int index, bool extend)
    {
        Caret = index;
        if (!extend)
            Anchor = index;
    }

    /// <summary>Moves the caret one character left or right (<paramref name="step"/> -1 or 1). Without
    /// <paramref name="extend"/>, a selection collapses to its start or end instead.</summary>
    public void Step(int step, int length, bool extend)
    {
        if (!extend && HasSelection)
            MoveTo(step < 0 ? SelectionStart : SelectionEnd, false);
        else
            MoveTo(Math.Clamp(Caret + step, 0, length), extend);
    }

    /// <summary>Selects the whole text.</summary>
    public void SelectAll(int length)
    {
        Anchor = 0;
        Caret = length;
    }

    /// <summary>The selected part of a text.</summary>
    public string Selected(string text) => text[SelectionStart..SelectionEnd];

    /// <summary>Puts text at the caret in place of the selection; the caret ends after it.</summary>
    public void Insert(ref string text, string inserted)
    {
        int start = SelectionStart;
        text = string.Concat(text.AsSpan(0, start), inserted, text.AsSpan(SelectionEnd));
        MoveTo(start + inserted.Length, false);
    }

    /// <summary>Removes the selection, or the character before the caret (<paramref name="forward"/> false) or after
    /// it (true).</summary>
    public void Erase(ref string text, bool forward)
    {
        if (!HasSelection)
        {
            if (forward ? Caret >= text.Length : Caret <= 0)
                return;
            Anchor = forward ? Caret + 1 : Caret - 1;
        }
        Insert(ref text, "");
    }
}
