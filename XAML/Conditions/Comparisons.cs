#pragma warning disable CS8981 // lowercase class names are the markup syntax

namespace Extrava.XAML;

// --- comparisons.
// {e:op rhs}       compares the subject in scope with rhs — inside a Match the subject is
//                  Match.Value, inside and/or/not it flows down from the parent condition,
//                  on a standalone bool property there is no subject and the case is simply
//                  unsatisfied (use {e:op lhs, rhs} there instead).
// {e:op lhs, rhs}  compares two operands and ignores the subject.

public sealed class eq : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public eq() { }
    public eq(object? rhs) => Rhs = rhs;
    public eq(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) == 0;
}

public sealed class neq : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public neq() { }
    public neq(object? rhs) => Rhs = rhs;
    public neq(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) != 0;
}

public sealed class gt : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public gt() { }
    public gt(object? rhs) => Rhs = rhs;
    public gt(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) > 0;
}

public sealed class gte : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public gte() { }
    public gte(object? rhs) => Rhs = rhs;
    public gte(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) >= 0;
}

public sealed class lt : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public lt() { }
    public lt(object? rhs) => Rhs = rhs;
    public lt(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) < 0;
}

public sealed class lte : Condition
{
    public object? Lhs { get; set; }
    public object? Rhs { get; set; }

    public lte() { }
    public lte(object? rhs) => Rhs = rhs;
    public lte(object? lhs, object? rhs) { Lhs = lhs; Rhs = rhs; }

    public override bool Evaluate(object? subject) =>
        Conditions.IsPending(Lhs) || Conditions.IsPending(Rhs) || Conditions.IsMissing(Lhs, subject)
            ? false
            : Conditions.Compare(Lhs ?? subject, Rhs) <= 0;
}
