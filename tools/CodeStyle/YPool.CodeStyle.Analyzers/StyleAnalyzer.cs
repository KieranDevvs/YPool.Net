using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace YPool.CodeStyle;

/// <summary>Reports the repository's code-style rules, YP0001 to YP0007 (see <see cref="Rules"/>).</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StyleAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Rules.UseInterpolation, Rules.OneTypePerFile, Rules.FileNameMatchesType, Rules.BlankLineAroundBlock,
        Rules.BlankLineBeforeJump, Rules.FullWords, Rules.OneVariablePerDeclaration);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var list = start.Options.AdditionalFiles.FirstOrDefault(file => Path.GetFileName(file.Path) == Names.FileName);
            var names = new Names(list?.GetText(start.CancellationToken)?.ToString());
            start.RegisterSyntaxNodeAction(ReportConcatenation, SyntaxKind.AddExpression, SyntaxKind.InvocationExpression);
            start.RegisterSyntaxTreeAction(ReportLayout);
            start.RegisterSyntaxNodeAction(nodeContext => ReportNames(nodeContext, names), NameAnalysis.DeclarationKinds);
        });
    }

    private static void ReportConcatenation(SyntaxNodeAnalysisContext context)
    {
        var node = (ExpressionSyntax)context.Node;

        if (Concatenation.IsReportable(node, context.SemanticModel, context.CancellationToken))
        {
            var location = node is BinaryExpressionSyntax binary ? binary.OperatorToken.GetLocation() : node.GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(Rules.UseInterpolation, location));
        }
    }

    private static void ReportLayout(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);

        if (root is CompilationUnitSyntax unit)
        {
            var types = TypeLayout.TopLevelTypes(unit);

            if (types.Count > 0)
            {
                var primary = TypeLayout.Primary(context.Tree.FilePath, types);

                foreach (var type in types.Where(candidate => candidate != primary))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rules.OneTypePerFile, IdentifierOf(type).GetLocation(),
                        TypeLayout.NameOf(type)));
                }

                if (!TypeLayout.FileNameFits(context.Tree.FilePath, primary))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rules.FileNameMatchesType, IdentifierOf(primary).GetLocation(),
                        TypeLayout.NameOf(primary)));
                }
            }
        }

        foreach (var declaration in Declarations.WithSeveralVariables(root))
        {
            foreach (var variable in declaration.Variables.Skip(1))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.OneVariablePerDeclaration, variable.Identifier.GetLocation(),
                    variable.Identifier.ValueText));
            }
        }

        foreach (var gap in Spacing.MissingBlankLines(root))
        {
            context.ReportDiagnostic(Diagnostic.Create(gap.Rule, gap.Node.GetFirstToken().GetLocation(), gap.What));
        }
    }

    private static void ReportNames(SyntaxNodeAnalysisContext context, Names names)
    {
        foreach (var (identifier, kind) in NameAnalysis.Declared(context.Node, context.SemanticModel, context.CancellationToken))
        {
            var problem = names.Problem(identifier.ValueText, kind, out var suggestion);

            if (problem is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rules.FullWords, identifier.GetLocation(), identifier.ValueText,
                    suggestion is null ? $" ({problem})" : $" ({problem}): '{suggestion}'?"));
            }
        }
    }

    private static SyntaxToken IdentifierOf(MemberDeclarationSyntax type) => type switch
    {
        BaseTypeDeclarationSyntax declaration => declaration.Identifier,
        DelegateDeclarationSyntax declaration => declaration.Identifier,
        _ => type.GetFirstToken(),
    };
}
