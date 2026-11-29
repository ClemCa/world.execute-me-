using System.Globalization;
using System.Numerics;

namespace WorldExecuteMe.Compiler;

internal enum Verdict { True, False, Error, Unproven }

internal sealed record WorldEvent(string Name, string[] Arguments);
internal sealed record Failure(Source At, Verdict Verdict, string Message, Call? Reason = null);

internal sealed class Execution(int id, int? parent, Fact? premise, World world)
{
    public int Id { get; } = id;
    public int? Parent { get; } = parent;
    public Fact? Premise { get; } = premise;
    public World World { get; set; } = world;
    public List<WorldEvent> Events { get; } = [];
    public Failure? Failure { get; set; }
    public Execution? Recovery { get; set; }
    public Verdict Verdict => Failure?.Verdict ?? Verdict.True;
}

internal sealed class Evaluator(CheckedModule module, bool trace)
{
    private static readonly double FloatEpsilon = double.BitIncrement(1.0) - 1.0;
    private static readonly IReadOnlyDictionary<string, string> NoBindings = new Dictionary<string, string>();
    private readonly List<string> traceEntries = [];
    private readonly List<Execution> rehearsals = [];
    private int nextId = 1;

    public IReadOnlyList<string> TraceEntries => traceEntries;
    public IReadOnlyList<Execution> Rehearsals => rehearsals;

    public Execution Evaluate(IReadOnlyDictionary<string, string> inputs)
    {
        var root = new Execution(0, null, null, new World(module));
        var initial = root.World.Fork();
        foreach (var cell in module.Cells.Values)
        {
            if (!cell.StartsUnknown && (cell.Initial is { } value || inputs.TryGetValue(cell.Path, out value)))
            {
                initial.Values.Add(cell.Path, value);
            }
        }
        foreach (var given in module.Module.Body.OfType<GivenStmt>())
        {
            initial.Held.TryAdd(given.Fact, $"given on line {given.At.Line}");
        }
        if (initial.Refresh() is { } conflict)
        {
            Fail(root, new Failure(new Source(1, 1), Verdict.Error, conflict));
            return root;
        }
        root.World = initial;
        Execute(module.Module.Body, root);
        Recover(module.Module.Body, root, initial);
        return root;
    }

    private void Execute(List<Stmt> body, Execution scope)
    {
        foreach (var statement in body)
        {
            if (scope.Failure is not null)
            {
                break;
            }
            switch (statement)
            {
                case CellStmt or GivenStmt or RuleStmt or ActionStmt or RecoverStmt or TheoremStmt or TupleStmt or RelationStmt:
                    break;
                case ClaimStmt claim:
                {
                    var proof = Prove(claim.Condition, scope.World, NoBindings);
                    if (proof.Proven)
                    {
                        Trace(scope, $"claim proven: {proof.Reason}");
                    }
                    else
                    {
                        Fail(scope, new Failure(claim.At, Verdict.False, $"claim not proven: {proof.Reason}"));
                    }
                    break;
                }
                case WhenStmt gate:
                {
                    var proof = Prove(gate.Condition, scope.World, NoBindings);
                    Trace(scope, $"when {(proof.Proven ? "proven" : "skipped")}: {proof.Reason}");
                    if (proof.Proven)
                    {
                        Execute(gate.Body, scope);
                    }
                    break;
                }
                case SupposeStmt suppose:
                    Rehearse(suppose, scope);
                    break;
                case RepeatStmt repeat:
                    for (var pass = 0; pass < repeat.Count && scope.Failure is null; pass++)
                    {
                        Trace(scope, $"repeat {pass + 1}/{repeat.Count}");
                        Execute(repeat.Body, scope);
                    }
                    break;
                default:
                    Commit(statement, scope);
                    break;
            }
        }
    }

    private void Rehearse(SupposeStmt suppose, Execution parent)
    {
        var branch = new Execution(nextId++, parent.Id, suppose.Premise, parent.World);
        rehearsals.Add(branch);
        Trace(branch, $"suppose {suppose.Premise} (from world {parent.Id})");

        var assumed = parent.World.Fork();
        if (module.Cells.ContainsKey(suppose.Premise.Subject))
        {
            assumed.Values[suppose.Premise.Subject] = suppose.Premise.Value;
        }
        else
        {
            assumed.Held.TryAdd(suppose.Premise, "rehearsal premise");
        }
        if (assumed.Refresh() is { } conflict)
        {
            Fail(branch, new Failure(suppose.At, Verdict.False, conflict));
        }
        else
        {
            branch.World = assumed;
            Execute(suppose.Body, branch);
            Recover(suppose.Body, branch, parent.World);
        }
        Trace(branch, $"end rehearsal ({branch.Verdict.ToString().ToLowerInvariant()}); no changes committed to world {parent.Id}");
    }

