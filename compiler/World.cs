namespace WorldExecuteMe.Compiler;

internal readonly record struct Share(string Source, string Recipient, string Payload);
internal sealed record FactProof(string Reason, Fact[] Premises, Share[] Shares)
{
    public override string ToString() => Reason;
}

internal sealed record ClaimGuard(Fact[] Facts, Func<World, bool>? Verify);
internal sealed record ConditionalClaim(Fact[] Assumptions, Fact Conclusion, Source At,
    Func<World, bool>? VerifyOutcome = null, bool ProjectsSlot = false, Func<World, bool>? VerifyGuard = null)
{
    public bool RequiresVerification => VerifyOutcome is not null || VerifyGuard is not null;
    public bool Verify(World world) => (VerifyGuard?.Invoke(world) ?? true) && (VerifyOutcome?.Invoke(world) ?? true);
}
internal sealed record ConditionalProof(ConditionalClaim Claim, FactProof Proof);
internal readonly record struct EvidenceConflict(string Message, bool Contradictory);

// Derived evidence is read from the current world, never added to Held.
// Forks share the previously computed closure until a write needs a new one.
internal sealed class World(CheckedModule module)
{
    public Dictionary<string, string> Values { get; private init; } = new(StringComparer.Ordinal);
    private Dictionary<string, string> projectedValues = new(StringComparer.Ordinal);
    private HashSet<string> assumedSlots = new(StringComparer.Ordinal);
    public Dictionary<string, ItemValue> Data { get; private init; } = new(StringComparer.Ordinal);
    public Dictionary<Fact, string> Held { get; private init; } = [];
    public HashSet<Share> Shares { get; private init; } = [];
    public Call? CollapseReason { get; set; }
    private IReadOnlyDictionary<string, Call> direct = module.Relations.Direct;
    public IReadOnlyDictionary<string, Call> Relationships { get; private set; } = module.Relations.Initial;
    public IReadOnlyDictionary<Fact, FactProof> Evidence { get; private set; } = new Dictionary<Fact, FactProof>();
    private List<ConditionalProof> conditionalProofs = [];
    public bool HasPredictions => conditionalProofs.Any(proof => proof.Claim.RequiresVerification);
    public string? Value(string path) => projectedValues.GetValueOrDefault(path) ?? Values.GetValueOrDefault(path);

    public void AssumeSlot(string path, string value)
    {
        Values[path] = value;
        assumedSlots.Add(path);
    }

    public World Fork() => new(module)
    {
        Values = new(Values, StringComparer.Ordinal),
        projectedValues = new(projectedValues, StringComparer.Ordinal),
        assumedSlots = new(assumedSlots, StringComparer.Ordinal),
        Data = new(Data, StringComparer.Ordinal),
        Held = new(Held),
        Shares = new(Shares),
        Evidence = Evidence,
        conditionalProofs = [.. conditionalProofs],
        CollapseReason = CollapseReason,
        direct = direct,
        Relationships = Relationships,
    };

    public World ProbeFork()
    {
        var probe = Fork();
        // A probe must establish its outcome without using any prediction,
        // including the very prediction being evaluated.
        probe.conditionalProofs.RemoveAll(proof => proof.Claim.RequiresVerification || proof.Claim.ProjectsSlot);
        return probe;
    }

    public bool ChangeTuple(Call tuple, bool add)
    {
        var updated = new Dictionary<string, Call>(direct);
        if (add) updated[tuple.ToString()] = tuple;
        else if (!updated.Remove(tuple.ToString())) return false;
        Relationships = module.Relations.Close(updated.Values);
        direct = updated;
        return true;
    }

