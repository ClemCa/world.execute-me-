namespace WorldExecuteMe.Compiler;

//! tree-walking evaluator. executes the AST against the world model,
//! producing a verdict and optional trace/detailed output.
public sealed class Evaluator
{
    private readonly World world;
    private readonly Diagnostics diagnostics;
    private readonly bool trace;
    private readonly List<string> traceLog = [];
    private readonly Dictionary<string, (FuncHead Head, List<Stmt> Body)> functions = new(StringComparer.Ordinal);

    public Evaluator(World world, Diagnostics diagnostics, bool trace = false)
    {
        this.world = world;
        this.diagnostics = diagnostics;
        this.trace = trace;
    }

    public Verdict Evaluate(Module module)
    {
        ExecuteStatements(module.Body, world.Current);
        return BuildVerdict();
    }

    private Verdict BuildVerdict() => world.Root.Status switch
    {
        LayerStatus.Disproven => Verdict.False,
        LayerStatus.Errored => Verdict.Error,
        _ => Verdict.True,
    };

    private void Trace(string message)
    {
        if (trace)
        {
            traceLog.Add(message);
        }
    }

    private void ExecuteStatements(IEnumerable<Stmt> statements, Layer layer)
    {
        foreach (var statement in statements)
        {
            if (layer.Status != LayerStatus.Open)
            {
                break;
            }
            ExecuteStatement(statement, layer);
        }
    }

    private void ExecuteStatement(Stmt statement, Layer layer)
    {
        switch (statement)
        {
            case ClaimStmt claim:
                ExecuteClaim(claim, layer);
                break;

            case CallStmt call:
                ExecuteCall(call.Call, layer);
                break;

            case DeclareStmt declare:
                ExecuteDeclare(declare, layer);
                break;

            case ExpectStmt:
                layer.ExpectsError = true;
                Trace("expect error");
                break;

            case BlockStmt block:
                ExecuteBlock(block, layer);
                break;
        }
    }

    private void ExecuteBlock(BlockStmt block, Layer parentLayer)
    {
        switch (block.Head)
        {
            case ClaimHead head:
                ExecuteClaimBlock(head, block, parentLayer);
                break;

            case IfHead head:
                ExecuteIf(head, block, parentLayer);
                break;

            case UntilHead head:
                ExecuteUntil(head, block, parentLayer);
                break;

            case FuncHead head:
                RegisterFunction(head, block.Body);
                break;

            case WhenHead head:
                ExecuteWhen(head, block, parentLayer);
                break;
        }
    }

    //! a claim scope settles its own content when it runs to the end. the claim
    //! is added to the layer and travels up with the rest of the proofs.
    private void ExecuteClaimBlock(ClaimHead head, BlockStmt block, Layer parentLayer)
    {
        var key = CanonicalKey(head.Claim);
        var label = $"claim({key})";
        world.EnterClaim(label);
        var claimLayer = world.Current;

        Trace($"enter claim: {label}");
        ExecuteStatements(block.Body, claimLayer);

        if (claimLayer.Status == LayerStatus.Open)
        {
            AssertClaim(head.Claim, claimLayer);
            if (claimLayer.Status == LayerStatus.Open)
            {
                claimLayer.Status = LayerStatus.Proven;
                Trace($"claim proven: {key}");
                world.Promote(claimLayer);
            }
        }
        else
        {
            Trace($"claim failed: {key} ({claimLayer.Status})");
        }

        world.ExitCurrent();
    }

    //! `if` assumes its condition and runs the body. the assumption is local and
    //! is excluded from promotion; a contradiction disproves this hypothesis.
    private void ExecuteIf(IfHead head, BlockStmt block, Layer parentLayer)
    {
        var key = CanonicalKey(head.Condition);
        var label = $"if({key})";
        world.EnterIf(label);
        var ifLayer = world.Current;

        Trace($"enter if: {label}");
        AssumeClaim(head.Condition, ifLayer);

        if (ifLayer.Status == LayerStatus.Open)
        {
            ExecuteStatements(block.Body, ifLayer);
        }

        if (ifLayer.Status == LayerStatus.Open)
        {
            ifLayer.Status = LayerStatus.Proven;
        }

        if (ifLayer.Status == LayerStatus.Proven)
        {
            world.Promote(ifLayer);
        }
        else
        {
            Trace($"if failed: {key} ({ifLayer.Status})");
        }

        world.ExitCurrent();
    }

