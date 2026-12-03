using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Build.Locator;

namespace YPool.CodeStyle;

/// <summary>
/// The code-style tool. Run from the repository root:
/// <c>dotnet run --project tools/CodeStyle/YPool.CodeStyle -- &lt;command&gt;</c> (see tools/CodeStyle/README.md).
/// </summary>
public static class Program
{
    private const string Usage = """
        Usage: dotnet run --project tools/CodeStyle/YPool.CodeStyle -- <command> [options]

        Commands:
          check                 Report every code-style problem left (YP rules and the .editorconfig IDE rules).
          fix                   Fix everything that can be fixed automatically: dotnet format (braces, var,
                                file-scoped namespaces, usings, formatting), then interpolation (YP0001),
                                one type per file (YP0002, YP0003), one variable per declaration
                                (YP0007) and blank lines (YP0004, YP0005).
          names [file]          List the names that aren't full words (YP0006) with a suggested name, as a
                                tab-separated list to review and save as tools/CodeStyle/renames.tsv.
          rename [file]         Apply the renames in tools/CodeStyle/renames.tsv (or [file]).
          properties [file]     Turn accessor methods (GetX/SetX, IsX, HasX) into properties where that can't
                                change what any code means; lists what was converted and what was refused.
          tokens [file]         Write every file's tokens without comments or spacing (compare two dumps to
                                check that an edit changed only comments).
          usings                Remove the using directives a file doesn't need, and sort the rest.
                                --from-implicit: first write the SDK's implicit usings into every file
                                (to switch ImplicitUsings off; build first).

        Options:
          --solution <path>     The solution (default: YPool.slnx in the current directory).
        """;

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            Console.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        MSBuildLocator.RegisterDefaults();
        var solutionIndex = Array.IndexOf(args, "--solution");
        var solutionPath = Path.GetFullPath(solutionIndex >= 0 && solutionIndex + 1 < args.Length ? args[solutionIndex + 1] : "YPool.slnx");
        var rest = args.Skip(1).Where((_, index) => solutionIndex < 0 || (index + 1 != solutionIndex && index + 1 != solutionIndex + 1)).ToArray();

        return await Commands.RunAsync(args[0], solutionPath, rest);
    }
}
