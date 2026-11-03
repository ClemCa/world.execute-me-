namespace WorldExecuteMe.Compiler;

//! stage two: nest flat per-line statements by their indentation column, then
//! translate every ClemToken-shaped node into the records in Ast.cs. All shape
//! errors are reported here; the builder returns whatever it could recover.
public static class AstBuilder
{
    public static Module Build(List<SyntaxLine> lines, Diagnostics diagnostics)
    {
        var index = 0;
        return new Module(BuildBody(lines, ref index, 0, diagnostics));
    }

    private static List<Stmt> BuildBody(List<SyntaxLine> lines, ref int index, int parentColumn, Diagnostics diagnostics)
    {
        List<Stmt> body = [];

        while (index < lines.Count && lines[index].Column > parentColumn)
        {
            var line = lines[index];
            index++;

            for (var position = 0; position < line.Statements.Count; position++)
            {
                var node = line.Statements[position];
                var shape = node.Children.Count == 0 ? null : node.Children[0];
                if (shape?.Name == "header")
                {
                    if (position != line.Statements.Count - 1)
                    {
                        diagnostics.Error(line.Number, line.Column, "a block header must be the last statement on its line");
                    }

                    var head = BuildHead(shape, line, diagnostics);
                    var nested = BuildBody(lines, ref index, line.Column, diagnostics);
                    if (head is not null)
                    {
                        body.Add(new BlockStmt(line.Number, line.Column, head, nested));
                    }
                    break;
                }

                var statement = BuildStatement(node, line, diagnostics);
                if (statement is not null)
                {
                    body.Add(statement);
                }
            }
        }

        return body;
    }

    private static Stmt? BuildStatement(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        if (node.Children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "empty statement");
            return null;
        }

