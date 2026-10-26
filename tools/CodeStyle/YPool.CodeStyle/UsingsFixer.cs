using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>
/// Makes every file list the using directives it needs, and only those, sorted with System namespaces first.
/// While a project still has implicit (global) usings, their namespaces are written into each file first, so the
/// project can then switch them off.
/// </summary>
public static class UsingsFixer
{
    private static readonly Regex GlobalUsing = new(@"^\s*global using (?:global::)?([\w.]+);", RegexOptions.Multiline);

    public static Task<int> RunAsync(Solution solution) => RunAsync(solution, fromImplicit: false);

    /// <param name="solution">The solution.</param>
    /// <param name="fromImplicit">
    /// First write the SDK's implicit usings into every file (when switching ImplicitUsings off; they are read from
    /// the last build's generated <c>.GlobalUsings.g.cs</c>, so build first).
    /// </param>
    public static async Task<int> RunAsync(Solution solution, bool fromImplicit)
    {
        var changed = 0;

        foreach (var projectId in solution.ProjectIds)
        {
            var project = solution.GetProject(projectId)!;

            if (project.Language != LanguageNames.CSharp)
            {
                continue;
            }

            // Bind documentation comments too, so a using needed only by a <see cref="..."/> counts as used.
            project = project.WithParseOptions(((CSharpParseOptions)project.ParseOptions!).WithDocumentationMode(DocumentationMode.Diagnose));

            // The SDK's implicit usings arrive as a generated file of global usings: take it out and list its
            // namespaces in each file instead.
            // (A design-time build doesn't generate it, so it is read from the last build's obj folder.)
            var implicitNamespaces = new List<string>();

            foreach (var generated in project.Documents.Where(document => document.FilePath?.EndsWith(".GlobalUsings.g.cs", StringComparison.Ordinal) == true).ToList())
            {
                project = project.RemoveDocument(generated.Id);
            }

            var objFolder = Path.Combine(Path.GetDirectoryName(project.FilePath)!, "obj");
            var globalUsings = Directory.Exists(objFolder)
                ? Directory.GetFiles(objFolder, $"{Path.GetFileNameWithoutExtension(project.FilePath)}.GlobalUsings.g.cs", SearchOption.AllDirectories)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
                : null;

            if (globalUsings is not null && fromImplicit)
            {
                implicitNamespaces.AddRange(GlobalUsing.Matches(await File.ReadAllTextAsync(globalUsings)).Select(match => match.Groups[1].Value));
            }

            var documents = project.Documents.Where(document => document.FilePath is { } path && !Commands.IsGenerated(path)).ToList();

            foreach (var document in documents)
            {
                var root = (CompilationUnitSyntax)(await project.GetDocument(document.Id)!.GetSyntaxRootAsync())!;

                if (implicitNamespaces.Count > 0)
                {
                    root = AddUsings(root, implicitNamespaces);
                }

                project = project.GetDocument(document.Id)!.WithSyntaxRoot(root).Project;
            }

            foreach (var document in documents)
            {
                var current = project.GetDocument(document.Id)!;
                var root = (CompilationUnitSyntax)(await current.GetSyntaxRootAsync())!;
                var model = (await current.GetSemanticModelAsync())!;

                var unnecessary = model.GetDiagnostics()
                    .Where(diagnostic => diagnostic.Id is "CS8019" or "CS0105")
                    .Select(diagnostic => root.FindNode(diagnostic.Location.SourceSpan))
                    .OfType<UsingDirectiveSyntax>()
                    .Where(directive => directive.GlobalKeyword.IsKind(SyntaxKind.None))
                    .ToList();

                var fixedRoot = WithoutLeadingBlankLines(
                    Sort(unnecessary.Count > 0 ? root.RemoveNodes(unnecessary, SyntaxRemoveOptions.KeepLeadingTrivia)! : root));
                var original = (await solution.GetDocument(document.Id)!.GetSyntaxRootAsync())!;

                if (fixedRoot.ToFullString() != original.ToFullString())
                {
                    await SourceFiles.WriteAsync(document, fixedRoot);
                    changed++;
                }
            }
        }

        Console.WriteLine($"  usings updated in {changed} files.");

        return 0;
    }

