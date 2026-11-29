using System;
using System.IO;
using System.Text.Json;
using ClemToken;

namespace WorldExecuteMe.Compiler;

internal static class Program
{
    private const string Name = "wec";
    private const string Version = "0.1.0";
    private const string RunUsage = "wec run [--input path=value] [--no-prompt] [--detailed | --detailed-full] [--trace] <file>";

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintHelp();
            return 0;
        }

        return args[0] switch
        {
            "-v" or "--version" => PrintVersion(),
            "check" => Check(args[1..]),
            "ast" => DumpAst(args[1..]),
            "run" => Run(args[1..]),
            _ => Unknown(args[0]),
        };
    }

    private static int PrintVersion()
    {
        Console.WriteLine($"{Name} {Version}");
        var parserVersion = typeof(Navigator).Assembly.GetName().Version;
        Console.WriteLine($"parser: ClemToken {parserVersion?.ToString(3) ?? "unknown"}");
        return 0;
    }

    private static int Check(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine($"usage: {Name} check <file>");
            return 2;
        }

        var path = args[0];
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"{path}: file not found");
            return 1;
        }

        var diagnostics = new Diagnostics();
        var lines = SyntaxFile.Read(path, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }

        var module = AstBuilder.Build(lines, diagnostics);
        if (!diagnostics.HasErrors)
        {
            var checkedModule = Checker.Check(module, diagnostics);
            foreach (var theorem in checkedModule.ProvenTheorems)
                Console.WriteLine($"theorem {theorem}: proved");
        }
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }

        Console.WriteLine($"{path}: ok ({module.Body.Count} top-level statements)");
        return 0;
    }

    private static int DumpAst(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine($"usage: {Name} ast <file>");
            return 2;
        }

        var path = args[0];
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"{path}: file not found");
            return 1;
        }

        var diagnostics = new Diagnostics();
        var lines = SyntaxFile.Read(path, diagnostics);
        var module = AstBuilder.Build(lines, diagnostics);
        diagnostics.Report(Console.Error, path);
        if (diagnostics.HasErrors)
        {
            return 1;
        }

        AstDump.Write(module, Console.Out);
        return 0;
    }

    private static int Run(string[] args)
    {
        var detailed = false;
        var detailedFull = false;
        var trace = false;
        var noPrompt = false;
        List<string> inputArgs = [];
        string? path = null;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--input" when index + 1 < args.Length:
                    inputArgs.Add(args[++index]);
                    break;
                case "--no-prompt":
                    noPrompt = true;
                    break;
                case "--detailed":
                    detailed = true;
                    break;
                case "--detailed-full":
                    detailedFull = true;
                    break;
                case "--trace":
                    trace = true;
                    break;
                case var argument when path is null && !argument.StartsWith('-'):
                    path = argument;
                    break;
                default:
                    Console.Error.WriteLine($"usage: {RunUsage}");
                    return 2;
            }
        }

        if (path is null)
        {
            Console.Error.WriteLine($"usage: {RunUsage}");
            return 2;
        }

        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"{path}: file not found");
            return 1;
        }

        var diagnostics = new Diagnostics();
        var lines = SyntaxFile.Read(path, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }

        var module = AstBuilder.Build(lines, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }
        var checkedModule = Checker.Check(module, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }
        if (!ReadInputs(inputArgs, checkedModule, out var inputs))
        {
            return 2;
        }
        if (!noPrompt && !Console.IsInputRedirected)
        {
            PromptForMissingInputs(checkedModule, inputs);
        }

        var evaluator = new Evaluator(checkedModule, trace);
        var result = evaluator.Evaluate(inputs);
        if (result.Failure is { } failure)
        {
            var label = failure.Verdict == Verdict.Unproven ? "unproven: " : "";
            Console.Error.WriteLine($"{path}:{failure.At.Line}:{failure.At.Column}: {label}{failure.Message}");
        }
        if (result.Recovery?.Failure is { } recoveryFailure)
        {
            Console.Error.WriteLine($"{path}:{recoveryFailure.At.Line}:{recoveryFailure.At.Column}: recovery: {recoveryFailure.Message}");
        }

        if (trace)
        {
            foreach (var entry in evaluator.TraceEntries)
            {
                Console.Error.WriteLine(entry);
            }
        }

        if (detailed || detailedFull)
        {
            PrintDetailed(result, checkedModule, detailedFull ? evaluator.Rehearsals : null);
        }
        else
        {
            Console.WriteLine($"world is {VerdictText(result)}");
            if (result.Recovery is { } recovery)
            {
                Console.WriteLine($"recovery is {VerdictText(recovery)}");
            }
        }

        return result.Verdict == Verdict.True ? 0 : 1;
    }

    private static bool ReadInputs(List<string> arguments, CheckedModule module, out Dictionary<string, string> inputs)
    {
        inputs = new(StringComparer.Ordinal);
        foreach (var argument in arguments)
        {
            var equals = argument.IndexOf('=');
            if (equals <= 0 || equals == argument.Length - 1)
            {
                Console.Error.WriteLine($"use --input path=value, got '{argument}'");
                return false;
            }
            var path = argument[..equals];
            if (!module.Cells.TryGetValue(path, out var cell) || !cell.IsInput)
            {
                Console.Error.WriteLine($"'{path}' is not a declared input");
                return false;
            }
            var value = ValidateInput(cell, argument[(equals + 1)..]);
            if (value is null)
            {
                return false;
            }
            if (!inputs.TryAdd(path, value))
            {
                Console.Error.WriteLine($"input '{path}' supplied more than once");
                return false;
            }
        }
        return true;
    }

    private static void PromptForMissingInputs(CheckedModule module, Dictionary<string, string> inputs)
    {
        foreach (var cell in module.Cells.Values)
        {
            if (!cell.IsInput || inputs.ContainsKey(cell.Path))
            {
                continue;
            }
            while (true)
            {
                Console.Error.Write($"{cell.Path} ({cell.DomainLabel}; Enter to skip): ");
                var line = Console.ReadLine();
                if (line is null)
                {
                    Console.Error.WriteLine();
                    return;
                }
                var answer = line.Trim();
                if (answer.Length == 0)
                {
                    break;
                }
                var value = ValidateInput(cell, answer);
                if (value is not null)
                {
                    inputs.Add(cell.Path, value);
                    break;
                }
            }
        }
    }

    private static string? ValidateInput(CellStmt cell, string answer)
    {
        var value = Names.NumberKind(answer) != NumericKind.None ? Names.Number(answer) : answer;
        if (cell.Accepts(value))
        {
            return value;
        }
        Console.Error.WriteLine($"'{value}' is outside the domain of '{cell.Path}' ({cell.DomainLabel})");
        return null;
    }

    private static string VerdictText(Execution scope) => scope.Verdict.ToString().ToLowerInvariant();

    private static void PrintDetailed(Execution root, CheckedModule module, IReadOnlyList<Execution>? rehearsals)
    {
        var output = Describe(root);
        if (rehearsals is not null)
        {
            output["rehearsals"] = rehearsals.Select(Describe);
        }
        var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        Console.WriteLine(JsonSerializer.Serialize(output, options));

        Dictionary<string, object?> Describe(Execution timeline)
        {
            var description = new Dictionary<string, object?>
            {
                ["id"] = timeline.Id, ["parent"] = timeline.Parent, ["premise"] = timeline.Premise?.ToString(),
                ["verdict"] = VerdictText(timeline), ["failure"] = timeline.Failure?.Message,
                ["state"] = State(timeline.World), ["truths"] = Truths(timeline.World), ["events"] = timeline.Events,
                ["relationships"] = timeline.World.Relationships.Keys.Order(StringComparer.Ordinal),
            };
            if (timeline.Failure?.Reason is { } reason)
            {
                description["exception"] = new WorldEvent(reason.Name, reason.Arguments);
            }
            if (timeline.Recovery is { } recovery)
            {
                description["recovery"] = Describe(recovery);
            }
            return description;
        }

        Dictionary<string, object?> State(World world) => module.Cells.Keys.Order(StringComparer.Ordinal)
            .ToDictionary(path => path, path => world.Data.GetValueOrDefault(path)?.ForJson()
                ?? world.Values.GetValueOrDefault(path), StringComparer.Ordinal);

        IEnumerable<string> Truths(World world) => world.Evidence.Keys.Where(fact => !module.Cells.ContainsKey(fact.Subject))
            .Select(fact => fact.ToString()).Order(StringComparer.Ordinal);
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"unknown command '{command}'");
        Console.Error.WriteLine($"try '{Name} --help'");
        return 2;
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"{Name} — compiler for world.execute(me);");
        Console.WriteLine();
        Console.WriteLine("usage:");
        Console.WriteLine($"  {Name} check <file>");
        Console.WriteLine($"  {Name} ast <file>");
        Console.WriteLine($"  {RunUsage}");
        Console.WriteLine($"  {Name} --version");
        Console.WriteLine($"  {Name} --help");
        Console.WriteLine();
        Console.WriteLine("`check` parses the file and reports static errors.");
        Console.WriteLine("`ast` prints the parsed module for debugging.");
        Console.WriteLine("`run` executes the program.");
        Console.WriteLine("  --input         supply one input as path=value (repeatable)");
        Console.WriteLine("  --no-prompt     leave missing inputs unknown even in a terminal");
        Console.WriteLine("  --detailed      verdict, current state, facts, and live events as JSON");
        Console.WriteLine("  --detailed-full also includes rehearsal outcomes and local events");
        Console.WriteLine("  --trace         execution trace to stderr");
    }
}