    private void Recover(List<Stmt> body, Execution scope, World entry)
    {
        if (scope.Failure?.Reason is not { } reason || body.LastOrDefault() is not RecoverStmt clause
            || !clause.Reason.Matches(reason))
        {
            return;
        }
        var world = entry.Fork();
        world.CollapseReason = reason;
        var recovery = new Execution(nextId++, scope.Id, null, world);
        scope.Recovery = recovery;
        Trace(recovery, $"recover {reason} from world {scope.Id}");
        Execute(clause.Body, recovery);
    }

    private void Commit(Stmt statement, Execution scope)
    {
        var candidate = scope.World.Fork();
        var staged = new StagedEffects();
        if (Effect(statement, candidate, NoBindings, staged) is { } failure)
        {
            Fail(scope, failure);
            return;
        }
        scope.World = candidate;
        scope.Events.AddRange(staged.Events);
        foreach (var step in staged.Trace)
        {
            Trace(scope, step);
        }
    }

    private Failure? Effect(Stmt statement, World world, IReadOnlyDictionary<string, string> bindings,
        StagedEffects? staged) => statement switch
    {
        InvokeStmt invoke => Perform(invoke.Term, invoke.At, world, bindings, staged),
        SwitchStmt change => Switch(change, world, bindings, staged),
        SetStmt set => Set(set, world, bindings, staged),
        EmitStmt emit => Emit(emit, bindings, staged),
        ChangeTupleStmt change => world.ChangeTuple(Relations.Substitute(change.Tuple, bindings), change.Add)
            ? null : Error(change.At, $"no direct evidence for {Relations.Substitute(change.Tuple, bindings)}"),
        WhenStmt gate => GuardedEffects(gate, world, bindings, staged),
        RaiseStmt raise => Raise(raise, world, bindings),
        _ => throw new InvalidOperationException("expected a checked effect"),
    };

    private Failure? GuardedEffects(WhenStmt gate, World world, IReadOnlyDictionary<string, string> bindings,
        StagedEffects? staged)
    {
        if (Prove(gate.Condition, world, bindings).Proven)
            foreach (var child in gate.Body)
                if (Effect(child, world, bindings, staged) is { } failure) return failure;
        return null;
    }

    private Failure? Raise(RaiseStmt raise, World world, IReadOnlyDictionary<string, string> bindings)
    {
        if (raise.Guard is not null && !Prove(raise.Guard, world, bindings).Proven)
        {
            return null;
        }
        var reason = ResolveCall(raise.Reason, bindings);
        return new Failure(raise.At, Verdict.Unproven, $"raised {reason}", reason);
    }

    private static Failure? Emit(EmitStmt emit, IReadOnlyDictionary<string, string> bindings, StagedEffects? staged)
    {
        if (staged is not null)
        {
            var call = ResolveCall(emit.Event, bindings);
            staged.Events.Add(new WorldEvent(call.Name, call.Arguments));
            staged.Trace.Add($"emit {call}");
        }
        return null;
    }

    private Failure? Switch(SwitchStmt change, World world, IReadOnlyDictionary<string, string> bindings,
        StagedEffects? staged)
    {
        var path = Names.ResolvePath(change.Path, bindings);
        var from = Names.Resolve(change.From, bindings);
        var to = Names.Resolve(change.To, bindings);
        if (!module.Cells.TryGetValue(path, out var cell) || cell.IsInput)
        {
            return Error(change.At, $"'{path}' is not a mutable slot");
        }
        if ((!cell.Accepts(from) && !(cell.StartsUnknown && from == "unknown")) || !cell.Accepts(to))
        {
            return Error(change.At, $"switch values must belong to the domain of '{path}'");
        }
        var current = world.Values.GetValueOrDefault(path, "unknown");
        if (current != from)
        {
            return Error(change.At, $"cannot switch '{path}' from {from}: current value is {current}");
        }
        return WriteSlot(change.At, path, to, $"switch {path} from {from} to {to}", world, staged);
    }