    //! `when` is a gate, not a hypothesis: it runs only if the condition is
    //! already proven, and it never asserts the condition itself.
    private void ExecuteWhen(WhenHead head, BlockStmt block, Layer parentLayer)
    {
        var key = CanonicalKey(head.Condition);
        if (!EvaluateClaim(head.Condition))
        {
            Trace($"when not proven: {key}");
            return;
        }

        Trace($"when proven: {key}");
        ExecuteStatements(block.Body, parentLayer);
    }

    //! `until` runs the body first, then tests the condition. each pass is a
    //! fresh scope; only truths and permanents carry forward. a later pass wins
    //! where two passes conflict; otherwise results coexist.
    private void ExecuteUntil(UntilHead head, BlockStmt block, Layer parentLayer)
    {
        var key = CanonicalKey(head.Condition);
        var label = $"until({key})";
        world.EnterUntil(label);
        var untilLayer = world.Current;

        Trace($"enter until: {label}");

        const int maxPasses = 1000;
        var terminated = false;

        for (var pass = 0; pass < maxPasses; pass++)
        {
            var passLabel = $"{label} pass {pass + 1}";
            world.EnterIteration(passLabel, untilLayer);
            var passLayer = world.Current;

            Trace($"enter {passLabel}");
            ExecuteStatements(block.Body, passLayer);

            var status = passLayer.Status == LayerStatus.Open ? LayerStatus.Proven : passLayer.Status;
            if (status == LayerStatus.Proven)
            {
                MergePass(passLayer, untilLayer);
            }
            world.ExitCurrent();

            if (status == LayerStatus.Errored)
            {
                untilLayer.Status = LayerStatus.Errored;
                Trace($"{passLabel} errored");
                break;
            }

            if (status == LayerStatus.Disproven)
            {
                untilLayer.Status = LayerStatus.Disproven;
                Trace($"{passLabel} disproven");
                break;
            }

            if (untilLayer.Status != LayerStatus.Open)
            {
                break;
            }

            if (EvaluateClaim(head.Condition))
            {
                untilLayer.Status = LayerStatus.Proven;
                terminated = true;
                Trace($"until condition met: {key}");
                break;
            }
        }

        if (!terminated && untilLayer.Status == LayerStatus.Open)
        {
            //! a non-terminating loop is a valid program, not a world error:
            //! it simply never promotes. the cap is an implementation guard.
            Trace("until loop did not terminate");
            untilLayer.Status = LayerStatus.Errored;
        }

        if (untilLayer.Status == LayerStatus.Proven)
        {
            world.Promote(untilLayer);
        }

        world.ExitCurrent();
    }

    private void MergePass(Layer passLayer, Layer untilLayer)
    {
        //! removals in a pass are local to the loop scope; they shadow the
        //! parent for the rest of the loop but do not travel upward.
        foreach (var key in passLayer.Removed)
        {
            untilLayer.Own.RemoveAll(t => t.Key == key);
            untilLayer.Removed.Add(key);
        }

        foreach (var truth in passLayer.Own)
        {
            var counterpart = ClaimKey.NegateKey(truth.Key);
            untilLayer.Removed.Remove(truth.Key);

            if (untilLayer.Own.Any(t => t.Key == counterpart))
            {
                untilLayer.Own.RemoveAll(t => t.Key == counterpart);
            }
            else if (untilLayer.Own.Any(t => t.Key == truth.Key))
            {
                continue;
            }
            else if (world.FindTruthFrom(untilLayer, counterpart) is not null)
            {
                untilLayer.Status = LayerStatus.Disproven;
                return;
            }

            untilLayer.Own.Add(new Truth(truth.Key, untilLayer) { Simple = truth.Simple, Claim = truth.Claim });
        }
    }

    private void RegisterFunction(FuncHead head, List<Stmt> body)
    {
        functions[head.Name] = (head, body);
        Trace($"define function: {head.Name}");
    }

    private void ExecuteClaim(ClaimStmt statement, Layer layer)
    {
        var claim = statement.Claim;

        if (claim.Parts.Count == 1
            && !claim.Negated
            && claim.Parts[0].Simple.Predicate is ActionPredicate action)
        {
            ExecuteAction(
                claim.Parts[0].Simple.Subject,
                action,
                statement.Line,
                statement.Column,
                layer);
            return;
        }

        if (TryAssignPermanent(claim, layer))
        {
            return;
        }

        AssertClaim(claim, layer);
    }

