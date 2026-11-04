using System.Text;

namespace WorldExecuteMe.Compiler;

//! a canonical spelling for a claim. two claims with the same key are the same
//! statement for linking, retraction, and storage; spelling does not matter.
public static class ClaimKey
{
    public static string Of(Claim claim)
    {
        var text = new StringBuilder();
        //! `not x is y` and `x is not y` are the same claim; fold the outer
        //! negation into a single `is` clause so keys agree however it was spelled.
        var fold = claim.Negated && claim.Parts.Count == 1;
        if (claim.Negated && !fold)
        {
            text.Append("not ");
        }

        for (var i = 0; i < claim.Parts.Count; i++)
        {
            if (i > 0)
            {
                text.Append(claim.Parts[i].Op == LogicOp.Or ? " or " : " and ");
            }

            WriteSimple(text, claim.Parts[i].Simple, fold);
        }

        return text.ToString();
    }

    //! logical negation, in the form the storage layer compares against.
    //! compound claims toggle the outer flag; De Morgan is not applied because
    //! the surface has no parentheses to make it useful.
    public static Claim Negate(Claim claim)
    {
        if (claim.Parts.Count == 1 && claim.Parts[0].Simple.Predicate is IsPredicate isPredicate)
        {
            var part = claim.Parts[0];
            var simple = part.Simple with
            {
                Predicate = isPredicate with { Negated = claim.Negated == isPredicate.Negated },
            };
            return new Claim(false, [part with { Simple = simple }]);
        }

        return claim with { Negated = !claim.Negated };
    }

    private static void WriteSimple(StringBuilder text, SimpleClaim claim, bool negate)
    {
        if (negate && claim.Predicate is not IsPredicate)
        {
            text.Append("not ");
        }

        text.Append(claim.Subject.Text);
        text.Append(' ');

        switch (claim.Predicate)
        {
            case IsPredicate isPredicate:
                text.Append("is ");
                if (isPredicate.Negated != negate)
                {
                    text.Append("not ");
                }
                WriteExpr(text, isPredicate.Value);
                break;

            case HasPredicate has:
                text.Append("has(").Append(has.Name);
                if (has.Value is not null)
                {
                    text.Append(" = ");
                    WriteExpr(text, has.Value);
                }
                text.Append(')');
                break;

            case CanPredicate can:
                text.Append("can ").Append(VerbText(can.Verb)).Append(' ');
                WriteExpr(text, can.Value);
                break;

            case ActionPredicate action:
                text.Append(VerbText(action.Verb)).Append(' ');
                WriteExpr(text, action.Value);
                break;

            default:
                text.Append('?');
                break;
        }
    }

    public static string VerbText(Verb verb) => verb switch
    {
        Verb.Give => "give",
        Verb.Grant => "grant",
        Verb.Share => "share",
        _ => "?",
    };

    public static void WriteExpr(StringBuilder text, Expr expression)
    {
        switch (expression)
        {
            case ValueExpr value:
                WriteValue(text, value.Value);
                break;

            case BinaryExpr binary:
                text.Append('(');
                WriteExpr(text, binary.Left);
                text.Append(' ').Append(binary.Op).Append(' ');
                WriteExpr(text, binary.Right);
                text.Append(')');
                break;

            default:
                text.Append('?');
                break;
        }
    }

    private static void WriteValue(StringBuilder text, Value value)
    {
        switch (value)
        {
            case NumberValue number:
                text.Append(number.Number);
                break;

            case PathValue path:
                text.Append(path.Path.Text);
                break;

            default:
                text.Append('?');
                break;
        }
    }

    //! canonical negation. a simple `is` claim carries its negation after the
    //! verb, so toggling that one word is the exact complement. a compound claim
    //! negates as a whole; toggling one disjunct would name a different claim.
    //! every other predicate also negates by an outer `not`.
    public static string NegateKey(string key)
    {
        if (key.StartsWith("not "))
        {
            return key[4..];
        }

        if (!key.Contains(" and ", StringComparison.Ordinal)
            && !key.Contains(" or ", StringComparison.Ordinal))
        {
            var isIndex = key.IndexOf(" is ", StringComparison.Ordinal);
            if (isIndex >= 0)
            {
                var after = isIndex + 4;
                if (key.Length >= after + 4 && key.AsSpan(after, 4).SequenceEqual("not "))
                {
                    return key.Remove(after, 4);
                }
                return key.Insert(after, "not ");
            }
        }

        return "not " + key;
    }
}
