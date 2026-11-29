namespace WorldExecuteMe.Compiler;

internal readonly record struct Share(string Source, string Recipient, string Payload);

// Rules and shares are read from current evidence, never added to Held.
// Forks share the previously computed closure until a write needs a new one.
internal sealed class World(CheckedModule module)
{
    public Dictionary<string, string> Values { get; private init; } = new(StringComparer.Ordinal);
    public Dictionary<string, ItemValue> Data { get; private init; } = new(StringComparer.Ordinal);
    public Dictionary<Fact, string> Held { get; private init; } = [];
    public HashSet<Share> Shares { get; private init; } = [];
    public Call? CollapseReason { get; set; }
    private IReadOnlyDictionary<string, Call> direct = module.Relations.Direct;
    public IReadOnlyDictionary<string, Call> Relationships { get; private set; } = module.Relations.Initial;
    public IReadOnlyDictionary<Fact, string> Evidence { get; private set; } = new Dictionary<Fact, string>();

    public World Fork() => new(module)
    {
        Values = new(Values, StringComparer.Ordinal),
        Data = new(Data, StringComparer.Ordinal),
        Held = new(Held),
        Shares = new(Shares),
        Evidence = Evidence,
        CollapseReason = CollapseReason,
        direct = direct,
        Relationships = Relationships,
    };

    public bool ChangeTuple(Call tuple, bool add)
    {
        var updated = new Dictionary<string, Call>(direct);
        if (add) updated[tuple.ToString()] = tuple;
        else if (!updated.Remove(tuple.ToString())) return false;
        Relationships = module.Relations.Close(updated.Values);
        direct = updated;
        return true;
    }

    public string? Refresh()
    {
        var facts = new Dictionary<Fact, string>(Held);
        foreach (var (path, value) in Values)
        {
            facts.Add(new Fact(path, Relation.Is, value), "current value");
            foreach (var other in module.Cells[path].Domain)
            {
                if (other != value)
                {
                    facts.Add(new Fact(path, Relation.Is, other, Negated: true), $"{path} is {value}");
                }
            }
        }

        // A fresh least fixed point is essential: a cycle of rules/shares cannot
        // keep itself alive after its last independently held premise is gone.
        bool changed;
        do
        {
            changed = false;
            var round = facts.Keys.ToHashSet();
            var byPredicate = round.ToLookup(f => (f.Relation, f.Value, f.Negated));

            foreach (var rule in module.Rules)
            {
                var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var conclusion in Match(rule, 0, bindings, round, byPredicate))
                {
                    if (module.Cells.ContainsKey(conclusion.Subject))
                    {
                        return $"rule '{rule.Signature.Name}' cannot write slot or input '{conclusion.Subject}'";
                    }
                    var premises = rule.Premises.Select(f => ResolveSubject(f, bindings));
                    changed |= facts.TryAdd(conclusion, $"rule {rule.Signature.Name} from {string.Join(" and ", premises)}");
                }
            }
            foreach (var share in Shares)
            {
                var source = new Fact(share.Source, Relation.Has, share.Payload);
                if (round.Contains(source))
                {
                    var recipient = source with { Subject = share.Recipient };
                    changed |= facts.TryAdd(recipient, $"shared from {source}");
                }
            }
        } while (changed);

        foreach (var fact in facts.Keys)
        {
            if (!fact.Negated && facts.TryGetValue(fact.Opposite, out var opposition))
            {
                return $"conflicting evidence: {fact} ({facts[fact]}) and {fact.Opposite} ({opposition})";
            }
        }
        Evidence = facts;
        return null;
    }

    public string? Support(Fact fact) => Evidence.GetValueOrDefault(fact) ?? NumericNegation(fact);

    // For numeric domains, establish only the unequal values that are queried.
    private string? NumericNegation(Fact fact)
    {
        if (fact is { Relation: Relation.Is, Negated: true }
            && module.Cells.TryGetValue(fact.Subject, out var cell) && cell.Numeric != NumericKind.None && cell.Accepts(fact.Value)
            && Values.TryGetValue(fact.Subject, out var value) && value != fact.Value)
            return $"{fact.Subject} is {value}";
        return null;
    }

    private IEnumerable<Fact> Match(Rule rule, int index, Dictionary<string, string> bindings,
        HashSet<Fact> known, ILookup<(Relation, string, bool), Fact> byPredicate)
    {
        if (index == rule.Premises.Length)
        {
            yield return ResolveSubject(rule.Conclusion, bindings);
            yield break;
        }

        var premise = rule.Premises[index];
        var head = Names.Head(premise.Subject);
        if (!rule.Signature.Parameters.Contains(head) || bindings.ContainsKey(head))
        {
            var resolved = ResolveSubject(premise, bindings);
            if (known.Contains(resolved) || NumericNegation(resolved) is not null)
            {
                foreach (var fact in Match(rule, index + 1, bindings, known, byPredicate))
                {
                    yield return fact;
                }
            }
            yield break;
        }

        var suffix = premise.Subject[head.Length..];
        var candidates = byPredicate[(premise.Relation, premise.Value, premise.Negated)];
        if (premise is { Relation: Relation.Is, Negated: true } && Names.NumberKind(premise.Value) != NumericKind.None)
        {
            candidates = candidates.Concat(Values.Keys.Select(path => premise with { Subject = path })
                .Where(fact => NumericNegation(fact) is not null));
        }
        foreach (var candidate in candidates)
        {
            var subject = Names.Head(candidate.Subject);
            if (candidate.Subject[subject.Length..] != suffix)
            {
                continue;
            }
            bindings.Add(head, subject);
            foreach (var fact in Match(rule, index + 1, bindings, known, byPredicate))
            {
                yield return fact;
            }
            bindings.Remove(head);
        }
    }

    private static Fact ResolveSubject(Fact fact, IReadOnlyDictionary<string, string> bindings) =>
        fact with { Subject = Names.ResolvePath(fact.Subject, bindings) };
}
