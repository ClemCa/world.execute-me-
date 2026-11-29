using System.Collections.Immutable;

namespace WorldExecuteMe.Compiler;

public sealed class RecordSchemas : Dictionary<string, Dictionary<string, ItemType>>
{
    internal ItemType? Field(ItemType? type, string field) =>
        type is RecordItemType record && TryGetValue(record.Name, out var fields)
            ? fields.GetValueOrDefault(field) : null;
}

public sealed record RecordItemType(string Name) : ItemType
{
    public override string ToString() => $"record {Name}";

    internal override string? Rejection(ItemValue value, RecordSchemas records, World? world,
        Func<string, bool>? reference = null)
    {
        if (IsReference(value, reference)) return null;
        if (value is not RecordValue record || record.Name != Name)
            return $"expected a {Name} record, got {value}";
        if (!records.TryGetValue(Name, out var fields)) return $"unknown record type '{Name}'";
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (var (field, item) in record.Fields)
        {
            if (!seen.Add(field)) return $"duplicate field '{field}' in {Name}";
            if (!fields.TryGetValue(field, out var type)) return $"unknown field '{field}' in {Name}";
            if (type.Rejection(item, records, world, reference) is { } reason)
                return $"{Name}.{field}: {reason}";
        }
        foreach (var field in fields.Keys)
            if (!seen.Contains(field)) return $"missing field '{field}' in {Name}";
        return null;
    }
}

public sealed record RecordValue : ItemValue
{
    public RecordValue(string name, ImmutableArray<KeyValuePair<string, ItemValue>> fields)
    {
        Name = name;
        Fields = [.. fields.OrderBy(field => field.Key, StringComparer.Ordinal)];
    }

    public string Name { get; }
    public ImmutableArray<KeyValuePair<string, ItemValue>> Fields { get; }

    public bool Equals(RecordValue? other) =>
        other is not null && Name == other.Name && Fields.SequenceEqual(other.Fields);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Name, StringComparer.Ordinal);
        foreach (var field in Fields) hash.Add(field);
        return hash.ToHashCode();
    }

    internal override object ForJson() =>
        Fields.ToDictionary(field => field.Key, field => field.Value.ForJson(), StringComparer.Ordinal);

    public override string ToString() =>
        $"{Name}{{{string.Join(", ", Fields.Select(field => $"{field.Key}: {field.Value}"))}}}";
}
