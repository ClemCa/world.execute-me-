namespace WorldExecuteMe.Compiler;

//! readable AST dump for `wec ast`. it follows the record shapes, not the
//! source spelling, so a builder mistake is easy to spot.
public static class AstDump
{
    public static void Write(Module module, TextWriter writer)
    {
        foreach (var statement in module.Body)
        {
            WriteStmt(statement, writer, 0);
        }
    }

    private static void WriteStmt(Stmt statement, TextWriter writer, int depth)
    {
        var pad = new string(' ', depth * 2);
        switch (statement)
        {
            case ClaimStmt claim:
                writer.WriteLine($"{pad}claim {FormatClaim(claim.Claim)}");
                break;

            case CallStmt call:
                writer.WriteLine($"{pad}call {FormatCall(call.Call)}");
                break;

            case DeclareStmt declare:
                writer.WriteLine($"{pad}permanent {declare.Name} = {FormatExpr(declare.Value)}");
                break;

            case ExpectStmt:
                writer.WriteLine($"{pad}expect error");
                break;

            case BlockStmt block:
                writer.WriteLine($"{pad}{FormatHead(block.Head)}:");
                foreach (var child in block.Body)
                {
                    WriteStmt(child, writer, depth + 1);
                }
                break;
        }
    }

    private static string FormatHead(BlockHead head) => head switch
    {
        ClaimHead claim => $"claim({FormatClaim(claim.Claim)})",
        WhenHead whenHead => $"when {FormatClaim(whenHead.Condition)}",
        IfHead ifHead => $"if {FormatClaim(ifHead.Condition)}",
        UntilHead untilHead => $"until {FormatClaim(untilHead.Condition)}",
        WithHead withHead => $"with carries({string.Join(", ", withHead.Payload.Select(FormatArg))})",
        FuncHead func => $"{func.Name}({string.Join(", ", func.Params.Select(FormatArg))})",
        _ => "?",
    };

    private static string FormatCall(Call call)
    {
        return $"{call.Name}({string.Join(", ", call.Args.Select(FormatArg))})";
    }

    private static string FormatArg(Arg arg) => arg switch
    {
        ExprArg expression => FormatExpr(expression.Value),
        ClaimArg claim => FormatClaim(claim.Value),
        NamedArg named => $"{named.Name} = {FormatArg(named.Value)}",
        _ => "?",
    };

    private static string FormatClaim(Claim claim)
    {
        var prefix = claim.Negated ? "not " : "";
        var parts = claim.Parts.Select((part, index) =>
        {
            var connector = index == 0 ? "" : part.Op == LogicOp.Or ? " or " : " and ";
            return connector + FormatSimple(part.Simple);
        });
        return prefix + string.Concat(parts);
    }

    private static string FormatSimple(SimpleClaim claim)
    {
        return $"{claim.Subject} {FormatPredicate(claim.Predicate)}";
    }

    private static string FormatPredicate(Predicate predicate) => predicate switch
    {
        IsPredicate isPredicate => $"is {(isPredicate.Negated ? "not " : "")}{FormatExpr(isPredicate.Value)}",
        HasPredicate has => has.Value is null
            ? $"has({has.Name})"
            : $"has({has.Name} = {FormatExpr(has.Value)})",
        CanPredicate can => $"can {FormatVerb(can.Verb)} {FormatExpr(can.Value)}",
        ActionPredicate action => $"{FormatVerb(action.Verb)} {FormatExpr(action.Value)}",
        _ => "?",
    };

    private static string FormatVerb(Verb verb) => verb switch
    {
        Verb.Give => "give",
        Verb.Grant => "grant",
        Verb.Share => "share",
        _ => "?",
    };

    private static string FormatExpr(Expr expression) => expression switch
    {
        ValueExpr value => FormatValue(value.Value),
        BinaryExpr binary => $"{FormatExpr(binary.Left)} {binary.Op} {FormatExpr(binary.Right)}",
        _ => "?",
    };

    private static string FormatValue(Value value) => value switch
    {
        NumberValue number => number.Number.ToString(),
        PathValue path => path.Path.Text,
        _ => "?",
    };
}
