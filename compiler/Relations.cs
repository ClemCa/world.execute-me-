namespace WorldExecuteMe.Compiler;

// Positive, function-free implications. Matching premises never invents names.
public sealed class Relations
{
    private readonly Dictionary<string, int> arities = new() { ["exists"] = 1 };
    private readonly List<(Signature Variables, TupleRuleStmt Rule)> rules = [];
    public IReadOnlyDictionary<string, Call> Initial { get; private set; } = new Dictionary<string, Call>();
    public IReadOnlyDictionary<string, Call> Direct { get; private set; } = new Dictionary<string, Call>();

    public bool Declare(Signature signature) => arities.TryAdd(signature.Name, signature.Parameters.Length);
    public void AddRule(Signature signature, TupleRuleStmt rule) => rules.Add((signature, rule));
    public void Initialize(IEnumerable<Call> seeds)
    {
        Direct = seeds.DistinctBy(c => c.ToString()).ToDictionary(c => c.ToString());
        Initial = Close(Direct.Values);
    }

    public void CheckTermination(Diagnostics diagnostics)
    {
        var edges = rules.SelectMany(entry => entry.Rule.Premises.Select(p =>
            (From: p.Name, To: entry.Rule.Conclusion.Name))).ToList();
        edges.AddRange(arities.Keys.Select(name => (name, "exists")));
        var next = edges.ToLookup(edge => edge.From, edge => edge.To);
        foreach (var (_, rule) in rules.Where(entry => entry.Rule.Witness is not null))
        {
            var seen = new HashSet<string>();
            var pending = new Stack<string>();
            pending.Push(rule.Conclusion.Name);
            while (pending.TryPop(out var name))
            {
                if (!seen.Add(name)) continue;
                foreach (var target in next[name]) pending.Push(target);
            }
            if (rule.Premises.Any(p => seen.Contains(p.Name)))
                diagnostics.Error(rule.At.Line, rule.At.Column, "termination not proved: generated witness can feed a premise of its own rule");
        }
    }

    public void Validate(Call tuple, Source at, Diagnostics diagnostics)
    {
        if (!arities.TryGetValue(tuple.Name, out var arity))
            diagnostics.Error(at.Line, at.Column, $"undeclared relation '{tuple.Name}'");
        else if (tuple.Arguments.Length != arity)
            diagnostics.Error(at.Line, at.Column, $"relation '{tuple.Name}' expects {arity} arguments");
    }

    public string? CheckCases(TheoremStmt theorem, ProveStmt goal)
    {
        // These symbols cannot occur in source. Distinct parameters must not
        // unify accidentally with one another or with a program constant.
        var arbitrary = theorem.Signature.Parameters.ToDictionary(x => x, x => "$" + x);
        var cases = theorem.Body.OfType<CasesStmt>().ToArray();
        var premises = theorem.Body.OfType<TupleStmt>().Select(p => p.Tuple).ToArray();
        return Visit(0);

        string? Visit(int index)
        {
            if (index < cases.Length)
            {
                var restricted = cases[index];
                foreach (var value in restricted.Domain)
                {
                    arbitrary[restricted.Parameter] = value;
                    if (Visit(index + 1) is { } failure) return failure;
                }
                return null;
            }
            var known = Close(premises.Select(p => Substitute(p, arbitrary)));
            // Match the existential in the original pattern, not after substitution:
            // a finite case value may have the same spelling as its binder.
            const string wildcard = "?witness";
            var terms = goal.Goal.Arguments.Select(x =>
                x == goal.Witness ? wildcard : Names.Resolve(x, arbitrary)).ToArray();
            var wanted = new Call(goal.Goal.Name, terms);
            if (known.Values.Where(c => c.Name == wanted.Name).Any(c =>
                Unify(wanted, c, [wildcard], new Dictionary<string, string>()) is not null)) return null;
            return cases.Length == 0 ? "" : " for " +
                string.Join(", ", cases.Select(c => $"{c.Parameter}={arbitrary[c.Parameter]}"));
        }
    }

    internal Dictionary<string, Call> Close(IEnumerable<Call> seeds)
    {
        Dictionary<string, Call> known = [];
        Dictionary<string, string> witnesses = [];
        void Add(Call tuple)
        {
            if (!known.TryAdd(tuple.ToString(), tuple)) return;
            foreach (var arg in tuple.Arguments)
            {
                var exists = new Call("exists", [arg]);
                known.TryAdd(exists.ToString(), exists);
            }
        }
        foreach (var seed in seeds) Add(seed);
        int previous;
        do
        {
            previous = known.Count;
            var round = known.Values.ToLookup(c => c.Name);
            foreach (var (variables, rule) in rules)
            {
                IEnumerable<Dictionary<string, string>> matches = [new()];
                foreach (var premise in rule.Premises)
                {
                    matches = matches.SelectMany(binding => round[premise.Name]
                        .Select(tuple => Unify(premise, tuple, variables.Parameters, binding))
                        .OfType<Dictionary<string, string>>());
                }
                foreach (var binding in matches)
                {
                    if (rule.Witness is { } witness)
                    {
                        var instance = variables.Name + "(" + string.Join(",", variables.Parameters.Select(p => binding[p])) + ")";
                        if (!witnesses.TryGetValue(instance, out var value))
                            witnesses.Add(instance, value = "#" + witnesses.Count);
                        binding[witness] = value;
                    }
                    Add(Substitute(rule.Conclusion, binding));
                }
            }
        } while (known.Count != previous);
        return known;
    }

    private static Dictionary<string, string>? Unify(Call pattern, Call tuple, string[] variables,
        Dictionary<string, string> source)
    {
        var result = new Dictionary<string, string>(source);
        for (int i = 0; i < pattern.Arguments.Length; i++)
        {
            var term = pattern.Arguments[i];
            var value = tuple.Arguments[i];
            if (variables.Contains(term) && result.TryAdd(term, value)) continue;
            if (Names.Resolve(term, result) != value) return null;
        }
        return result;
    }

    internal static Call Substitute(Call tuple, IReadOnlyDictionary<string, string> binding) =>
        tuple with { Arguments = tuple.Arguments.Select(x => Names.Resolve(x, binding)).ToArray() };
}
