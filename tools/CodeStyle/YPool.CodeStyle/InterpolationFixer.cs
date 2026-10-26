using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>
/// YP0001: rewrites string concatenations as interpolated strings. Each rewrite is checked: the new string must
/// still be a plain <c>string</c> where it is used (not a <c>FormattableString</c> or an interpolated-string
/// handler, which would change which overload is called, apart from <c>StringBuilder.Append</c>'s, which appends
/// the same text) and the file must compile as before; otherwise that concatenation is left as it was.
/// </summary>
public static class InterpolationFixer
{
    private const string AnnotationKind = "YPool.CodeStyle.Interpolation";

    public static async Task<int> RunAsync(Solution solution)
    {
        var changedFiles = 0;
        var converted = 0;
        var kept = new List<string>();

        foreach (var original in Commands.SourceDocuments(solution).ToList())
        {
            var document = original;
            var changed = false;

            for (var pass = 0; pass < 6; pass++)
            {
                var (next, count, refused) = await FixOnceAsync(document);
                kept.AddRange(refused);

                if (count == 0)
                {
                    break;
                }

                document = next;
                converted += count;
                changed = true;
            }

            if (changed)
            {
                changedFiles++;
                await SourceFiles.WriteAsync(document, (await document.GetSyntaxRootAsync())!);
            }
        }

        Console.WriteLine($"  {converted} concatenations converted in {changedFiles} files.");

        foreach (var line in kept.Distinct())
        {
            Console.WriteLine($"  kept: {line}");
        }

        return 0;
    }

    private static async Task<(Document Document, int Count, List<string> Kept)> FixOnceAsync(Document document)
    {
        var root = (await document.GetSyntaxRootAsync())!;
        var model = (await document.GetSemanticModelAsync())!;
        var candidates = root.DescendantNodes().OfType<ExpressionSyntax>()
            .Where(expression => Concatenation.IsReportable(expression, model, default))
            .ToList();
        // Inner concatenations (inside a hole of an outer one) are done on the next pass.
        var outermost = candidates.Where(concatenation => !concatenation.Ancestors().Any(ancestor => ancestor is ExpressionSyntax ancestorExpression && candidates.Contains(ancestorExpression))).ToList();

        if (outermost.Count == 0)
        {
            return (document, 0, []);
        }

        var originals = new Dictionary<string, ExpressionSyntax>();
        var rewritten = root.ReplaceNodes(outermost, (node, _) =>
        {
            var id = originals.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            originals[id] = node;

            return Concatenation.ToInterpolation(node, model, default).WithAdditionalAnnotations(new SyntaxAnnotation(AnnotationKind, id));
        });

        var errorsBefore = CountErrors(model);
        var candidate = document.WithSyntaxRoot(rewritten);
        var newModel = (await candidate.GetSemanticModelAsync())!;
        var newRoot = (await candidate.GetSyntaxRootAsync())!;
        var refused = new List<string>();
        var revert = new List<SyntaxNode>();

        foreach (var node in newRoot.GetAnnotatedNodes(AnnotationKind).OfType<ExpressionSyntax>())
        {
            var info = newModel.GetTypeInfo(node);
            var conversion = newModel.GetConversion(node);
            // StringBuilder.Append(...) with an interpolated string appends the same text through its handler.
            var stringBuilderHandler = conversion.IsInterpolatedStringHandler
                && info.ConvertedType?.ToDisplayString() == "System.Text.StringBuilder.AppendInterpolatedStringHandler";

            if (!stringBuilderHandler && (info.ConvertedType?.SpecialType != SpecialType.System_String || conversion.IsInterpolatedStringHandler))
            {
                revert.Add(node);
            }
        }

        if (CountErrors(newModel) > errorsBefore)
        {
            revert = newRoot.GetAnnotatedNodes(AnnotationKind).ToList(); // something didn't parse or bind: keep them all
        }

        if (revert.Count > 0)
        {
            newRoot = newRoot.ReplaceNodes(revert, (node, _) =>
            {
                var id = node.GetAnnotations(AnnotationKind).First().Data!;
                var original = originals[id];
                refused.Add($"{document.FilePath}: {original}");

                return original.WithoutAnnotations(AnnotationKind);
            });
        }

        var count = outermost.Count - revert.Count;

        return (count == 0 ? document : document.WithSyntaxRoot(newRoot), count, refused);
    }

    private static int CountErrors(SemanticModel model) =>
        model.GetDiagnostics().Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
}