    public bool AddProof(ConditionalClaim claim, World verified)
    {
        if (!claim.Verify(verified)) return false;
        if (claim.ProjectsSlot)
        {
            if (claim.Assumptions.Contains(claim.Conclusion)) return false;
            if (claim.VerifyGuard is not null || !conditionalProofs.Any(entry => entry.Claim.ProjectsSlot
                    && entry.Claim.VerifyGuard is null
                    && entry.Claim.Conclusion == claim.Conclusion
                    && claim.Assumptions.ToHashSet().SetEquals(entry.Claim.Assumptions)))
            {
                conditionalProofs.Add(new(claim, new($"rehearsal slot claim on line {claim.At.Line}",
                    claim.Assumptions, [])));
            }
            return true;
        }
        if (claim.VerifyOutcome is not null)
        {
            conditionalProofs.Add(new(claim, new($"rehearsal prediction on line {claim.At.Line} from {string.Join(" and ", claim.Assumptions)}",
                claim.Assumptions, [])));
            return true;
        }
        if (module.Cells.ContainsKey(claim.Conclusion.Subject) || !verified.Evidence.ContainsKey(claim.Conclusion))
            return false;

        var leaves = claim.Assumptions.ToHashSet();
        var links = new HashSet<Share>();
        var visited = new HashSet<Fact>();
        var pending = new Stack<Fact>();
        pending.Push(claim.Conclusion);
        while (pending.TryPop(out var fact))
        {
            if (!visited.Add(fact)) continue;
            if (!verified.Evidence.TryGetValue(fact, out var proof) || proof.Premises.Length == 0
                || verified.conditionalProofs.Any(entry => ReferenceEquals(entry.Proof, proof)
                     && entry.Claim.RequiresVerification))
            {
                leaves.Add(fact);
                continue;
            }
            links.UnionWith(proof.Shares);
            foreach (var premise in proof.Premises) pending.Push(premise);
        }

        // A claim of a premise or of already held evidence cannot supply new support.
        if (leaves.Contains(claim.Conclusion)) return false;
        if (claim.VerifyGuard is not null || !conditionalProofs.Any(existing => existing.Claim.At == claim.At
                && existing.Claim.Conclusion == claim.Conclusion
                && existing.Claim.VerifyGuard is null
                && leaves.SetEquals(existing.Proof.Premises) && links.SetEquals(existing.Proof.Shares)))
        {
            conditionalProofs.Add(new(claim, new($"rehearsal claim on line {claim.At.Line} from {string.Join(" and ", leaves)}",
                [.. leaves], [.. links])));
        }
        return true;
    }

    public bool SupportsImplication(Fact[] premises, Fact conclusion, World assumed)
    {
        var assumptions = premises.ToHashSet();
        return conditionalProofs.Any(entry => entry.Claim.Conclusion == conclusion
            && assumptions.SetEquals(entry.Claim.Assumptions)
            && entry.Proof.Premises.All(fact => assumed.Support(fact) is not null)
            && entry.Proof.Shares.All(assumed.Shares.Contains)
            && entry.Claim.Verify(assumed));
    }

