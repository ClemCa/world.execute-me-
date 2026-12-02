namespace WorldExecuteMe.Compiler;

public sealed record Rule(Signature Signature, Fact[] Premises, Fact Conclusion);
public sealed record CheckedModule(Module Module, Dictionary<string, CellStmt> Cells,
    Dictionary<string, ActionStmt> Actions, List<Rule> Rules, Relations Relations, List<string> ProvenTheorems,
    RecordSchemas Records);

public sealed class Checker(Diagnostics diagnostics)
{
    private static readonly HashSet<string> NoParameters = [];
    private readonly Dictionary<string, CellStmt> cells = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ActionStmt> actions = new(StringComparer.Ordinal);
    private readonly HashSet<string> ruleNames = new(StringComparer.Ordinal);
    private readonly List<Rule> rules = [];
    private readonly Dictionary<string, List<(string Name, Source At)>> dependencies = new(StringComparer.Ordinal);
    private readonly HashSet<Fact> givens = [];
    private readonly Relations relations = new();
    private readonly HashSet<string> theoremNames = [];
    private readonly RecordSchemas records = new();

    public static CheckedModule Check(Module module, Diagnostics diagnostics) =>
        new Checker(diagnostics).Check(module);

    private CheckedModule Check(Module module)
    {
        List<Stmt> expanded = [];
        HashSet<string> entities = [];
        foreach (var statement in module.Body)
        {
            if (statement is not WorldStmt world)
            {
                expanded.Add(statement);
                continue;
            }
            if (!ReferenceEquals(statement, module.Body[0]))
                Error(world.At, "the optional world definition must be the first statement");
            foreach (var declaration in world.Body)
            {
                if (declaration is EntityStmt entity)
                {
                    if (!entities.Add(entity.Name)) Error(entity.At, $"duplicate entity '{entity.Name}'");
                    expanded.Add(new TupleStmt(entity.At, new Call("exists", [entity.Name])));
                    foreach (var field in entity.Body)
                    {
                        if (field is CellStmt cell)
                            expanded.Add(cell with { Path = entity.Name + "." + cell.Path });
                        else if (field is EntityFactStmt fact)
                            expanded.Add(new GivenStmt(fact.At, fact.Fact with { Subject = entity.Name }));
                        else
                            Error(field.At, "entity fields must be predicates, slots, or inputs");
                    }
                    continue;
                }
                if (declaration is not (GivenStmt or TupleStmt or RuleStmt or CellStmt or ActionStmt or RelationStmt or TheoremStmt or RecordStmt))
                    Error(declaration.At, "a world definition contains only declarations");
                expanded.Add(declaration);
            }
        }
        module = new Module(expanded);
        foreach (var record in module.Body.OfType<RecordStmt>())
            DeclareRecord(record);
        foreach (var field in module.Body.OfType<RecordStmt>().SelectMany(record => record.Body.OfType<RecordFieldStmt>()))
            CheckType(field.Type, field.At);
        foreach (var statement in module.Body)
        {
            switch (statement)
            {
                case CellStmt cell:
                    CheckCell(cell);
                    break;
                case RelationStmt relation:
                    CheckSignature(relation.Signature, relation.At);
                    if (!relations.Declare(relation.Signature))
                        Error(relation.At, $"duplicate relation '{relation.Signature.Name}'");
                    break;
                case ActionStmt action when !actions.TryAdd(action.Signature.Name, action):
                    Error(action.At, $"duplicate action '{action.Signature.Name}'");
                    break;
            }
        }
        foreach (var statement in module.Body)
        {
            switch (statement)
            {
                case CellStmt:
                case RelationStmt:
                case RecordStmt:
                    break;
                case TupleStmt tuple:
                    relations.Validate(tuple.Tuple, tuple.At, diagnostics);
                    break;
                case TheoremStmt theorem:
                    CheckTheorem(theorem);
                    break;
                case GivenStmt given:
                    CheckOrdinaryFact(given.Fact, given.At, NoParameters);
                    if (givens.Contains(given.Fact.Opposite))
                    {
                        Error(given.At, $"contradictory starting facts: {given.Fact} and {given.Fact.Opposite}");
                    }
                    givens.Add(given.Fact);
                    break;
                case RuleStmt rule:
                    CheckRule(rule);
                    break;
                case ActionStmt action when ReferenceEquals(actions[action.Signature.Name], action):
                    CheckAction(action);
                    break;
                case ActionStmt:
                    break;
                default:
                    CheckLive(statement, ReferenceEquals(statement, module.Body[^1]));
                    break;
            }
        }
        CheckActionCycles();
        relations.CheckTermination(diagnostics);
        List<string> proven = [];
        if (!diagnostics.HasErrors)
        {
            relations.Initialize(module.Body.OfType<TupleStmt>().Select(t => t.Tuple));
            foreach (var theorem in module.Body.OfType<TheoremStmt>())
            {
                var goal = (ProveStmt)theorem.Body[^1];
                var failure = relations.CheckCases(theorem, goal);
                if (failure is not null)
                    Error(goal.At, $"theorem '{theorem.Signature.Name}' cannot prove {goal.Goal} from its premises{failure}");
                else
                    proven.Add(theorem.Signature.Name);
            }
        }
        return new CheckedModule(module, cells, actions, rules, relations, proven, records);
    }

