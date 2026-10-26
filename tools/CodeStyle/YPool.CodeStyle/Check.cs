using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace YPool.CodeStyle;

/// <summary>The <c>check</c> command: reports what is left of YP0001-YP0006.</summary>
public static class Check
{
    public static async Task<int> RunAsync(Solution solution)
    {
        var diagnostics = await AnalyzeAsync(solution);

        foreach (var group in diagnostics.GroupBy(reported => reported.Id).OrderBy(grouping => grouping.Key))
        {
            Console.WriteLine($"{group.Key}: {group.Count()}");

            foreach (var diagnostic in group.Take(15))
            {
                Console.WriteLine($"  {Describe(diagnostic, solution)}");
            }
        }

        Console.WriteLine(diagnostics.Count == 0 ? "No code-style problems." : $"{diagnostics.Count} code-style problems.");

        return diagnostics.Count == 0 ? 0 : 1;
    }

    /// <summary>Every YP diagnostic in the solution's own (not generated) sources.</summary>
    public static async Task<List<Diagnostic>> AnalyzeAsync(Solution solution, CancellationToken cancellationToken = default)
    {
        var results = new List<Diagnostic>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var project in solution.Projects)
        {
            var compilation = await project.GetCompilationAsync(cancellationToken);

            if (compilation is null)
            {
                continue;
            }

            var additional = project.AdditionalDocuments
                .Select(document => (AdditionalText)new DocumentText(document.FilePath!, File.ReadAllText(document.FilePath!)))
                .Concat(ListFile(solution))
                .GroupBy(text => Path.GetFileName(text.Path))
                .Select(grouping => grouping.First())
                .ToImmutableArray();
            var options = new AnalyzerOptions(additional);
            var analyzed = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new StyleAnalyzer()), options);

            foreach (var diagnostic in await analyzed.GetAnalyzerDiagnosticsAsync(cancellationToken))
            {
                var path = diagnostic.Location.SourceTree?.FilePath;

                if (path is null || Commands.IsGenerated(path))
                {
                    continue;
                }

                // Linked or shared files appear in several projects: report them once.
                var key = $"{diagnostic.Id}|{path}|{diagnostic.Location.SourceSpan.Start}";

                if (seen.Add(key))
                {
                    results.Add(diagnostic);
                }
            }
        }

        return results.OrderBy(reported => reported.Location.SourceTree!.FilePath, StringComparer.Ordinal)
            .ThenBy(reported => reported.Location.SourceSpan.Start).ToList();
    }

    public static string Describe(Diagnostic diagnostic, Solution solution)
    {
        var span = diagnostic.Location.GetLineSpan();
        var root = Path.GetDirectoryName(solution.FilePath) ?? "";
        var path = Path.GetRelativePath(root, span.Path);

        return $"{path}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1}): {diagnostic.Id} {diagnostic.GetMessage()}";
    }

    /// <summary>The abbreviation list, also when a project doesn't list it as an additional file.</summary>
    private static IEnumerable<AdditionalText> ListFile(Solution solution)
    {
        var path = Path.Combine(Path.GetDirectoryName(solution.FilePath) ?? "", "tools", "CodeStyle", Names.FileName);

        if (File.Exists(path))
        {
            yield return new DocumentText(path, File.ReadAllText(path));
        }
    }

    private sealed class DocumentText(string path, string text) : AdditionalText
    {
        private readonly SourceText _text = SourceText.From(text);

        public override string Path { get; } = path;

        public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
    }
}