        var shape = node.Children[0];
        return shape.Name switch
        {
            "claim" => BuildClaimStmt(shape, line, diagnostics),
            "call" => BuildCallStmt(shape, line, diagnostics),
            "declaration" => BuildDeclare(shape, line, diagnostics),
            "expect_stmt" => new ExpectStmt(line.Number, line.Column),
            _ => Unexpected(shape, line, diagnostics),
        };
    }

    private static Stmt? Unexpected(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        diagnostics.Error(line.Number, line.Column, $"unexpected statement shape '{node.Name}'");
        return null;
    }

    private static ClaimStmt? BuildClaimStmt(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var claim = BuildClaim(node, line, diagnostics);
        return claim is null ? null : new ClaimStmt(line.Number, line.Column, claim);
    }

    private static CallStmt? BuildCallStmt(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var call = BuildCall(node, line, diagnostics);
        return call is null ? null : new CallStmt(line.Number, line.Column, call);
    }

    private static DeclareStmt? BuildDeclare(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var path = node.Child("path");
        var expression = node.Child("expression");
        if (path is null || expression is null)
        {
            diagnostics.Error(line.Number, line.Column, "declaration needs a name and a value");
            return null;
        }

        return new DeclareStmt(line.Number, line.Column, BuildPath(path), BuildExpression(expression, line, diagnostics));
    }

    private static BlockHead? BuildHead(SyntaxNode header, SyntaxLine line, Diagnostics diagnostics)
    {
        if (header.Children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "empty block header");
            return null;
        }

        var shape = header.Children[0];
        return shape.Name switch
        {
            "call_header" => BuildCallHead(shape, line, diagnostics),
            "keyword_header" => BuildKeywordHead(shape, line, diagnostics),
            "with_header" => BuildWithHead(shape, line, diagnostics),
            _ => null,
        };
    }

    private static BlockHead? BuildCallHead(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var callNode = node.Child("call");
        var call = callNode is null ? null : BuildCall(callNode, line, diagnostics);
        if (call is null)
        {
            return null;
        }

        if (call.Name.Text == "claim")
        {
            if (call.Args.Count == 1 && call.Args[0] is ClaimArg claim)
            {
                return new ClaimHead(claim.Value);
            }

            diagnostics.Error(line.Number, line.Column, "claim(...) needs exactly one claim");
            return null;
        }

        if (call.Name.Text == "hypothesis")
        {
            if (call.Args.Count > 0 && call.Args[0] is ExprArg { Value: ValueExpr { Value: PathValue path } })
            {
                return new FuncHead(path.Path.Text, call.Args[1..]);
            }

            diagnostics.Error(line.Number, line.Column, "hypothesis(...) needs a function name");
            return null;
        }

        return new FuncHead(call.Name.Text, call.Args);
    }

    private static BlockHead? BuildKeywordHead(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var keyword = node.Child("header_kw");
        var claimNode = node.Child("claim");
        if (keyword is null || keyword.Children.Count == 0 || claimNode is null)
        {
            diagnostics.Error(line.Number, line.Column, "block header is missing its condition");
            return null;
        }

        var condition = BuildClaim(claimNode, line, diagnostics);
        if (condition is null)
        {
            return null;
        }

        return keyword.Children[0].Name switch
        {
            "when" => new WhenHead(condition),
            "if" => new IfHead(condition),
            "until" => new UntilHead(condition),
            _ => null,
        };
    }

    private static BlockHead? BuildWithHead(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var args = node.Find("args");
        var payload = args is null ? [] : BuildArgs(args, line, diagnostics);
        if (payload.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "with carries(...) needs at least one carried value");
            return null;
        }

        return new WithHead(payload);
    }

    private static Call? BuildCall(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var callable = node.Child("callable");
        var path = callable?.Child("path");
        if (path is null)
        {
            diagnostics.Error(line.Number, line.Column, "call needs a name");
            return null;
        }

        var args = node.Find("args") is { } argsNode ? BuildArgs(argsNode, line, diagnostics) : [];
        return new Call(BuildPath(path), args);
    }

    private static List<Arg> BuildArgs(SyntaxNode args, SyntaxLine line, Diagnostics diagnostics)
    {
        List<Arg> result = [];
        foreach (var node in args.FindAll("arg"))
        {
            var arg = BuildArg(node, line, diagnostics);
            if (arg is not null)
            {
                result.Add(arg);
            }
        }
        return result;
    }

    private static Arg? BuildArg(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        if (node.Children.Count == 0)
        {
            return null;
        }

        var shape = node.Children[0];
        switch (shape.Name)
        {
            case "claim":
                return BuildClaim(shape, line, diagnostics) is { } claim ? new ClaimArg(claim) : null;

            case "expression":
                return new ExprArg(BuildExpression(shape, line, diagnostics));

            case "named_arg":
            {
                var name = shape.Child("word")?.Value;
                var value = shape.Child("arg_value");
                if (name is null || value is null || value.Children.Count == 0)
                {
                    diagnostics.Error(line.Number, line.Column, "named argument needs a name and a value");
                    return null;
                }
                var inner = value.Children[0];
                Arg? arg = inner.Name == "claim"
                    ? BuildClaim(inner, line, diagnostics) is { } namedClaim ? new ClaimArg(namedClaim) : null
                    : new ExprArg(BuildExpression(inner, line, diagnostics));
                return arg is null ? null : new NamedArg(name, arg);
            }

            default:
                diagnostics.Error(line.Number, line.Column, $"unexpected argument shape '{shape.Name}'");
                return null;
        }
    }

    private static Claim? BuildClaim(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var children = node.Children;
        if (children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "claim has no content");
            return null;
        }

        var index = 0;
        var negated = false;
        if (children[index].Name == "not")
        {
            negated = true;
            index++;
        }

        List<ClaimPart> parts = [];
        var op = LogicOp.And;
        while (index < children.Count)
        {
            var simpleNode = children[index];
            if (simpleNode.Name != "simple_claim")
            {
                diagnostics.Error(line.Number, line.Column, $"expected a claim, found '{simpleNode.Name}'");
                return null;
            }

            var simple = BuildSimpleClaim(simpleNode, line, diagnostics);
            if (simple is null)
            {
                return null;
            }

            // the first part has no connector; every later part carries the
            // operator that introduced it, so storage order matches evaluation.
            parts.Add(new ClaimPart(op, simple));
            index++;

            if (index < children.Count && children[index].Name == "logic")
            {
                var logic = children[index];
                op = logic.Children.Count > 0 && logic.Children[0].Name == "or" ? LogicOp.Or : LogicOp.And;
                index++;

                if (index >= children.Count || children[index].Name != "simple_claim")
                {
                    diagnostics.Error(line.Number, line.Column, "a logical operator needs a following claim");
                    return null;
                }
            }
        }

        if (parts.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "claim has no simple claim");
            return null;
        }

        return new Claim(negated, parts);
    }

    private static SimpleClaim? BuildSimpleClaim(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var subject = node.Child("subject")?.Child("path");
        var predicate = node.Child("predicate");
        if (subject is null || predicate is null || predicate.Children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "claim needs a subject and a predicate");
            return null;
        }

        var built = BuildPredicate(predicate.Children[0], line, diagnostics);
        return built is null ? null : new SimpleClaim(BuildPath(subject), built);
    }

    private static Predicate? BuildPredicate(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        switch (node.Name)
        {
            case "is_clause":
            {
                var negated = node.Children.Count > 1 && node.Children[1].Name == "not";
                var expression = node.Child("expression");
                if (expression is null)
                {
                    diagnostics.Error(line.Number, line.Column, "is needs a value");
                    return null;
                }
                return new IsPredicate(negated, BuildExpression(expression, line, diagnostics));
            }

            case "has_clause":
                return BuildHas(node, line, diagnostics);

            case "can_clause":
            {
                var verb = node.Child("verb");
                var value = node.Child("value");
                if (verb is null || value is null || !TryVerb(verb, out var kind))
                {
                    diagnostics.Error(line.Number, line.Column, "can needs a known verb and an object");
                    return null;
                }
                return new CanPredicate(kind, ValueExprOf(value, line, diagnostics));
            }

            case "action_clause":
            {
                var verb = node.Child("verb");
                var value = node.Child("value");
                if (verb is null || value is null || !TryVerb(verb, out var kind))
                {
                    diagnostics.Error(line.Number, line.Column, "action needs a known verb and an object");
                    return null;
                }
                return new ActionPredicate(kind, ValueExprOf(value, line, diagnostics));
            }

            default:
                diagnostics.Error(line.Number, line.Column, $"unexpected predicate '{node.Name}'");
                return null;
        }
    }

    private static HasPredicate? BuildHas(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var group = node.Child("property_group");
        if (group is not null)
        {
            var property = group.Child("property");
            if (property is not null)
            {
                var name = property.Child("word")?.Value;
                var value = property.Child("value");
                if (name is null || value is null)
                {
                    diagnostics.Error(line.Number, line.Column, "property needs a name and a value");
                    return null;
                }
                return new HasPredicate(name, ValueExprOf(value, line, diagnostics));
            }

            var bare = group.Child("value");
            if (bare is not null)
            {
                return new HasPredicate(ValueText(bare), null);
            }

            diagnostics.Error(line.Number, line.Column, "has(...) needs a property or value");
            return null;
        }

        var direct = node.Child("value");
        return direct is null
            ? null
            : new HasPredicate(ValueText(direct), null);
    }

    private static Expr BuildExpression(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var children = node.Children;
        if (children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "empty expression");
            return new ValueExpr(new NumberValue(0));
        }

        var expression = BuildTerm(children[0], line, diagnostics);
        var index = 1;
        while (index < children.Count)
        {
            var marker = children[index++];
            string op;
            SyntaxNode right;

            if (marker.Name is "+" or "-")
            {
                if (index >= children.Count)
                {
                    diagnostics.Error(line.Number, line.Column, "an operator needs a following term");
                    break;
                }
                op = marker.Name;
                right = children[index++];
            }
            else if (marker.Name == "Anonymous" && marker.Children.Count >= 2)
            {
                // ClemToken groups `+ term` / `- term` under one Anonymous node.
                op = marker.Children[0].Name;
                right = marker.Children[^1];
            }
            else
            {
                diagnostics.Error(line.Number, line.Column, $"unexpected operator '{marker.Name}'");
                break;
            }

            expression = new BinaryExpr(expression, op, BuildTerm(right, line, diagnostics));
        }

        return expression;
    }

    private static Expr BuildTerm(SyntaxNode node, SyntaxLine line, Diagnostics diagnostics)
    {
        var value = node.Name == "value" ? node : node.Child("value");
        if (value is null || value.Children.Count == 0)
        {
            diagnostics.Error(line.Number, line.Column, "term has no value");
            return new ValueExpr(new NumberValue(0));
        }

        var shape = value.Children[0];
        if (shape.Name == "number")
        {
            if (long.TryParse(shape.Value, out var number))
            {
                return new ValueExpr(new NumberValue(number));
            }
            diagnostics.Error(line.Number, line.Column, $"'{shape.Value}' is not a number");
            return new ValueExpr(new NumberValue(0));
        }

        return new ValueExpr(new PathValue(BuildPath(shape)));
    }

    private static Expr ValueExprOf(SyntaxNode value, SyntaxLine line, Diagnostics diagnostics)
    {
        if (value.Name == "value")
        {
            return BuildTerm(value, line, diagnostics);
        }
        return new ValueExpr(new PathValue(BuildPath(value)));
    }

    private static string ValueText(SyntaxNode value)
    {
        if (value.Children.Count == 0)
        {
            return value.Value;
        }

        var shape = value.Children[0];
        return shape.Name == "path" ? BuildPath(shape).Text : shape.Value;
    }

    private static Path BuildPath(SyntaxNode node)
    {
        List<string> words = [];
        foreach (var child in node.Children)
        {
            if (child.Name == "word" && child.Value.Length > 0)
            {
                words.Add(child.Value);
            }
        }
        if (words.Count == 0 && node.Value.Length > 0)
        {
            words.Add(node.Value);
        }
        return new Path(string.Join('.', words));
    }

    private static bool TryVerb(SyntaxNode node, out Verb verb)
    {
        verb = default;
        if (node.Children.Count == 0)
        {
            return false;
        }

        switch (node.Children[0].Name)
        {
            case "give":
                verb = Verb.Give;
                return true;
            case "grant":
                verb = Verb.Grant;
                return true;
            case "share":
                verb = Verb.Share;
                return true;
            default:
                return false;
        }
    }
}