    private void DeclareRecord(RecordStmt record)
    {
        Dictionary<string, ItemType> fields = new(StringComparer.Ordinal);
        if (!records.TryAdd(record.Name, fields))
            Error(record.At, $"duplicate record '{record.Name}'");
        foreach (var statement in record.Body)
        {
            if (statement is not RecordFieldStmt field)
                Error(statement.At, "a record declaration contains only typed fields");
            else if (!fields.TryAdd(field.Name, field.Type))
                Error(field.At, $"duplicate field '{field.Name}' in {record.Name}");
        }
    }

    private void CheckType(ItemType type, Source at)
    {
        switch (type)
        {
            case RecordItemType record when !records.ContainsKey(record.Name):
                Error(at, $"unknown record type '{record.Name}'");
                break;
            case ListType list:
                CheckType(list.Element, at);
                break;
            case ScalarItemType scalar when scalar.Domain.Distinct().Count() != scalar.Domain.Length:
                Error(at, $"duplicate value in item domain '{scalar}'");
                break;
        }
    }

    private void CheckTheorem(TheoremStmt theorem)
    {
        var variables = CheckSignature(theorem.Signature, theorem.At);
        if (!theoremNames.Add(theorem.Signature.Name))
            Error(theorem.At, $"duplicate theorem '{theorem.Signature.Name}'");
        if (theorem.Body.LastOrDefault() is not ProveStmt goal || theorem.Body.SkipLast(1).Any(s => s is not (TupleStmt or CasesStmt)))
        {
            Error(theorem.At, "a theorem contains local cases and relation givens followed by one prove goal");
            return;
        }
        foreach (var premise in theorem.Body.OfType<TupleStmt>())
            relations.Validate(premise.Tuple, premise.At, diagnostics);
        relations.Validate(goal.Goal, goal.At, diagnostics);
        HashSet<string> restricted = [];
        foreach (var cases in theorem.Body.OfType<CasesStmt>())
        {
            if (!variables.Contains(cases.Parameter) || !restricted.Add(cases.Parameter))
                Error(cases.At, "cases must restrict a theorem parameter exactly once");
            if (cases.Domain.Distinct().Count() != cases.Domain.Length)
                Error(cases.At, "duplicate case value");
        }
        if (goal.Witness is { } name && (variables.Contains(name) || !goal.Goal.Arguments.Contains(name)))
            Error(goal.At, "an existential witness needs a fresh name occurring in the goal");
    }