    private Failure? Set(SetStmt set, World world, IReadOnlyDictionary<string, string> bindings, StagedEffects? staged)
    {
        var path = Names.ResolvePath(set.Path, bindings);
        if (!module.Cells.TryGetValue(path, out var cell) || cell.IsInput || cell.Numeric == NumericKind.None)
            return Error(set.At, $"'{path}' is not a mutable numeric slot");
        if (EvaluateNumber(set.Value, world, bindings) is not { } value)
            return Error(set.At, $"no finite numeric value for {set.Value}");
        var text = value.FormatAs(cell.Numeric);
        if (text is null)
            return Error(set.At, $"cannot store {value} in '{path}' ({cell.DomainLabel})");
        return WriteSlot(set.At, path, text, $"set {path} = {text}", world, staged);
    }

    private static Failure? WriteSlot(Source at, string path, string value, string trace, World world, StagedEffects? staged)
    {
        world.Values[path] = value;
        if (world.Refresh() is { } conflict)
        {
            return Error(at, conflict);
        }
        staged?.Trace.Add(trace);
        return null;
    }

    private Failure? Perform(ActionTerm term, Source at, World world, IReadOnlyDictionary<string, string> bindings,
        StagedEffects? staged)
    {
        if (term is Transfer transfer)
        {
            var resolved = new Transfer(Names.Resolve(transfer.Sender, bindings), transfer.Verb,
                Names.Resolve(transfer.Recipient, bindings), Names.Resolve(transfer.Payload, bindings));
            return Deliver(resolved, at, world, staged);
        }

        var call = ResolveCall((Call)term, bindings);
        var action = module.Actions[call.Name];
        var locals = action.Signature.Parameters.Zip(call.Arguments)
            .ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
        foreach (var statement in action.Body)
        {
            if (statement is RequiresStmt requirement)
            {
                var proof = Prove(requirement.Condition, world, locals);
                if (!proof.Proven)
                {
                    return Error(at, $"{call} blocked by requirement on line {requirement.At.Line}: {proof.Reason}");
                }
                staged?.Trace.Add($"{call} requires: {proof.Reason}");
            }
            else if (Effect(statement, world, locals, staged) is { } failure)
            {
                return failure with { At = at, Message = $"{call} failed at line {failure.At.Line}: {failure.Message}" };
            }
        }
        return null;
    }

    private Failure? Deliver(Transfer transfer, Source at, World world, StagedEffects? staged)
    {
        if (!Names.IsName(transfer.Sender) || !Names.IsName(transfer.Recipient) || !Names.IsName(transfer.Payload))
        {
            return Error(at, $"{transfer}: transfer participants and payload must be names, not numbers");
        }
        foreach (var actor in new[] { transfer.Sender, transfer.Recipient })
        {
            var path = actor + ".presence";
            if (module.Cells.ContainsKey(path) && world.Values.GetValueOrDefault(path) != "present")
            {
                return Error(at, $"{transfer}: {actor}'s presence is {world.Values.GetValueOrDefault(path, "unknown")}");
            }
        }
        var source = new Fact(transfer.Sender, Relation.Has, transfer.Payload);
        if (!world.Evidence.TryGetValue(source, out var evidence))
        {
            return Error(at, $"{transfer}: not proven that {source}");
        }
        var recipient = source with { Subject = transfer.Recipient };
        if (source == recipient)
        {
            return null;
        }
        if (module.Cells.ContainsKey(recipient.Subject))
        {
            return Error(at, $"{transfer}: cannot write slot or input '{recipient.Subject}'");
        }

        switch (transfer.Verb)
        {
            case TransferVerb.Give:
                if (!world.Held.Remove(source))
                {
                    return Error(at, $"{transfer}: the payload is supported by {evidence}, not held independently");
                }
                world.Held.TryAdd(recipient, $"gift from {transfer.Sender}");
                break;
            case TransferVerb.Grant:
                world.Held.TryAdd(recipient, $"grant from {transfer.Sender}");
                break;
            case TransferVerb.Share:
                world.Shares.Add(new Share(transfer.Sender, transfer.Recipient, transfer.Payload));
                break;
        }
        if (world.Refresh() is { } conflict)
        {
            return Error(at, $"{transfer}: {conflict}");
        }
        if (transfer.Verb == TransferVerb.Give && world.Evidence.TryGetValue(source, out var remaining))
        {
            return Error(at, $"{transfer}: the source would still have the payload ({remaining})");
        }
        staged?.Trace.Add($"{transfer} ({source} from {evidence})");
        return null;
    }

