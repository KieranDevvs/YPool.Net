using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace YPool.CodeStyle;

/// <summary>Writes fixed sources back to disk, keeping each file's encoding (with or without a BOM) and line endings.</summary>
public static class SourceFiles
{
    private static readonly UTF8Encoding WithBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly UTF8Encoding WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task WriteAsync(Document document, SyntaxNode root)
    {
        var text = root.ToFullString();
        await WriteAsync(document.FilePath!, text);
    }

    public static async Task WriteAsync(string path, string text)
    {
        var encoding = File.Exists(path) && HasBom(path) ? WithBom : WithoutBom;
        await File.WriteAllTextAsync(path, text, encoding);
    }

    /// <summary>The line ending the file uses (LF unless it has CRLF).</summary>
    public static string EndOfLine(SourceText text) =>
        text.Lines.Count > 1 && text.ToString(TextSpan.FromBounds(text.Lines[0].End, text.Lines[0].EndIncludingLineBreak)) == "\r\n"
            ? "\r\n"
            : "\n";

    private static bool HasBom(string path)
    {
        var bytes = File.ReadAllBytes(path).Take(3).ToArray();
        return bytes.Length == 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
    }
}
