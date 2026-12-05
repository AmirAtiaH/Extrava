#pragma warning disable CS8981 // lowercase class names are the markup syntax

namespace Extrava.XAML;

// --- logic. The subject flows into operands that don't have their own left side.
// {e:and a, b, c} works too (the XAML compiler matches constructors by argument count);
// for more operands chain: {e:and {e:and a, b}, c}.

public sealed class and : Condition
{
    private readonly object?[]? _operands;

    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public and() { }
    public and(object? lhs) => Lhs = lhs;
    public and(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }
    public and(object? first, object? second, object? third) => _operands = new[] { first, second, third };

    public override bool Evaluate(object? subject)
    {
        if (_operands is { Length: > 0 })
        {
            foreach (var operand in _operands)
                if (!Conditions.Evaluate(operand, subject))
                    return false;
            return true;
        }

        return Conditions.Evaluate(Lhs ?? subject, subject) && Conditions.Evaluate(Rhs, subject);
    }
}

public sealed class or : Condition
{
    private readonly object?[]? _operands;

    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public or() { }
    public or(object? lhs) => Lhs = lhs;
    public or(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }
    public or(object? first, object? second, object? third) => _operands = new[] { first, second, third };

    public override bool Evaluate(object? subject)
    {
        if (_operands is { Length: > 0 })
        {
            foreach (var operand in _operands)
                if (Conditions.Evaluate(operand, subject))
                    return true;
            return false;
        }

        return Conditions.Evaluate(Lhs ?? subject, subject) || Conditions.Evaluate(Rhs, subject);
    }
}

public sealed class not : Condition
{
    public object? Cond { get; set; }

    public not() { }
    public not(object? cond) => Cond = cond;

    public override bool Evaluate(object? subject) => !Conditions.Evaluate(Cond, subject);
}

public sealed class isnull : Condition
{
    public override bool Evaluate(object? subject) => subject is null;
}

public sealed class issome : Condition
{
    public override bool Evaluate(object? subject) => subject is not null;
}
