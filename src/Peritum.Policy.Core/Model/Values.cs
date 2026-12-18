using System.Globalization;

namespace Peritum.Policy.Core.Model;

public abstract record FactValue
{
    public static FactValue Bool(bool value) => new BoolFact(value);
    public static FactValue Number(decimal value) => new NumberFact(value);
    public static FactValue Text(string value) => new StringFact(value);
    public static FactValue List(IReadOnlyList<FactValue> items) => new ListFact(items);
    public static readonly FactValue Null = NullFact.Instance;
}

public sealed record BoolFact(bool Value) : FactValue;
public sealed record NumberFact(decimal Value) : FactValue;
public sealed record StringFact(string Value) : FactValue;
public sealed record ListFact(IReadOnlyList<FactValue> Items) : FactValue;
public sealed record NullFact : FactValue
{
    public static readonly NullFact Instance = new();
}

public abstract record ConditionScalar
{
    public abstract bool Matches(FactValue value);

    public static ConditionScalar FromObject(object? value) => value switch
    {
        null => NullScalar.Instance,
        bool b => new BoolScalar(b),
        string s => new StringScalar(s),
        DateTime date => new StringScalar(DateOnly.FromDateTime(date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        DateTimeOffset date => new StringScalar(DateOnly.FromDateTime(date.DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
        byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal =>
            new NumberScalar(ToDecimal(value)),
        _ => throw new ConditionSyntaxException($"Value '{value}' is not a boolean, number, string, or null."),
    };

    public static decimal ToDecimal(object value) =>
        Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture);
}

public sealed record BoolScalar(bool Value) : ConditionScalar
{
    public override bool Matches(FactValue value) => value is BoolFact fact && fact.Value == Value;
}

public sealed record NumberScalar(decimal Value) : ConditionScalar
{
    public override bool Matches(FactValue value) => value is NumberFact fact && fact.Value == Value;
}

public sealed record StringScalar(string Value) : ConditionScalar
{
    public override bool Matches(FactValue value) =>
        value is StringFact fact && string.Equals(fact.Value, Value, StringComparison.Ordinal);
}

public sealed record NullScalar : ConditionScalar
{
    public static readonly NullScalar Instance = new();
    public override bool Matches(FactValue value) => value is NullFact;
}

public enum ConditionOperator
{
    Eq,
    Ne,
    In,
    Contains,
    Gte,
    Lte,
    Exists,
}
