namespace WorldExecuteMe.Compiler;

//! the abstract shape of a program. it keeps no ClemToken types: the parse copy
//! is a separate stage, and every later pass works on these records only.
public sealed record Module(List<Stmt> Body);

public abstract record Stmt(int Line, int Column);

//! a bare claim used as a statement, e.g. `i can give light` or `counter is 3`.
public sealed record ClaimStmt(int Line, int Column, Claim Claim) : Stmt(Line, Column);

//! `assert(...)`, `retract(...)`, `example()`, ...
public sealed record CallStmt(int Line, int Column, Call Call) : Stmt(Line, Column);

//! `permanent counter is 3`
public sealed record DeclareStmt(int Line, int Column, Path Name, Expr Value) : Stmt(Line, Column);

//! `expect error`
public sealed record ExpectStmt(int Line, int Column) : Stmt(Line, Column);

//! a statement that opens an indented block. the head decides how the body is
//! entered; the body is already nested by the time this record exists.
public sealed record BlockStmt(int Line, int Column, BlockHead Head, List<Stmt> Body) : Stmt(Line, Column);

public abstract record BlockHead;

//! `claim(you is light):`
public sealed record ClaimHead(Claim Claim) : BlockHead;

//! `when <claim>:`, `if <claim>:`, `until <claim>:`
public sealed record WhenHead(Claim Condition) : BlockHead;
public sealed record IfHead(Claim Condition) : BlockHead;
public sealed record UntilHead(Claim Condition) : BlockHead;

//! `with carries(...):`
public sealed record WithHead(List<Arg> Payload) : BlockHead;

//! any other `name(...):`, treated as a function body. `hypothesis(example):`
//! declares the function named by its first argument.
public sealed record FuncHead(string Name, List<Arg> Params) : BlockHead;

//! `name(...)`, with named arguments allowed.
public sealed record Call(Path Name, List<Arg> Args);

public abstract record Arg;
public sealed record ExprArg(Expr Value) : Arg;
public sealed record ClaimArg(Claim Value) : Arg;
public sealed record NamedArg(string Name, Arg Value) : Arg;

//! values support `+` and `-` only, and evaluate left to right.
public abstract record Expr;
public sealed record ValueExpr(Value Value) : Expr;
public sealed record BinaryExpr(Expr Left, string Op, Expr Right) : Expr;

public abstract record Value;
public sealed record NumberValue(long Number) : Value;
public sealed record PathValue(Path Path) : Value;

//! a dotted name. the AST stores the canonical text, so `i`, `i.glow`, and
//! `a.b.c` compare and print without a separate segment list.
public readonly record struct Path(string Text)
{
    public string Root
    {
        get
        {
            var dot = Text.IndexOf('.');
            return dot < 0 ? Text : Text[..dot];
        }
    }

    public override string ToString() => Text;
}

//! a claim splits at `and` / `or` for storage but keeps the compound order for
//! evaluation. the first part always carries `And` as a neutral operator.
public sealed record Claim(bool Negated, List<ClaimPart> Parts);

public sealed record ClaimPart(LogicOp Op, SimpleClaim Simple);

public sealed record SimpleClaim(Path Subject, Predicate Predicate);

public abstract record Predicate;

public sealed record IsPredicate(bool Negated, Expr Value) : Predicate;

//! `has(light)` has a name and no value; `has(shape = round)` has both.
public sealed record HasPredicate(string Name, Expr? Value) : Predicate;

//! `can give light`: a capability, not an action.
public sealed record CanPredicate(Verb Verb, Expr Value) : Predicate;

//! `i give you`: the action itself.
public sealed record ActionPredicate(Verb Verb, Expr Value) : Predicate;

public enum Verb
{
    Give,
    Grant,
    Share,
}

public enum LogicOp
{
    And,
    Or,
}
