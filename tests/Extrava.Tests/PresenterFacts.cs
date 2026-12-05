using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Extrava.UI;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

/// <summary>
/// Presenter renders Content into the layout around its ContentPresenter slot — these
/// cover the slot handling and the incremental add/remove fast paths.
/// </summary>
public class PresenterFacts
{
    private sealed record Fixture(Presenter Presenter, StackPanel Layout, ContentPresenter Slot);

    private static Fixture Slotted()
    {
        var layout = new StackPanel();
        var slot = new ContentPresenter();

        layout.Children.Add(new Border { Name = "before" });
        layout.Children.Add(slot);
        layout.Children.Add(new Border { Name = "after" });

        return new Fixture(new Presenter { Layout = layout }, layout, slot);
    }

    /// <summary>Child names, with wrapped non-control content shown as its text.</summary>
    private static string Layout(StackPanel layout) =>
        string.Join(",", layout.Children.Select(c =>
            (c as Border)?.Name is { } name ? name
                : c is ContentPresenter { Content: string text } ? text
                : c.GetType().Name));

    [AvaloniaFact]
    public void Content_Loads_Around_The_Slot_In_Order()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add(new Border { Name = "a" });
        f.Presenter.Content.Add(new Border { Name = "b" });
        f.Presenter.Content.Add(new Border { Name = "c" });

        // The slot is replaced by the content, which lands between the layout's own children.
        Assert.Equal("before,a,b,c,after", Layout(f.Layout));
    }

    [AvaloniaFact]
    public void Incremental_Add_Inserts_At_The_Right_Position()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add(new Border { Name = "a" });
        f.Presenter.Content.Add(new Border { Name = "c" });
        f.Presenter.Content.Insert(1, new Border { Name = "b" }); // middle
        f.Presenter.Content.Insert(0, new Border { Name = "z" }); // front

        Assert.Equal("before,z,a,b,c,after", Layout(f.Layout));
    }

    [AvaloniaFact]
    public void Incremental_Remove_Only_Removes_That_Item()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add(new Border { Name = "a" });
        f.Presenter.Content.Add(new Border { Name = "b" });
        f.Presenter.Content.Add(new Border { Name = "c" });

        f.Presenter.Content.RemoveAt(0); // remove "a"

        Assert.Equal("before,b,c,after", Layout(f.Layout));
    }

    [AvaloniaFact]
    public void Removing_The_Last_Item_Restores_The_Slot()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add(new Border { Name = "a" });
        f.Presenter.Content.Add(new Border { Name = "b" });
        Assert.Equal("before,a,b,after", Layout(f.Layout)); // slot replaced

        f.Presenter.Content.RemoveAt(1);
        f.Presenter.Content.RemoveAt(0);

        Assert.Equal("before,ContentPresenter,after", Layout(f.Layout)); // slot is back
    }

    [AvaloniaFact]
    public void Non_Control_Items_Are_Wrapped_By_A_ContentPresenter()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add("text-a");
        f.Presenter.Content.Add(new Border { Name = "b" });

        Assert.Equal("before,text-a,b,after", Layout(f.Layout));
    }

    [AvaloniaFact]
    public void Slotless_Layout_Appends_In_Order()
    {
        var layout = new StackPanel();
        var presenter = new Presenter { Layout = layout };
        ShowWindow(presenter);

        presenter.Content.Add(new Border { Name = "a" });
        presenter.Content.Add(new Border { Name = "b" });
        presenter.Content.Insert(1, new Border { Name = "c" });

        Assert.Equal("a,c,b", Layout(layout));
    }

    [AvaloniaFact]
    public void Stale_Fast_Path_Falls_Back_To_A_Rebuild()
    {
        var f = Slotted();
        ShowWindow(f.Presenter);

        f.Presenter.Content.Add(new Border { Name = "a" });
        f.Layout.Children.RemoveAt(1); // externally remove the rendered "a"

        f.Presenter.Content.Add(new Border { Name = "b" });

        // The tracked control is gone, so the fast path bails and everything is re-rendered.
        Assert.Equal("before,a,b,after", Layout(f.Layout));
    }
}
