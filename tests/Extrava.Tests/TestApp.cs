using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Extrava;

[assembly: AvaloniaTestApplication(typeof(Extrava.Tests.TestAppBuilder))]

namespace Extrava.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public class TestApp : Application
{
    public override void OnFrameworkInitializationCompleted()
    {
        Styles.Add(new ExtravaTheme());
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Test utilities: builds windows, drives layout passes, and invokes markup extensions directly.</summary>
public static class Xaml
{
    public static Window ShowWindow(Control content, double width = 800, double height = 600)
    {
        var window = new Window { Content = content, Width = width, Height = height };
        window.Show();
        LayoutPass(window);
        return window;
    }

    public static void LayoutPass(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    public static void Resize(Window window, double width, double height)
    {
        window.Width = width;
        window.Height = height;
        LayoutPass(window);
    }

    /// <summary>Runs a markup extension against a target object/property, like XAML would.</summary>
    public static object Provide(MarkupExtension extension, object targetObject, object targetProperty) =>
        extension.ProvideValue(new Provider(new ProvideValueTarget(targetObject, targetProperty)));

    public static BindingBase Binding(MarkupExtension extension, AvaloniaObject target, AvaloniaProperty property) =>
        (BindingBase)Provide(extension, target, property);

    private sealed class Provider(IProvideValueTarget target) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(IProvideValueTarget) ? target : null;
    }

    private sealed class ProvideValueTarget(object targetObject, object targetProperty) : IProvideValueTarget
    {
        public object TargetObject => targetObject;
        public object TargetProperty => targetProperty;
    }
}

/// <summary>Minimal assertion API for the console test harness.</summary>
public static class Assert
{
    public static void Equal<T>(T expected, T? actual)
    {
        if (!Equals(expected, actual))
            throw new AssertionException($"Expected '{expected}' but got '{actual}'.");
    }

    public static void True(bool? condition, string message = "Expected true.")
    {
        if (condition != true)
            throw new AssertionException(message);
    }

    public static void False(bool? condition, string message = "Expected false.")
    {
        if (condition != false)
            throw new AssertionException(message);
    }

    public static void NotNull(object? value, string message = "Expected a non-null value.")
    {
        if (value is null)
            throw new AssertionException(message);
    }

    public static T IsType<T>(object? value)
    {
        if (value is not T typed)
            throw new AssertionException($"Expected a {typeof(T)} but got '{value?.GetType()}'.");
        return typed;
    }

    public sealed class AssertionException(string message) : Exception(message);
}
