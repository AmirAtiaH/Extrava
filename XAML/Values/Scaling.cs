using System;
using System.Globalization;
using System.Reflection;
using Avalonia;

namespace Extrava.XAML;

/// <summary>
/// Uniform / per-side value: (x), (x, y) = (x, y, x, y), (x, y, z, w).
/// Converts to Thickness and CornerRadius, so one type serves every "box" property.
/// </summary>
public struct Vector4
{
    public double x, y, z, w;

    public Vector4(double X) => (x, y, z, w) = (X, X, X, X);
    public Vector4(double X, double Y) => (x, y, z, w) = (X, Y, X, Y);
    public Vector4(double X, double Y, double Z, double W) => (x, y, z, w) = (X, Y, Z, W);

    public static Vector4 operator *(Vector4 v, double scalar) =>
        new(v.x * scalar, v.y * scalar, v.z * scalar, v.w * scalar);

    public static implicit operator Thickness(Vector4 v) => new(v.x, v.y, v.z, v.w);
    public static implicit operator CornerRadius(Vector4 v) => new(v.x, v.y, v.z, v.w);
}

/// <summary>
/// The single place where a value is scaled and shaped to the target property's type.
/// Shared by rem (global scale) and nem (font-size scale).
/// </summary>
internal static class Scaling
{
    public static object Apply(object value, double scale, Type targetType)
    {
        if (targetType == typeof(double))       return Scalar(value) * scale;
        if (targetType == typeof(Thickness))    return (Thickness)(Vector(value) * scale);
        if (targetType == typeof(CornerRadius)) return (CornerRadius)(Vector(value) * scale);

        throw new NotSupportedException($"Target type '{targetType.Name}' is not supported by rem/nem.");
    }

    public static Type TargetTypeOf(object? property) => property switch
    {
        AvaloniaProperty p => p.PropertyType,
        PropertyInfo pi    => pi.PropertyType,
        _                  => typeof(double),
    };

    public static string? NameOf(object? property) => property switch
    {
        AvaloniaProperty p => p.Name,
        PropertyInfo pi    => pi.Name,
        _                  => null,
    };

    private static double Scalar(object value) => value switch
    {
        double d       => d,
        Vector4        => throw new NotSupportedException("A single value is required for this property."),
        IConvertible n => Convert.ToDouble(n, CultureInfo.InvariantCulture),
        _              => throw new NotSupportedException($"Value type '{value.GetType().Name}' is not supported."),
    };

    private static Vector4 Vector(object value) => value switch
    {
        Vector4 v      => v,
        double d       => new(d),
        IConvertible n => new(Convert.ToDouble(n, CultureInfo.InvariantCulture)),
        _              => throw new NotSupportedException($"Value type '{value.GetType().Name}' is not supported."),
    };
}