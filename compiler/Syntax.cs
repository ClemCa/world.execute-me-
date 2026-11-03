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
            return null;
        }

        var root = Copy(navigator.CurrentTree());
        var error = Find(root, "Error");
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

        var program = Find(root, "program");
        var line = program is null ? null : Find(program, "line");
        if (line is null || line.Children.Count == 0)
        {
            diagnostics.Error(number, 1, "line did not produce a statement shape");
            return null;
        }

        var shape = line.Children[0];
        var body = Find(shape, "line_body");
        if (body is null)
        {
            return [];
        }

        var statements = body.Children.Where(c => c.Name == "statement").ToList();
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
        var compiled = System.IO.Path.ChangeExtension(source, ".cta");

        if (!File.Exists(source))
        {
            diagnostics.Error(1, 1, $"grammar not found: {source}");
            return false;
        }

        try
        {
            if (!File.Exists(compiled) || File.GetLastWriteTimeUtc(source) > File.GetLastWriteTimeUtc(compiled))
            {
                // Compile to a private file and move it into place. Two `wec`
                // processes may start together; neither may read a half-written
                // cache, so the visible path only ever holds a complete file.
                var temporary = compiled + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.ReadAllText(source).ToGrammar(temporary);
                try
                {
                    File.Move(temporary, compiled, true);
                }
                catch (IOException)
                {
                    // Another process won the race and holds the cache open.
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

    private static SyntaxNode? Find(SyntaxNode node, string name)
    {
        if (node.Name == name)
        {
            return node;
        }
        foreach (var child in node.Children)
        {
            if (Find(child, name) is { } found)
            {
                return found;
            }
        }
        return null;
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
