using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;

namespace ReconMediaPlayer.App.Views;

/// <summary>
/// Says a window's own words in the language in use, and again when the language changes. It
/// looks at the words written into the window's layout (a label, a button, a tip, a name for a
/// screen reader), finds each in the table by its English, and sets the translation. The English
/// is remembered on the control, so changing language back and forth always starts from it.
/// Words that come from the model (a title, a message) are said by the model in the
/// language itself; a bound word keeps its binding here, because the new words are only a current value.
/// </summary>
public static class Localizer
{
    private static readonly AvaloniaProperty[] Spoken =
    [
        TextBlock.TextProperty,
        ContentControl.ContentProperty,
        MenuItem.HeaderProperty,
        HeaderedContentControl.HeaderProperty,
        ToolTip.TipProperty,
        AutomationProperties.NameProperty,
        TextBox.WatermarkProperty,
        ComboBox.PlaceholderTextProperty,
        Window.TitleProperty
    ];

    // The English each control was given in its layout, by property.
    private static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<AvaloniaProperty, (string English, string Said)>> English = new();

    /// <summary>Says the window's words now, and again each time the language changes, until it closes.</summary>
    public static void Follow(Window window)
    {
        void Again() => Apply(window);
        Again();
        Words.Changed += Again;
        window.Closed += (_, _) => Words.Changed -= Again;
    }

    /// <summary>Says everything in a window's layout in the language in use.</summary>
    public static void Apply(ILogical root)
    {
        foreach (var node in new[] { root }.Concat(root.GetLogicalDescendants()))
        {
            if (node is not AvaloniaObject target) continue;
            foreach (var property in Spoken) Say(target, property);
            // A menu's items are in its header's tree, not the window's logical one, until it opens.
            if (node is MenuItem { Items.Count: > 0 } menu)
                foreach (var item in menu.Items.OfType<ILogical>()) Apply(item);
        }
    }

    private static void Say(AvaloniaObject target, AvaloniaProperty property)
    {
        if (!AvaloniaPropertyRegistry.Instance.IsRegistered(target, property)) return;
        if (target.GetValue(property) is not string now) return;
        var notes = English.GetOrCreateValue(target);

        // What the layout wrote is remembered with what was set in its place. If the words are
        // something else now, something else changed them, and they are no longer the layout's.
        if (!notes.TryGetValue(property, out var note) || note.Said != now)
        {
            notes.Remove(property);
            if (Words.Row(now) is null) return;
            note = (now, now);
        }

        var said = Words.T(note.English);
        notes[property] = (note.English, said);
        // Not SetValue: a word that is bound keeps its binding, which says it again itself.
        if (said != now) target.SetCurrentValue(property, said);
    }

}
