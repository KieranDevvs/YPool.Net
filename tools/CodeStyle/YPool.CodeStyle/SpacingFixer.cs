using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace YPool.CodeStyle;

/// <summary>YP0004 and YP0005: adds the missing blank lines around blocks, members and jump statements.</summary>
public static class SpacingFixer
{
    public static async Task<int> RunAsync(Solution solution)
    {
        var files = 0;
        var lines = 0;

        foreach (var document in Commands.SourceDocuments(solution))
        {
            var root = (await document.GetSyntaxRootAsync())!;
            var gaps = Spacing.MissingBlankLines(root).Select(gap => gap.Node).Distinct().ToList();

            if (gaps.Count == 0)
            {
                continue;
            }

            var endOfLine = SourceFiles.EndOfLine(await document.GetTextAsync());
            var fixedRoot = root.ReplaceNodes(gaps, (_, rewritten) => Spacing.WithBlankLineBefore(rewritten, endOfLine));
            await SourceFiles.WriteAsync(document, fixedRoot);
            files++;
            lines += gaps.Count;
        }

        Console.WriteLine($"  {lines} blank lines added in {files} files.");

        return 0;
    }
}