    private (bool Proven, string Reason) Prove(Condition condition, World world,
        IReadOnlyDictionary<string, string> bindings)
    {
        List<string> failures = [];
        foreach (var conjunction in condition.Alternatives)
        {
            List<string> evidence = [];
            foreach (var test in conjunction)
            {
                var result = ProveTest(test, world, bindings);
                if (!result.Proven)
                {
                    failures.Add(result.Reason);
                    break;
                }
                evidence.Add(result.Reason);
            }
            if (evidence.Count == conjunction.Length)
            {
                return (true, string.Join(" and ", evidence));
            }
        }
        return (false, string.Join("; or ", failures));
    }

    private (bool Proven, string Reason) ProveTest(Test test, World world, IReadOnlyDictionary<string, string> bindings)
    {
        if (test is FactTest fact)
        {
            var resolved = fact.Fact with
            {
                Subject = Names.ResolvePath(fact.Fact.Subject, bindings),
                Value = Names.Resolve(fact.Fact.Value, bindings),
            };
            if (world.Support(resolved) is { } support)
            {
                return (true, $"{resolved} ({support})");
            }
            if (world.Support(resolved.Opposite) is not null)
            {
                return (false, $"{resolved.Opposite} is proven, not {resolved}");
            }
            return (false, $"no evidence for {resolved}");
        }
        if (test is TupleTest tupleTest)
        {
            var tuple = Relations.Substitute(tupleTest.Tuple, bindings);
            return world.Relationships.ContainsKey(tuple.ToString())
                ? (true, $"established relation {tuple}") : (false, $"no evidence for {tuple}");
        }
        if (test is RaisedTest raised)
        {
            var reason = ResolveCall(raised.Reason, bindings);
            return world.CollapseReason?.Matches(reason) == true
                ? (true, $"recovery evidence: {reason}") : (false, $"no recovery evidence for {reason}");
        }
        if (test is ComparisonTest comparison)
        {
            if (EvaluateNumber(comparison.Left, world, bindings) is not { } left)
                return (false, $"no finite numeric value for {comparison.Left}");
            if (EvaluateNumber(comparison.Right, world, bindings) is not { } right)
                return (false, $"no finite numeric value for {comparison.Right}");
            if (comparison.Tolerance is { } toleranceExpression)
            {
                if (EvaluateNumber(toleranceExpression, world, bindings) is not { } tolerance)
                    return (false, $"no finite numeric value for tolerance {toleranceExpression}");
                if (tolerance.CompareTo(default) < 0)
                    return (false, $"tolerance must be nonnegative, got {tolerance}");
                return WithinTolerance(left, right, tolerance);
            }
            if (comparison.Operator == "~=")
                return WithinTolerance(left, right, new NumericValue(null, FloatEpsilon));
            var order = left.CompareTo(right);
            var holds = comparison.Operator switch
            {
                "<" => order < 0,
                "<=" => order <= 0,
                ">" => order > 0,
                ">=" => order >= 0,
                "==" => order == 0,
                "!=" => order != 0,
                _ => throw new InvalidOperationException("unknown numeric comparison"),
            };
            return (holds, $"{left} {comparison.Operator} {right} ({(holds ? "holds" : "does not hold")})");
        }
        var can = (CanTest)test;
        var failure = Perform(can.Term, default, world.Fork(), bindings, null);
        return failure is null ? (true, $"{can} is feasible") : (false, failure.Message);
    }

    private static (bool Proven, string Reason) WithinTolerance(NumericValue left, NumericValue right,
        NumericValue tolerance)
    {
        var holds = left.IsWithin(right, tolerance);
        return (holds, $"{left} == {right} +- {tolerance} ({(holds ? "holds" : "does not hold")})");
    }

