namespace WorldExecuteMe.Compiler;

//! one problem at a known place in the source. Lines and columns are 1-based;
//! columns count characters within the physical line.
public readonly record struct Diagnostic(int Line, int Column, string Message)
{
    public override string ToString() => $"{Line}:{Column}: {Message}";
}

//! every pass appends here instead of throwing. one run therefore reports every
//! problem it can see, and the caller decides whether to stop after this stage.
public sealed class Diagnostics
{
    private readonly List<Diagnostic> items = [];

    public IReadOnlyList<Diagnostic> Items => items;
    public bool HasErrors => items.Count > 0;

    public void Error(int line, int column, string message)
    {
        items.Add(new Diagnostic(line, column, message));
    }

    public void Report(TextWriter writer, string path)
    {
        foreach (var item in items.OrderBy(d => d.Line).ThenBy(d => d.Column))
        {
            writer.WriteLine($"{path}:{item.Line}:{item.Column}: {item.Message}");
        }
    }
}