    public EvidenceConflict? Refresh()
    {
        // Start from stored values each time; an old projection cannot keep itself alive.
        projectedValues = new(StringComparer.Ordinal);
        var seen = new List<Dictionary<string, string>> { projectedValues };
        while (true)
        {
            if (CloseEvidence(out var facts) is { } invalid) return invalid;
            var next = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (claim, proof) in conditionalProofs)
            {
                if (!claim.ProjectsSlot || assumedSlots.Contains(claim.Conclusion.Subject)
                    || !proof.Premises.All(fact => facts.ContainsKey(fact) || CellTest(fact) is not null)
                    || !claim.Verify(this))
                    continue;
                var (path, _, value, _) = claim.Conclusion;
                if (next.TryGetValue(path, out var previous) && previous != value)
                    return new($"conflicting evidence: '{path}' is projected as both {previous} and {value}", true);
                next[path] = value;
            }
            if (SameValues(projectedValues, next))
            {
                foreach (var (fact, proof) in facts)
                {
                    if (!fact.Negated && facts.TryGetValue(fact.Opposite, out var opposite))
                        return new($"conflicting evidence: {fact} ({proof}) and {fact.Opposite} ({opposite})", true);
                }
                Evidence = facts;
                return null;
            }
            if (seen.Any(previous => SameValues(previous, next)))
                return new("conditional slot claims do not settle on a consistent state", true);
            projectedValues = next;
            seen.Add(next);
        }
    }

    private static bool SameValues(Dictionary<string, string> left, Dictionary<string, string> right) =>
        left.Count == right.Count && left.All(entry => right.GetValueOrDefault(entry.Key) == entry.Value);

    private EvidenceConflict? CloseEvidence(out Dictionary<Fact, FactProof> facts)
    {
        facts = Held.ToDictionary(entry => entry.Key, entry => new FactProof(entry.Value, [], []));
        foreach (var path in Values.Keys.Concat(projectedValues.Keys).Distinct())
        {
            var value = Value(path)!;
            facts.Add(new Fact(path, Relation.Is, value), new("current value", [], []));
            foreach (var other in module.Cells[path].Domain)
            {
                if (other != value)
                {
                    facts.Add(new Fact(path, Relation.Is, other, Negated: true), new($"{path} is {value}", [], []));
                }
            }
        }

        // A fresh least fixed point is essential: a cycle of deductions cannot
        // keep itself alive after its last independently held premise is gone.
        var predictions = new Dictionary<ConditionalClaim, bool>();
        bool changed;
        do
        {
            changed = false;
            var round = facts.Keys.ToHashSet();
            var byPredicate = round.ToLookup(f => (f.Relation, f.Value, f.Negated));

            foreach (var (claim, proof) in conditionalProofs)
            {
                if (!claim.ProjectsSlot && proof.Premises.All(fact => round.Contains(fact) || CellTest(fact) is not null)
                    && proof.Shares.All(Shares.Contains)
                    && (!claim.RequiresVerification || VerifyPrediction(claim)))
                    changed |= facts.TryAdd(claim.Conclusion, proof);
            }
            foreach (var rule in module.Rules)
            {
                var bindings = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var conclusion in Match(rule, 0, bindings, round, byPredicate))
                {
                    if (module.Cells.ContainsKey(conclusion.Subject))
                    {
                        return new($"rule '{rule.Signature.Name}' cannot write slot or input '{conclusion.Subject}'", false);
                    }
                    var premises = rule.Premises.Select(f => ResolveSubject(f, bindings)).ToArray();
                    changed |= facts.TryAdd(conclusion, new($"rule {rule.Signature.Name} from {string.Join(" and ", premises)}",
                        premises, []));
                }
            }
            foreach (var share in Shares)
            {
                var source = new Fact(share.Source, Relation.Has, share.Payload);
                if (round.Contains(source))
                {
                    var recipient = source with { Subject = share.Recipient };
                    changed |= facts.TryAdd(recipient, new($"shared from {source}", [source], [share]));
                }
            }
        } while (changed);

        return null;

        bool VerifyPrediction(ConditionalClaim claim)
        {
            if (!predictions.TryGetValue(claim, out var verified))
            {
                verified = claim.Verify(this);
                predictions.Add(claim, verified);
            }
            return verified;
        }
    }

    public string? Support(Fact fact) => Evidence.GetValueOrDefault(fact)?.Reason ?? CellTest(fact);

    private string? CellTest(Fact fact)
    {
        if (module.Cells.TryGetValue(fact.Subject, out var cell) && cell.IsUnknownTest(fact))
        {
            var value = Value(fact.Subject);
            return (value is null) != fact.Negated
                ? value is null ? "no value is known" : $"current value is {value}"
                : null;
        }
        return NumericNegation(fact);
    }

    // For numeric domains, establish only the unequal values that are queried.
    private string? NumericNegation(Fact fact)
    {
        if (fact is { Relation: Relation.Is, Negated: true }
            && module.Cells.TryGetValue(fact.Subject, out var cell) && cell.Numeric != NumericKind.None && cell.Accepts(fact.Value)
            && Value(fact.Subject) is { } value && value != fact.Value)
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
            candidates = candidates.Concat(Values.Keys.Concat(projectedValues.Keys).Distinct().Select(path => premise with { Subject = path })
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