    private static NumericValue? EvaluateNumber(NumericExpression expression, World world,
        IReadOnlyDictionary<string, string> bindings)
    {
        switch (expression)
        {
            case NumericLiteral literal:
                return NumericValue.Parse(literal.Value);
            case NumericReference reference:
                var text = bindings.GetValueOrDefault(reference.Path)
                    ?? world.Values.GetValueOrDefault(Names.ResolvePath(reference.Path, bindings));
                return text is null ? null : NumericValue.Parse(text);
            case NumericSum sum:
                if (EvaluateNumber(sum.First, world, bindings) is not { } total) return null;
                foreach (var (op, operand) in sum.Rest)
                {
                    if (EvaluateNumber(operand, world, bindings) is not { } value
                        || total.Combine(value, op) is not { } combined) return null;
                    total = combined;
                }
                return total;
            default:
                throw new InvalidOperationException("unknown numeric expression");
        }
    }

    private readonly record struct NumericValue(BigInteger? Integer, double Float)
    {
        public static NumericValue? Parse(string text) => Names.NumberKind(text) switch
        {
            NumericKind.Integer => new(BigInteger.Parse(text, CultureInfo.InvariantCulture), 0),
            NumericKind.Float => new(null, double.Parse(text, CultureInfo.InvariantCulture)),
            _ => null,
        };

        public override string ToString() => Integer?.ToString(CultureInfo.InvariantCulture) ?? Names.Float(Float);

        private double AsFloat() => Integer is { } exact
            ? double.Parse(exact.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : Float;

        public string? FormatAs(NumericKind kind)
        {
            if (kind == NumericKind.Integer) return Integer?.ToString(CultureInfo.InvariantCulture);
            var approximate = AsFloat();
            return double.IsFinite(approximate) ? Names.Float(approximate) : null;
        }

        public NumericValue? Combine(NumericValue other, string op)
        {
            if (Integer is { } left && other.Integer is { } right)
                return new(op == "+" ? left + right : left - right, 0);
            var x = AsFloat();
            var y = other.AsFloat();
            if (!double.IsFinite(x) || !double.IsFinite(y)) return null;
            var result = op == "+" ? x + y : x - y;
            return double.IsFinite(result) ? new(null, result) : null;
        }

        public int CompareTo(NumericValue other)
        {
            if (Integer is { } left)
                return other.Integer is { } right ? left.CompareTo(right) : CompareMixed(left, other.Float);
            return other.Integer is { } exact ? -CompareMixed(exact, Float) : Float.CompareTo(other.Float);
        }

        public bool IsWithin(NumericValue other, NumericValue tolerance) =>
            BigInteger.Abs(BinaryUnits() - other.BinaryUnits()) <= tolerance.BinaryUnits();

        // Measure in units of the smallest positive binary64 value (2^-1074).
        // The distance stays exact even for mixed types and cannot overflow.
        private BigInteger BinaryUnits()
        {
            if (Integer is { } exact) return exact << 1074;
            var bits = BitConverter.DoubleToUInt64Bits(Float);
            var exponent = (int)((bits >> 52) & 0x7ff);
            var fraction = bits & ((1UL << 52) - 1);
            BigInteger units = exponent == 0
                ? new BigInteger(fraction)
                : new BigInteger(fraction | (1UL << 52)) << (exponent - 1);
            return Float < 0 ? -units : units;
        }

        private static int CompareMixed(BigInteger integer, double approximate)
        {
            // Compare the represented float without rounding the integer to binary64.
            var whole = Math.Truncate(approximate);
            var order = integer.CompareTo(new BigInteger(whole));
            return order != 0 ? order : whole.CompareTo(approximate);
        }
    }

    private static Call ResolveCall(Call call, IReadOnlyDictionary<string, string> bindings) =>
        call with { Arguments = call.Arguments.Select(argument => Names.Resolve(argument, bindings)).ToArray() };

    private static Failure Error(Source at, string message) => new(at, Verdict.Error, message);

    private void Fail(Execution scope, Failure failure)
    {
        scope.Failure = failure;
        Trace(scope, $"line {failure.At.Line}: {failure.Message}");
    }

    private void Trace(Execution scope, string message)
    {
        if (trace)
        {
            traceEntries.Add($"[world {scope.Id}] {message}");
        }
    }

    private sealed class StagedEffects
    {
        public List<WorldEvent> Events { get; } = [];
        public List<string> Trace { get; } = [];
    }
}