    //! a claim on a declared permanent rebinds it. permanents are the only state
    //! that survives a loop pass, so `counter is counter - 1` is how a pass
    //! updates it. the new value is also asserted as an ordinary fact.
    private bool TryAssignPermanent(Claim claim, Layer layer)
    {
        if (claim.Parts.Count != 1 || claim.Negated)
        {
            return false;
        }

        var simple = claim.Parts[0].Simple;
        if (simple.Predicate is not IsPredicate { Negated: false } predicate)
        {
            return false;
        }

        if (!world.HasPermanent(simple.Subject.Root))
        {
            return false;
        }

        var value = EvaluateExpr(predicate.Value);
        world.SetPermanent(simple.Subject.Root, value);
        Trace($"assign permanent {simple.Subject.Root} = {value}");
        return true;
    }

    private void AssertClaim(Claim claim, Layer layer)
    {
        var canonical = Canonical(claim);

        if (canonical.Parts.Count == 1)
        {
            AddSimple(canonical.Parts[0].Simple, layer);
            return;
        }

        if (!canonical.Negated && canonical.Parts.All(p => p.Op == LogicOp.And))
        {
            foreach (var part in canonical.Parts)
            {
                AddSimple(part.Simple, layer);
                if (layer.Status != LayerStatus.Open)
                {
                    return;
                }
            }
            return;
        }

        var key = ClaimKey.Of(canonical);
        world.AddTruth(new Truth(key, layer) { Claim = canonical });
    }

    private void AssumeClaim(Claim claim, Layer layer)
    {
        var canonical = Canonical(claim);

        if (canonical.Parts.Count == 1)
        {
            var part = canonical.Parts[0];
            if (ContradictsPermanent(part.Simple))
            {
                layer.Status = LayerStatus.Disproven;
                Trace($"assumption contradicts permanent: {part.Simple.Subject.Root}");
                return;
            }

            var key = ClaimKey.Of(new Claim(false, [part]));
            layer.Premises.Add(key);
            world.AddTruth(new Truth(key, part.Simple, layer));
            return;
        }

        if (!canonical.Negated && canonical.Parts.All(p => p.Op == LogicOp.And))
        {
            foreach (var part in canonical.Parts)
            {
                if (ContradictsPermanent(part.Simple))
                {
                    layer.Status = LayerStatus.Disproven;
                    Trace($"assumption contradicts permanent: {part.Simple.Subject.Root}");
                    return;
                }

                var key = ClaimKey.Of(new Claim(false, [part]));
                layer.Premises.Add(key);
                world.AddTruth(new Truth(key, part.Simple, layer));
                if (layer.Status != LayerStatus.Open)
                {
                    return;
                }
            }
            return;
        }

        var wholeKey = ClaimKey.Of(canonical);
        layer.Premises.Add(wholeKey);
        world.AddTruth(new Truth(wholeKey, layer) { Claim = canonical });
    }

    private void AddSimple(SimpleClaim simple, Layer layer)
    {
        //! a claim about a declared permanent is judged against its current
        //! value. asserting a different value is a contradiction, not a fact.
        if (ContradictsPermanent(simple))
        {
            layer.Status = LayerStatus.Disproven;
            Trace($"contradiction: {simple.Subject.Root} does not equal its permanent value");
            return;
        }

        var key = ClaimKey.Of(new Claim(false, [new ClaimPart(LogicOp.And, simple)]));
        world.AddTruth(new Truth(key, simple, layer));
    }

    private bool ContradictsPermanent(SimpleClaim simple)
    {
        if (simple.Predicate is not IsPredicate predicate || !world.HasPermanent(simple.Subject.Root))
        {
            return false;
        }

        var equal = (world.GetPermanent(simple.Subject.Root) ?? 0) == EvaluateExpr(predicate.Value);
        return predicate.Negated ? equal : !equal;
    }

