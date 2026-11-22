namespace WorldExecuteMe.Compiler;

public static class AstBuilder
{
    public static Module Build(List<SyntaxLine> lines, Diagnostics diagnostics)
    {
        var index = 0;
        return new Module(BuildBody(lines, ref index, 0, 1, diagnostics));
    }

    private static List<Stmt> BuildBody(List<SyntaxLine> lines, ref int index, int parentColumn, int column,
        Diagnostics diagnostics)
    {
        List<Stmt> body = [];
        while (index < lines.Count && lines[index].Column > parentColumn)
        {
            var line = lines[index++];
            if (line.Column != column)
            {
                diagnostics.Error(line.Number, line.Column, "indentation does not match any open block");
            }

            for (var position = 0; position < line.Statements.Count; position++)
            {
                var node = line.Statements[position];
                var at = new Source(line.Number, Math.Max(line.Column, node.Start + 1));
                try
                {
                    var shape = node.Children.Single();
                    if (shape.Name != "header")
                    {
                        body.Add(BuildStatement(shape, at));
                        continue;
                    }

                    if (position != line.Statements.Count - 1)
                    {
                        diagnostics.Error(at.Line, at.Column, "a block header must be the last statement on its line");
                    }

                    List<Stmt> nested = [];
                    if (index < lines.Count && lines[index].Column > line.Column)
                    {
                        nested = BuildBody(lines, ref index, line.Column, lines[index].Column, diagnostics);
                    }
                    else
                    {
                        diagnostics.Error(at.Line, at.Column, "a block needs an indented body");
                    }
                    body.Add(BuildHeader(shape.Children.Single(), at, nested));
                    break;
                }
                catch (InvalidOperationException exception)
                {
                    diagnostics.Error(at.Line, at.Column, exception.Message);
                }
            }
        }
        return body;
    }

    private static Stmt BuildHeader(SyntaxNode node, Source at, List<Stmt> body) => node.Name switch
    {
        "rule_header" => new RuleStmt(at, BuildSignature(Need(node, "signature")), body),
        "action_header" => new ActionStmt(at, BuildSignature(Need(node, "signature")), body),
        "when_header" => new WhenStmt(at, BuildCondition(Need(node, "condition")), body),
        "suppose_header" => new SupposeStmt(at, BuildFact(Need(node, "fact")), body),
        "repeat_header" => new RepeatStmt(at, BuildRepeat(Need(node, "number")), body),
        _ => throw new InvalidOperationException($"unexpected block '{node.Name}'"),
    };

    private static Stmt BuildStatement(SyntaxNode node, Source at) => node.Name switch
    {
        "given_stmt" => new GivenStmt(at, BuildFact(Need(node, "fact"))),
        "slot_stmt" => new CellStmt(at, BuildPath(Need(node, "path")), BuildDomain(node),
            BuildValue(node.Child("value") ?? throw Missing(node, "initial value"))),
        "input_stmt" => new CellStmt(at, BuildPath(Need(node, "path")), BuildDomain(node), null),
        "rule_line" => new ImplicationStmt(at, Need(node, "fact_list").FindAll("fact").Select(BuildFact).ToArray(),
            BuildFact(node.Child("fact") ?? throw Missing(node, "conclusion"))),
        "requires_stmt" => new RequiresStmt(at, BuildCondition(Need(node, "condition"))),
        "claim_stmt" => new ClaimStmt(at, BuildCondition(Need(node, "condition"))),
        "switch_stmt" => BuildSwitch(node, at),
        "emit_stmt" => new EmitStmt(at, BuildCall(Need(node, "invoke"))),
        "transfer" or "invoke" => new InvokeStmt(at, BuildTerm(node)),
        _ => throw new InvalidOperationException($"unexpected statement '{node.Name}'"),
    };

    private static string[] BuildDomain(SyntaxNode node) =>
        Need(node, "domain").FindAll("value").Select(BuildValue).ToArray();

    private static Signature BuildSignature(SyntaxNode node) =>
        new(Need(node, "word").Value, node.Find("parameters")?.FindAll("word").Select(word => word.Value).ToArray() ?? []);

    private static int BuildRepeat(SyntaxNode node) =>
        int.TryParse(Names.Number(node.Value), out var count) ? count :
            throw new InvalidOperationException("repeat count exceeds 2147483647");

    private static SwitchStmt BuildSwitch(SyntaxNode node, Source at)
    {
        var values = node.FindAll("value").Select(BuildValue).ToArray();
        return new SwitchStmt(at, BuildPath(Need(node, "path")), values[0], values[1]);
    }

    private static Fact BuildFact(SyntaxNode node)
    {
        var path = BuildPath(Need(node, "path"));
        var clause = Need(node, "predicate").Children.Single();
        var negated = clause.Name is "is_not_clause" or "has_not_clause";
        return clause.Name is "is_clause" or "is_not_clause"
            ? new Fact(path, Relation.Is, BuildValue(Need(clause, "value")), negated)
            : new Fact(path, Relation.Has, Need(clause, "word").Value, negated);
    }

    private static Condition BuildCondition(SyntaxNode node) =>
        new(node.FindAll("conjunction").Select(group => group.FindAll("test").Select(BuildTest).ToArray()).ToArray());

    private static Test BuildTest(SyntaxNode node) => node.Children.Single() is { Name: "can_test" } can
        ? new CanTest(BuildTerm(Need(can, "action_term").Children.Single()))
        : new FactTest(BuildFact(Need(node, "fact")));

    private static ActionTerm BuildTerm(SyntaxNode node)
    {
        if (node.Name == "invoke")
        {
            return BuildCall(node);
        }

        var words = node.FindAll("word").Select(word => word.Value).ToArray();
        var verb = Need(node, "verb").Value switch
        {
            "give" => TransferVerb.Give,
            "grant" => TransferVerb.Grant,
            "share" => TransferVerb.Share,
            _ => throw new InvalidOperationException("unknown transfer verb"),
        };
        return new Transfer(words[0], verb, words[1], words[2]);
    }

    private static Call BuildCall(SyntaxNode node) =>
        new(Need(node, "word").Value, node.Find("arguments")?.FindAll("value").Select(BuildValue).ToArray() ?? []);

    private static string BuildPath(SyntaxNode node) =>
        string.Join(".", node.FindAll("word").Select(word => word.Value));

    private static string BuildValue(SyntaxNode node) =>
        node.Find("number") is { } number ? Names.Number(number.Value) : Need(node, "word").Value;

    private static SyntaxNode Need(SyntaxNode node, string name) => node.Find(name) ?? throw Missing(node, name);

    private static InvalidOperationException Missing(SyntaxNode node, string name) =>
        new($"'{node.Name}' is missing {name}");
}