    private void CheckCell(CellStmt cell)
    {
        if (!cells.TryAdd(cell.Path, cell))
        {
            Error(cell.At, $"duplicate slot or input '{cell.Path}'");
        }
        if (cell.Domain.Distinct().Count() != cell.Domain.Length)
        {
            Error(cell.At, $"duplicate value in domain of '{cell.Path}'");
        }
        if (cell.Initial is { } initial && !cell.StartsUnknown && !cell.Accepts(initial))
        {
            Error(cell.At, $"initial value '{initial}' is outside the domain of '{cell.Path}'");
        }
        if (cell.DataType is { } type)
        {
            CheckType(type, cell.At);
            if (cell.InitialData is { } value && type.Rejection(value, records, null) is { } reason)
                Error(cell.At, $"initial value of '{cell.Path}': {reason}");
        }
    }

    private HashSet<string> CheckSignature(Signature signature, Source at)
    {
        var parameters = signature.Parameters.ToHashSet(StringComparer.Ordinal);
        if (parameters.Count != signature.Parameters.Length)
        {
            Error(at, $"duplicate parameter in '{signature}'");
        }
        return parameters;
    }

    private void CheckRule(RuleStmt rule)
    {
        var signature = rule.Signature;
        if (!ruleNames.Add(signature.Name))
        {
            Error(rule.At, $"duplicate rule '{signature.Name}'");
        }
        var parameters = CheckSignature(signature, rule.At);
        if (rule.Body is [TupleRuleStmt tuples])
        {
            foreach (var tuple in tuples.Premises.Append(tuples.Conclusion))
                relations.Validate(tuple, tuples.At, diagnostics);
            foreach (var name in parameters)
                if (!tuples.Premises.Any(p => p.Arguments.Contains(name)))
                    Error(tuples.At, $"unbound relation rule parameter '{name}'");
            if (tuples.Witness is { } witness && (parameters.Contains(witness) || !tuples.Conclusion.Arguments.Contains(witness)
                || tuples.Premises.Any(p => p.Arguments.Contains(witness))))
                Error(tuples.At, "the generated witness must be fresh and occur in the conclusion");
            relations.AddRule(signature, tuples);
            return;
        }
        if (rule.Body is not [ImplicationStmt implication])
        {
            Error(rule.At, "a rule body must contain exactly one implication");
            return;
        }

        foreach (var name in parameters)
        {
            if (!implication.Premises.Any(fact => Names.Head(fact.Subject) == name))
            {
                Error(implication.At, $"rule parameter '{name}' must occur as a subject on the left of '=>'");
            }
        }
        foreach (var fact in implication.Premises)
        {
            CheckFact(fact, implication.At, parameters, NoParameters);
        }
        CheckOrdinaryFact(implication.Conclusion, implication.At, parameters);
        rules.Add(new Rule(signature, implication.Premises, implication.Conclusion));
    }

    private void CheckAction(ActionStmt action)
    {
        var parameters = CheckSignature(action.Signature, action.At);
        var called = dependencies[action.Signature.Name] = [];
        var hasEffects = false;
        foreach (var statement in action.Body)
        {
            if (statement is RequiresStmt requirement)
            {
                if (hasEffects)
                {
                    Error(statement.At, "'requires' must come before the action's effects");
                }
                CheckCondition(requirement.Condition, requirement.At, parameters, called);
            }
            else
            {
                hasEffects = true;
                if (!CheckEffect(statement, parameters, called))
                {
                    Error(statement.At, "an action body accepts only 'requires', 'switch', 'emit', 'raise', transfers, and action calls");
                }
            }
        }
        if (!hasEffects)
        {
            Error(action.At, "an action needs at least one effect");
        }
    }

