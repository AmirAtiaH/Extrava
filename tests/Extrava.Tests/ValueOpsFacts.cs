using System;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using static Extrava.Tests.Xaml;

namespace Extrava.Tests;

/// <summary>
/// Tests loading Assets/ValueOps.axaml — the CSS min()/max()/clamp() value operators:
/// all-constant operands fold into one number, live units re-evaluate on every push.
/// </summary>
public class ValueOpsFacts
{
    private sealed record Usage(
        StackPanel Root, Border Clamped, Border Min, Border Max, Border Constant, TextBlock Fluid);

    private static Usage Load()
    {
        var root = (StackPanel)AvaloniaXamlLoader.Load(
            new Uri("avares://Extrava.Tests/Assets/ValueOps.axaml"));

        return new Usage(
            root,
            Child<Border>(root, "Clamped"),
            Child<Border>(root, "Min"),
            Child<Border>(root, "Max"),
            Child<Border>(root, "Constant"),
            Child<TextBlock>(root, "Fluid"));
    }

    private static T Child<T>(StackPanel root, string name) where T : Control
    {
        foreach (var child in root.Children)
            if (child is T typed && typed.Name == name)
                return typed;

        throw new InvalidOperationException($"'{name}' not found in ValueOps.axaml");
    }

    [AvaloniaFact]
    public void Clamp_Tracks_The_Window_Within_Its_Limits()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 500, height: 400);

        Assert.Equal(300d, usage.Clamped.Width); // 500 × 60% = 300, within [100, 400]

        Resize(window, 800, 700);
        Assert.Equal(400d, usage.Clamped.Width); // 480 clamps to the max

        Resize(window, 300, 300);
        Assert.Equal(180d, usage.Clamped.Width); // 180 stays above the min
    }

    [AvaloniaFact]
    public void Min_And_Max_Track_The_Window()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 500, height: 400);

        Assert.Equal(300d, usage.Min.Width); // min(300, 300)
        Assert.Equal(200d, usage.Max.Width); // max(150, 200)

        Resize(window, 800, 700);
        Assert.Equal(300d, usage.Min.Width); // min(480, 300) — the constant wins
        Assert.Equal(240d, usage.Max.Width); // max(240, 200) — the unit wins

        Resize(window, 300, 300);
        Assert.Equal(180d, usage.Min.Width); // min(180, 300)
        Assert.Equal(200d, usage.Max.Width); // max(90, 200)
    }

    [AvaloniaFact]
    public void Constant_Operands_Fold_Into_A_Plain_Number()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 500, height: 400);

        // All-constant min(300, 500) needs no binding at all.
        Assert.Equal(300d, usage.Constant.Width);
    }

    [AvaloniaFact]
    public void Clamp_Scales_Font_Size_Fluently()
    {
        var usage = Load();
        var window = ShowWindow(usage.Root, width: 500, height: 400);

        Assert.Equal(20d, usage.Fluid.FontSize); // 400 × 5% = 20, within [10, 40]

        Resize(window, 800, 1000);
        Assert.Equal(40d, usage.Fluid.FontSize); // 50 clamps to the max

        Resize(window, 800, 200);
        Assert.Equal(10d, usage.Fluid.FontSize); // 10 clamps to the min
    }
}
