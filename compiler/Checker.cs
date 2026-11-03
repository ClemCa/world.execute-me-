namespace WorldExecuteMe.Compiler;

//! static checks run after the AST exists and before anything executes. they are
//! deliberately conservative: names must be bound, links must point at a claim
//! that exists, and the calls with fixed shapes must use them.
public static class Checker
{
    public static void Check(Module module, Diagnostics diagnostics)
    {
        var functions = new Dictionary<string, FuncHead>(StringComparer.Ordinal);
        var claims = new HashSet<string>(StringComparer.Ordinal);

        CollectFunctions(module.Body, functions, diagnostics);
        CollectClaims(module.Body, claims);
        new Walk(diagnostics, functions, claims).Module(module);
    }

    private static void CollectFunctions(
        IEnumerable<Stmt> body,
        Dictionary<string, FuncHead> functions,
        Diagnostics diagnostics)
    {
        foreach (var statement in body)
        {
            if (statement is not BlockStmt block)
            {
                continue;
            }

            if (block.Head is FuncHead function && !functions.TryAdd(function.Name, function))
            {
                diagnostics.Error(block.Line, block.Column, $"function '{function.Name}' is declared twice");
            }

            CollectFunctions(block.Body, functions, diagnostics);
        }
    }

    private static void CollectClaims(IEnumerable<Stmt> body, HashSet<string> claims)
    {
        foreach (var statement in body)
        {
            switch (statement)
            {
                case ClaimStmt claim:
                    claims.Add(ClaimKey.Of(claim.Claim));
                    break;

                case CallStmt call:
                    CollectArgClaims(call.Call.Args, claims);
                    break;

                case BlockStmt block:
                    switch (block.Head)
                    {
                        case ClaimHead head:
                            claims.Add(ClaimKey.Of(head.Claim));
                            break;

                        case WhenHead head:
                            claims.Add(ClaimKey.Of(head.Condition));
                            break;

                        case IfHead head:
                            claims.Add(ClaimKey.Of(head.Condition));
                            break;

                        case UntilHead head:
                            claims.Add(ClaimKey.Of(head.Condition));
                            break;

                        case WithHead head:
                            CollectArgClaims(head.Payload, claims);
                            break;

                        case FuncHead head:
                            CollectArgClaims(head.Params, claims);
                            break;
                    }

                    CollectClaims(block.Body, claims);
                    break;
            }
        }
    }

    private static void CollectArgClaims(IEnumerable<Arg> args, HashSet<string> claims)
    {
        foreach (var argument in args)
        {
            switch (argument)
            {
                case ClaimArg claim:
                    claims.Add(ClaimKey.Of(claim.Value));
                    break;

                case NamedArg named:
                    CollectArgClaims([named.Value], claims);
                    break;
            }
        }
    }

