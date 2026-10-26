using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;

namespace YPool.CodeStyle;

/// <summary>
/// YP0002 and YP0003: moves each extra top-level type into its own file next to the original (with the original's
/// usings, trimmed afterwards by <see cref="UsingsFixer"/>), and renames a file after the type it keeps.
/// </summary>
public static class TypeSplitter
{
    private static readonly Regex ExtraBlankLines = new(@"(\r?\n)[ \t]*(\r?\n)([ \t]*\r?\n)+");

    public static async Task<int> RunAsync(Solution solution)
    {
        var moved = 0;
        var renamed = 0;
        var fileLocal = 0;
        var problems = new List<string>();

        foreach (var document in Commands.SourceDocuments(solution).ToList())
        {
            var path = document.FilePath!;
            var root = (CompilationUnitSyntax)(await document.GetSyntaxRootAsync())!;
            var types = TypeLayout.TopLevelTypes(root);

            if (types.Count == 0)
            {
                continue;
            }

            var primary = TypeLayout.Primary(path, types);
            var candidates = types.Where(candidate => candidate != primary).ToList();

            // A type only this file's remaining types use stays, as a 'file' type, when it compiles that way.
            var localized = 0;

            foreach (var name in await FileLocalTypesAsync(solution, document, root, primary, candidates))
            {
                var current = TypeLayout.TopLevelTypes(root).First(topLevelType => TypeLayout.NameOf(topLevelType) == name);
                var trial = root.ReplaceNode(current, MakeFileLocal(current));

                if (await CompilesAsWellAsync(document, root, trial))
                {
                    root = trial;
                    localized++;
                }
            }

            if (localized > 0)
            {
                fileLocal += localized;
                types = TypeLayout.TopLevelTypes(root);
                primary = TypeLayout.Primary(path, types);
            }

            var extra = types.Where(extraType => extraType != primary).ToList();
            var targetPath = TypeLayout.FileNameFits(path, primary)
                ? path
                : Path.Combine(Path.GetDirectoryName(path)!, $"{TypeLayout.FileNameFor(primary)}.cs");

            if (extra.Count == 0 && targetPath == path)
            {
                if (localized > 0)
                {
                    await SourceFiles.WriteAsync(path, root.ToFullString());
                }

                continue;
            }

            var endOfLine = SourceFiles.EndOfLine(await document.GetTextAsync());
            var newFiles = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var type in extra)
            {
                if (type.Parent is not FileScopedNamespaceDeclarationSyntax and not CompilationUnitSyntax)
                {
                    problems.Add($"{path}: {TypeLayout.NameOf(type)} is in a block namespace; convert it to file-scoped first");
                    continue;
                }

                if (type.GetLeadingTrivia().Any(trivia => trivia.IsDirective) || type.GetTrailingTrivia().Any(trivia => trivia.IsDirective))
                {
                    problems.Add($"{path}: {TypeLayout.NameOf(type)} has preprocessor directives around it; move it by hand");
                    continue;
                }

                var newPath = Path.Combine(Path.GetDirectoryName(path)!, $"{TypeLayout.FileNameFor(type)}.cs");

                if (File.Exists(newPath) || newFiles.ContainsKey(newPath) || newPath == targetPath)
                {
                    problems.Add($"{path}: {Path.GetFileName(newPath)} already exists; move {TypeLayout.NameOf(type)} by hand");
                    continue;
                }

                newFiles[newPath] = FileFor(root, type, endOfLine);
            }

            var movedTypes = extra.Where(extraType => newFiles.ContainsKey(Path.Combine(Path.GetDirectoryName(path)!, $"{TypeLayout.FileNameFor(extraType)}.cs"))).ToList();
            var remaining = movedTypes.Count > 0 ? root.RemoveNodes(movedTypes, SyntaxRemoveOptions.KeepNoTrivia)! : root;
            var remainingText = Tidy(remaining.ToFullString(), root.ToFullString());

            if (targetPath != path && File.Exists(targetPath))
            {
                problems.Add($"{path}: can't rename it to {Path.GetFileName(targetPath)}, which exists");
                targetPath = path;
            }

            foreach (var (newPath, text) in newFiles)
            {
                await SourceFiles.WriteAsync(newPath, text);
                moved++;
            }

            await SourceFiles.WriteAsync(path, remainingText);

            if (targetPath != path)
            {
                File.Move(path, targetPath);
                renamed++;
            }
        }

        Console.WriteLine($"  {moved} types moved to their own files, {fileLocal} made 'file' types, {renamed} files renamed.");

        foreach (var problem in problems)
        {
            Console.WriteLine($"  left: {problem}");
        }

