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
        WorldStmt s => ($"world {s.Name}:", s.Body),
        RelationStmt s => ($"relation {s.Signature}", null),
        TupleStmt s => ($"given {s.Tuple}", null),
        ChangeTupleStmt s => ($"{(s.Add ? "add" : "remove")} {s.Tuple}", null),
        EntityStmt s => ($"entity {s.Name}:", s.Body),
        EntityFactStmt s => (s.Fact.ToString()["self ".Length..], null),
        TupleRuleStmt s => ($"{string.Join(" and ", s.Premises.AsEnumerable())} => " +
            (s.Witness is null ? "" : $"some {s.Witness} where ") + s.Conclusion, null),
        TheoremStmt s => ($"theorem {s.Signature}:", s.Body),
        ProveStmt s => ("prove " + (s.Witness is null ? "" : $"some {s.Witness} where ") + s.Goal, null),
        CasesStmt s => ($"cases {s.Parameter}: {string.Join(" | ", s.Domain)}", null),
        CellStmt { IsInput: true } s => ($"input {s.Path}: {s.DomainLabel}", null),
        RecordStmt s => ($"record {s.Name}:", s.Body),
        RecordFieldStmt s => ($"{s.Name}: {s.Type}", null),
        CellStmt { DataType: not null } s => ($"slot {s.Path}: {s.DataType} = {s.InitialData?.ToString() ?? "unknown"}", null),
        CellStmt s => ($"slot {s.Path}: {s.DomainLabel} = {s.Initial}", null),
        RuleStmt s => ($"rule {s.Signature}:", s.Body),
        ActionStmt s => ($"action {s.Signature}:", s.Body),
        ImplicationStmt s => ($"{string.Join(" and ", s.Premises.AsEnumerable())} => {s.Conclusion}", null),
        RequiresStmt s => ($"requires {s.Condition}", null),
        ClaimStmt s => ($"{(s.Local ? "assert" : "claim")}({s.Condition})", null),
        ProjectedClaimStmt s => ($"claim({s.Conclusion} from {s.Action} => {s.Outcome})", null),
        AssertImplicationStmt s => ($"assert({string.Join(" and ", s.Premises.AsEnumerable())} => {s.Conclusion})", null),
        WhenStmt s => ($"when {s.Condition}:", s.Body),
        SupposeStmt s => ($"suppose {s.Premise}:", s.Body),
        RepeatStmt s => ($"repeat {s.Count}:", s.Body),
        ForStmt s => ($"for {s.Variable} in {s.Path}:", s.Body),
        SwitchStmt s => ($"switch {s.Path} from {s.From} to {s.To}", null),
        SetStmt s => ($"set {s.Path} = {s.Value}", null),
        SetDataStmt s => ($"set {s.Path} = {s.Value}", null),
        EmitStmt s => ($"emit {s.Event}", null),
        RaiseStmt s => ($"raise {s.Reason}" + (s.Guard is null ? "" : $" when {s.Guard}"), null),
        RecoverStmt s => ($"recover {s.Reason}:", s.Body),
        InvokeStmt s => (s.Term.ToString()!, null),
        _ => throw new InvalidOperationException("unknown statement"),
    };
}
