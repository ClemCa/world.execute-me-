namespace WorldExecuteMe.Compiler;

public static class AstDump
{
    public static void Write(Module module, TextWriter writer) => Write(module.Body, writer, "");

    private static void Write(IEnumerable<Stmt> statements, TextWriter writer, string indent)
    {
        foreach (var statement in statements)
        {
            var (text, body) = Describe(statement);
            writer.WriteLine($"{indent}{text}");
            if (body is not null)
            {
                Write(body, writer, indent + "  ");
            }
        }
    }

    private static (string Text, List<Stmt>? Body) Describe(Stmt statement) => statement switch
    {
        GivenStmt s => ($"given {s.Fact}", null),
        CellStmt { IsInput: true } s => ($"input {s.Path}: {string.Join(" | ", s.Domain)}", null),
        CellStmt s => ($"slot {s.Path}: {string.Join(" | ", s.Domain)} = {s.Initial}", null),
        RuleStmt s => ($"rule {s.Signature}:", s.Body),
        ActionStmt s => ($"action {s.Signature}:", s.Body),
        ImplicationStmt s => ($"{string.Join(" and ", s.Premises.AsEnumerable())} => {s.Conclusion}", null),
        RequiresStmt s => ($"requires {s.Condition}", null),
        ClaimStmt s => ($"claim({s.Condition})", null),
        WhenStmt s => ($"when {s.Condition}:", s.Body),
        SupposeStmt s => ($"suppose {s.Premise}:", s.Body),
        RepeatStmt s => ($"repeat {s.Count}:", s.Body),
        SwitchStmt s => ($"switch {s.Path} from {s.From} to {s.To}", null),
        EmitStmt s => ($"emit {s.Event}", null),
        InvokeStmt s => (s.Term.ToString()!, null),
        _ => throw new InvalidOperationException("unknown statement"),
    };
}