    private bool EvaluateClaim(Claim claim)
    {
        if (claim.Parts.Count == 0)
        {
            return true;
        }

        //! a disjunction or other compound claim may be held as one truth. test
        //! the whole claim before splitting it, so gating on exactly what was
        //! asserted succeeds even when neither side is separately known.
        if (world.IsProven(CanonicalKey(claim)))
        {
            return true;
        }

        if (claim.Parts.Count == 1)
        {
            var simple = claim.Parts[0].Simple;
            if (simple.Predicate is IsPredicate isPredicate && world.HasPermanent(simple.Subject.Root))
            {
                var equal = (world.GetPermanent(simple.Subject.Root) ?? 0) == EvaluateExpr(isPredicate.Value);
                var negated = isPredicate.Negated ^ claim.Negated;
                return negated ? !equal : equal;
            }

            return world.IsProven(CanonicalKey(claim));
        }

        //! absence never proves a negation: `not (a and b)` is true only when
        //! that claim was asserted, not because one side is unknown. a positive
        //! conjunction, however, is held when every part is held, which is how
        //! `assert(a and b)` splits its parts.
        if (claim.Negated || claim.Parts.Any(p => p.Op == LogicOp.Or))
        {
            return false;
        }

        return claim.Parts.All(p => EvaluateSimple(p.Simple));
    }

    private bool EvaluateSimple(SimpleClaim simple)
    {
        if (simple.Predicate is ActionPredicate)
        {
            return false;
        }

        if (simple.Predicate is IsPredicate isPredicate && world.HasPermanent(simple.Subject.Root))
        {
            var equal = (world.GetPermanent(simple.Subject.Root) ?? 0) == EvaluateExpr(isPredicate.Value);
            return isPredicate.Negated ? !equal : equal;
        }

        var key = ClaimKey.Of(new Claim(false, [new ClaimPart(LogicOp.And, CanonicalSimple(simple))]));
        return world.IsProven(key);
    }

    private string CanonicalKey(Claim claim) => ClaimKey.Of(Canonical(claim));

    private Claim Canonical(Claim claim)
    {
        var parts = new List<ClaimPart>(claim.Parts.Count);
        foreach (var part in claim.Parts)
        {
            parts.Add(part with { Simple = CanonicalSimple(part.Simple) });
        }
        return claim with { Parts = parts };
    }

    private SimpleClaim CanonicalSimple(SimpleClaim simple)
    {
        return simple with { Predicate = CanonicalPredicate(simple.Predicate) };
    }

    private Predicate CanonicalPredicate(Predicate predicate)
    {
        return predicate switch
        {
            IsPredicate isPredicate => isPredicate with { Value = Literal(isPredicate.Value) },
            HasPredicate has => has with { Value = has.Value is null ? null : Literal(has.Value) },
            CanPredicate can => can with { Value = Literal(can.Value) },
            ActionPredicate action => action with { Value = Literal(action.Value) },
            _ => predicate,
        };
    }

    //! arithmetic folds to a number before a claim is stored. a bare name stays a
    //! name: `you is light` and `has(shape = round)` are not permanent reads.
    private Expr Literal(Expr expression)
    {
        return expression switch
        {
            BinaryExpr binary => new ValueExpr(new NumberValue(EvaluateExpr(binary))),
            _ => expression,
        };
    }

    private long EvaluateExpr(Expr expression)
    {
        return expression switch
        {
            ValueExpr { Value: NumberValue number } => number.Number,
            ValueExpr { Value: PathValue path } => world.GetPermanent(path.Path.Root) ?? 0,
            BinaryExpr binary => EvaluateBinary(binary),
            _ => 0,
        };
    }

    private long EvaluateBinary(BinaryExpr binary)
    {
        var left = EvaluateExpr(binary.Left);
        var right = EvaluateExpr(binary.Right);
        return binary.Op switch
        {
            "+" => left + right,
            "-" => left - right,
            _ => 0,
        };
    }

    private void ExecuteDeclare(DeclareStmt declare, Layer layer)
    {
        var value = EvaluateExpr(declare.Value);
        world.SetPermanent(declare.Name.Root, value);

        var key = $"permanent {declare.Name.Root} = {value}";
        world.AddTruth(new Truth(key, layer));
        Trace($"declare permanent {declare.Name.Root} = {value}");
    }

    private void ExecuteCall(Call call, Layer layer)
    {
        switch (call.Name.Text)
        {
            case "assert":
                ExecuteAssert(call, layer);
                break;

            case "retract":
                ExecuteRetract(call, layer);
                break;

            case "relate":
                ExecuteRelate(call, layer);
                break;

            case "contradict":
                ExecuteContradict(call, layer);
                break;

            case "isolate":
                ExecuteIsolate(call, layer);
                break;

            case "fuse":
                ExecuteFuse(call, layer);
                break;

            case "prove":
                ExecuteProve(call, layer);
                break;

            case "give":
            case "grant":
            case "share":
                Trace($"verb call {call.Name.Text} needs a carrier; use a claim form");
                break;

            default:
                ExecuteUserFunction(call, layer);
                break;
        }
    }

