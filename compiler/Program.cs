using System;
using System.IO;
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
            _ => Unknown(args[0]),
        };
    }

    private static int PrintVersion()
    {
        Console.WriteLine($"{Name} {Version} (syntax pending)");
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

        // Deliberate stop point: the surface syntax is not chosen yet.
        // Once it is, this becomes the parse -> AST -> check pipeline.
        Console.Error.WriteLine($"{path}: syntax not settled; no grammar loaded");
        return 1;
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"unknown command '{command}'");
        Console.Error.WriteLine($"try '{Name} --help'");
        return 2;
    }

    private static void PrintHelp()
    {
        Console.WriteLine($"{Name} — compiler bootstrap for world.execute(me);");
        Console.WriteLine();
        Console.WriteLine("usage:");
        Console.WriteLine($"  {Name} --version");
        Console.WriteLine($"  {Name} check <file>");
        Console.WriteLine($"  {Name} --help");
        Console.WriteLine();
        Console.WriteLine("The surface syntax is not settled yet.");
        Console.WriteLine("`check` currently only verifies that the input file exists.");
        Console.WriteLine("Lexing, parsing, and evaluation land after the syntax is chosen.");
    }
}
