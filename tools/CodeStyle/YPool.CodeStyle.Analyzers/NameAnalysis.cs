using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>The names a declaration introduces that YP0006 checks, and what kind each is.</summary>
public static class NameAnalysis
{
    public static readonly SyntaxKind[] DeclarationKinds =
    [
        SyntaxKind.VariableDeclarator,
        SyntaxKind.Parameter,
        SyntaxKind.ForEachStatement,
        SyntaxKind.SingleVariableDesignation,
        SyntaxKind.CatchDeclaration,
        SyntaxKind.PropertyDeclaration,
        SyntaxKind.MethodDeclaration,
        SyntaxKind.EventDeclaration,
        SyntaxKind.LocalFunctionStatement,
    ];

    /// <summary>
    /// The names <paramref name="node"/> declares that this repository chooses. Names fixed by something else are
    /// left out: overrides and interface implementations (named by the base), and parameters of those.
    /// </summary>
    public static IEnumerable<(SyntaxToken Identifier, Names.Kind Kind)> Declared(SyntaxNode node, SemanticModel model,
        CancellationToken cancellationToken)
    {
        switch (node)
        {
            case VariableDeclaratorSyntax variable:
                if (variable.Parent?.Parent is FieldDeclarationSyntax or EventFieldDeclarationSyntax)
                {
                    yield return (variable.Identifier, variable.Parent.Parent is EventFieldDeclarationSyntax ? Names.Kind.Event : Names.Kind.Field);
                }
                else if (variable.Parent?.Parent is ForStatementSyntax)
                {
                    yield return (variable.Identifier, Names.Kind.ForLoopCounter);
                }
                else
                {
                    yield return (variable.Identifier, Names.Kind.Local);
                }

                break;
            case ParameterSyntax parameter when !parameter.Identifier.IsKind(SyntaxKind.None) && !parameter.Identifier.IsMissing:
                if (parameter.Identifier.ValueText == "_" || IsNamedByBase(parameter.Parent?.Parent, model, cancellationToken))
                {
                    break;
                }

                yield return (parameter.Identifier, Names.Kind.Parameter);
                break;
            case ForEachStatementSyntax loop:
                yield return (loop.Identifier, Names.Kind.Local);
                break;
            case SingleVariableDesignationSyntax designation:
                yield return (designation.Identifier, Names.Kind.Local);
                break;
            case CatchDeclarationSyntax caught when !caught.Identifier.IsKind(SyntaxKind.None):
                yield return (caught.Identifier, Names.Kind.Local);
                break;
            case PropertyDeclarationSyntax property when !IsNamedByBase(property, model, cancellationToken):
                yield return (property.Identifier, Names.Kind.Property);
                break;
            case MethodDeclarationSyntax method when !IsNamedByBase(method, model, cancellationToken):
                yield return (method.Identifier, Names.Kind.Method);
                break;
            case EventDeclarationSyntax declared when !IsNamedByBase(declared, model, cancellationToken):
                yield return (declared.Identifier, Names.Kind.Event);
                break;
            case LocalFunctionStatementSyntax function:
                yield return (function.Identifier, Names.Kind.Method);
                break;
        }
    }

    /// <summary>The member overrides or implements another member, which decides its name.</summary>
    public static bool IsNamedByBase(SyntaxNode? member, SemanticModel model, CancellationToken cancellationToken)
    {
        if (member is null || member is LambdaExpressionSyntax || member is AnonymousMethodExpressionSyntax
            || member is LocalFunctionStatementSyntax)
        {
            return false;
        }

        var symbol = model.GetDeclaredSymbol(member, cancellationToken);

        if (symbol is null)
        {
            return false;
        }

        if (symbol.IsOverride)
        {
            return true;
        }

        switch (symbol)
        {
            case IMethodSymbol method when method.ExplicitInterfaceImplementations.Length > 0:
            case IPropertySymbol property when property.ExplicitInterfaceImplementations.Length > 0:
            case IEventSymbol declared when declared.ExplicitInterfaceImplementations.Length > 0:
                return true;
        }

        var type = symbol.ContainingType;

        return type is not null && type.AllInterfaces.SelectMany(interfaceType => interfaceType.GetMembers())
            .Any(interfaceMember => SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(interfaceMember), symbol));
    }
}
