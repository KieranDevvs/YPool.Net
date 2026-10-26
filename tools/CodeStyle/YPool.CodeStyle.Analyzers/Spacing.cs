using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>YP0004 and YP0005: blank lines that separate blocks, members and jump statements.</summary>
public static class Spacing
{
    /// <summary>A place that needs a blank line before <see cref="Node"/>, and why.</summary>
    public readonly struct Gap
    {
        public Gap(SyntaxNode node, DiagnosticDescriptor rule, string what)
        {
            Node = node;
            Rule = rule;
            What = what;
        }

        public SyntaxNode Node { get; }

        public DiagnosticDescriptor Rule { get; }

        public string What { get; }
    }

    /// <summary>Every statement or member in <paramref name="root"/> that should have a blank line before it.</summary>
    public static IEnumerable<Gap> MissingBlankLines(SyntaxNode root)
    {
        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case BlockSyntax block:
                    foreach (var gap in InStatements(block.Statements, inSwitchSection: false))
                    {
                        yield return gap;
                    }

                    break;
                case SwitchSectionSyntax section:
                    foreach (var gap in InStatements(section.Statements, inSwitchSection: true))
                    {
                        yield return gap;
                    }

                    break;
                case TypeDeclarationSyntax type:
                    foreach (var gap in InMembers(type.Members))
                    {
                        yield return gap;
                    }

                    break;
            }
        }
    }

    /// <summary><paramref name="node"/> already has a blank line (or a preprocessor directive) before it.</summary>
    public static bool HasBlankLineBefore(SyntaxNode node)
    {
        foreach (var trivia in node.GetLeadingTrivia())
        {
            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return true; // a line with nothing but whitespace before the statement's first comment or token
            }

            if (trivia.IsDirective || trivia.IsKind(SyntaxKind.DisabledTextTrivia))
            {
                return true;
            }

            if (!trivia.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                return false; // a comment or documentation comment comes first
            }
        }

        return false;
    }

    /// <summary><paramref name="node"/> with a blank line added before it (before its comments, if any).</summary>
    public static SyntaxNode WithBlankLineBefore(SyntaxNode node, string endOfLine) =>
        node.WithLeadingTrivia(node.GetLeadingTrivia().Insert(0, SyntaxFactory.EndOfLine(endOfLine)));

    private static IEnumerable<Gap> InStatements(SyntaxList<StatementSyntax> statements, bool inSwitchSection)
    {
        for (var index = 1; index < statements.Count; index++)
        {
            var previous = statements[index - 1];
            var next = statements[index];

            if (HasBlankLineBefore(next))
            {
                continue;
            }

            if (IsBlockStatement(next))
            {
                yield return new Gap(next, Rules.BlankLineAroundBlock, Describe(next));
            }
            else if (IsBlockStatement(previous))
            {
                yield return new Gap(next, Rules.BlankLineAroundBlock, $"statement (it follows a multi-line {Describe(previous)})");
            }
            else if (!inSwitchSection && IsJump(next) && statements.Count > 2)
            {
                yield return new Gap(next, Rules.BlankLineBeforeJump, Describe(next));
            }
        }
    }

    private static IEnumerable<Gap> InMembers(SyntaxList<MemberDeclarationSyntax> members)
    {
        for (var index = 1; index < members.Count; index++)
        {
            var previous = members[index - 1];
            var next = members[index];

            // One-line fields and auto-properties may be grouped: the first may carry the group's comment.
            if (HasBlankLineBefore(next) || (IsOneLineFieldOrProperty(previous) && IsSimpleMember(next)))
            {
                continue;
            }

            yield return new Gap(next, Rules.BlankLineAroundBlock, "member");
        }
    }

    private static bool IsOneLineFieldOrProperty(MemberDeclarationSyntax member) =>
        (member is BaseFieldDeclarationSyntax || (member is PropertyDeclarationSyntax property && IsAutoProperty(property)))
        && SpansOneLine(member);

    /// <summary>A one-line field, event field or auto-property with no comment: these may be grouped.</summary>
    private static bool IsSimpleMember(MemberDeclarationSyntax member) =>
        IsOneLineFieldOrProperty(member)
        && !member.GetLeadingTrivia().Any(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
        && member.AttributeLists.Count == 0;

    private static bool IsAutoProperty(PropertyDeclarationSyntax property) =>
        property.AccessorList is { } accessors && accessors.Accessors.All(accessor => accessor.Body is null && accessor.ExpressionBody is null);

    private static bool IsBlockStatement(StatementSyntax statement) =>
        !SpansOneLine(statement) && statement is IfStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax
            or WhileStatementSyntax or DoStatementSyntax or SwitchStatementSyntax or TryStatementSyntax
            or UsingStatementSyntax or LockStatementSyntax or FixedStatementSyntax or CheckedStatementSyntax
            or UnsafeStatementSyntax or BlockSyntax or LocalFunctionStatementSyntax;

    private static bool IsJump(StatementSyntax statement) =>
        statement is ReturnStatementSyntax or ThrowStatementSyntax or BreakStatementSyntax or ContinueStatementSyntax;

    private static bool SpansOneLine(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return span.StartLinePosition.Line == span.EndLinePosition.Line;
    }

    private static string Describe(StatementSyntax statement) => statement switch
    {
        IfStatementSyntax => "if",
        ForStatementSyntax => "for loop",
        CommonForEachStatementSyntax => "foreach loop",
        WhileStatementSyntax => "while loop",
        DoStatementSyntax => "do loop",
        SwitchStatementSyntax => "switch",
        TryStatementSyntax => "try",
        UsingStatementSyntax => "using block",
        LockStatementSyntax => "lock",
        BlockSyntax => "block",
        LocalFunctionStatementSyntax => "local function",
        ReturnStatementSyntax => "return",
        ThrowStatementSyntax => "throw",
        BreakStatementSyntax => "break",
        ContinueStatementSyntax => "continue",
        _ => "statement",
    };
}
