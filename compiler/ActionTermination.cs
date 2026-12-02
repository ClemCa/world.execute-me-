namespace WorldExecuteMe.Compiler;

// Explore deterministic, closed finite-slot actions. Only active entries
// witness divergence: two completed calls can legitimately start identically.
internal static class ActionTermination
{
    public static string? Check(string start, Dictionary<string, ActionStmt> actions,
        Dictionary<string, CellStmt> cells)
    {
        if (ConsumesTuples(start, actions)) return null;
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>();
        var pending = new Stack<string>();
        pending.Push(start);
        while (pending.TryPop(out var name))
        {
            if (!seen.Add(name)) continue;
            var action = actions[name];
            if (action.Signature.Parameters.Length != 0 || !Supported(action.Body))
                return $"termination not proved for recursive action '{start}': '{name}' is outside finite-slot analysis";
        }

        var slots = paths.ToArray();
        var values = new Dictionary<string, string>();
        var active = new HashSet<string>();
        string? diagnostic = null;
        int budget = 100000;
        if (slots.Length > 64) return $"termination not proved for '{start}': too many slots";
        Explore(0);
        return diagnostic;

        bool Supported(List<Stmt> body)
        {
            foreach (var stmt in body)
            {
                switch (stmt)
                {
                    case SwitchStmt change when cells.TryGetValue(change.Path, out var slot) && slot.Numeric == NumericKind.None:
                        paths.Add(change.Path);
                        break;
                    case InvokeStmt { Term: Call call }:
                        pending.Push(call.Name);
                        break;
                    case WhenStmt gate when ConditionSupported(gate.Condition) && Supported(gate.Body):
                    case RequiresStmt requirement when ConditionSupported(requirement.Condition):
                    case EmitStmt:
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        bool ConditionSupported(Condition condition)
        {
            foreach (var test in condition.Alternatives.SelectMany(c => c))
            {
                if (test is not FactTest f || !cells.TryGetValue(f.Fact.Subject, out var slot)
                    || slot.IsInput || slot.Numeric != NumericKind.None)
                    return false;
                paths.Add(f.Fact.Subject);
            }
            return true;
        }

        void Explore(int index)
        {
            if (index == slots.Length)
            {
                var state = new Dictionary<string, string>(values);
                CallAction(start, state);
                return;
            }
            var path = slots[index];
            var cell = cells[path];
            foreach (var value in cell.StartsUnknown ? cell.Domain.Append("unknown") : cell.Domain)
            {
                values[path] = value;
                Explore(index + 1);
                if (diagnostic is not null) return;
            }
        }

        bool CallAction(string name, Dictionary<string, string> state)
        {
            var entry = $"{name}({string.Join(", ", slots.Select(s => $"{s}={state[s]}"))})";
            if (!active.Add(entry))
            {
                diagnostic = $"recursive action loops: re-entered {entry}";
                return false;
            }
            if (active.Count > 128 || --budget < 0)
            {
                diagnostic = $"termination not proved for '{start}': finite-slot analysis limit reached";
                return false;
            }
            bool returned = Run(actions[name].Body, state);
            active.Remove(entry);
            return returned;
        }

        bool Run(List<Stmt> body, Dictionary<string, string> state)
        {
            bool Proven(Condition condition) => condition.Alternatives.Any(group => group.Cast<FactTest>()
                .All(t => Matches(t.Fact)));

            bool Matches(Fact fact)
            {
                var cell = cells[fact.Subject];
                var value = state[fact.Subject];
                var unassigned = cell.StartsUnknown && value == "unknown";
                return cell.IsUnknownTest(fact)
                    ? unassigned != fact.Negated
                    : !unassigned && (value == fact.Value) != fact.Negated;
            }
            foreach (var stmt in body)
            {
                switch (stmt)
                {
                    case WhenStmt gate when Proven(gate.Condition) && !Run(gate.Body, state):
                    case RequiresStmt requirement when !Proven(requirement.Condition):
                    case InvokeStmt { Term: Call call } when !CallAction(call.Name, state):
                        return false;
                    case SwitchStmt change:
                        if (state[change.Path] != change.From) return false;
                        state[change.Path] = change.To;
                        break;
                }
            }
            return true;
        }
    }

    private static bool ConsumesTuples(string start, Dictionary<string, ActionStmt> actions)
    {
        // A successful sequential remove decreases the measure on subsequent
        // calls. A remove inside a conditional does not dominate later calls.
        var uncheckedEdges = new Dictionary<string, List<string>>();
        var pending = new Stack<string>();
        pending.Push(start);
        while (pending.TryPop(out var name))
        {
            if (uncheckedEdges.ContainsKey(name)) continue;
            List<string> edges = [];
            uncheckedEdges[name] = edges;
            if (!Walk(actions[name].Body, false, edges)) return false;
        }
        HashSet<string> open = [], done = [];
        return uncheckedEdges.Keys.All(Acyclic);

        bool Acyclic(string name)
        {
            if (done.Contains(name)) return true;
            if (!open.Add(name) || !uncheckedEdges[name].All(Acyclic)) return false;
            open.Remove(name);
            done.Add(name);
            return true;
        }

        bool Walk(List<Stmt> body, bool decreased, List<string> edges)
        {
            foreach (var stmt in body)
            {
                switch (stmt)
                {
                    case ChangeTupleStmt { Add: false }:
                        decreased = true;
                        break;
                    case InvokeStmt { Term: Call call }:
                        pending.Push(call.Name);
                        if (!decreased) edges.Add(call.Name);
                        break;
                    case WhenStmt gate when NoProbe(gate.Condition) && Walk(gate.Body, decreased, edges):
                    case RequiresStmt requirement when NoProbe(requirement.Condition):
                    case EmitStmt or SwitchStmt or SetStmt:
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        static bool NoProbe(Condition condition) =>
            condition.Alternatives.SelectMany(c => c).All(t => t switch
            {
                CanTest => false,
                QuantifiedTest quantified => NoProbe(quantified.Body),
                _ => true,
            });
    }
}
