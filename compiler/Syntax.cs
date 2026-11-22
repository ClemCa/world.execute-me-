using System.Security.Cryptography;
using System.Text;
using ClemToken;

namespace WorldExecuteMe.Compiler;

//! a copy of one ClemToken node. the parser's Tree is public but belongs to the
//! parser's lifetime; copying keeps every later pass free of ClemToken types.
public sealed record SyntaxNode(string Name, string Value, List<SyntaxNode> Children, int Start)
{
    public SyntaxNode? Child(string name)
    {
        foreach (var child in Children)
        {
            if (child.Name == name)
            {
                return child;
            }
        }
        return null;
    }

    //! depth-first search. ClemToken wraps references in a group named after the
    //! rule (e.g. `@args` around `args`), so some shapes are one level deeper
    //! than the grammar line suggests.
    public SyntaxNode? Find(string name)
    {
        if (Name == name)
        {
            return this;
        }
        foreach (var child in Children)
        {
            if (child.Find(name) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    public IEnumerable<SyntaxNode> FindAll(string name)
    {
        if (Name == name)
        {
            yield return this;
            // Grammar rules can wrap a token with the same name (e.g. word).
            yield break;
        }
        foreach (var child in Children)
        {
            foreach (var found in child.FindAll(name))
            {
                yield return found;
            }
        }
    }
}

//! one physical source line, already parsed. `Column` is the column of the first
//! non-whitespace character (1 when the line is not indented). `Statements` is
//! empty for a blank or comment-only line.
public sealed record SyntaxLine(int Number, int Column, string Indent, List<SyntaxNode> Statements);

//! stage one: turn source text into flat, per-line syntax nodes. parse errors
//! are collected here; later stages never see a line that failed to parse.
public static class SyntaxFile
{
    public static List<SyntaxLine> Read(string path, Diagnostics diagnostics)
    {
        var source = File.ReadAllText(path);
        if (!LoadGrammar(diagnostics))
        {
            return [];
        }

        var lines = Split(source);
        if (lines.Count == 0)
        {
            return [];
        }

        // The grammar requires a line break after every line. Parse a repaired
        // copy so the rest of the file can still be checked, but report the gap.
        var last = lines[^1];
        if (!last.HasBreak)
        {
            diagnostics.Error(last.Number, last.Body.Length + 1, "file must end with a line break");
        }

        List<SyntaxLine> result = [];
        foreach (var line in lines)
        {
            var text = line.Body + (line.HasBreak ? line.Terminator : "\n");
            var indent = 0;
            while (indent < line.Body.Length && (line.Body[indent] == ' ' || line.Body[indent] == '\t'))
            {
                indent++;
            }
            var nodes = ParseLine(text, line.Number, indent, diagnostics);
            if (nodes is null)
            {
                continue;
            }
            foreach (var node in nodes)
            {
                result.Add(node);
            }
        }
        return result;
    }

    //! Parse exactly one line. `@program` is anchored, so a broken line would
    //! otherwise swallow every line after it into one Error span.
    private static List<SyntaxLine>? ParseLine(string text, int number, int indent, Diagnostics diagnostics)
    {
        Navigator navigator = text.Parse();
        if (navigator.Children == 0)
        {
            diagnostics.Error(number, indent + 1, "line did not parse");
            return null;
        }

        var root = Copy(navigator.CurrentTree());
        var error = root.Find("Error");
        if (error is not null)
        {
            var preview = error.Value.Replace("\r", "\\r").Replace("\n", "\\n");
            if (preview.Length > 40)
            {
                preview = preview[..40] + "...";
            }
            diagnostics.Error(number, error.Start + 1, $"unexpected input '{preview}'");
            return null;
        }

        var line = root.Find("program")?.Find("line");
        if (line is null || line.Children.Count == 0)
        {
            diagnostics.Error(number, 1, "line did not produce a statement shape");
            return null;
        }

        var shape = line.Children[0];
        var body = shape.Find("line_body");
        if (body is null)
        {
            return [];
        }

        var statements = body.FindAll("statement").ToList();
        if (statements.Count == 0)
        {
            return [];
        }

        var indentText = shape.Child("indent")?.Value ?? new string(' ', indent);
        return [new SyntaxLine(number, indent + 1, indentText, statements)];
    }

    //! Compile `grammar.ct` beside the executable once, then reuse the preloaded
    //! rules for every line. The compiled form is a cache; the text stays the
    //! source of truth.
    private static bool LoadGrammar(Diagnostics diagnostics)
    {
        var source = System.IO.Path.Combine(AppContext.BaseDirectory, "grammar.ct");

        if (!File.Exists(source))
        {
            diagnostics.Error(1, 1, $"grammar not found: {source}");
            return false;
        }

        try
        {
            var grammar = File.ReadAllText(source);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(grammar)));
            var compiled = System.IO.Path.Combine(AppContext.BaseDirectory, $"grammar-{hash}.cta");
            if (!File.Exists(compiled))
            {
                // Compile to a private file and move it into place. Two `wec`
                // processes may start together; never replace the winner's file.
                var temporary = compiled + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    grammar.ToGrammar(temporary);
                    File.Move(temporary, compiled);
                }
                catch (IOException) when (File.Exists(compiled))
                {
                    // Another process published the same compiled grammar.
                }
                catch (UnauthorizedAccessException) when (File.Exists(compiled))
                {
                    // On Windows the winning process may already hold it open.
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            compiled.PreloadAsGrammar();
            return true;
        }
        catch (Exception exception)
        {
            diagnostics.Error(1, 1, $"grammar could not be loaded: {exception.Message}");
            return false;
        }
    }

    private static SyntaxNode Copy(Tree tree)
    {
        List<SyntaxNode> children = [];
        foreach (var child in tree.Children)
        {
            children.Add(Copy(child));
        }
        return new SyntaxNode(tree.Token.Name, tree.Token.Value, children, tree.Token.Start);
    }

    private readonly record struct SourceLine(int Number, string Body, string Terminator, bool HasBreak);

    private static List<SourceLine> Split(string text)
    {
        List<SourceLine> lines = [];
        var start = 0;
        var number = 1;

        while (start < text.Length)
        {
            var newline = text.IndexOf('\n', start);
            if (newline < 0)
            {
                lines.Add(new SourceLine(number, text[start..], "", false));
                break;
            }

            var bodyEnd = newline;
            var terminator = "\n";
            if (bodyEnd > start && text[bodyEnd - 1] == '\r')
            {
                bodyEnd--;
                terminator = "\r\n";
            }

            lines.Add(new SourceLine(number, text[start..bodyEnd], terminator, true));
            start = newline + 1;
            number++;
        }

        return lines;
    }
}
