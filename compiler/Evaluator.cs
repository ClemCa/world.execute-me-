namespace WorldExecuteMe.Compiler;

//! tree-walking evaluator. executes the AST against the world model,
//! producing a verdict and optional trace/detailed output.
public sealed class Evaluator
{
    private readonly World world;
    private readonly Diagnostics diagnostics;
    private readonly bool trace;
    private readonly List<string> traceLog = [];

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

    private Verdict BuildVerdict()
    {
        if (world.Root.Status == LayerStatus.Disproven)
        {
            return Verdict.False;
        }
        if (world.Root.Status == LayerStatus.Errored)
        {
            return Verdict.Error;
        }
        return Verdict.True;
    }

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
                ExecuteClaim(claim.Claim, layer);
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
        var head = block.Head;

        switch (head)
        {
            case ClaimHead claimHead:
                ExecuteClaimBlock(claimHead, block.Body, parentLayer);
                break;

            case IfHead ifHead:
                ExecuteIf(ifHead, block.Body, parentLayer);
                break;

            case UntilHead untilHead:
                ExecuteUntil(untilHead, block.Body, parentLayer, block);
                break;

            case WithHead withHead:
                ExecuteWith(withHead, block.Body, parentLayer);
                break;

            case FuncHead funcHead:
                ExecuteFunction(funcHead, block.Body, parentLayer);
                break;

            case WhenHead whenHead:
                ExecuteWhen(whenHead, block.Body, parentLayer);
                break;
        }
    }

    private void ExecuteClaimBlock(ClaimHead head, List<Stmt> body, Layer parentLayer)
    {
        var label = $"claim({head.Claim})";
        world.EnterClaim(label);
        var claimLayer = world.Current;
        claimLayer.Premise = ClaimKey.Of(head.Claim);

        Trace($"enter claim: {label}");

        var wasProven = world.IsProven(claimLayer.Premise);
        if (wasProven)
        {
            Trace($"claim already proven: {claimLayer.Premise}");
        }

        ExecuteStatements(body, claimLayer);

        if (claimLayer.Status == LayerStatus.Open)
        {
            claimLayer.Status = LayerStatus.Proven;
            world.AddTruth(new Truth(claimLayer.Premise, head.Claim, claimLayer));
            Trace($"claim proven: {claimLayer.Premise}");
            world.Promote(claimLayer);
        }
        else
        {
            Trace($"claim failed: {claimLayer.Premise} ({claimLayer.Status})");
        }

        world.ExitCurrent();
    }

    private void ExecuteIf(IfHead head, List<Stmt> body, Layer parentLayer)
    {
        var label = $"if({head.Condition})";
        world.EnterIf(label);
        var ifLayer = world.Current;
        ifLayer.Premise = ClaimKey.Of(head.Condition);

        Trace($"enter if: {label}");

        if (!world.IsProven(ifLayer.Premise))
        {
            Trace($"if condition not proven, skipping body: {ifLayer.Premise}");
            ifLayer.Status = LayerStatus.Proven;
            world.ExitCurrent();
            return;
        }

        Trace($"if condition proven, executing body");
        ExecuteStatements(body, ifLayer);

        if (ifLayer.Status == LayerStatus.Open)
        {
            ifLayer.Status = LayerStatus.Proven;
        }

        world.ExitCurrent();
    }

    private void ExecuteWhen(WhenHead head, List<Stmt> body, Layer parentLayer)
    {
        var label = $"when({head.Condition})";
        Trace($"enter when: {label}");

        if (!world.IsProven(ClaimKey.Of(head.Condition)))
        {
            Trace($"when condition not proven, skipping body");
            return;
        }

        Trace($"when condition proven, executing body in current layer");
        ExecuteStatements(body, parentLayer);
    }

    private void ExecuteUntil(UntilHead head, List<Stmt> body, Layer parentLayer, BlockStmt block)
    {
        var label = $"until({head.Condition})";
        world.EnterUntil(label);
        var untilLayer = world.Current;
        untilLayer.Premise = ClaimKey.Of(head.Condition);

        Trace($"enter until: {label}");

        const int maxIterations = 1000;
        for (var iter = 0; iter < maxIterations; iter++)
        {
            var iterLabel = $"{label} iter {iter}";
            world.EnterFunction(iterLabel);
            var iterLayer = world.Current;

            Trace($"enter {iterLabel}");
            ExecuteStatements(body, iterLayer);

            if (iterLayer.Status == LayerStatus.Errored)
            {
                untilLayer.Status = LayerStatus.Errored;
                world.ExitCurrent();
                break;
            }

            if (iterLayer.Status == LayerStatus.Disproven)
            {
                Trace($"{iterLabel} disproven");
                world.ExitCurrent();
                break;
            }

            iterLayer.Status = LayerStatus.Proven;

            foreach (var truth in iterLayer.Own)
            {
                if (truth.Key.StartsWith("permanent "))
                {
                    var name = truth.Key["permanent ".Length..];
                    world.SetPermanent(name, ExtractNumber(truth.Key));
                }
            }

            foreach (var truth in iterLayer.Own)
            {
                if (!untilLayer.Own.Any(t => t.Key == truth.Key))
                {
                    untilLayer.Own.Add(new Truth(truth.Key, untilLayer) { Simple = truth.Simple, Claim = truth.Claim });
                }
            }

            world.ExitCurrent();

            if (world.IsProven(untilLayer.Premise))
            {
                Trace($"until condition met: {untilLayer.Premise}");
                untilLayer.Status = LayerStatus.Proven;
                break;
            }

            if (iter == maxIterations - 1)
            {
                diagnostics.Error(block.Line, block.Column, "until loop exceeded max iterations");
                untilLayer.Status = LayerStatus.Errored;
            }
        }

        if (untilLayer.Status == LayerStatus.Open)
        {
            untilLayer.Status = LayerStatus.Proven;
        }

        foreach (var truth in untilLayer.Own)
        {
            if (truth.Key.StartsWith("permanent "))
            {
                var name = truth.Key["permanent ".Length..];
                world.SetPermanent(name, ExtractNumber(truth.Key));
            }
        }

        world.Promote(untilLayer);
        world.ExitCurrent();
    }

    private long ExtractNumber(string key)
    {
        var parts = key.Split('=');
        return parts.Length > 1 && long.TryParse(parts[1].Trim(), out var n) ? n : 0;
    }

    private void ExecuteWith(WithHead head, List<Stmt> body, Layer parentLayer)
    {
        var label = "with carries";
        world.EnterCarry(label);
        var carryLayer = world.Current;

        Trace($"enter with carries");

        foreach (var argument in head.Payload)
        {
            if (argument is ClaimArg claim)
            {
                var key = ClaimKey.Of(claim.Value);
                world.AddTruth(new Truth(key, claim.Value, carryLayer));
            }
        }

        ExecuteStatements(body, carryLayer);

        if (carryLayer.Status == LayerStatus.Open)
        {
            carryLayer.Status = LayerStatus.Proven;
            world.Promote(carryLayer);
        }

        world.ExitCurrent();
    }

    private void ExecuteFunction(FuncHead head, List<Stmt> body, Layer parentLayer)
    {
        var label = $"function({head.Name})";
        world.EnterFunction(label);
        var funcLayer = world.Current;

        Trace($"enter function: {label}");

        foreach (var parameter in head.Params)
        {
            if (parameter is ExprArg { Value: ValueExpr { Value: PathValue path } })
            {
                funcLayer.Permanents[path.Path.Root] = 0;
            }
        }

        ExecuteStatements(body, funcLayer);

        if (funcLayer.Status == LayerStatus.Open)
        {
            funcLayer.Status = LayerStatus.Proven;
        }

        world.ExitCurrent();
    }

    private void ExecuteClaim(Claim claim, Layer layer)
    {
        var value = EvaluateClaim(claim);
        if (value)
        {
            foreach (var part in claim.Parts)
            {
                var key = ClaimKey.Of(new Claim(false, [part]));
                world.AddTruth(new Truth(key, part.Simple, layer));
            }
        }
    }

    private bool EvaluateClaim(Claim claim)
    {
        if (claim.Parts.Count == 0)
        {
            return true;
        }

        var first = EvaluateSimple(claim.Parts[0].Simple);
        if (claim.Negated)
        {
            first = !first;
        }

        for (var i = 1; i < claim.Parts.Count; i++)
        {
            var part = claim.Parts[i];
            var value = EvaluateSimple(part.Simple);
            first = part.Op == LogicOp.And ? first && value : first || value;
        }

        return first;
    }

    private bool EvaluateSimple(SimpleClaim simple)
    {
        return simple.Predicate switch
        {
            IsPredicate isPred => EvaluateIs(simple.Subject, isPred),
            HasPredicate hasPred => EvaluateHas(simple.Subject, hasPred),
            CanPredicate canPred => EvaluateCan(simple.Subject, canPred),
            ActionPredicate actionPred => EvaluateAction(simple.Subject, actionPred),
            _ => false,
        };
    }

    private bool EvaluateIs(Path subject, IsPredicate predicate)
    {
        var key = $"{subject.Text} is ";
        if (predicate.Negated)
        {
            key += "not ";
        }
        key += predicate.Value switch
        {
            ValueExpr { Value: PathValue p } => p.Path.Text,
            ValueExpr { Value: NumberValue n } => n.Number.ToString(),
            BinaryExpr b => EvaluateExprToString(b),
            _ => predicate.Value.ToString(),
        };

        var negatedKey = ClaimKey.NegateKey(key);
        var hasPositive = world.IsProven(key);
        var hasNegative = world.IsProven(negatedKey);

        if (predicate.Negated)
        {
            return hasNegative || (!hasPositive && !hasNegative);
        }
        return hasPositive;
    }

    private bool EvaluateHas(Path subject, HasPredicate predicate)
    {
        if (predicate.Value is null)
        {
            var bareKey = $"{subject.Text} has({predicate.Name})";
            return world.IsProven(bareKey);
        }

        var key = $"{subject.Text} has({predicate.Name} = ";
        key += predicate.Value switch
        {
            ValueExpr { Value: PathValue p } => p.Path.Text,
            ValueExpr { Value: NumberValue n } => n.Number.ToString(),
            BinaryExpr b => EvaluateExprToString(b),
            _ => predicate.Value.ToString(),
        };
        key += ")";

        return world.IsProven(key);
    }

    private bool EvaluateCan(Path subject, CanPredicate predicate)
    {
        var key = $"{subject.Text} can {predicate.Verb.ToString().ToLower()} ";
        key += predicate.Value switch
        {
            ValueExpr { Value: PathValue p } => p.Path.Text,
            _ => predicate.Value.ToString(),
        };
        return world.IsProven(key);
    }

    private bool EvaluateAction(Path subject, ActionPredicate predicate)
    {
        return false;
    }

    private long EvaluateExpr(Expr expression)
    {
        return expression switch
        {
            ValueExpr { Value: NumberValue n } => n.Number,
            ValueExpr { Value: PathValue p } => world.GetPermanent(p.Path.Root) ?? 0,
            BinaryExpr b => EvaluateBinary(b),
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

    private string EvaluateExprToString(Expr expression)
    {
        return expression switch
        {
            ValueExpr { Value: NumberValue n } => n.Number.ToString(),
            ValueExpr { Value: PathValue p } => p.Path.Text,
            BinaryExpr b => $"({EvaluateExprToString(b.Left)} {b.Op} {EvaluateExprToString(b.Right)})",
            _ => expression.ToString(),
        };
    }

    private void ExecuteDeclare(DeclareStmt declare, Layer layer)
    {
        var value = EvaluateExpr(declare.Value);
        world.SetPermanent(declare.Name.Root, value);
        var key = $"permanent {declare.Name.Root} = {value}";
        world.AddTruth(new Truth(key, new SimpleClaim(declare.Name, new HasPredicate(declare.Name.Root, new ValueExpr(new NumberValue(value)))), layer));
        Trace($"declare permanent {declare.Name.Root} = {value}");
    }

    private void ExecuteCall(Call call, Layer layer)
    {
        var name = call.Name.Text;

        switch (name)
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
                ExecuteAction(call, layer);
                break;

            default:
                ExecuteUserFunction(call, layer);
                break;
        }
    }

    private void ExecuteAssert(Call call, Layer layer)
    {
        if (call.Args.Count == 0)
        {
            return;
        }
        if (call.Args[0] is ClaimArg claim)
        {
            var key = ClaimKey.Of(claim.Value);
            world.AddTruth(new Truth(key, claim.Value, layer));
            Trace($"assert: {key}");
        }
    }

    private void ExecuteRetract(Call call, Layer layer)
    {
        if (call.Args.Count == 0 || call.Args[0] is not ClaimArg claim)
        {
            return;
        }
        var key = ClaimKey.Of(claim.Value);
        var found = world.Current;
        while (found is not null)
        {
            var truth = found.Own.FirstOrDefault(t => t.Key == key);
            if (truth is not null)
            {
                found.Own.Remove(truth);
                Trace($"retract: {key} from {found.Label}");
                return;
            }
            found = found.Parent;
        }
    }

    private void ExecuteRelate(Call call, Layer layer)
    {
        Trace("relate (support edge, no-op)");
    }

    private void ExecuteContradict(Call call, Layer layer)
    {
        Trace("contradict (conflict check, handled by truth addition)");
    }

    private void ExecuteIsolate(Call call, Layer layer)
    {
        if (call.Args.Count == 0 || call.Args[0] is not ExprArg { Value: ValueExpr { Value: PathValue path } })
        {
            return;
        }
        world.MarkIsolated(path.Path.Root);
        Trace($"isolate: {path.Path.Root}");
    }

    private void ExecuteFuse(Call call, Layer layer)
    {
        if (call.Args.Count != 2)
        {
            return;
        }
        var a = call.Args[0] as ExprArg;
        var b = call.Args[1] as ExprArg;
        var aPath = a?.Value as ValueExpr;
        var bPath = b?.Value as ValueExpr;
        if (aPath?.Value is not PathValue ap || bPath?.Value is not PathValue bp)
        {
            return;
        }
        world.Fuse(ap.Path.Root, bp.Path.Root);
        Trace($"fuse: {ap.Path.Root} <-> {bp.Path.Root}");
    }

    private void ExecuteProve(Call call, Layer layer)
    {
        if (call.Args.Count == 0)
        {
            Trace("prove() - no claim to prove");
            return;
        }
        if (call.Args[0] is ClaimArg claim)
        {
            var key = ClaimKey.Of(claim.Value);
            if (world.IsProven(key))
            {
                Trace($"prove: {key} already proven");
            }
            else
            {
                Trace($"prove: {key} not proven");
            }
        }
    }

    private void ExecuteAction(Call call, Layer layer)
    {
        var verb = call.Name.Text;
        if (call.Args.Count == 0 || call.Args[0] is not ExprArg { Value: ValueExpr { Value: PathValue target } })
        {
            return;
        }

        var targetEntity = target.Path.Root;
        if (world.IsIsolated(targetEntity))
        {
            Trace($"action {verb} blocked: target {targetEntity} is isolated");
            return;
        }

        var sourceEntity = FindSourceForAction(verb, layer);
        if (sourceEntity is null)
        {
            Trace($"action {verb} failed: no source with can {verb}");
            return;
        }

        if (world.IsIsolated(sourceEntity))
        {
            Trace($"action {verb} blocked: source {sourceEntity} is isolated");
            return;
        }

        var payload = ExtractPayload(call);
        if (payload is null)
        {
            return;
        }

        if (!HasPayload(sourceEntity, payload))
        {
            Trace($"action {verb} failed: {sourceEntity} does not have {payload}");
            return;
        }

        switch (verb)
        {
            case "give":
                RemovePayload(sourceEntity, payload);
                AddPayload(targetEntity, payload, layer);
                Trace($"give: {sourceEntity} -> {targetEntity}: {payload}");
                break;

            case "grant":
                AddPayload(targetEntity, payload, layer);
                Trace($"grant: {sourceEntity} -> {targetEntity}: {payload}");
                break;

            case "share":
                AddPayload(targetEntity, payload, layer);
                Trace($"share: {sourceEntity} <-> {targetEntity}: {payload}");
                break;
        }
    }

    private string? FindSourceForAction(string verb, Layer layer)
    {
        var l = layer;
        while (l is not null)
        {
            foreach (var truth in l.Own)
            {
                if (truth.Simple is { Predicate: CanPredicate { Verb: var v } } && v.ToString().ToLower() == verb)
                {
                    return truth.Simple.Subject.Root;
                }
            }
            l = l.Parent;
        }
        return null;
    }

    private string? ExtractPayload(Call call)
    {
        if (call.Args[0] is not ExprArg { Value: ValueExpr { Value: PathValue path } })
        {
            return null;
        }
        return path.Path.Text;
    }

    private bool HasPayload(string entity, string payload)
    {
        var key = $"{entity} has({payload})";
        return world.IsProven(key);
    }

    private void AddPayload(string entity, string payload, Layer layer)
    {
        var key = $"{entity} has({payload})";
        world.AddTruth(new Truth(key, new SimpleClaim(new Path(entity), new HasPredicate(payload, null)), layer));
    }

    private void RemovePayload(string entity, string payload)
    {
        var key = $"{entity} has({payload})";
        var l = world.Current;
        while (l is not null)
        {
            var truth = l.Own.FirstOrDefault(t => t.Key == key);
            if (truth is not null)
            {
                l.Own.Remove(truth);
                return;
            }
            l = l.Parent;
        }
    }

    private void ExecuteUserFunction(Call call, Layer layer)
    {
        Trace($"call user function: {call.Name.Text}");
    }

    public IReadOnlyList<string> GetTrace() => traceLog;
}

public enum Verdict
{
    True,
    False,
    Error,
}