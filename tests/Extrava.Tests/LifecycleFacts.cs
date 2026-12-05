using System;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

/// <summary>
/// The anchor lifecycle of a shared resource condition ({e:dyn IsMobile}): when the
/// anchored page leaves the tree its operand bindings are released (the page is not
/// retained), and the condition follows the next live consumer.
/// </summary>
public class LifecycleFacts
{
    private sealed record Usage(Panel Root, Border Mobile);

    private static Usage Load()
    {
        var root = (Panel)AvaloniaXamlLoader.Load(
            new Uri("avares://Extrava.Tests/Assets/SetterUsage.axaml"));

        foreach (var child in root.Children)
            if (child is Border border && border.Name == "MobileOnly")
                return new Usage(root, border);

        throw new InvalidOperationException("'MobileOnly' not found in SetterUsage.axaml");
    }

    [AvaloniaFact]
    public void Closing_The_First_Window_Hands_The_Shared_Condition_To_The_Next()
    {
        var first = Load();
        var second = Load();

        var w1 = ShowWindow(first.Root, width: 500, height: 400);
        var w2 = ShowWindow(second.Root, width: 500, height: 400);

        // The shared IsMobile condition is anchored to the first tree, so both see
        // its geometry: rmin(500, 400) < 600.
        Assert.True(first.Mobile.IsVisible);
        Assert.True(second.Mobile.IsVisible);

        w1.Close();
        Dispatcher.UIThread.RunJobs();

        // The first tree is gone; the condition follows the second window now.
        Resize(w2, 900, 700);
        Assert.False(second.Mobile.IsVisible); // rmin(900, 700) >= 600
    }

    [AvaloniaFact]
    public void A_Tree_Shown_After_Close_Anchors_Fresh()
    {
        var first = Load();
        var w1 = ShowWindow(first.Root, width: 500, height: 400);
        Assert.True(first.Mobile.IsVisible);

        w1.Close();
        Dispatcher.UIThread.RunJobs();

        // A new page anchors the condition to its own tree, not the closed one.
        var second = Load();
        var w2 = ShowWindow(second.Root, width: 900, height: 700);
        Assert.False(second.Mobile.IsVisible);
    }
}
