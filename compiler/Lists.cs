using System.Collections.Immutable;

namespace WorldExecuteMe.Compiler;

public abstract record ItemType
{
    internal abstract string? Rejection(ItemValue value, RecordSchemas records, World? world,
        Func<string, bool>? reference = null);

    protected static bool IsReference(ItemValue value, Func<string, bool>? reference) =>
        value is AtomItem atom && reference?.Invoke(atom.Value) == true;
}

public sealed record ListType(ItemType Element, bool IsSet) : ItemType
{
    public override string ToString() => $"{(IsSet ? "set" : "list")}<{Element}>";
    internal override string? Rejection(ItemValue value, RecordSchemas records, World? world,
        Func<string, bool>? reference = null)
    {
        if (IsReference(value, reference)) return null;
        if (value is not ListValue list || list.IsSet != IsSet)
            return $"expected {(IsSet ? "a set" : "a list")}, got {value}";
        foreach (var item in list.Items)
        {
            if (Element.Rejection(item, records, world, reference) is { } reason) return reason;
        }
        return null;
    }
}

public sealed record ScalarItemType(string[] Domain) : ItemType
{
    public override string ToString() => string.Join(" | ", Domain);
    internal override string? Rejection(ItemValue value, RecordSchemas records, World? world,
        Func<string, bool>? reference = null)
    {
        if (IsReference(value, reference)) return null;
        if (value is AtomItem atom && (Domain switch
            {
                ["int"] => Names.NumberKind(atom.Value) == NumericKind.Integer,
                ["float"] => Names.NumberKind(atom.Value) == NumericKind.Float,
                _ => Domain.Contains(atom.Value),
            })) return null;
        return $"{value} is outside the item domain {string.Join(" | ", Domain)}";
    }
}

public sealed record EvidenceItemType(Relation Relation, string Value) : ItemType
{
    public override string ToString() => $"{(Relation == Relation.Is ? "is" : "has")} {Value}";
    internal override string? Rejection(ItemValue value, RecordSchemas records, World? world,
        Func<string, bool>? reference = null)
    {
        if (IsReference(value, reference)) return null;
        if (value is not AtomItem atom || !atom.Value.Split('.').All(Names.IsIdentifier))
            return $"expected a subject, got {value}";
        var fact = new Fact(atom.Value, Relation, Value);
        return world is null || world.Support(fact) is not null ? null : $"cannot prove {fact}";
    }
}

public abstract record ItemValue
{
    internal abstract object ForJson();
}

public sealed record AtomItem(string Value) : ItemValue
{
    internal override object ForJson() => Value;
    public override string ToString() => Value;
}

public sealed record ListValue : ItemValue
{
    public ListValue(ImmutableArray<ItemValue> items, bool isSet)
    {
        IsSet = isSet;
        Members = isSet ? items.ToImmutableHashSet() : null;
        Items = Members is null ? items : [.. Members.OrderBy(item => item.ToString(), StringComparer.Ordinal)];
    }

    public ImmutableArray<ItemValue> Items { get; }
    public bool IsSet { get; }
    private ImmutableHashSet<ItemValue>? Members { get; }
    internal bool Contains(ItemValue item) => Members?.Contains(item) ?? Items.Contains(item);

    public bool Equals(ListValue? other) =>
        other is not null && IsSet == other.IsSet && Items.SequenceEqual(other.Items);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsSet);
        foreach (var item in Items) hash.Add(item);
        return hash.ToHashCode();
    }

    internal override object ForJson() => Items.Select(item => item.ForJson()).ToArray();
    public override string ToString() => (IsSet ? "{" : "[") + string.Join(", ", Items) + (IsSet ? "}" : "]");
}
