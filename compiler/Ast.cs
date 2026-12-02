using System.Globalization;
using System.Text.RegularExpressions;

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
public sealed record RecordStmt(Source At, string Name, List<Stmt> Body) : Stmt(At);
public sealed record RecordFieldStmt(Source At, string Name, ItemType Type) : Stmt(At);
public sealed record EntityFactStmt(Source At, Fact Fact) : Stmt(At);
public sealed record TheoremStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ProveStmt(Source At, Call Goal, string? Witness) : Stmt(At);
public sealed record CasesStmt(Source At, string Parameter, string[] Domain) : Stmt(At);
public sealed record GivenStmt(Source At, Fact Fact) : Stmt(At);
public enum NumericKind { None, Integer, Float }

public sealed record CellStmt(Source At, string Path, string[] Domain, string? Initial, NumericKind Numeric,
    ItemType? DataType = null, ItemValue? InitialData = null) : Stmt(At)
{
    public bool IsInput => DataType is null && Initial is null;
    public bool StartsUnknown => Initial == "unknown" && !Domain.Contains("unknown");
    public bool IsUnknownTest(Fact fact) =>
        DataType is null && fact is { Relation: Relation.Is, Value: "unknown" } && !Accepts("unknown");
    public string DomainLabel => Numeric switch
    {
        NumericKind.Integer => "int",
        NumericKind.Float => "float",
        _ => string.Join(" | ", Domain),
    };
    public bool Accepts(string value) => Numeric == NumericKind.None
        ? Domain.Contains(value) : Names.NumberKind(value) == Numeric;
}

public sealed record RuleStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ActionStmt(Source At, Signature Signature, List<Stmt> Body) : Stmt(At);
public sealed record ImplicationStmt(Source At, Fact[] Premises, Fact Conclusion) : Stmt(At);
public sealed record RequiresStmt(Source At, Condition Condition) : Stmt(At);
public sealed record ClaimStmt(Source At, Condition Condition, bool Local = false) : Stmt(At);
public sealed record ProjectedClaimStmt(Source At, Fact Conclusion, ActionTerm Action, Condition Outcome) : Stmt(At);
public sealed record AssertImplicationStmt(Source At, Fact[] Premises, Fact Conclusion) : Stmt(At);
public sealed record WhenStmt(Source At, Condition Condition, List<Stmt> Body) : Stmt(At);
public sealed record SupposeStmt(Source At, Fact Premise, List<Stmt> Body) : Stmt(At);
public sealed record RepeatStmt(Source At, int Count, List<Stmt> Body) : Stmt(At);
public sealed record ForStmt(Source At, string Variable, string Path, List<Stmt> Body) : Stmt(At);
public sealed record SwitchStmt(Source At, string Path, string From, string To) : Stmt(At);
public sealed record SetStmt(Source At, string Path, NumericExpression Value) : Stmt(At);
public sealed record SetDataStmt(Source At, string Path, ItemValue Value) : Stmt(At);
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
public sealed record QuantifiedTest(bool All, string Variable, string Path, Condition Body) : Test
{
    public override string ToString() => $"{(All ? "all" : "any")}({Variable} in {Path}: {Body})";
}
public sealed record MembershipTest(ItemValue Item, string Path) : Test
{
    public override string ToString() => $"{Item} in {Path}";
}
public sealed record ComparisonTest(NumericExpression Left, string Operator, NumericExpression Right,
    NumericExpression? Tolerance = null) : Test
{
    public override string ToString() => $"{Left} {Operator} {Right}"
        + (Tolerance is null ? "" : $" +- {Tolerance}");
}

public abstract record NumericExpression;
public sealed record ListLength(string Path) : NumericExpression
{
    public override string ToString() => $"length({Path})";
}
public sealed record NumericLiteral(string Value) : NumericExpression
{
    public override string ToString() => Value;
}
public sealed record NumericReference(string Path) : NumericExpression
{
    public override string ToString() => Path;
}
public sealed record NumericSum(NumericExpression First, (string Operator, NumericExpression Operand)[] Rest)
    : NumericExpression
{
    public override string ToString() => $"({First}{string.Concat(Rest.Select(t => $" {t.Operator} {t.Operand}"))})";
}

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

    public static bool IsName(string value) =>
        value.Length > 0 && (char.IsAsciiLetter(value[0]) || value[0] == '_');

    public static bool IsIdentifier(string value) => IsName(value)
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');

    public static bool IsInteger(string value)
    {
        var digits = value.AsSpan();
        if (!digits.IsEmpty && digits[0] == '-') digits = digits[1..];
        return !digits.IsEmpty && digits.IndexOfAnyExceptInRange('0', '9') < 0;
    }

    private static readonly Regex FloatLiteral = new(@"\A-?[0-9]+(?:\.[0-9]+(?:[eE][+-]?[0-9]+)?|[eE][+-]?[0-9]+)\z");

    public static NumericKind NumberKind(string value) => IsInteger(value) ? NumericKind.Integer
        : FloatLiteral.IsMatch(value) && TryFloat(value, out _) ? NumericKind.Float : NumericKind.None;

    public static bool TryFloat(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    public static string Float(double value)
    {
        if (value == 0) return "0.0";
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.Contains('.') || text.Contains('E') ? text : text + ".0";
    }

    public static string Number(string text)
    {
        if (!IsInteger(text))
        {
            if (TryFloat(text, out var value)) return Float(value);
            throw new InvalidOperationException($"'{text}' is outside the finite float range");
        }
        var negative = text[0] == '-';
        var digits = (negative ? text[1..] : text).TrimStart('0');
        return digits.Length == 0 ? "0" : negative ? "-" + digits : digits;
    }
}
