using System;
using System.IO;
using System.Text.Json;
using ClemToken;

namespace WorldExecuteMe.Compiler;

internal static class Program
{
    private const string Name = "wec";
    private const string Version = "0.1.0";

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
        Checker.Check(module, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }

        Console.WriteLine($"{path}: ok ({module.Body.Count} top-level statements)");
        return 0;
    }

    //! temporary window into the pipeline. `check` is the product; `ast` exists
    //! so shape mistakes are visible without a debugger.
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
        string? path = null;

        foreach (var arg in args)
        {
            switch (arg)
            {
                case "--detailed":
                    detailed = true;
                    break;
                case "--detailed-full":
                    detailedFull = true;
                    break;
                case "--trace":
                    trace = true;
                    break;
                default:
                    if (path is null)
                    {
                        path = arg;
                    }
                    else
                    {
                        Console.Error.WriteLine($"usage: {Name} run [--detailed] [--detailed-full] [--trace] <file>");
                        return 2;
                    }
                    break;
            }
        }

        if (path is null)
        {
            Console.Error.WriteLine($"usage: {Name} run [--detailed] [--detailed-full] [--trace] <file>");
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
        Checker.Check(module, diagnostics);
        if (diagnostics.HasErrors)
        {
            diagnostics.Report(Console.Error, path);
            return 1;
        }

        var world = new World();
        var evaluator = new Evaluator(world, diagnostics, trace);
        var verdict = evaluator.Evaluate(module);

        if (verdict == Verdict.Error)
        {
            diagnostics.Report(Console.Error, path);
        }

        if (trace)
        {
            foreach (var entry in evaluator.GetTrace())
            {
                Console.Error.WriteLine(entry);
            }
        }

        if (detailedFull)
        {
            PrintDetailedFull(world);
        }
        else if (detailed)
        {
            PrintDetailed(world);
        }
        else
        {
            Console.WriteLine(verdict switch
            {
                Verdict.True => "world is true",
                Verdict.False => "world is false",
                Verdict.Error => "world is error",
                _ => "world is unknown",
            });
        }

        return verdict == Verdict.True ? 0 : 1;
    }

    private static void PrintDetailed(World world)
    {
        var truths = world.Root.Own
            .Where(t => !t.Key.StartsWith("permanent "))
            .Select(t => t.Key)
            .OrderBy(k => k)
            .ToArray();

        var output = new
        {
            verdict = world.Root.Status == LayerStatus.Disproven ? "false" :
                      world.Root.Status == LayerStatus.Errored ? "error" : "true",
            truths,
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        Console.WriteLine(JsonSerializer.Serialize(output, options));
    }

    private static void PrintDetailedFull(World world)
    {
        var layers = world.AllLayers.Select(l => new
        {
            label = l.Label,
            kind = l.Kind.ToString(),
            status = l.Status.ToString(),
            parent = l.Parent?.Label ?? "null",
            premises = l.Premises.ToArray(),
            expectsError = l.ExpectsError,
            sawError = l.SawError,
            isolated = l.Isolated.ToArray(),
            removed = l.Removed.ToArray(),
            fusions = l.Fusions.Select(f => new { a = f.Item1, b = f.Item2 }).ToArray(),
            ownTruths = l.Own.Select(t => new
            {
                key = t.Key,
                origin = t.Origin.Label,
            }).ToArray(),
        }).ToArray();

        var output = new
        {
            verdict = world.Root.Status == LayerStatus.Disproven ? "false" :
                      world.Root.Status == LayerStatus.Errored ? "error" : "true",
            layers,
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        Console.WriteLine(JsonSerializer.Serialize(output, options));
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
        Console.WriteLine($"  {Name} run [--detailed] [--detailed-full] [--trace] <file>");
        Console.WriteLine($"  {Name} --version");
        Console.WriteLine($"  {Name} --help");
        Console.WriteLine();
        Console.WriteLine("`check` parses the file and reports syntax errors.");
        Console.WriteLine("`ast` prints the parsed module for debugging.");
        Console.WriteLine("`run` executes the program.");
        Console.WriteLine("  --detailed      verdict + top-level truths as JSON");
        Console.WriteLine("  --detailed-full verdict + all layers/branches as JSON");
        Console.WriteLine("  --trace         execution trace to stderr");
    }
}