    private static CompilationUnitSyntax AddUsings(CompilationUnitSyntax root, IEnumerable<string> namespaces)
    {
        var present = new HashSet<string>(root.Usings.Where(directive => directive.Alias is null && directive.StaticKeyword.IsKind(SyntaxKind.None))
            .Select(directive => directive.NamespaceOrType.ToString()), StringComparer.Ordinal);
        var missing = namespaces.Where(present.Add).ToList();

        if (missing.Count == 0)
        {
            return root;
        }

        var endOfLine = root.DescendantTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)).ToString();

        if (endOfLine.Length == 0)
        {
            endOfLine = "\n";
        }

        var added = missing.Select(namespaceName => SyntaxFactory.UsingDirective(SyntaxFactory.ParseName(namespaceName))
            .NormalizeWhitespace().WithTrailingTrivia(SyntaxFactory.EndOfLine(endOfLine)));

        if (root.Usings.Count == 0)
        {
            // Keep a file header comment above the usings, and a blank line before what follows.
            var first = root.Members.FirstOrDefault()?.GetFirstToken() ?? root.EndOfFileToken;
            var header = first.LeadingTrivia;
            var withUsings = root.AddUsings(added.ToArray());
            var firstUsing = withUsings.Usings[0];
            withUsings = withUsings.ReplaceNode(firstUsing, firstUsing.WithLeadingTrivia(header));
            var last = withUsings.Usings.Last();
            withUsings = withUsings.ReplaceNode(last, last.WithTrailingTrivia(SyntaxFactory.EndOfLine(endOfLine), SyntaxFactory.EndOfLine(endOfLine)));
            var member = withUsings.Members.FirstOrDefault();

            if (member is not null)
            {
                withUsings = withUsings.ReplaceToken(member.GetFirstToken(), member.GetFirstToken().WithLeadingTrivia());
            }

            return withUsings;
        }

        return root.AddUsings(added.ToArray());
    }

    /// <summary>The file without blank lines before its first line of text (a removed first using can leave one).</summary>
    private static CompilationUnitSyntax WithoutLeadingBlankLines(CompilationUnitSyntax root)
    {
        var first = root.GetFirstToken(includeZeroWidth: true);
        var trivia = first.LeadingTrivia;
        var skip = 0;

        while (skip < trivia.Count && (trivia[skip].IsKind(SyntaxKind.EndOfLineTrivia) || trivia[skip].IsKind(SyntaxKind.WhitespaceTrivia)))
        {
            skip++;
        }

        // Keep the indentation of the first line, if any (none at the top of a file).
        return skip == 0 ? root : root.ReplaceToken(first, first.WithLeadingTrivia(trivia.Skip(skip)));
    }

    /// <summary>Sorts the usings: System namespaces first, then the others, then static usings, then aliases.</summary>
    private static CompilationUnitSyntax Sort(CompilationUnitSyntax root)
    {
        if (root.Usings.Count < 2 || root.Usings.Skip(1).Any(directive => directive.GetLeadingTrivia().Any(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia)
            && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))))
        {
            return root; // comments or directives between the usings: leave the order to a person
        }

        var header = root.Usings[0].GetLeadingTrivia();
        var trailing = root.Usings.Last().GetTrailingTrivia();
        var endOfLine = SyntaxFactory.EndOfLine(root.Usings[0].GetTrailingTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)).ToString() is { Length: > 0 } eol ? eol : "\n");

        var sorted = root.Usings
            .OrderBy(directive => directive.Alias is not null ? 3 : !directive.StaticKeyword.IsKind(SyntaxKind.None) ? 2 : IsSystem(directive) ? 0 : 1)
            .ThenBy(directive => directive.NamespaceOrType.ToString(), StringComparer.Ordinal)
            .Select(directive => directive.WithLeadingTrivia().WithTrailingTrivia(endOfLine))
            .ToList();

        sorted[0] = sorted[0].WithLeadingTrivia(header);
        sorted[^1] = sorted[^1].WithTrailingTrivia(trailing);

        return root.WithUsings(SyntaxFactory.List(sorted));
    }

    private static bool IsSystem(UsingDirectiveSyntax directive)
    {
        var name = directive.NamespaceOrType.ToString();
        return name == "System" || name.StartsWith("System.", StringComparison.Ordinal);
    }
}
