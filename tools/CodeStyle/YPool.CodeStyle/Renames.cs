using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace YPool.CodeStyle;

/// <summary>
/// The <c>rename</c> command: renames the declarations listed in a tab-separated file (the format
/// <see cref="NamesReport"/> writes: path, line, name, occurrence on the line, new name), with all their references,
/// overrides, implementations and documentation-comment mentions. A rename is refused (and reported) when the new
/// name could change what any code refers to: when the new name is already visible where the symbol is used, or
/// when code in the symbol's scope already uses the new name for something else.
/// </summary>
public static class Renames
{
    public static async Task<int> RunAsync(Solution solution, string listPath)
    {
        var root = Path.GetDirectoryName(solution.FilePath)!;
        var entries = File.ReadAllLines(listPath).Skip(1)
            .Select(line => line.Split('\t'))
            .Where(fields => fields.Length >= 5 && fields[4].Trim().Length > 0 && !fields[0].StartsWith('#'))
            .ToList();
        var plans = new List<(ISymbol Symbol, string NewName, string Where)>();
        var refused = new List<string>();

        foreach (var fields in entries)
        {
            var where = $"{fields[0]}:{fields[1]} {fields[2]} -> {fields[4]}";
            var symbol = await FindAsync(solution, Path.Combine(root, fields[0]), int.Parse(fields[1]) - 1, fields[2], int.Parse(fields[3]));

            if (symbol is null)
            {
                refused.Add($"{where}: declaration not found");
                continue;
            }

            plans.Add((symbol, fields[4].Trim(), where));
        }

        var renamed = new HashSet<ISymbol>(plans.Select(plan => plan.Symbol), SymbolEqualityComparer.Default);
        var changes = new Dictionary<DocumentId, List<TextChange>>();
        var applied = 0;

        foreach (var (symbol, newName, where) in plans)
        {
            var locations = await LocationsAsync(solution, symbol);
            var problem = await ConflictAsync(solution, symbol, newName, locations, renamed, plans);

            if (problem is not null)
            {
                refused.Add($"{where}: {problem}");
                continue;
            }

            var text = SyntaxFacts.GetKeywordKind(newName) != SyntaxKind.None ? $"@{newName}" : newName;

            foreach (var (documentId, span) in locations)
            {
                if (!changes.TryGetValue(documentId, out var list))
                {
                    changes[documentId] = list = [];
                }

                list.Add(new TextChange(span, text));
            }

            applied++;
        }

        foreach (var (documentId, list) in changes)
        {
            var document = solution.GetDocument(documentId)!;
            var source = await document.GetTextAsync();
            var distinct = list.GroupBy(change => change.Span).Select(grouping => grouping.First()).OrderBy(change => change.Span.Start).ToList();
            await SourceFiles.WriteAsync(document.FilePath!, source.WithChanges(distinct).ToString());
        }

        Console.WriteLine($"{applied} renamed, {refused.Count} refused.");

        foreach (var line in refused)
        {
            Console.WriteLine($"  refused: {line}");
        }

        return refused.Count == 0 ? 0 : 1;
    }

    private static async Task<ISymbol?> FindAsync(Solution solution, string path, int line, string name, int occurrence)
    {
        var full = Path.GetFullPath(path);
        var document = solution.Projects.SelectMany(project => project.Documents).FirstOrDefault(candidate => candidate.FilePath == full);

        if (document is null)
        {
            return null;
        }

        var text = await document.GetTextAsync();

        if (line >= text.Lines.Count)
        {
            return null;
        }

        var root = (await document.GetSyntaxRootAsync())!;
        var span = text.Lines[line].Span;
        var token = root.DescendantTokens(span)
            .Where(identifier => identifier.IsKind(SyntaxKind.IdentifierToken) && identifier.ValueText == name && span.Contains(identifier.Span))
            .Skip(occurrence).FirstOrDefault();

        return token.IsKind(SyntaxKind.None) ? null : NamesReport.DeclaredSymbol(token, (await document.GetSemanticModelAsync())!);
    }

    /// <summary>Every place the symbol's name is written: declarations, references, cascaded overrides and implementations, doc-comment mentions.</summary>
    private static async Task<List<(DocumentId Document, TextSpan Span)>> LocationsAsync(Solution solution, ISymbol symbol)
    {
        var results = new List<(DocumentId, TextSpan)>();

        void Add(Location location)
        {
            if (location.IsInSource && solution.GetDocument(location.SourceTree) is { } document
                && !Commands.IsGenerated(document.FilePath ?? ""))
            {
                results.Add((document.Id, location.SourceSpan));
            }
        }

        foreach (var referenced in await SymbolFinder.FindReferencesAsync(symbol, solution))
        {
            if (referenced.Definition.Name != symbol.Name)
            {
                continue; // e.g. a property's accessor methods
            }

            foreach (var location in referenced.Definition.Locations)
            {
                Add(location);
            }

            foreach (var reference in referenced.Locations)
            {
                if (!reference.IsImplicit)
                {
                    Add(reference.Location);
                }
            }
        }

        // <param name="x"/> and <paramref name="x"/> in the method's documentation comment.
        if (symbol is IParameterSymbol or ITypeParameterSymbol && symbol.ContainingSymbol is { } method)
        {
            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                var node = await reference.GetSyntaxAsync();

                foreach (var attribute in node.GetLeadingTrivia().Select(trivia => trivia.GetStructure()).OfType<DocumentationCommentTriviaSyntax>()
                    .SelectMany(comment => comment.DescendantNodes()).OfType<XmlNameAttributeSyntax>().Where(nameAttribute => nameAttribute.Identifier.Identifier.ValueText == symbol.Name))
                {
                    Add(attribute.Identifier.GetLocation());
                }
            }
        }