    private sealed class Walk(
        Diagnostics diagnostics,
        Dictionary<string, FuncHead> functions,
        HashSet<string> claims)
    {
        private readonly List<HashSet<string>> scopes = [];
        private int line;
        private int column;

        public void Module(Module module)
        {
            scopes.Add(["me", "i", "you"]);
            Statements(module.Body);
        }

        private void Statements(IEnumerable<Stmt> body)
        {
            foreach (var statement in body)
            {
                line = statement.Line;
                column = statement.Column;
                Statement(statement);
            }
        }

        private void Statement(Stmt statement)
        {
            switch (statement)
            {
                case ClaimStmt claim:
                    CheckClaim(claim.Claim);
                    break;

                case CallStmt call:
                    CheckCall(call.Call, call.Line, call.Column);
                    break;

                case DeclareStmt declare:
                    CheckExpr(declare.Value);
                    scopes[^1].Add(declare.Name.Root);
                    break;

                case ExpectStmt:
                    break;

                case BlockStmt block:
                    line = block.Line;
                    column = block.Column;
                    CheckHead(block);
                    scopes.Add([]);
                    if (block.Head is FuncHead function)
                    {
                        BindParams(function.Params);
                    }
                    Statements(block.Body);
                    scopes.RemoveAt(scopes.Count - 1);
                    break;
            }
        }

        private void CheckHead(BlockStmt block)
        {
            switch (block.Head)
            {
                case ClaimHead claim:
                    CheckClaim(claim.Claim);
                    break;

                case WhenHead whenHead:
                    CheckClaim(whenHead.Condition);
                    break;

                case IfHead ifHead:
                    CheckClaim(ifHead.Condition);
                    break;

                case UntilHead until:
                    CheckClaim(until.Condition);
                    break;

                case WithHead with:
                    if (with.Payload.Count == 0)
                    {
                        diagnostics.Error(block.Line, block.Column, "with carries(...) needs at least one payload");
                    }
                    foreach (var argument in with.Payload)
                    {
                        CheckArg(argument);
                    }
                    break;

                case FuncHead function:
                    foreach (var parameter in function.Params)
                    {
                        CheckArg(parameter);
                    }
                    break;
            }
        }

        private void CheckCall(Call call, int callLine, int callColumn)
        {
            line = callLine;
            column = callColumn;
            var name = call.Name.Text;

            switch (name)
            {
                case "assert":
                {
                    var claim = ClaimArg(call, 1, "assert");
                    if (claim is not null)
                    {
                        CheckClaim(claim);
                    }
                    break;
                }

                case "retract":
                {
                    var claim = ClaimArg(call, 1, "retract");
                    if (claim is not null)
                    {
                        CheckClaim(claim);
                        CheckLink(claim);
                    }
                    break;
                }

                case "relate":
                case "contradict":
                {
                    if (call.Args.Count != 2)
                    {
                        diagnostics.Error(line, column, $"{name} expects 2 arguments, got {call.Args.Count}");
                        break;
                    }
                    foreach (var argument in call.Args)
                    {
                        var claim = ClaimOf(argument);
                        if (claim is null)
                        {
                            diagnostics.Error(line, column, $"{name} arguments must be claims");
                            continue;
                        }
                        CheckClaim(claim);
                        CheckLink(claim);
                    }
                    break;
                }

                case "isolate":
                {
                    var target = ExprArg(call, 1, "isolate");
                    if (target is not null)
                    {
                        RequireExprPaths(target);
                    }
                    break;
                }

                case "fuse":
                {
                    if (call.Args.Count != 2)
                    {
                        diagnostics.Error(line, column, $"fuse expects 2 arguments, got {call.Args.Count}");
                        break;
                    }
                    foreach (var argument in call.Args)
                    {
                        var target = ExprOf(argument);
                        if (target is null)
                        {
                            diagnostics.Error(line, column, "fuse arguments must be paths");
                            continue;
                        }
                        RequireExprPaths(target);
                    }
                    break;
                }

                case "prove":
                {
                    if (call.Args.Count == 0)
                    {
                        break;
                    }
                    if (call.Args.Count != 1)
                    {
                        diagnostics.Error(line, column, "prove takes no argument or one claim");
                        break;
                    }
                    var claim = ClaimOf(call.Args[0]);
                    if (claim is null)
                    {
                        diagnostics.Error(line, column, "prove expects a claim");
                        break;
                    }
                    CheckClaim(claim);
                    break;
                }

                case "give":
                case "grant":
                case "share":
                {
                    var target = ExprArg(call, 1, name);
                    if (target is not null)
                    {
                        RequireExprPaths(target);
                    }
                    break;
                }

                case "claim":
                    diagnostics.Error(line, column, "claim(...) is only a block head");
                    break;

                default:
                    if (!functions.TryGetValue(name, out var function))
                    {
                        diagnostics.Error(line, column, $"unknown call '{name}'");
                        break;
                    }
                    if (call.Args.Count != function.Params.Count)
                    {
                        diagnostics.Error(
                            line,
                            column,
                            $"{name} expects {function.Params.Count} argument(s), got {call.Args.Count}");
                    }
                    foreach (var argument in call.Args)
                    {
                        CheckArg(argument);
                    }
                    break;
            }
        }

        private Claim? ClaimArg(Call call, int count, string name)
        {
            if (call.Args.Count != count)
            {
                diagnostics.Error(line, column, $"{name} expects {count} argument(s), got {call.Args.Count}");
                return null;
            }

            var claim = ClaimOf(call.Args[0]);
            if (claim is null)
            {
                diagnostics.Error(line, column, $"{name} expects a claim");
            }
            return claim;
        }

        private Expr? ExprArg(Call call, int count, string name)
        {
            if (call.Args.Count != count)
            {
                diagnostics.Error(line, column, $"{name} expects {count} argument(s), got {call.Args.Count}");
                return null;
            }

            var expression = ExprOf(call.Args[0]);
            if (expression is null)
            {
                diagnostics.Error(line, column, $"{name} expects an expression");
            }
            return expression;
        }

        private void CheckLink(Claim claim)
        {
            var key = ClaimKey.Of(claim);
            if (!claims.Contains(key))
            {
                diagnostics.Error(line, column, $"link target is not a claim in this program: {key}");
            }
        }

        private void CheckClaim(Claim claim)
        {
            foreach (var part in claim.Parts)
            {
                var simple = part.Simple;
                RequirePath(simple.Subject);

                switch (simple.Predicate)
                {
                    case IsPredicate isPredicate:
                        CheckExpr(isPredicate.Value);
                        break;

                    case HasPredicate has:
                        if (has.Value is not null)
                        {
                            CheckExpr(has.Value);
                        }
                        break;

                    case CanPredicate can:
                        CheckExpr(can.Value);
                        break;

                    case ActionPredicate action:
                        RequireExprPaths(action.Value);
                        break;
                }
            }
        }

        private void CheckExpr(Expr expression)
        {
            if (expression is BinaryExpr binary)
            {
                CheckExpr(binary.Left);
                CheckExpr(binary.Right);
            }
        }

        private void RequireExprPaths(Expr expression)
        {
            switch (expression)
            {
                case ValueExpr { Value: PathValue path }:
                    RequirePath(path.Path);
                    break;

                case BinaryExpr binary:
                    RequireExprPaths(binary.Left);
                    RequireExprPaths(binary.Right);
                    break;
            }
        }

        private void RequirePath(Path path)
        {
            if (!IsBound(path.Root))
            {
                diagnostics.Error(line, column, $"unbound name '{path.Root}'");
            }
        }

        private void BindParams(IEnumerable<Arg> parameters)
        {
            foreach (var parameter in parameters)
            {
                if (ExprOf(parameter) is ValueExpr { Value: PathValue path })
                {
                    scopes[^1].Add(path.Path.Root);
                }
            }
        }

        private bool IsBound(string name)
        {
            for (var i = scopes.Count - 1; i >= 0; i--)
            {
                if (scopes[i].Contains(name))
                {
                    return true;
                }
            }
            return false;
        }

        private void CheckArg(Arg argument)
        {
            switch (argument)
            {
                case ExprArg expression:
                    CheckExpr(expression.Value);
                    break;

                case ClaimArg claim:
                    CheckClaim(claim.Value);
                    break;

                case NamedArg named:
                    CheckArg(named.Value);
                    break;
            }
        }

        private static Claim? ClaimOf(Arg argument) => argument switch
        {
            ClaimArg claim => claim.Value,
            NamedArg named => ClaimOf(named.Value),
            _ => null,
        };

        private static Expr? ExprOf(Arg argument) => argument switch
        {
            ExprArg expression => expression.Value,
            NamedArg named => ExprOf(named.Value),
            _ => null,
        };
    }
}
