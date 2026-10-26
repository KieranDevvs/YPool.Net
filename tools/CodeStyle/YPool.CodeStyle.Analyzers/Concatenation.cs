using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>YP0001: string concatenation (<c>+</c> or <c>string.Concat</c>) and its conversion to interpolation.</summary>
public static class Concatenation
{
    /// <summary>
    /// <paramref name="node"/> is a string concatenation to convert: the outermost <c>+</c> of a chain that builds a
    /// string (or a <c>string.Concat</c> call of separate values), not a compile-time constant, not inside an
    /// expression tree, and with no comments or directives inside it.
    /// </summary>
    public static bool IsReportable(ExpressionSyntax node, SemanticModel model, CancellationToken cancellationToken)
    {
        if (node is BinaryExpressionSyntax binary)
        {
            if (!binary.IsKind(SyntaxKind.AddExpression) || !IsString(binary, model, cancellationToken))
            {
                return false;
            }

            if (Unparenthesized(binary).Parent is BinaryExpressionSyntax outer && outer.IsKind(SyntaxKind.AddExpression)
                && IsString(outer, model, cancellationToken))
            {
                return false; // part of a longer chain: reported once, on the outermost '+'
            }
        }
        else if (node is InvocationExpressionSyntax invocation)
        {
            if (!IsStringConcatOfValues(invocation, model, cancellationToken))
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        if (model.GetConstantValue(node, cancellationToken).HasValue)
        {
            return false; // constants only, e.g. a long literal split over several lines
        }

        if (IsLineWrapping(node, model, cancellationToken))
        {
            return false; // strings joined only to wrap a long line
        }

        if (node.DescendantTrivia().Any(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) || trivia.IsDirective))
        {
            return false;
        }

        if (node.DescendantTokens().Any(token => token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)
            || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken) || token.IsKind(SyntaxKind.InterpolatedSingleLineRawStringStartToken)
            || token.IsKind(SyntaxKind.InterpolatedMultiLineRawStringStartToken) || token.IsKind(SyntaxKind.Utf8StringLiteralToken)))
        {
            return false;
        }

        return !IsInExpressionTree(node, model, cancellationToken);
    }

    /// <summary>
    /// The interpolated string that builds the same string as <paramref name="node"/>. A concatenation written over
    /// several lines keeps its line breaks: each line becomes one interpolated string, joined by '+' as before
    /// (which <see cref="IsReportable"/> accepts as line wrapping).
    /// </summary>
    public static ExpressionSyntax ToInterpolation(ExpressionSyntax node, SemanticModel model, CancellationToken cancellationToken)
    {
        var parts = Parts(node, model, cancellationToken).ToList();
        var segments = new List<List<ExpressionSyntax>> { new() };

        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0 && StartLine(parts[index]) > EndLine(parts[index - 1]))
            {
                segments.Add([]);
            }

            segments[segments.Count - 1].Add(parts[index]);
        }

        var leadingOperator = node.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>()
            .Any(binary => binary.IsKind(SyntaxKind.AddExpression) && IsFirstOnLine(binary.OperatorToken));
        var text = new StringBuilder();

        for (var index = 0; index < segments.Count; index++)
        {
            if (index > 0)
            {
                var indentation = Indentation(segments[index][0]);
                text.Append(leadingOperator ? $"\n{indentation}+ " : $" +\n{indentation}");
            }

            text.Append(Segment(segments[index], model, cancellationToken));
        }

        return SyntaxFactory.ParseExpression(text.ToString()).WithTriviaFrom(node);
    }

    /// <summary>A concatenation over several lines of nothing but literals and interpolated strings.</summary>
    private static bool IsLineWrapping(ExpressionSyntax node, SemanticModel model, CancellationToken cancellationToken) =>
        node is BinaryExpressionSyntax && StartLine(node) != EndLine(node)
        && Parts(node, model, cancellationToken).All(part => Unwrapped(part) is InterpolatedStringExpressionSyntax
            || (Unwrapped(part) is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)));

    private static string Segment(List<ExpressionSyntax> parts, SemanticModel model, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();

        foreach (var part in parts)
        {
            Append(text, part, model, cancellationToken);
        }

        var body = text.ToString();
        var hasHoles = parts.Any(candidate => !IsTextOnly(Unwrapped(candidate)));

        return hasHoles ? $"$\"{body}\"" : $"\"{body.Replace("{{", "{").Replace("}}", "}")}\"";
    }

    private static bool IsTextOnly(ExpressionSyntax part) =>
        (part is LiteralExpressionSyntax literal && (literal.IsKind(SyntaxKind.StringLiteralExpression)
            || literal.IsKind(SyntaxKind.CharacterLiteralExpression) || literal.IsKind(SyntaxKind.NullLiteralExpression)))
        || (part is InterpolatedStringExpressionSyntax interpolated && interpolated.Contents.All(content => content is InterpolatedStringTextSyntax));

    private static ExpressionSyntax Unwrapped(ExpressionSyntax part)
    {
        var inner = part;

        while (inner is ParenthesizedExpressionSyntax parenthesized)
        {
            inner = parenthesized.Expression;
        }

        return inner;
    }

    private static int StartLine(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line;

    private static int EndLine(SyntaxNode node) => node.GetLocation().GetLineSpan().EndLinePosition.Line;

    private static bool IsFirstOnLine(SyntaxToken token) =>
        token.GetPreviousToken().TrailingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));

    /// <summary>The whitespace at the start of the line <paramref name="part"/> starts on.</summary>
    private static string Indentation(ExpressionSyntax part)
    {
        var text = part.SyntaxTree.GetText();
        var line = text.Lines[StartLine(part)].ToString();

        return line.Substring(0, line.Length - line.TrimStart().Length);
    }

    private static bool IsString(ExpressionSyntax node, SemanticModel model, CancellationToken cancellationToken) =>
        model.GetTypeInfo(node, cancellationToken).Type?.SpecialType == SpecialType.System_String;

    private static ExpressionSyntax Unparenthesized(ExpressionSyntax node)
    {
        var current = node;

        while (current.Parent is ParenthesizedExpressionSyntax parenthesized)
        {
            current = parenthesized;
        }

        return current;
    }

    private static bool IsStringConcatOfValues(InvocationExpressionSyntax invocation, SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (invocation.ArgumentList.Arguments.Count < 2
            || model.GetSymbolInfo(invocation, cancellationToken).Symbol is not IMethodSymbol method
            || method.Name != "Concat" || method.ContainingType.SpecialType != SpecialType.System_String)
        {
            return false;
        }

        // Concat(IEnumerable<...>) and arrays passed as the params array are not separate values.
        return invocation.ArgumentList.Arguments.All(argument => argument.NameColon is null && argument.RefKindKeyword.IsKind(SyntaxKind.None)
            && model.GetTypeInfo(argument.Expression, cancellationToken).Type is { } type && type.TypeKind != TypeKind.Array);
    }

    private static bool IsInExpressionTree(SyntaxNode node, SemanticModel model, CancellationToken cancellationToken)
    {
        var expressionType = model.Compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1");

        foreach (var lambda in node.Ancestors().OfType<LambdaExpressionSyntax>())
        {
            var converted = model.GetTypeInfo(lambda, cancellationToken).ConvertedType as INamedTypeSymbol;

            if (converted is not null && expressionType is not null
                && SymbolEqualityComparer.Default.Equals(converted.OriginalDefinition, expressionType))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The values the string is built from, in order (nested string concatenations flattened).</summary>
    private static IEnumerable<ExpressionSyntax> Parts(ExpressionSyntax node, SemanticModel model, CancellationToken cancellationToken)
    {
        if (node is InvocationExpressionSyntax invocation)
        {
            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                yield return argument.Expression;
            }

            yield break;
        }

        var binary = (BinaryExpressionSyntax)node;

        foreach (var side in new[] { binary.Left, binary.Right })
        {
            var inner = side;

            while (inner is ParenthesizedExpressionSyntax parenthesized)
            {
                inner = parenthesized.Expression;
            }

            // String concatenation is associative, so a string-building operand is flattened; any other operand
            // (an int sum, a char sum) is one value.
            if (inner is BinaryExpressionSyntax nested && nested.IsKind(SyntaxKind.AddExpression)
                && IsString(nested, model, cancellationToken))
            {
                foreach (var part in Parts(nested, model, cancellationToken))
                {
                    yield return part;
                }
            }
            else
            {
                yield return side;
            }
        }
    }

    private static void Append(StringBuilder text, ExpressionSyntax part, SemanticModel model, CancellationToken cancellationToken)
    {
        var inner = part;

        while (inner is ParenthesizedExpressionSyntax parenthesized)
        {
            inner = parenthesized.Expression;
        }

        switch (inner)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                AppendEscaped(text, literal.Token.ValueText);
                return;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.CharacterLiteralExpression):
                AppendEscaped(text, literal.Token.ValueText);
                return;
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NullLiteralExpression):
                return; // concatenating null adds nothing
            case InterpolatedStringExpressionSyntax interpolated
                when interpolated.StringStartToken.IsKind(SyntaxKind.InterpolatedStringStartToken)
                    || interpolated.StringStartToken.IsKind(SyntaxKind.InterpolatedVerbatimStringStartToken):
                foreach (var content in interpolated.Contents)
                {
                    if (content is InterpolatedStringTextSyntax piece)
                    {
                        AppendEscaped(text, piece.TextToken.ValueText);
                    }
                    else
                    {
                        text.Append(content.ToString());
                    }
                }

                return;
        }

        if (model.GetConstantValue(inner, cancellationToken) is { HasValue: true, Value: string constant }
            && inner is not IdentifierNameSyntax && inner is not MemberAccessExpressionSyntax)
        {
            AppendEscaped(text, constant); // e.g. "a" + "b" inside a longer chain
            return;
        }

        var expression = inner.WithoutTrivia();
        var needsParentheses = expression.DescendantNodesAndSelf().Any(descendant => descendant is ConditionalExpressionSyntax
            || descendant is AliasQualifiedNameSyntax || descendant is LambdaExpressionSyntax || descendant is SwitchExpressionSyntax);
        text.Append('{');
        text.Append(needsParentheses ? $"({expression})" : expression.ToString());
        text.Append('}');
    }

    private static void AppendEscaped(StringBuilder text, string value)
    {
        foreach (var character in value)
        {
            switch (character)
            {
                case '{':
                    text.Append("{{");
                    break;
                case '}':
                    text.Append("}}");
                    break;
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                case '\0':
                    text.Append("\\0");
                    break;
                default:
                    if (char.IsControl(character) || char.IsSurrogate(character) || character == '\u2028' || character == '\u2029' || character == '\u0085')
                    {
                        text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        text.Append(character);
                    }

                    break;
            }
        }
    }
}