        return results.Distinct().ToList();
    }

    private static async Task<string?> ConflictAsync(Solution solution, ISymbol symbol, string newName,
        List<(DocumentId Document, TextSpan Span)> locations, HashSet<ISymbol> renamed,
        List<(ISymbol Symbol, string NewName, string Where)> plans)
    {
        var bare = newName.TrimStart('@');

        if (!SyntaxFacts.IsValidIdentifier(bare))
        {
            return $"'{newName}' is not a valid name";
        }

        // 1. Wherever the symbol is written, nothing called newName may already be visible there.
        foreach (var (documentId, span) in locations)
        {
            var document = solution.GetDocument(documentId)!;
            var model = (await document.GetSemanticModelAsync())!;
            var root = (await document.GetSyntaxRootAsync())!;
            var token = root.FindToken(span.Start);
            var container = ContainerFor(token, model, symbol);
            var visible = model.LookupSymbols(span.Start, container, bare)
                .Where(visibleSymbol => !SymbolEqualityComparer.Default.Equals(visibleSymbol, symbol)).ToList();

            if (visible.Count > 0)
            {
                return $"'{bare}' already means {visible[0].ToDisplayString()} at {Describe(document, span)}";
            }
        }

        // 2. Code in the symbol's scope that already uses newName for something else would be captured.
        foreach (var scope in Scopes(symbol))
        {
            var model = solution.GetDocument(scope.SyntaxTree)!.GetSemanticModelAsync().Result!;

            foreach (var token in scope.DescendantTokens().Where(candidate => candidate.IsKind(SyntaxKind.IdentifierToken) && candidate.ValueText == bare))
            {
                var bound = token.Parent is { } parent ? model.GetSymbolInfo(parent).Symbol ?? model.GetDeclaredSymbol(parent) : null;

                if (bound is not null && !renamed.Contains(bound))
                {
                    return $"'{bare}' is already used for {bound.ToDisplayString()} in its scope ({Describe(solution.GetDocument(scope.SyntaxTree)!, token.Span)})";
                }
            }
        }

        // 3. Another listed rename to the same name in an overlapping scope.
        foreach (var other in plans.Where(plan => plan.NewName == newName && !SymbolEqualityComparer.Default.Equals(plan.Symbol, symbol)))
        {
            // Overloads renamed together stay overloads.
            if (symbol is IMethodSymbol && other.Symbol is IMethodSymbol && other.Symbol.Name == symbol.Name
                && SymbolEqualityComparer.Default.Equals(other.Symbol.ContainingType, symbol.ContainingType))
            {
                continue;
            }

            if (Scopes(symbol).Any(ownScope => Scopes(other.Symbol).Any(otherScope => ownScope.SyntaxTree == otherScope.SyntaxTree && ownScope.Span.IntersectsWith(otherScope.Span))))
            {
                return $"{other.Where} gives the same name in an overlapping scope";
            }
        }

        return null;
    }

    /// <summary>The type to look the new name up in when the symbol is written after a dot (<c>x.Name</c>), else null.</summary>
    private static INamespaceOrTypeSymbol? ContainerFor(SyntaxToken token, SemanticModel model, ISymbol symbol)
    {
        switch (token.Parent?.Parent)
        {
            case MemberAccessExpressionSyntax access when access.Name == token.Parent:
                return model.GetTypeInfo(access.Expression).Type ?? (model.GetSymbolInfo(access.Expression).Symbol as INamespaceOrTypeSymbol);
            case QualifiedNameSyntax qualified when qualified.Right == token.Parent:
                return model.GetSymbolInfo(qualified.Left).Symbol as INamespaceOrTypeSymbol;
            case MemberBindingExpressionSyntax:
                return symbol.ContainingType;
        }

        // A member's own declaration: other members of its type.
        return symbol is IFieldSymbol or IPropertySymbol or IMethodSymbol or IEventSymbol
            && token.Parent is MemberDeclarationSyntax or VariableDeclaratorSyntax
            ? symbol.ContainingType
            : null;
    }

    /// <summary>Where the symbol can be referred to without qualification.</summary>
    private static IEnumerable<SyntaxNode> Scopes(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            var node = reference.GetSyntax();
            var scope = symbol switch
            {
                // A foreach variable is scoped to its own statement (its declaration is the statement itself).
                ILocalSymbol => node.AncestorsAndSelf().FirstOrDefault(ancestor => ancestor is BlockSyntax or SwitchSectionSyntax or ForStatementSyntax
                    or CommonForEachStatementSyntax or UsingStatementSyntax or LambdaExpressionSyntax or CatchClauseSyntax
                    or ArrowExpressionClauseSyntax or FixedStatementSyntax),
                IParameterSymbol => node.Ancestors().FirstOrDefault(ancestor => ancestor is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax
                    or LambdaExpressionSyntax or AnonymousMethodExpressionSyntax or IndexerDeclarationSyntax or TypeDeclarationSyntax
                    or DelegateDeclarationSyntax),
                _ => node.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault(),
            };

            if (scope is not null)
            {
                yield return scope;
            }
        }
    }

    private static string Describe(Document document, TextSpan span)
    {
        var line = document.GetTextAsync().Result.Lines.GetLineFromPosition(span.Start).LineNumber + 1;
        return $"{Path.GetFileName(document.FilePath)}:{line}";
    }
}