    private void ExecuteAssert(Call call, Layer layer)
    {
        if (call.Args.Count == 0 || ClaimOf(call.Args[0]) is not { } claim)
        {
            return;
        }

        AssertClaim(claim, layer);
        Trace($"assert: {CanonicalKey(claim)}");
    }

    private void ExecuteRetract(Call call, Layer layer)
    {
        if (call.Args.Count == 0 || ClaimOf(call.Args[0]) is not { } claim)
        {
            return;
        }

        var key = CanonicalKey(claim);
        Trace(world.RemoveTruth(key)
            ? $"retract: {key}"
            : $"retract: {key} not held");
    }

    private void ExecuteRelate(Call call, Layer layer)
    {
        if (call.Args.Count != 2
            || ClaimOf(call.Args[0]) is not { } left
            || ClaimOf(call.Args[1]) is not { } right)
        {
            return;
        }

        Trace($"relate: {CanonicalKey(left)} supports {CanonicalKey(right)}");
    }

    //! an explicit contradiction only bites when both claims are held in this
    //! scope. the scope that would hold both is the one that is disproven.
    private void ExecuteContradict(Call call, Layer layer)
    {
        if (call.Args.Count != 2
            || ClaimOf(call.Args[0]) is not { } left
            || ClaimOf(call.Args[1]) is not { } right)
        {
            return;
        }

        var leftKey = CanonicalKey(left);
        var rightKey = CanonicalKey(right);

        if (world.FindTruth(leftKey) is null || world.FindTruth(rightKey) is null)
        {
            Trace($"contradict: {leftKey} vs {rightKey} (not both held)");
            return;
        }

        layer.Status = LayerStatus.Disproven;
        Trace($"contradict: {leftKey} vs {rightKey} (layer disproven)");
    }

    private void ExecuteIsolate(Call call, Layer layer)
    {
        if (call.Args.Count == 0
            || ExprOf(call.Args[0]) is not ValueExpr { Value: PathValue path })
        {
            return;
        }

        world.MarkIsolated(path.Path.Root);
        Trace($"isolate: {path.Path.Root}");
    }

    private void ExecuteFuse(Call call, Layer layer)
    {
        if (call.Args.Count != 2
            || ExprOf(call.Args[0]) is not ValueExpr { Value: PathValue a }
            || ExprOf(call.Args[1]) is not ValueExpr { Value: PathValue b })
        {
            return;
        }

        world.Fuse(a.Path.Root, b.Path.Root);
        Trace($"fuse: {a.Path.Root} <-> {b.Path.Root}");
    }

    private void ExecuteProve(Call call, Layer layer)
    {
        if (call.Args.Count == 0)
        {
            Trace("prove()");
            return;
        }

        if (ClaimOf(call.Args[0]) is { } claim)
        {
            var key = CanonicalKey(claim);
            Trace(world.IsProven(key)
                ? $"prove: {key} already held"
                : $"prove: {key} not held");
        }
    }

    //! `i give you` names the target and the verb; the payload comes from the
    //! capability `i can give ...` and the property it names. the carrier is the
    //! claim's subject, never an incidental other holder of the same verb.
    private void ExecuteAction(Path subject, ActionPredicate action, int line, int column, Layer layer)
    {
        var target = action.Value switch
        {
            ValueExpr { Value: PathValue path } => path.Path.Text,
            _ => null,
        };

        if (target is null)
        {
            Fail(layer, line, column, $"{subject} {VerbText(action.Verb)} needs a target");
            return;
        }

        if (world.IsIsolated(subject.Text) || world.IsIsolated(target))
        {
            Fail(layer, line, column, $"action {VerbText(action.Verb)} blocked: isolation");
            return;
        }

        var capability = FindCapability(subject.Text, action.Verb);
        if (capability is null)
        {
            Fail(layer, line, column, $"{subject} cannot {VerbText(action.Verb)} anything here");
            return;
        }

        var payload = FindPayload(subject.Text, capability.Value.Name);
        if (payload is null || payload.Simple is null)
        {
            Fail(layer, line, column, $"{subject} does not have {capability.Value.Name}");
            return;
        }

        switch (action.Verb)
        {
            case Verb.Give:
                world.RemoveTruth(payload.Key);
                AddPayload(target, payload.Simple, layer);
                Trace($"give: {subject} -> {target}: {payload.Key}");
                break;

            case Verb.Grant:
                AddPayload(target, payload.Simple, layer);
                Trace($"grant: {subject} -> {target}: {payload.Key}");
                break;

            case Verb.Share:
                AddPayload(target, payload.Simple, layer);
                Trace($"share: {subject} <-> {target}: {payload.Key}");
                break;
        }
    }

