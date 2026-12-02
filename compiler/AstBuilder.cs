using System.Globalization;
using System.Numerics;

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
        "world_header" => new WorldStmt(at, Need(node, "word").Value, body),
        "entity_header" => new EntityStmt(at, Need(node, "word").Value, body),
        "record_header" => new RecordStmt(at, Need(node, "word").Value, body),
        "theorem_header" => new TheoremStmt(at, BuildSignature(Need(node, "signature")), body),
        "recover_header" => new RecoverStmt(at, BuildCall(Need(node, "invoke")), body),
        "action_header" => new ActionStmt(at, BuildSignature(Need(node, "signature")), body),
        "when_header" => new WhenStmt(at, BuildCondition(Need(node, "condition")), body),
        "suppose_header" => new SupposeStmt(at, BuildFact(Need(node, "fact")), body),
        "repeat_header" => new RepeatStmt(at, BuildRepeat(Need(node, "count")), body),
        "for_header" => new ForStmt(at, Need(node, "word").Value, BuildPath(Need(node, "path")), body),
        _ => throw new InvalidOperationException($"unexpected block '{node.Name}'"),
    };

    private static Stmt BuildStatement(SyntaxNode node, Source at) => node.Name switch
    {
        "given_stmt" => new GivenStmt(at, BuildFact(Need(node, "fact"))),
        "entity_fact" => new EntityFactStmt(at, BuildPredicate("self", node)),
        "relation_stmt" => new RelationStmt(at, BuildSignature(Need(node, "signature"))),
        "given_tuple" => new TupleStmt(at, BuildCall(Need(node, "invoke"))),
        "add_tuple" or "remove_tuple" => new ChangeTupleStmt(at, BuildCall(Need(node, "invoke")), node.Name == "add_tuple"),
        "prove_stmt" => new ProveStmt(at, BuildCall(Need(node, "invoke")), node.Find("existential")?.Find("word")?.Value),
        "cases_stmt" => new CasesStmt(at, Need(node, "word").Value, BuildDomain(node)),
        "tuple_rule" => new TupleRuleStmt(at, Need(node, "tuple_list").FindAll("invoke").Select(BuildCall).ToArray(),
            BuildCall(node.Child("invoke") ?? throw Missing(node, "conclusion")), node.Find("existential")?.Find("word")?.Value),
        "slot_stmt" or "input_stmt" => BuildCell(node, at),
        "data_slot" => new CellStmt(at, BuildPath(Need(node, "path")), [], null, NumericKind.None,
            BuildType(Need(node, "data_type")),
            node.Child("data_literal") is { } literal ? BuildItem(literal) : null),
        "record_field" => new RecordFieldStmt(at, Need(node, "word").Value, BuildType(Need(node, "item_type"))),
        "rule_line" => new ImplicationStmt(at, Need(node, "fact_list").FindAll("fact").Select(BuildFact).ToArray(),
            BuildFact(node.Child("fact") ?? throw Missing(node, "conclusion"))),
        "requires_stmt" => new RequiresStmt(at, BuildCondition(Need(node, "condition"))),
        "claim_stmt" => new ClaimStmt(at, BuildCondition(Need(node, "condition"))),
        "assert_stmt" => new ClaimStmt(at, BuildCondition(Need(node, "condition")), Local: true),
        "projected_claim" => new ProjectedClaimStmt(at, BuildFact(Need(node, "fact")),
            BuildTerm(Need(node, "action_term").Children.Single()), BuildCondition(Need(node, "condition"))),
        "assert_implication" => new AssertImplicationStmt(at,
            Need(node, "fact_list").FindAll("fact").Select(BuildFact).ToArray(),
            BuildFact(node.Child("fact") ?? throw Missing(node, "conclusion"))),
        "switch_stmt" => BuildSwitch(node, at),
        "set_stmt" => new SetStmt(at, BuildPath(Need(node, "path")), BuildMath(Need(node, "math"))),
        "set_data" => new SetDataStmt(at, BuildPath(Need(node, "path")), BuildItem(Need(node, "data_literal"))),
        "raise_stmt" => new RaiseStmt(at, BuildCall(Need(node, "invoke")),
            node.Find("condition") is { } guard ? BuildCondition(guard) : null),
        "emit_stmt" => new EmitStmt(at, BuildCall(Need(node, "invoke"))),
        "transfer" or "invoke" => new InvokeStmt(at, BuildTerm(node)),
        _ => throw new InvalidOperationException($"unexpected statement '{node.Name}'"),
    };

    private static string[] BuildDomain(SyntaxNode node) =>
        Need(node, "domain").FindAll("value").Select(BuildValue).ToArray();

    private static ItemType BuildType(SyntaxNode node) => node.Name switch
    {
        "item_type" or "data_type" or "collection_type" => BuildType(node.Children.Single()),
        "list_type" or "set_type" => new ListType(BuildType(Need(node, "item_type")), node.Name == "set_type"),
        "record_type" => new RecordItemType(Need(node, "word").Value),
        "evidence_type" when node.Find("is_clause") is { } test =>
            new EvidenceItemType(Relation.Is, BuildValue(Need(test, "value"))),
        "evidence_type" => new EvidenceItemType(Relation.Has, Need(node, "word").Value),
        "domain" => new ScalarItemType(node.FindAll("value").Select(BuildValue).ToArray()),
        _ => throw new InvalidOperationException($"unexpected item type '{node.Name}'"),
    };

    private static ItemValue BuildItem(SyntaxNode node) => node.Name switch
    {
        "item" or "data_literal" => BuildItem(node.Children.Single()),
        "range_literal" => BuildRange(Need(node, "integer_range").Value),
        "list_literal" or "set_literal" => new ListValue([.. node.FindAll("item").Select(BuildItem)], node.Name == "set_literal"),
        "record_literal" => new RecordValue(Need(node, "word").Value, [.. node.FindAll("field_value").Select(field =>
                KeyValuePair.Create(Need(field, "word").Value, BuildItem(Need(field, "item"))))]),
        "item_atom" => new AtomItem(node.Find("number") is { } number ? Names.Number(number.Value)
            : string.Join(".", Need(node, "item_path").Value.Split('.', StringSplitOptions.TrimEntries))),
        _ => throw new InvalidOperationException($"unexpected item '{node.Name}'"),
    };

    private static ListValue BuildRange(string text)
    {
        const int maxItems = 100_000;
        var separator = text.IndexOf("..", StringComparison.Ordinal);
        var start = BigInteger.Parse(text.AsSpan(0, separator), CultureInfo.InvariantCulture);
        var end = BigInteger.Parse(text.AsSpan(separator + 2), CultureInfo.InvariantCulture);
        var count = BigInteger.Max(0, end - start);
        if (count > maxItems)
            throw new InvalidOperationException($"a range literal can contain at most {maxItems} items");
        return new ListValue([.. Enumerable.Range(0, (int)count)
            .Select(offset => new AtomItem((start + offset).ToString(CultureInfo.InvariantCulture)))], false);
    }

    private static CellStmt BuildCell(SyntaxNode node, Source at)
    {
        var domain = BuildDomain(node);
        var initial = node.Name == "slot_stmt"
            ? BuildValue(node.Child("value") ?? throw Missing(node, "initial value"))
            : null;
        var numeric = domain switch
        {
            ["int"] => NumericKind.Integer,
            ["float"] => NumericKind.Float,
            _ => NumericKind.None,
        };
        return new CellStmt(at, BuildPath(Need(node, "path")), numeric == NumericKind.None ? domain : [], initial, numeric);
    }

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
        return BuildPredicate(BuildPath(Need(node, "path")), node);
    }

    private static Fact BuildPredicate(string path, SyntaxNode node)
    {
        var clause = Need(node, "predicate").Children.Single();
        var negated = clause.Name is "is_not_clause" or "has_not_clause";
        return clause.Name is "is_clause" or "is_not_clause"
            ? new Fact(path, Relation.Is, BuildValue(Need(clause, "value")), negated)
            : new Fact(path, Relation.Has, Need(clause, "word").Value, negated);
    }

    private static Condition BuildCondition(SyntaxNode node) =>
        new(node.FindAll("conjunction").Select(group => group.FindAll("test").Select(BuildTest).ToArray()).ToArray());

    private static Test BuildTest(SyntaxNode node) => node.Children.Single().Name switch
    {
        "can_test" => new CanTest(BuildTerm(Need(node, "action_term").Children.Single())),
        "raised_test" => new RaisedTest(BuildCall(Need(node, "invoke"))),
        "invoke" => new TupleTest(BuildCall(Need(node, "invoke"))),
        "compare" or "tolerant_compare" => BuildComparison(node.Children.Single()),
        "membership" => BuildMembership(node.Children.Single()),
        "quantified" => BuildQuantified(node.Children.Single()),
        _ => new FactTest(BuildFact(Need(node, "fact"))),
    };

    private static MembershipTest BuildMembership(SyntaxNode node) =>
        new(BuildItem(Need(node, "item").Children.Single()),
            BuildPath(node.Child("path") ?? throw Missing(node, "path")));

    private static QuantifiedTest BuildQuantified(SyntaxNode node) =>
        new(Need(node, "quantifier").Value == "all", Need(node, "word").Value,
            BuildPath(Need(node, "path")), BuildCondition(Need(node, "condition")));

    private static ComparisonTest BuildComparison(SyntaxNode node)
    {
        var operands = node.FindAll("math").ToArray();
        var op = Need(node, "compare_op").Value;
        if (node.Name == "tolerant_compare" && op != "==")
            throw new InvalidOperationException("an explicit '+-' tolerance requires '=='");
        return new ComparisonTest(BuildMath(operands[0]), op, BuildMath(operands[1]),
            node.Name == "tolerant_compare" ? BuildMath(operands[2]) : null);
    }

    private static NumericExpression BuildMath(SyntaxNode node)
    {
        var firstAtom = node.Child("math_atom") ?? throw Missing(node, "first numeric operand");
        var first = BuildMathAtom(firstAtom);
        var rest = node.Children.Where(child => child != firstAtom).SelectMany(child => child.FindAll("math_tail")).Select(tail =>
            (Need(tail, "math_op").Value, BuildMathAtom(Need(tail, "math_atom")))).ToArray();
        return rest.Length == 0 ? first : new NumericSum(first, rest);
    }

    private static NumericExpression BuildMathAtom(SyntaxNode node)
    {
        if (node.Find("math") is { } nested) return BuildMath(nested);
        if (node.Find("length") is { } length) return new ListLength(BuildPath(Need(length, "path")));
        if (node.Find("number") is { } number) return new NumericLiteral(Names.Number(number.Value));
        return new NumericReference(BuildPath(Need(node, "path")));
    }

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
