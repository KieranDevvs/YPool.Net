using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>YP0007: splits declarations of several variables into one declaration each.</summary>
public static class DeclarationSplitter
{
    public static async Task<int> RunAsync(Solution solution)
    {
        var files = 0;
        var split = 0;

        foreach (var document in Commands.SourceDocuments(solution))
        {
            var root = (await document.GetSyntaxRootAsync())!;
            var owners = Declarations.WithSeveralVariables(root).Select(declaration => declaration.Parent!).ToList();

            if (owners.Count == 0)
            {
                continue;
            }

            var endOfLine = SourceFiles.EndOfLine(await document.GetTextAsync());
            var annotated = owners.Select(_ => new SyntaxAnnotation()).ToList();
            var map = owners.Zip(annotated).ToDictionary(pair => pair.First, pair => pair.Second);
            var fixedRoot = root.ReplaceNodes(owners, (original, rewritten) => rewritten.WithAdditionalAnnotations(map[original]));

            // Nested declarations (a lambda's locals inside a field's initializer) are split innermost first.
            foreach (var annotation in annotated.AsEnumerable().Reverse())
            {
                var current = fixedRoot.GetAnnotatedNodes(annotation).Single();
                var parts = Declarations.Split(current, endOfLine);

                // A top-level statement is wrapped in a global statement, one per part.
                fixedRoot = current.Parent is GlobalStatementSyntax global
                    ? fixedRoot.ReplaceNode(global, parts.Select(part => SyntaxFactory.GlobalStatement((StatementSyntax)part)))
                    : fixedRoot.ReplaceNode(current, parts);
            }

            await SourceFiles.WriteAsync(document, fixedRoot);
            files++;
            split += owners.Count;
        }

        Console.WriteLine($"  {split} declarations split in {files} files.");

        return 0;
    }
}