    private (string Name, Truth Truth)? FindCapability(string subject, Verb verb)
    {
        for (var layer = world.Current; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            for (var i = layer.Own.Count - 1; i >= 0; i--)
            {
                var truth = layer.Own[i];
                if (truth.Simple is not { Predicate: CanPredicate can } simple)
                {
                    continue;
                }
                if (simple.Subject.Text != subject && !world.AreFused(subject, simple.Subject.Text))
                {
                    continue;
                }
                if (can.Verb != verb)
                {
                    continue;
                }
                if (!world.Holds(simple))
                {
                    continue;
                }

                var name = can.Value switch
                {
                    ValueExpr { Value: PathValue path } => path.Path.Text,
                    _ => null,
                };
                if (name is not null)
                {
                    return (name, truth);
                }
            }
        }
        return null;
    }

    private Truth? FindPayload(string subject, string name)
    {
        for (var layer = world.Current; layer is not null; layer = layer.Parent)
        {
            if (layer.Status is LayerStatus.Disproven or LayerStatus.Errored)
            {
                continue;
            }

            for (var i = layer.Own.Count - 1; i >= 0; i--)
            {
                var truth = layer.Own[i];
                if (truth.Simple is not { Predicate: HasPredicate has } simple)
                {
                    continue;
                }
                if (simple.Subject.Text != subject && !world.AreFused(subject, simple.Subject.Text))
                {
                    continue;
                }
                if (has.Name == name)
                {
                    if (world.Holds(simple))
                    {
                        return truth;
                    }
                }
            }
        }
        return null;
    }

    private void AddPayload(string target, SimpleClaim payload, Layer layer)
    {
        var moved = payload with { Subject = new Path(target) };
        AddSimple(moved, layer);
    }

    private void Fail(Layer layer, int line, int column, string message)
    {
        layer.SawError = true;
        Trace($"error: {message}");

        if (layer.ExpectsError)
        {
            layer.Status = LayerStatus.Proven;
            Trace("error expected; absorbed");
            return;
        }

        layer.Status = LayerStatus.Errored;
        if (ReferenceEquals(layer, world.Root))
        {
            diagnostics.Error(line, column, message);
        }
    }

    private void ExecuteUserFunction(Call call, Layer layer)
    {
        if (!functions.TryGetValue(call.Name.Text, out var function))
        {
            Trace($"unknown function: {call.Name.Text}");
            return;
        }

        world.EnterFunction($"function({call.Name.Text})");
        var functionLayer = world.Current;

        Trace($"enter function: {call.Name.Text}");
        BindParameters(function.Head, call, functionLayer);
        ExecuteStatements(function.Body, functionLayer);

        if (functionLayer.Status == LayerStatus.Open)
        {
            functionLayer.Status = LayerStatus.Proven;
        }

        if (functionLayer.Status == LayerStatus.Proven)
        {
            world.Promote(functionLayer);
        }

        world.ExitCurrent();
    }

    private void BindParameters(FuncHead head, Call call, Layer layer)
    {
        var count = Math.Min(head.Params.Count, call.Args.Count);
        for (var i = 0; i < count; i++)
        {
            if (head.Params[i] is not ExprArg { Value: ValueExpr { Value: PathValue name } })
            {
                continue;
            }

            if (ExprOf(call.Args[i]) is { } value)
            {
                layer.Permanents[name.Path.Root] = EvaluateExpr(value);
            }
        }
    }

    private static string VerbText(Verb verb) => verb switch
    {
        Verb.Give => "give",
        Verb.Grant => "grant",
        Verb.Share => "share",
        _ => "?",
    };

    private static Claim? ClaimOf(Arg argument) => argument switch
    {
        ClaimArg claim => claim.Value,
        NamedArg named => ClaimOf(named.Value),
        _ => null,
    };

    private static Expr? ExprOf(Arg argument) => argument switch
    {
        ExprArg expression => expression.Value,
        NamedArg named => ExprOf(named.Value),
        _ => null,
    };

    public IReadOnlyList<string> GetTrace() => traceLog;
}

public enum Verdict
{
    True,
    False,
    Error,
}