    private void CheckLive(Stmt statement, bool timelineEnd = false, HashSet<string>? locals = null,
        bool inRehearsal = false)
    {
        var parameters = locals ?? NoParameters;
        switch (statement)
        {
            case ClaimStmt claim:
                CheckCondition(claim.Condition, claim.At, parameters, null);
                break;
            case ProjectedClaimStmt claim:
                if (!inRehearsal)
                    Error(claim.At, "a prediction belongs inside 'suppose'");
                if (!parameters.Contains(Names.Head(claim.Conclusion.Subject))
                    && (cells.ContainsKey(claim.Conclusion.Subject) || FindFieldType(claim.Conclusion.Subject) is not null))
                    Error(claim.At, "a prediction conclusion must be an ordinary fact");
                CheckFact(claim.Conclusion, claim.At, parameters, parameters);
                CheckTerm(claim.Action, claim.At, null);
                CheckCondition(claim.Outcome, claim.At, parameters, null);
                break;
            case AssertImplicationStmt check:
                foreach (var fact in check.Premises)
                    CheckFact(fact, check.At, parameters, parameters, allowUnknownTest: true);
                CheckFact(check.Conclusion, check.At, parameters, parameters);
                break;
            case RecoverStmt recovery:
                if (!timelineEnd)
                {
                    Error(recovery.At, "'recover' must end the live timeline or a 'suppose' body");
                }
                foreach (var child in recovery.Body)
                {
                    CheckLive(child, locals: parameters);
                }
                break;
            case WhenStmt gate:
                CheckCondition(gate.Condition, gate.At, parameters, null);
                foreach (var child in gate.Body)
                {
                    CheckLive(child, locals: parameters, inRehearsal: inRehearsal);
                }
                break;
            case SupposeStmt suppose:
                CheckFact(suppose.Premise, suppose.At, parameters, parameters);
                if (!parameters.Contains(Names.Head(suppose.Premise.Subject)))
                {
                    if (FindFieldType(suppose.Premise.Subject) is not null)
                        Error(suppose.At, "a rehearsal premise cannot write a record field");
                    else if (cells.ContainsKey(suppose.Premise.Subject) && suppose.Premise.Negated)
                        Error(suppose.At, "'suppose' on a slot or input needs a concrete value");
                }
                foreach (var child in suppose.Body)
                {
                    CheckLive(child, ReferenceEquals(child, suppose.Body[^1]), parameters, inRehearsal: true);
                }
                break;
            case RepeatStmt repeat:
                foreach (var child in repeat.Body)
                {
                    CheckLive(child, locals: parameters, inRehearsal: inRehearsal);
                }
                break;
            case ForStmt loop:
                CheckCollectionPath(loop.Path, loop.At, parameters);
                var loopParameters = new HashSet<string>(parameters) { loop.Variable };
                foreach (var child in loop.Body)
                    CheckLive(child, locals: loopParameters, inRehearsal: inRehearsal);
                break;
            default:
                if (!CheckEffect(statement, parameters, null))
                {
                    Error(statement.At, statement switch
                    {
                        RuleStmt or ActionStmt or GivenStmt or CellStmt or RecordStmt => "declarations belong at the top level",
                        RecordFieldStmt => "a typed field belongs inside a record declaration",
                        ImplicationStmt => "an implication belongs inside a rule",
                        RequiresStmt => "'requires' belongs inside an action",
                        _ => "unexpected statement",
                    });
                }
                break;
        }
    }

