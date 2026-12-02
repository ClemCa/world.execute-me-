using System.Globalization;
using System.Numerics;
using Bindings = System.Collections.Immutable.ImmutableDictionary<string, WorldExecuteMe.Compiler.ItemValue>;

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
    public List<ConditionalClaim> Claims { get; } = [];
    public List<ClaimGuard> Guards { get; } = [];
    public Failure? Failure { get; set; }
    public Execution? Recovery { get; set; }
    public Verdict Verdict => Failure?.Verdict ?? Verdict.True;
}

internal sealed class Evaluator(CheckedModule module, bool trace)
{
    private static readonly double FloatEpsilon = double.BitIncrement(1.0) - 1.0;
    private static readonly Bindings NoBindings = Bindings.Empty.WithComparers(StringComparer.Ordinal);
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
            Fail(root, Conflict(new Source(1, 1), conflict));
            return root;
        }
        foreach (var cell in module.Cells.Values)
        {
            if (cell.InitialData is { } value && cell.DataType!.Rejection(value, module.Records, initial) is { } reason)
            {
                root.World = initial;
                Fail(root, InvalidData(cell.At, cell, reason));
                Recover(module.Module.Body, root, initial, NoBindings);
                return root;
            }
        }
        foreach (var cell in module.Cells.Values)
        {
            if (cell.InitialData is { } value)
                initial.Data.Add(cell.Path, value);
        }
        root.World = initial;
        Execute(module.Module.Body, root, NoBindings);
        Recover(module.Module.Body, root, initial, NoBindings);
        return root;
    }

    private void Execute(List<Stmt> body, Execution scope, Bindings bindings)
    {
        foreach (var statement in body)
        {
            if (scope.Failure is not null)
            {
                break;
            }
            switch (statement)
            {
                case CellStmt or GivenStmt or RuleStmt or ActionStmt or RecoverStmt or TheoremStmt or TupleStmt or RelationStmt or RecordStmt:
                    break;
                case ClaimStmt claim:
                {
                    var keyword = claim.Local ? "assert" : "claim";
                    var proof = Prove(claim.Condition, scope.World, bindings);
                    if (proof.Proven)
                    {
                        Trace(scope, $"{keyword} proven: {proof.Reason}");
                        if (!claim.Local && scope.Premise is not null)
                            CollectClaims(claim, scope, bindings);
                    }
                    else
                    {
                        Fail(scope, new Failure(claim.At, Verdict.False, $"{keyword} not proven: {proof.Reason}"));
                    }
                    break;
                }
                case ProjectedClaimStmt prediction:
                    CollectPrediction(prediction, scope, bindings);
                    break;
                case AssertImplicationStmt implication:
                    AssertImplication(implication, scope, bindings);
                    break;
                case WhenStmt gate:
                {
                    var proof = Prove(gate.Condition, scope.World, bindings);
                    Trace(scope, $"when {(proof.Proven ? "proven" : "skipped")}: {proof.Reason}");
                    if (proof.Proven)
                    {
                        scope.Guards.Add(CaptureGuard(gate.Condition, scope.World, bindings));
                        Execute(gate.Body, scope, bindings);
                        scope.Guards.RemoveAt(scope.Guards.Count - 1);
                    }
                    break;
                }
                case SupposeStmt suppose:
                    Rehearse(suppose, scope, bindings);
                    break;
                case RepeatStmt repeat:
                    for (var pass = 0; pass < repeat.Count && scope.Failure is null; pass++)
                    {
                        Trace(scope, $"repeat {pass + 1}/{repeat.Count}");
                        Execute(repeat.Body, scope, bindings);
                    }
                    break;
                case ForStmt loop:
                    if (FindCollection(loop.Path, scope.World, bindings) is not { } collection)
                    {
                        Fail(scope, UnknownCollection(loop.At, loop.Path));
                        break;
                    }
                    foreach (var item in collection.Items)
                    {
                        if (scope.Failure is not null) break;
                        Trace(scope, $"for {loop.Variable} = {item}");
                        Execute(loop.Body, scope, bindings.SetItem(loop.Variable, item));
                    }
                    break;
                default:
                    Commit(statement, scope, bindings);
                    break;
            }
        }
    }

    private void Rehearse(SupposeStmt suppose, Execution parent, Bindings bindings)
    {
        var premise = ResolveFact(suppose.Premise, bindings);
        var branch = new Execution(nextId++, parent.Id, premise, parent.World);
        rehearsals.Add(branch);
        Trace(branch, $"suppose {premise} (from world {parent.Id})");

        if (TryReadField(suppose.Premise.Subject, parent.World, bindings, out _, out _))
        {
            Fail(branch, Error(suppose.At, "a rehearsal premise cannot write a record field"));
            return;
        }
        if (module.Cells.TryGetValue(premise.Subject, out var cell))
        {
            if (premise.Relation != Relation.Is || premise.Negated || !cell.Accepts(premise.Value))
            {
                Fail(branch, Error(suppose.At, $"'{premise.Subject}' needs a concrete value in its domain"));
                return;
            }
        }
        var assumed = Assume(parent.World, premise);
        if (assumed.Refresh() is { } conflict)
        {
            Fail(branch, Conflict(suppose.At, conflict));
        }
        else if (CheckData(assumed, suppose.At) is { } invalid)
        {
            Fail(branch, invalid);
            Recover(suppose.Body, branch, parent.World, bindings);
        }
        else
        {
            branch.World = assumed;
            Execute(suppose.Body, branch, bindings);
            Recover(suppose.Body, branch, parent.World, bindings);
            if (branch.Verdict == Verdict.True)
                PublishClaims(branch, parent, assumed, premise, suppose.At);
        }
        Trace(branch, $"end rehearsal ({branch.Verdict.ToString().ToLowerInvariant()}); effects stay in world {branch.Id}");
    }

    private World Assume(World world, Fact premise)
    {
        var assumed = world.Fork();
        if (module.Cells.TryGetValue(premise.Subject, out var cell))
        {
            if (!premise.Negated && !cell.IsUnknownTest(premise))
                assumed.AssumeSlot(premise.Subject, premise.Value);
        }
        else
            assumed.Held.TryAdd(premise, "rehearsal premise");
        return assumed;
    }

    private void CollectClaims(ClaimStmt claim, Execution scope, Bindings bindings)
    {
        foreach (var alternative in claim.Condition.Alternatives)
        {
            // A disjunction only supplies facts from an arm actually proved.
            var facts = alternative.OfType<FactTest>()
                .Where(test => !TryReadField(test.Fact.Subject, scope.World, bindings, out _, out _))
                .ToArray();
            if (facts.Length == 0 || !alternative.All(test => ProveTest(test, scope.World, bindings).Proven))
                continue;
            foreach (var test in facts)
            {
                var conclusion = ResolveFact(test.Fact, bindings);
                var projectsSlot = module.Cells.TryGetValue(conclusion.Subject, out var slot)
                    && !slot.IsInput && conclusion is { Relation: Relation.Is, Negated: false }
                    && slot.Accepts(conclusion.Value);
                RememberClaim(scope, new([], conclusion, claim.At, ProjectsSlot: projectsSlot));
            }
        }
    }

    private ClaimGuard CaptureGuard(Condition condition, World world, Bindings bindings)
    {
        foreach (var arm in condition.Alternatives)
        {
            if (!arm.All(test => ProveTest(test, world, bindings).Proven)) continue;
            var facts = new List<Fact>();
            var checks = new List<Test>();
            foreach (var test in arm)
            {
                if (test is FactTest fact && !TryReadField(fact.Fact.Subject, world, bindings, out _, out _))
                    facts.Add(ResolveFact(fact.Fact, bindings));
                else
                    checks.Add(test);
            }
            return new([.. facts], checks.Count == 0 ? null : parent =>
            {
                var probe = parent.ProbeFork();
                return probe.Refresh() is null && checks.All(test => ProveTest(test, probe, bindings).Proven);
            });
        }
        throw new InvalidOperationException("cannot capture an unproven guard");
    }

    private static void RememberClaim(Execution scope, ConditionalClaim claim)
    {
        scope.Claims.Add(WithGuards(claim, scope.Guards));
    }

    private static ConditionalClaim WithGuards(ConditionalClaim claim, List<ClaimGuard> guards)
    {
        var checks = guards.Select(guard => guard.Verify).OfType<Func<World, bool>>().ToArray();
        return claim with
        {
            Assumptions = [.. guards.SelectMany(guard => guard.Facts).Concat(claim.Assumptions).Distinct()],
            VerifyGuard = checks.Length == 0 ? claim.VerifyGuard
                : world => checks.All(check => check(world)) && (claim.VerifyGuard?.Invoke(world) ?? true),
        };
    }

    private void CollectPrediction(ProjectedClaimStmt prediction, Execution scope, Bindings bindings)
    {
        var conclusion = ResolveFact(prediction.Conclusion, bindings);
        if (scope.Premise is null || module.Cells.ContainsKey(conclusion.Subject)
            || TryReadField(prediction.Conclusion.Subject, scope.World, bindings, out _, out _))
        {
            Fail(scope, Error(prediction.At, "a prediction needs a 'suppose' timeline and an ordinary fact as its conclusion"));
            return;
        }

        bool Verify(World world)
        {
            var probe = world.ProbeFork();
            return probe.Refresh() is null
                && Perform(prediction.Action, prediction.At, probe, bindings, null) is null
                && CheckData(probe, prediction.At) is null
                && Prove(prediction.Outcome, probe, bindings).Proven;
        }

        if (!Verify(scope.World))
            Fail(scope, new Failure(prediction.At, Verdict.False, $"prediction not proven: {conclusion}"));
        else
            RememberClaim(scope, new([], conclusion, prediction.At, Verify));
    }

    private void AssertImplication(AssertImplicationStmt implication, Execution scope, Bindings bindings)
    {
        var premises = implication.Premises.Select(fact => ResolveFact(fact, bindings)).ToArray();
        var conclusion = ResolveFact(implication.Conclusion, bindings);
        var assumed = scope.World.Fork();
        foreach (var fact in premises)
        {
            if (module.Cells.TryGetValue(fact.Subject, out var cell)
                && (fact.Relation != Relation.Is || (!cell.Accepts(fact.Value) && !cell.IsUnknownTest(fact))))
            {
                Fail(scope, Error(implication.At, $"'{fact.Subject}' needs a concrete value in its domain"));
                return;
            }
            assumed = Assume(assumed, fact);
        }
        var description = $"{string.Join(" and ", premises.AsEnumerable())} => {conclusion}";
        if (assumed.Refresh() is null && premises.All(fact => assumed.Support(fact) is not null)
            && scope.World.SupportsImplication(premises, conclusion, assumed))
            Trace(scope, $"assert proven: {description}");
        else
            Fail(scope, new Failure(implication.At, Verdict.False, $"conditional proof not found or no longer supported: {description}"));
    }

    private void PublishClaims(Execution branch, Execution parent, World assumed, Fact premise, Source at)
    {
        if (branch.Claims.Count == 0) return;

        var candidate = parent.World.Fork();
        var published = new List<ConditionalClaim>();
        foreach (var claim in branch.Claims)
        {
            // Rebuild the prerequisites from the parent's entry evidence.
            // Only a slot claim carries a value observed after rehearsal effects.
            var conditional = WithGuards(claim with { Assumptions = [premise, .. claim.Assumptions] }, parent.Guards);
            var verified = assumed;
            foreach (var inner in conditional.Assumptions.Where(fact => fact != premise))
                verified = Assume(verified, inner);
            // Nested premises are conjunctive, so verify their combined world.
            if ((ReferenceEquals(verified, assumed)
                    || (verified.Refresh() is null && CheckData(verified, claim.At) is null))
                && conditional.Assumptions.All(fact => verified.Support(fact) is not null)
                && candidate.AddProof(conditional, verified))
                published.Add(conditional);
        }
        if (published.Count == 0) return;
        if (candidate.Refresh() is { } conflict)
        {
            Fail(parent, Conflict(at, conflict));
            return;
        }
        if (CheckData(candidate, at) is { } invalid)
        {
            Fail(parent, invalid);
            return;
        }
        parent.World = candidate;
        if (parent.Premise is not null) parent.Claims.AddRange(published);
        foreach (var claim in published)
            Trace(parent, $"verified conditional claim: {string.Join(" and ", claim.Assumptions)} => {claim.Conclusion} (line {claim.At.Line})");
    }

    private void Recover(List<Stmt> body, Execution scope, World entry, Bindings bindings)
    {
        if (scope.Failure?.Reason is not { } reason || body.LastOrDefault() is not RecoverStmt clause
            || !ResolveCall(clause.Reason, bindings).Matches(reason))
        {
            return;
        }
        var world = entry.Fork();
        world.CollapseReason = reason;
        var recovery = new Execution(nextId++, scope.Id, null, world);
        scope.Recovery = recovery;
        Trace(recovery, $"recover {reason} from world {scope.Id}");
        Execute(clause.Body, recovery, bindings);
    }

    private void Commit(Stmt statement, Execution scope, Bindings bindings)
    {
        var candidate = scope.World.Fork();
        var staged = new StagedEffects();
        if ((Effect(statement, candidate, bindings, staged) ?? CheckData(candidate, statement.At)) is { } failure)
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

    private Failure? CheckData(World world, Source at)
    {
        foreach (var (path, value) in world.Data)
        {
            var cell = module.Cells[path];
            if (cell.DataType!.Rejection(value, module.Records, world) is { } reason)
                return InvalidData(at, cell, reason);
        }
        return null;
    }

    private static Failure InvalidData(Source at, CellStmt cell, string reason) =>
        cell.DataType is RecordItemType
            ? new(at, Verdict.Unproven, $"record '{cell.Path}' is invalid: {reason}", new Call("record_invalidated", []))
            : new(at, Verdict.Unproven, $"collection '{cell.Path}' is invalid: {reason}", new Call("list_invalidated", []));

    private Failure? Effect(Stmt statement, World world, Bindings bindings,
        StagedEffects? staged) => statement switch
    {
        InvokeStmt invoke => Perform(invoke.Term, invoke.At, world, bindings, staged),
        SwitchStmt change => Switch(change, world, bindings, staged),
        SetStmt set => Set(set, world, bindings, staged),
        SetDataStmt set => SetData(set, world, bindings, staged),
        EmitStmt emit => Emit(emit, bindings, staged),
        ChangeTupleStmt change => ChangeTuple(change, world, bindings),
        WhenStmt gate => GuardedEffects(gate, world, bindings, staged),
        ForStmt loop => EnumerateEffects(loop, world, bindings, staged),
        RaiseStmt raise => Raise(raise, world, bindings),
        _ => throw new InvalidOperationException("expected a checked effect"),
    };

    private static Failure? ChangeTuple(ChangeTupleStmt change, World world, Bindings bindings)
    {
        var tuple = ResolveCall(change.Tuple, bindings);
        return world.ChangeTuple(tuple, change.Add)
            ? RefreshPredictions(world, change.At) : Error(change.At, $"no direct evidence for {tuple}");
    }

    private static Failure? RefreshPredictions(World world, Source at) =>
        world.HasPredictions && world.Refresh() is { } conflict ? Conflict(at, conflict) : null;

    private Failure? SetData(SetDataStmt set, World world, Bindings bindings,
        StagedEffects? staged)
    {
        var path = ResolvePath(set.Path, bindings);
        if (!module.Cells.TryGetValue(path, out var cell) || cell.DataType is not { } type)
            return Error(set.At, $"'{path}' is not a record or collection slot");
        if (ResolveItem(set.Value, world, bindings) is not { } value)
            return new(set.At, Verdict.Unproven, $"no known value for a field in {set.Value}");
        if (type.Rejection(value, module.Records, null) is { } mismatch)
            return Error(set.At, $"'{path}': {mismatch}");
        if (type.Rejection(value, module.Records, world) is { } reason)
            return InvalidData(set.At, cell, reason);
        world.Data[path] = value;
        staged?.Trace.Add($"set {path} = {value}");
        return RefreshPredictions(world, set.At);
    }

    private ItemValue? ResolveItem(ItemValue item, World world, Bindings bindings)
    {
        switch (item)
        {
            case AtomItem atom:
                if (bindings.TryGetValue(atom.Value, out var local)) return local;
                return TryReadField(atom.Value, world, bindings, out var field, out _)
                    ? field : new AtomItem(ResolvePath(atom.Value, bindings));
            case ListValue collection:
                var items = collection.Items.Select(child => ResolveItem(child, world, bindings)).ToArray();
                return items.Contains(null) ? null : new ListValue([.. items.Select(child => child!)], collection.IsSet);
            case RecordValue record:
                var fields = record.Fields.Select(field =>
                    (field.Key, Value: ResolveItem(field.Value, world, bindings))).ToArray();
                return fields.Any(field => field.Value is null) ? null
                    : new RecordValue(record.Name, [.. fields.Select(field => KeyValuePair.Create(field.Key, field.Value!))]);
            default:
                throw new InvalidOperationException("unknown item value");
        }
    }

    private ListValue? FindCollection(string path, World world, Bindings bindings)
    {
        if (bindings.TryGetValue(path, out var local))
            return local is AtomItem atom ? world.Data.GetValueOrDefault(atom.Value) as ListValue : local as ListValue;
        return TryReadField(path, world, bindings, out var field, out _)
            ? field as ListValue : world.Data.GetValueOrDefault(ResolvePath(path, bindings)) as ListValue;
    }

    private bool TryReadField(string path, World world, Bindings bindings, out ItemValue? value, out ItemType? type)
    {
        var head = Names.Head(path);
        if (head.Length < path.Length && bindings.GetValueOrDefault(head) is RecordValue record)
            return ReadPath(path[(head.Length + 1)..], record, new RecordItemType(record.Name), out value, out type);

        var resolved = ResolvePath(path, bindings);
        var prefix = resolved;
        while (!module.Cells.ContainsKey(prefix) && prefix.LastIndexOf('.') is var dot && dot >= 0)
        {
            prefix = prefix[..dot];
            if (module.Cells.TryGetValue(prefix, out var cell) && cell.DataType is RecordItemType)
                return ReadPath(resolved[(dot + 1)..], world.Data.GetValueOrDefault(prefix), cell.DataType, out value, out type);
        }
        value = null;
        type = null;
        return false;
    }

    private bool ReadPath(string path, ItemValue? parent, ItemType? parentType, out ItemValue? value, out ItemType? type)
    {
        foreach (var field in path.Split('.'))
        {
            parentType = module.Records.Field(parentType, field);
            parent = (parent as RecordValue)?.Fields.FirstOrDefault(entry => entry.Key == field).Value;
        }
        value = parent;
        type = parentType;
        return true;
    }

    private static Failure UnknownCollection(Source at, string path) =>
        new(at, Verdict.Unproven, $"no known collection for '{path}'");

    private Failure? EnumerateEffects(ForStmt loop, World world, Bindings bindings, StagedEffects? staged)
    {
        if (FindCollection(loop.Path, world, bindings) is not { } collection)
            return UnknownCollection(loop.At, loop.Path);
        foreach (var item in collection.Items)
        {
            staged?.Trace.Add($"for {loop.Variable} = {item}");
            var locals = bindings.SetItem(loop.Variable, item);
            foreach (var child in loop.Body)
                if (Effect(child, world, locals, staged) is { } failure) return failure;
        }
        return null;
    }

    private Failure? GuardedEffects(WhenStmt gate, World world, Bindings bindings,
        StagedEffects? staged)
    {
        if (Prove(gate.Condition, world, bindings).Proven)
            foreach (var child in gate.Body)
                if (Effect(child, world, bindings, staged) is { } failure) return failure;
        return null;
    }

    private Failure? Raise(RaiseStmt raise, World world, Bindings bindings)
    {
        if (raise.Guard is not null && !Prove(raise.Guard, world, bindings).Proven)
        {
            return null;
        }
        var reason = ResolveCall(raise.Reason, bindings);
        return new Failure(raise.At, Verdict.Unproven, $"raised {reason}", reason);
    }

    private static Failure? Emit(EmitStmt emit, Bindings bindings, StagedEffects? staged)
    {
        if (staged is not null)
        {
            var call = ResolveCall(emit.Event, bindings);
            staged.Events.Add(new WorldEvent(call.Name, call.Arguments));
            staged.Trace.Add($"emit {call}");
        }
        return null;
    }

    private Failure? Switch(SwitchStmt change, World world, Bindings bindings,
        StagedEffects? staged)
    {
        var path = ResolvePath(change.Path, bindings);
        var from = Resolve(change.From, bindings);
        var to = Resolve(change.To, bindings);
        if (!module.Cells.TryGetValue(path, out var cell) || cell.IsInput)
        {
            return Error(change.At, $"'{path}' is not a mutable slot");
        }
        if ((!cell.Accepts(from) && !(cell.StartsUnknown && from == "unknown")) || !cell.Accepts(to))
        {
            return Error(change.At, $"switch values must belong to the domain of '{path}'");
        }
        var current = world.Value(path) ?? "unknown";
        if (current != from)
        {
            return Error(change.At, $"cannot switch '{path}' from {from}: current value is {current}");
        }
        return WriteSlot(change.At, path, to, $"switch {path} from {from} to {to}", world, staged);
    }

    private Failure? Set(SetStmt set, World world, Bindings bindings, StagedEffects? staged)
    {
        var path = ResolvePath(set.Path, bindings);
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
            return Conflict(at, conflict);
        }
        staged?.Trace.Add(trace);
        return null;
    }

    private Failure? Perform(ActionTerm term, Source at, World world, Bindings bindings,
        StagedEffects? staged)
    {
        if (term is Transfer transfer)
        {
            var resolved = new Transfer(Resolve(transfer.Sender, bindings), transfer.Verb,
                Resolve(transfer.Recipient, bindings), Resolve(transfer.Payload, bindings));
            return Deliver(resolved, at, world, staged);
        }

        var call = ResolveCall((Call)term, bindings);
        var action = module.Actions[call.Name];
        var arguments = ((Call)term).Arguments;
        var locals = NoBindings.AddRange(action.Signature.Parameters.Zip(arguments,
            (parameter, argument) => KeyValuePair.Create(parameter,
                bindings.GetValueOrDefault(argument) ?? new AtomItem(argument))));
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
            return Error(at, $"{transfer}: transfer participants and payload must be names");
        }
        foreach (var actor in new[] { transfer.Sender, transfer.Recipient })
        {
            var path = actor + ".presence";
            if (module.Cells.ContainsKey(path) && world.Value(path) != "present")
            {
                return Error(at, $"{transfer}: {actor}'s presence is {world.Value(path) ?? "unknown"}");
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
            return Conflict(at, conflict) with { Message = $"{transfer}: {conflict.Message}" };
        }
        if (transfer.Verb == TransferVerb.Give && world.Evidence.TryGetValue(source, out var remaining))
        {
            return Error(at, $"{transfer}: the source would still have the payload ({remaining})");
        }
        staged?.Trace.Add($"{transfer} ({source} from {evidence})");
        return null;
    }

    private (bool Proven, string Reason) Prove(Condition condition, World world, Bindings bindings)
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

    private (bool Proven, string Reason) ProveTest(Test test, World world, Bindings bindings)
    {
        if (test is FactTest fact)
        {
            var resolved = ResolveFact(fact.Fact, bindings);
            if (TryReadField(fact.Fact.Subject, world, bindings, out var field, out var type))
            {
                if (field is not AtomItem atom) return (false, $"no known scalar value for {fact.Fact.Subject}");
                if (type is ScalarItemType scalar)
                {
                    var holds = resolved.Relation == Relation.Is && (resolved.Negated
                        ? atom.Value != resolved.Value
                            && scalar.Rejection(new AtomItem(resolved.Value), module.Records, null) is null
                        : atom.Value == resolved.Value);
                    return (holds, $"{fact.Fact.Subject} is {atom.Value}");
                }
                resolved = resolved with { Subject = atom.Value };
            }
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
            var tuple = ResolveCall(tupleTest.Tuple, bindings);
            return world.Relationships.ContainsKey(tuple.ToString())
                ? (true, $"established relation {tuple}") : (false, $"no evidence for {tuple}");
        }
        if (test is RaisedTest raised)
        {
            var reason = ResolveCall(raised.Reason, bindings);
            return world.CollapseReason?.Matches(reason) == true
                ? (true, $"recovery evidence: {reason}") : (false, $"no recovery evidence for {reason}");
        }
        if (test is MembershipTest membership)
        {
            if (FindCollection(membership.Path, world, bindings) is not { } collection)
                return (false, $"no known collection for '{membership.Path}'");
            if (ResolveItem(membership.Item, world, bindings) is not { } item)
                return (false, $"no known value for {membership.Item}");
            return collection.Contains(item)
                ? (true, $"{item} is in {membership.Path}")
                : (false, $"{item} is absent from {membership.Path}");
        }
        if (test is QuantifiedTest quantified)
        {
            if (FindCollection(quantified.Path, world, bindings) is not { } collection)
                return (false, $"no known collection for '{quantified.Path}'");
            foreach (var item in collection.Items)
            {
                var result = Prove(quantified.Body, world, bindings.SetItem(quantified.Variable, item));
                if (result.Proven != quantified.All)
                    return (result.Proven, $"{quantified.Variable} = {item}: {result.Reason}");
            }
            return quantified.All ? (true, $"{quantified} holds") : (false, $"no witness for {quantified}");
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
        var candidate = world.Fork();
        var failure = Perform(can.Term, default, candidate, bindings, null) ?? CheckData(candidate, default);
        return failure is null ? (true, $"{can} is feasible") : (false, failure.Message);
    }

    private static (bool Proven, string Reason) WithinTolerance(NumericValue left, NumericValue right,
        NumericValue tolerance)
    {
        var holds = left.IsWithin(right, tolerance);
        return (holds, $"{left} == {right} +- {tolerance} ({(holds ? "holds" : "does not hold")})");
    }

    private NumericValue? EvaluateNumber(NumericExpression expression, World world, Bindings bindings)
    {
        switch (expression)
        {
            case ListLength length:
                var list = FindCollection(length.Path, world, bindings);
                return list is null ? null : new NumericValue(list.Items.Length, 0);
            case NumericLiteral literal:
                return NumericValue.Parse(literal.Value);
            case NumericReference reference:
                if (TryReadField(reference.Path, world, bindings, out var field, out _))
                    return field is AtomItem atom ? NumericValue.Parse(atom.Value) : null;
                var text = bindings.TryGetValue(reference.Path, out var local)
                    ? (local as AtomItem)?.Value : world.Value(ResolvePath(reference.Path, bindings));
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

    private static string Resolve(string name, Bindings bindings) => bindings.TryGetValue(name, out var value)
        ? value.ToString()! : name;

    private static string ResolvePath(string path, Bindings bindings)
    {
        var head = Names.Head(path);
        return Resolve(head, bindings) + path[head.Length..];
    }

    private static Fact ResolveFact(Fact fact, Bindings bindings) => fact with
    {
        Subject = ResolvePath(fact.Subject, bindings),
        Value = Resolve(fact.Value, bindings),
    };

    private static Call ResolveCall(Call call, Bindings bindings) =>
        call with { Arguments = call.Arguments.Select(argument => Resolve(argument, bindings)).ToArray() };

    private static Failure Error(Source at, string message) => new(at, Verdict.Error, message);

    private static Failure Conflict(Source at, EvidenceConflict conflict) =>
        new(at, conflict.Contradictory ? Verdict.False : Verdict.Error, conflict.Message);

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
