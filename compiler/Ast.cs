namespace WorldExecuteMe.Compiler;

public sealed record Module(List<Stmt> Body);

public readonly record struct Source(int Line, int Column);

public abstract record Stmt(Source At);
public sealed record WorldStmt(Source At, string Name, List<Stmt> Body) : Stmt(At);
public sealed record RelationStmt(Source At, Signature Signature) : Stmt(At);
public sealed record TupleStmt(Source At, Call Tuple) : Stmt(At);
public sealed record ChangeTupleStmt(Source At, Call Tuple, bool Add) : Stmt(At);
public sealed record TupleRuleStmt(Source At, Call[] Premises, Call Conclusion, string? Witness) : Stmt(At);
public sealed record EntityStmt(Source At, string Name, List<Stmt> Body) : Stmt(At);
public sealed record EntityFactStmt(Source At, Fact Fact) : Stmt(At);
public sealed record TheoremStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ProveStmt(Source At, Call Goal, string? Witness) : Stmt(At);
public sealed record CasesStmt(Source At, string Parameter, string[] Domain) : Stmt(At);
public sealed record GivenStmt(Source At, Fact Fact) : Stmt(At);
public sealed record CellStmt(Source At, string Path, string[] Domain, string? Initial) : Stmt(At)
{
    public bool IsInput => Initial is null;
    public bool StartsUnknown => Initial == "unknown" && !Domain.Contains("unknown");
}

public sealed record RuleStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ActionStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ImplicationStmt(Source At, Fact[] Premises, Fact Conclusion) : Stmt(At);
public sealed record RequiresStmt(Source At, Condition Condition) : Stmt(At);
public sealed record ClaimStmt(Source At, Condition Condition) : Stmt(At);
public sealed record WhenStmt(Source At, Condition Condition, List<Stmt> Body) : Stmt(At);
public sealed record SupposeStmt(Source At, Fact Premise, List<Stmt> Body) : Stmt(At);
public sealed record RepeatStmt(Source At, int Count, List<Stmt> Body) : Stmt(At);
public sealed record SwitchStmt(Source At, string Path, string From, string To) : Stmt(At);
public sealed record EmitStmt(Source At, Call Event) : Stmt(At);
public sealed record RaiseStmt(Source At, Call Reason, Condition? Guard) : Stmt(At);
public sealed record RecoverStmt(Source At, Call Reason, List<Stmt> Body) : Stmt(At);
public sealed record InvokeStmt(Source At, ActionTerm Term) : Stmt(At);

public sealed record Signature(string Name, string[] Parameters)
{
    public override string ToString() => $"{Name}({string.Join(", ", Parameters)})";
}

public enum Relation { Is, Has }

public readonly record struct Fact(string Subject, Relation Relation, string Value, bool Negated = false)
{
    public Fact Opposite => this with { Negated = !Negated };
    public override string ToString() =>
        $"{Subject} {(Relation == Relation.Is ? "is" : "has")}{(Negated ? " not" : "")} {Value}";
}

// The grammar gives `and` precedence over `or`. Preserve both levels in the AST.
public sealed record Condition(Test[][] Alternatives)
{
    public override string ToString() =>
        string.Join(" or ", Alternatives.Select(group => string.Join(" and ", group.AsEnumerable())));
}

public abstract record Test;
public sealed record TupleTest(Call Tuple) : Test
{
    public override string ToString() => Tuple.ToString();
}
public sealed record RaisedTest(Call Reason) : Test
{
    public override string ToString() => $"raised({Reason})";
}
public sealed record FactTest(Fact Fact) : Test
{
    public override string ToString() => Fact.ToString();
}
public sealed record CanTest(ActionTerm Term) : Test
{
    public override string ToString() => $"can({Term})";
}

public abstract record ActionTerm;
public sealed record Call(string Name, string[] Arguments) : ActionTerm
{
    public bool Matches(Call other) => Name == other.Name && Arguments.SequenceEqual(other.Arguments);
    public override string ToString() => $"{Name}({string.Join(", ", Arguments)})";
}

public enum TransferVerb { Give, Grant, Share }

public sealed record Transfer(string Sender, TransferVerb Verb, string Recipient, string Payload) : ActionTerm
{
    public override string ToString() => $"{Sender} {Verb.ToString().ToLowerInvariant()} {Recipient} carrying {Payload}";
}

internal static class Names
{
    public static string Head(string path)
    {
        var dot = path.IndexOf('.');
        return dot < 0 ? path : path[..dot];
    }

    public static string Resolve(string name, IReadOnlyDictionary<string, string> bindings) =>
        bindings.GetValueOrDefault(name, name);

    public static string ResolvePath(string path, IReadOnlyDictionary<string, string> bindings)
    {
        var head = Head(path);
        return Resolve(head, bindings) + path[head.Length..];
    }

    // Source values are already checked by the grammar; a value substituted
    // into a name position must not be a number.
    public static bool IsName(string value) => !char.IsAsciiDigit(value[0]);

    public static string Number(string text)
    {
        var digits = text.TrimStart('0');
        return digits.Length == 0 ? "0" : digits;
    }
}