    private bool CheckEffect(Stmt statement, HashSet<string> parameters, List<(string Name, Source At)>? called)
    {
        switch (statement)
        {
            case ForStmt loop:
                CheckCollectionPath(loop.Path, loop.At, parameters);
                var loopParameters = new HashSet<string>(parameters) { loop.Variable };
                foreach (var child in loop.Body)
                    if (!CheckEffect(child, loopParameters, called))
                        Error(child.At, "expected an action effect inside 'for'");
                return true;
            case WhenStmt guard when called is not null:
                CheckCondition(guard.Condition, guard.At, parameters, called);
                foreach (var child in guard.Body)
                    if (!CheckEffect(child, parameters, called))
                        Error(child.At, "expected a guarded action effect");
                return true;
            case EmitStmt:
                return true;
            case ChangeTupleStmt change:
                relations.Validate(change.Tuple, change.At, diagnostics);
                return true;
            case SetStmt set:
                if (!parameters.Contains(Names.Head(set.Path))
                    && (!cells.TryGetValue(set.Path, out var target) || target.IsInput || target.Numeric == NumericKind.None))
                    Error(set.At, $"'{set.Path}' is not a mutable numeric slot");
                CheckNumericExpression(set.Value, set.At, parameters);
                return true;
            case SetDataStmt set:
                if (parameters.Contains(Names.Head(set.Path))) return true;
                if (!cells.TryGetValue(set.Path, out var dataCell) || dataCell.DataType is not { } type)
                    Error(set.At, $"'{set.Path}' is not a record or collection slot");
                else if (type.Rejection(set.Value, records, null,
                             path => parameters.Contains(Names.Head(path)) || FindFieldType(path) is not null) is { } reason)
                    Error(set.At, $"'{set.Path}': {reason}");
                return true;
            case RaiseStmt raise:
                if (raise.Guard is not null)
                {
                    CheckCondition(raise.Guard, raise.At, parameters, called);
                }
                return true;
            case InvokeStmt invoke:
                CheckTerm(invoke.Term, invoke.At, called);
                return true;
            case SwitchStmt change:
                if (parameters.Contains(Names.Head(change.Path)))
                {
                    return true; // Validated against the resolved slot at runtime.
                }
                if (!cells.TryGetValue(change.Path, out var cell))
                {
                    Error(change.At, $"unknown slot '{change.Path}'");
                }
                else if (cell.IsInput)
                {
                    Error(change.At, $"input '{cell.Path}' is read-only");
                }
                else
                {
                    if (!(cell.StartsUnknown && change.From == "unknown"))
                        CheckValue(cell, change.From, change.At, parameters);
                    CheckValue(cell, change.To, change.At, parameters);
                }
                return true;
            default:
                return false;
        }
    }

    private void CheckCondition(Condition condition, Source at, HashSet<string> parameters,
        List<(string Name, Source At)>? called)
    {
        foreach (var test in condition.Alternatives.SelectMany(group => group))
        {
            if (test is FactTest fact)
            {
                CheckFact(fact.Fact, at, parameters, parameters, allowUnknownTest: true);
            }
            else if (test is CanTest can)
            {
                CheckTerm(can.Term, at, called);
            }
            else if (test is TupleTest tuple)
                relations.Validate(tuple.Tuple, at, diagnostics);
            else if (test is MembershipTest membership)
                CheckCollectionPath(membership.Path, at, parameters);
            else if (test is QuantifiedTest quantified)
            {
                CheckCollectionPath(quantified.Path, at, parameters);
                CheckCondition(quantified.Body, at, new HashSet<string>(parameters) { quantified.Variable }, called);
            }
            else if (test is ComparisonTest comparison)
            {
                CheckNumericExpression(comparison.Left, at, parameters);
                CheckNumericExpression(comparison.Right, at, parameters);
                if (comparison.Tolerance is { } tolerance)
                    CheckNumericExpression(tolerance, at, parameters);
            }
        }
    }

    private void CheckCollectionPath(string path, Source at, HashSet<string> parameters)
    {
        if (!parameters.Contains(Names.Head(path))
            && (cells.GetValueOrDefault(path)?.DataType ?? FindFieldType(path)) is not ListType)
            Error(at, $"'{path}' is not a collection slot or field");
    }

    private ItemType? FindFieldType(string path)
    {
        var dot = path.LastIndexOf('.');
        if (dot < 0 || cells.ContainsKey(path)) return null;
        var parent = path[..dot];
        return records.Field(cells.GetValueOrDefault(parent)?.DataType ?? FindFieldType(parent), path[(dot + 1)..]);
    }

