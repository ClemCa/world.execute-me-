namespace WorldExecuteMe.Compiler;

public sealed record Rule(Signature Signature, Fact[] Premises, Fact Conclusion);
public sealed record CheckedModule(Module Module, Dictionary<string, CellStmt> Cells,
    Dictionary<string, ActionStmt> Actions, List<Rule> Rules);

public sealed class Checker(Diagnostics diagnostics)
{
    private static readonly HashSet<string> NoParameters = [];
    private readonly Dictionary<string, CellStmt> cells = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ActionStmt> actions = new(StringComparer.Ordinal);
    private readonly HashSet<string> ruleNames = new(StringComparer.Ordinal);
    private readonly List<Rule> rules = [];
    private readonly Dictionary<string, List<(string Name, Source At)>> dependencies = new(StringComparer.Ordinal);
    private readonly HashSet<Fact> givens = [];

    public static CheckedModule Check(Module module, Diagnostics diagnostics) =>
        new Checker(diagnostics).Check(module);

    private CheckedModule Check(Module module)
    {
        foreach (var statement in module.Body)
        {
            switch (statement)
            {
                case CellStmt cell:
                    CheckCell(cell);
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
                    CheckLive(statement);
                    break;
            }
        }
        CheckActionCycles();
        return new CheckedModule(module, cells, actions, rules);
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
        if (cell.Initial is { } initial && !cell.Domain.Contains(initial))
        {
            Error(cell.At, $"initial value '{initial}' is outside the domain of '{cell.Path}'");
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
                    Error(statement.At, "an action body accepts only 'requires', 'switch', 'emit', transfers, and action calls");
                }
            }
        }
        if (!hasEffects)
        {
            Error(action.At, "an action needs at least one effect");
        }
    }

    private void CheckLive(Stmt statement)
    {
        switch (statement)
        {
            case ClaimStmt claim:
                CheckCondition(claim.Condition, claim.At, NoParameters, null);
                break;
            case WhenStmt gate:
                CheckCondition(gate.Condition, gate.At, NoParameters, null);
                foreach (var child in gate.Body)
                {
                    CheckLive(child);
                }
                break;
            case SupposeStmt suppose:
                CheckFact(suppose.Premise, suppose.At, NoParameters, NoParameters);
                if (cells.ContainsKey(suppose.Premise.Subject) && suppose.Premise.Negated)
                {
                    Error(suppose.At, "'suppose' on a slot or input needs a concrete value");
                }
                foreach (var child in suppose.Body)
                {
                    CheckLive(child);
                }
                break;
            case RepeatStmt repeat:
                foreach (var child in repeat.Body)
                {
                    CheckLive(child);
                }
                break;
            default:
                if (!CheckEffect(statement, NoParameters, null))
                {
                    Error(statement.At, statement switch
                    {
                        RuleStmt or ActionStmt or GivenStmt or CellStmt => "declarations belong at the top level",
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
            case EmitStmt:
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
                CheckFact(fact.Fact, at, parameters, parameters);
            }
            else if (test is CanTest can)
            {
                CheckTerm(can.Term, at, called);
            }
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
        if (!subjectParameters.Contains(Names.Head(fact.Subject)) && cells.ContainsKey(fact.Subject))
        {
            Error(at, $"facts cannot write slot or input '{fact.Subject}'");
        }
    }

    private void CheckFact(Fact fact, Source at, HashSet<string> subjectParameters, HashSet<string> valueParameters)
    {
        if (subjectParameters.Contains(Names.Head(fact.Subject)) || !cells.TryGetValue(fact.Subject, out var cell))
        {
            return;
        }
        if (fact.Relation == Relation.Has)
        {
            Error(at, $"use 'is' to test slot or input '{cell.Path}'");
            return;
        }
        CheckValue(cell, fact.Value, at, valueParameters);
    }

    private void CheckValue(CellStmt cell, string value, Source at, HashSet<string> valueParameters)
    {
        if (!valueParameters.Contains(value) && !cell.Domain.Contains(value))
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
                    Error(at, $"recursive action dependency on '{target}'");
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