        return 0;
    }

    /// <summary>
    /// The types among <paramref name="candidates"/> used only by the types that stay in this file (the primary type
    /// and each other), that nothing outside the code finds: not test classes (test frameworks only see public
    /// classes) and without attributes.
    /// </summary>
    private static async Task<List<string>> FileLocalTypesAsync(Solution solution, Document document, CompilationUnitSyntax root,
        MemberDeclarationSyntax primary, List<MemberDeclarationSyntax> candidates)
    {
        var model = (await document.GetSemanticModelAsync())!;
        var usedBy = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var type in candidates)
        {
            if (type.AttributeLists.Count > 0 || type.DescendantNodes().OfType<AttributeSyntax>()
                .Any(attribute => attribute.Name.ToString() is "Fact" or "Theory" or "SkippableFact" or "SkippableTheory" or "Collection" or "CollectionDefinition"))
            {
                continue;
            }

            if (model.GetDeclaredSymbol(type) is not INamedTypeSymbol symbol
                || symbol.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree != type.SyntaxTree))
            {
                continue;
            }

            // In a test project a public class may be a test class whose tests it inherits; test frameworks only
            // find public classes, so it keeps its own file.
            if (IsTestProject(document.Project) && symbol.DeclaredAccessibility == Accessibility.Public)
            {
                continue;
            }

            var users = new HashSet<string>(StringComparer.Ordinal);
            var outside = false;

            foreach (var location in (await SymbolFinder.FindReferencesAsync(symbol, solution)).SelectMany(referencedSymbol => referencedSymbol.Locations))
            {
                if (location.Location.SourceTree != type.SyntaxTree)
                {
                    outside = true;
                    break;
                }

                var user = root.FindNode(location.Location.SourceSpan).AncestorsAndSelf()
                    .LastOrDefault(ancestor => ancestor is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax) as MemberDeclarationSyntax;
                users.Add(user is null ? "" : TypeLayout.NameOf(user));
            }

            if (!outside)
            {
                usedBy[TypeLayout.NameOf(type)] = users;
            }
        }

        // Keep only the types whose users all stay: repeat until nothing more drops out.
        var staying = new HashSet<string>(usedBy.Keys, StringComparer.Ordinal) { TypeLayout.NameOf(primary), "" };
        bool changed;

        do
        {
            changed = false;

            foreach (var name in usedBy.Keys.Where(staying.Contains).ToList())
            {
                if (usedBy[name].Any(userName => userName != name && !staying.Contains(userName)))
                {
                    staying.Remove(name);
                    changed = true;
                }
            }
        }
        while (changed);

        return usedBy.Keys.Where(staying.Contains).ToList();
    }

    private static bool IsTestProject(Project project) =>
        project.MetadataReferences.OfType<PortableExecutableReference>()
            .Any(reference => Path.GetFileName(reference.FilePath ?? "").StartsWith("xunit", StringComparison.OrdinalIgnoreCase));

    /// <summary><paramref name="type"/> declared 'file' instead of public, internal or private.</summary>
    private static MemberDeclarationSyntax MakeFileLocal(MemberDeclarationSyntax type)
    {
        var accessibility = type.Modifiers.Where(token => token.IsKind(SyntaxKind.PublicKeyword) || token.IsKind(SyntaxKind.InternalKeyword)
            || token.IsKind(SyntaxKind.PrivateKeyword) || token.IsKind(SyntaxKind.ProtectedKeyword)).ToList();
        var leading = type.GetLeadingTrivia();
        var stripped = type.WithoutLeadingTrivia();
        var modifiers = stripped.Modifiers;

        foreach (var modifier in accessibility)
        {
            modifiers = modifiers.Remove(modifiers.First(existing => existing.IsKind(modifier.Kind())));
        }

        modifiers = modifiers.Insert(0, SyntaxFactory.Token(SyntaxKind.FileKeyword).WithTrailingTrivia(SyntaxFactory.Space));

        return stripped.WithModifiers(modifiers).WithLeadingTrivia(leading);
    }

    private static async Task<bool> CompilesAsWellAsync(Document document, SyntaxNode before, SyntaxNode after)
    {
        var errorsBefore = (await document.WithSyntaxRoot(before).GetSemanticModelAsync())!.GetDiagnostics()
            .Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var errorsAfter = (await document.WithSyntaxRoot(after).GetSemanticModelAsync())!.GetDiagnostics()
            .Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        return errorsAfter <= errorsBefore;
    }

    /// <summary>A file holding just <paramref name="type"/>: the original file's usings and namespace, then the type.</summary>
    private static string FileFor(CompilationUnitSyntax root, MemberDeclarationSyntax type, string endOfLine)
    {
        var text = new StringBuilder();

        foreach (var directive in root.Usings)
        {
            text.Append(directive.WithoutLeadingTrivia().WithoutTrailingTrivia().ToFullString()).Append(endOfLine);
        }

        if (root.Usings.Count > 0)
        {
            text.Append(endOfLine);
        }

        if (type.Parent is FileScopedNamespaceDeclarationSyntax fileScopedNamespace)
        {
            text.Append($"namespace {fileScopedNamespace.Name};").Append(endOfLine).Append(endOfLine);
        }

        var body = type.ToFullString();
        text.Append(body.TrimStart('\r', '\n').TrimEnd()).Append(endOfLine);

        return text.ToString();
    }

    /// <summary>Removing types can leave runs of blank lines: collapse them, unless the file already had such runs.</summary>
    private static string Tidy(string text, string original)
    {
        if (ExtraBlankLines.IsMatch(original))
        {
            return text;
        }

        var tidied = ExtraBlankLines.Replace(text, "$1$2");

        return $"{tidied.TrimEnd()}{(text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n")}";
    }
}
