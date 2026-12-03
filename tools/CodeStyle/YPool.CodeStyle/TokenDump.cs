using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace YPool.CodeStyle;

/// <summary>
/// The <c>tokens</c> command: writes every source file's tokens without their trivia (comments, white space), one
/// file per line. Two dumps are equal when only comments and spacing changed, so a comment-only edit can be
/// checked to leave the code exactly as it was.
/// </summary>
public static class TokenDump
{
    public static async Task<int> RunAsync(Solution solution, string outputPath)
    {
        var root = Path.GetDirectoryName(solution.FilePath)!;
        var text = new StringBuilder();

        foreach (var document in Commands.SourceDocuments(solution).OrderBy(document => document.FilePath, System.StringComparer.Ordinal))
        {
            var syntax = (await document.GetSyntaxRootAsync())!;
            text.Append(Path.GetRelativePath(root, document.FilePath!)).Append('\t');
            text.AppendJoin(' ', syntax.DescendantTokens().Select(token => token.Text));
            text.Append('\n');
        }

        await File.WriteAllTextAsync(outputPath, text.ToString());

        return 0;
    }
}
