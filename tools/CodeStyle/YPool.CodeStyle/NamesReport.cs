using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>
/// The <c>names</c> command: lists every name that isn't made of full words (YP0006) as a tab-separated file, one
/// line per declaration, in the format <see cref="Renames"/> reads. The last column is a suggested name (from the
/// abbreviation list, or from the declaration's type) to review before renaming.
/// </summary>
public static class NamesReport
{
    public const string Header = "path\tline\tname\toccurrence\tnew name\tkind\ttype\tin\tcode";

    public static async Task<int> RunAsync(Solution solution, string outputPath)
    {
        var root = Path.GetDirectoryName(solution.FilePath)!;
        var diagnostics = (await Check.AnalyzeAsync(solution)).Where(diagnostic => diagnostic.Id == Rules.FullWords.Id).ToList();
        var lines = new List<string> { Header };
        var listPath = Path.Combine(root, "tools", "CodeStyle", Names.FileName);
        var names = new Names(File.Exists(listPath) ? await File.ReadAllTextAsync(listPath) : null);

        foreach (var diagnostic in diagnostics)
        {
            var tree = diagnostic.Location.SourceTree!;
            var document = solution.GetDocument(tree)!;
            var model = (await document.GetSemanticModelAsync())!;
            var token = (await tree.GetRootAsync()).FindToken(diagnostic.Location.SourceSpan.Start);

            var symbol = DeclaredSymbol(token, model);
            var line = tree.GetLineSpan(token.Span).StartLinePosition.Line;
            var occurrence = OccurrenceOnLine(token);

            names.Problem(token.ValueText, Names.Kind.Local, out var fromList);
            var suggestion = fromList ?? FromType(symbol);
            var type = symbol switch
            {
                ILocalSymbol local => local.Type.ToDisplayString(),
                IParameterSymbol parameter => parameter.Type.ToDisplayString(),
                IFieldSymbol field => field.Type.ToDisplayString(),
                IPropertySymbol property => property.Type.ToDisplayString(),
                IMethodSymbol method => method.ReturnType.ToDisplayString(),
                IEventSymbol declared => declared.Type.ToDisplayString(),
                _ => "",
            };
            var container = symbol?.ContainingSymbol?.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat) ?? "";
            var code = tree.GetText().Lines[line].ToString().Trim().Replace('\t', ' ');
            lines.Add(string.Join("\t", Path.GetRelativePath(root, tree.FilePath).Replace('\\', '/'), line + 1, token.ValueText,
                occurrence, suggestion ?? "", symbol?.Kind.ToString() ?? "", type, container, code));
        }

        await File.WriteAllLinesAsync(outputPath, lines, new UTF8Encoding(false));
        Console.WriteLine($"{diagnostics.Count} names listed in {outputPath}.");

        return 0;
    }

    public static ISymbol? DeclaredSymbol(SyntaxToken token, SemanticModel model)
    {
        for (var node = token.Parent; node is not null; node = node.Parent)
        {
            var symbol = model.GetDeclaredSymbol(node);

            if (symbol is not null && symbol.Name == token.ValueText)
            {
                return symbol;
            }

            if (node is StatementSyntax or MemberDeclarationSyntax)
            {
                break;
            }
        }

        return null;
    }

    /// <summary>Which of the identifiers on its line spelled like <paramref name="token"/> it is (0 = the first).</summary>
    public static int OccurrenceOnLine(SyntaxToken token)
    {
        var tree = token.SyntaxTree!;
        var line = tree.GetText().Lines[tree.GetLineSpan(token.Span).StartLinePosition.Line];

        return tree.GetRoot().DescendantTokens(line.Span)
            .Where(candidate => candidate.IsKind(SyntaxKind.IdentifierToken) && candidate.ValueText == token.ValueText && line.Span.Contains(candidate.Span))
            .TakeWhile(candidate => candidate.SpanStart < token.SpanStart)
            .Count();
    }

    /// <summary>A name from the declaration's type: <c>PoolBall b</c> → <c>ball</c>, <c>JGraphics g</c> → <c>graphics</c>.</summary>
    private static string? FromType(ISymbol? symbol)
    {
        var type = symbol switch
        {
            ILocalSymbol local => local.Type,
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            _ => null,
        };

        if (type is null || type.SpecialType != SpecialType.None || type is IArrayTypeSymbol or ITypeParameterSymbol
            || type.TypeKind == TypeKind.Delegate || type.IsAnonymousType || type.IsTupleType || type.Name.Length == 0)
        {
            return null;
        }

        var name = type.Name;

        if (type.TypeKind == TypeKind.Interface && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1]))
        {
            name = name.Substring(1);
        }

        // The last word of the type's name: PoolBall → ball, YahooGraphics → graphics.
        var start = name.Length - 1;

        while (start > 0 && !char.IsUpper(name[start]))
        {
            start--;
        }

        var word = name.Substring(start);

        if (word.Length < 3)
        {
            word = name;
        }

        var result = $"{char.ToLowerInvariant(word[0])}{word.Substring(1)}";
        var keyword = SyntaxFacts.GetKeywordKind(result);
        var prefixed = keyword != SyntaxKind.None ? $"@{result}" : result;

        return symbol is IFieldSymbol { DeclaredAccessibility: Accessibility.Private, IsConst: false } ? $"_{result}" : prefixed;
    }
}