    private void CheckNumericExpression(NumericExpression expression, Source at, HashSet<string> parameters)
    {
        switch (expression)
        {
            case ListLength length:
                CheckCollectionPath(length.Path, at, parameters);
                break;
            case NumericReference reference when !parameters.Contains(Names.Head(reference.Path)):
                if (cells.TryGetValue(reference.Path, out var cell)
                    ? cell.DataType is not null
                        || (cell.Numeric == NumericKind.None && !cell.Domain.All(v => Names.NumberKind(v) != NumericKind.None))
                    : FindFieldType(reference.Path) is not ScalarItemType scalar
                        || (!(scalar.Domain is ["int"] or ["float"])
                            && !scalar.Domain.All(v => Names.NumberKind(v) != NumericKind.None)))
                    Error(at, $"'{reference.Path}' is not a numeric slot, input, or field");
                break;
            case NumericSum sum:
                CheckNumericExpression(sum.First, at, parameters);
                foreach (var (_, operand) in sum.Rest)
                    CheckNumericExpression(operand, at, parameters);
                break;
        }
    }

    private void CheckTerm(ActionTerm term, Source at, List<(string Name, Source At)>? called)
    {
        if (term is not Call call)
        {
            return;
        }
        if (!actions.TryGetValue(call.Name, out var action))
        {
            Error(at, $"unknown action '{call.Name}'");
        }
        else if (call.Arguments.Length != action.Signature.Parameters.Length)
        {
            Error(at, $"action '{call.Name}' expects {action.Signature.Parameters.Length} arguments, got {call.Arguments.Length}");
        }
        else
        {
            called?.Add((call.Name, at));
        }
    }

    private void CheckOrdinaryFact(Fact fact, Source at, HashSet<string> subjectParameters)
    {
        if (subjectParameters.Contains(Names.Head(fact.Subject))) return;
        if (FindFieldType(fact.Subject) is not null)
            Error(at, $"facts cannot write record field '{fact.Subject}'");
        else if (cells.ContainsKey(fact.Subject))
        {
            Error(at, $"facts cannot write slot or input '{fact.Subject}'");
        }
    }

    private void CheckFact(Fact fact, Source at, HashSet<string> subjectParameters, HashSet<string> valueParameters,
        bool allowUnknownTest = false)
    {
        if (subjectParameters.Contains(Names.Head(fact.Subject))) return;
        if (FindFieldType(fact.Subject) is ScalarItemType scalar)
        {
            if (fact.Relation != Relation.Is)
                Error(at, $"use 'is' to test record field '{fact.Subject}'");
            else if (scalar.Rejection(new AtomItem(fact.Value), records, null, valueParameters.Contains) is { } reason)
                Error(at, $"'{fact.Subject}': {reason}");
            return;
        }
        if (!cells.TryGetValue(fact.Subject, out var cell))
        {
            return;
        }
        if (fact.Relation == Relation.Has)
        {
            Error(at, $"use 'is' to test slot or input '{cell.Path}'");
            return;
        }
        if (!allowUnknownTest || !cell.IsUnknownTest(fact))
            CheckValue(cell, fact.Value, at, valueParameters);
    }

    private void CheckValue(CellStmt cell, string value, Source at, HashSet<string> valueParameters)
    {
        if (!valueParameters.Contains(value) && !cell.Accepts(value))
        {
            Error(at, $"'{value}' is outside the domain of '{cell.Path}'");
        }
    }

    private void CheckActionCycles()
    {
        var open = new HashSet<string>(StringComparer.Ordinal);
        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in dependencies.Keys)
        {
            Visit(name);
        }

        void Visit(string name)
        {
            if (done.Contains(name))
            {
                return;
            }
            open.Add(name);
            foreach (var (target, at) in dependencies[name])
            {
                if (open.Contains(target))
                {
                    if (!diagnostics.HasErrors && ActionTermination.Check(target, actions, cells) is { } reason)
                        Error(at, reason);
                }
                else
                {
                    Visit(target);
                }
            }
            open.Remove(name);
            done.Add(name);
        }
    }

    private void Error(Source at, string message) => diagnostics.Error(at.Line, at.Column, message);
}
