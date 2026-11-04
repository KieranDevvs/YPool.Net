using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>YP0007: one variable per declaration.</summary>
public static class Declarations
{
    /// <summary>
    /// Local, field and event declarations that declare more than one variable. A <c>for</c> loop's own
    /// declaration and the resources of a <c>using</c> or <c>fixed</c> statement can't be split, so they are allowed.
    /// </summary>
    public static IEnumerable<VariableDeclarationSyntax> WithSeveralVariables(SyntaxNode root) =>
        root.DescendantNodes().OfType<VariableDeclarationSyntax>()
            .Where(declaration => declaration.Variables.Count > 1
                && declaration.Parent is LocalDeclarationStatementSyntax or FieldDeclarationSyntax or EventFieldDeclarationSyntax);

    /// <summary>
    /// The statement or member split into one per variable, in order, each with the original's modifiers,
    /// attributes and type. The first keeps the original's leading trivia; its documentation, which documented
    /// every variable, is repeated for the others.
    /// </summary>
    public static IReadOnlyList<SyntaxNode> Split(SyntaxNode owner, string endOfLine)
    {
        var declaration = owner switch
        {
            LocalDeclarationStatementSyntax local => local.Declaration,
            BaseFieldDeclarationSyntax field => field.Declaration,
            _ => throw new System.ArgumentException("not a declaration", nameof(owner)),
        };
        var leading = owner.GetLeadingTrivia();
        var indentation = leading.Reverse().TakeWhile(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)).Reverse().ToList();
        var documentation = leading.Where(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)).ToList();
        var parts = new List<SyntaxNode>();

        for (var i = 0; i < declaration.Variables.Count; i++)
        {
            var variable = declaration.Variables[i].WithoutTrivia();
            var single = declaration.WithVariables(SyntaxFactory.SingletonSeparatedList(variable));
            var part = owner switch
            {
                LocalDeclarationStatementSyntax local => (SyntaxNode)local.WithDeclaration(single),
                FieldDeclarationSyntax field => field.WithDeclaration(single),
                EventFieldDeclarationSyntax field => field.WithDeclaration(single),
                _ => owner,
            };

            if (i > 0)
            {
                var trivia = new List<SyntaxTrivia>();

                foreach (var comment in documentation)
                {
                    trivia.AddRange(indentation);
                    trivia.Add(comment);
                }

                trivia.AddRange(indentation);
                part = part.WithLeadingTrivia(trivia);
            }

            part = i < declaration.Variables.Count - 1
                ? part.WithTrailingTrivia(SyntaxFactory.EndOfLine(endOfLine))
                : part.WithTrailingTrivia(owner.GetTrailingTrivia());
            parts.Add(part);
        }

        return parts;
    }
}
