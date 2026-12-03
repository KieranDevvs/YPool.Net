using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace YPool.CodeStyle;

/// <summary>
/// The <c>properties</c> command: turns accessor methods into properties. <c>T GetX()</c> (or <c>bool IsX()</c>,
/// <c>bool HasX()</c>) becomes the property <c>X</c> (<c>IsX</c>, <c>HasX</c>), and a matching <c>void SetX(T)</c> its
/// setter; every call becomes a property access or assignment, and documentation references follow.
/// <para>Only accessors that read as properties are converted: a getter must be a single expression with no calls
/// (a computation stays a method), and the conversion is refused, with the reason, when it could change what any
/// code means: the getter or setter is used other than by a direct call (a delegate, <c>nameof</c>); an override,
/// implementation or overload can't be converted with it; the getter and setter differ in kind (virtual, static);
/// or the new name is already visible where the property would be used or declared.</para>
/// </summary>
public static class PropertyConversion
{
    private static readonly string[] Prefixes = ["Get", "Is", "Has"];

    private sealed record Accessor(IMethodSymbol Method, MethodDeclarationSyntax Syntax, Document Document);

    private sealed class Family
    {
        public required string PropertyName { get; init; }

        public required List<Accessor> Getters { get; init; }

        public List<Accessor> Setters { get; set; } = [];

        /// <summary>Accessors that only read (or write) a member already named like the property: they go, and their calls use that member.</summary>
        public HashSet<string> Aliases { get; } = new(StringComparer.Ordinal);

        /// <summary>The members those accessors stand for.</summary>
        public HashSet<string> AliasMembers { get; } = new(StringComparer.Ordinal);
    }

    public static async Task<int> RunAsync(Solution solution, string reportPath)
    {
        var accessors = await CollectAsync(solution);
        // Keyed by documentation ID: the same method seen from another project's compilation is another symbol object.
        var byMethod = accessors.GroupBy(accessor => Id(accessor.Method), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var refused = new List<string>();
        var families = new List<Family>();
        var claimed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var getter in accessors.Where(accessor => IsGetterShape(accessor.Method)))
        {
            if (claimed.Contains(Id(getter.Method)))
            {
                continue;
            }

            var where = $"{getter.Method.ContainingType.Name}.{getter.Method.Name}";
            var members = await FamilyOfAsync(solution, getter.Method);
            members.ForEach(member => claimed.Add(Id(member)));

            var problem = members.Select(member => byMethod.ContainsKey(Id(member)) ? null : $"{member.ToDisplayString()} isn't converted source")
                .FirstOrDefault(message => message is not null);
            problem ??= members.Select(member => GetterProblem(byMethod[Id(member)])).FirstOrDefault(message => message is not null);

            if (problem is not null)
            {
                refused.Add($"{where}: {problem}");
                continue;
            }

            if (SyntaxFacts.GetKeywordKind(PropertyName(getter.Method.Name)) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(PropertyName(getter.Method.Name)) != SyntaxKind.None)
            {
                refused.Add($"{where}: the property's name would be a keyword");
                continue;
            }

            var family = new Family { PropertyName = PropertyName(getter.Method.Name), Getters = [.. members.Select(member => byMethod[Id(member)])] };
            var setterProblem = await PairSettersAsync(solution, family, accessors, byMethod);

            if (setterProblem is not null)
            {
                refused.Add($"{where}: setter {setterProblem}");
                continue;
            }

            families.Add(family);
        }

        // References and conflicts, then the edits.
        var referenceEdits = new Dictionary<DocumentId, List<TextChange>>();
        var accepted = new List<Family>();

        foreach (var family in families)
        {
            var where = $"{family.Getters[0].Method.ContainingType.Name}.{family.Getters[0].Method.Name}";
            var edits = new Dictionary<DocumentId, List<TextChange>>();
            var problem = await ReferenceEditsAsync(solution, family, edits) ?? await ConflictAsync(solution, family, families);

            if (problem is not null)
            {
                refused.Add($"{where}: {problem}");
                continue;
            }

            foreach (var (document, list) in edits)
            {
                if (!referenceEdits.TryGetValue(document, out var all))
                {
                    referenceEdits[document] = all = [];
                }

                all.AddRange(list);
            }

            accepted.Add(family);
        }

        // Pass 1: references (and setter parameters becoming 'value'), with the semantic model.
        foreach (var (documentId, list) in referenceEdits)
        {
            var document = solution.GetDocument(documentId)!;
            var text = await document.GetTextAsync();
            var changes = list.Distinct().OrderBy(change => change.Span.Start).ThenBy(change => change.Span.Length).ToList();
            await SourceFiles.WriteAsync(document.FilePath!, text.WithChanges(changes).ToString());
        }

        // Pass 2: declarations, on the rewritten text (syntax only).
        var declarations = accepted.SelectMany(family => family.Getters.Select(getter => (Family: family, Accessor: getter, Getter: true))
                .Concat(family.Setters.Select(setter => (Family: family, Accessor: setter, Getter: false))))
            .GroupBy(item => item.Accessor.Document.FilePath!, StringComparer.Ordinal);

        foreach (var file in declarations)
        {
            var source = SourceText.From(await File.ReadAllTextAsync(file.Key));
            var tree = CSharpSyntaxTree.ParseText(source, (CSharpParseOptions)file.First().Accessor.Document.Project.ParseOptions!);
            var root = await tree.GetRootAsync();
            var endOfLine = SourceFiles.EndOfLine(source);
            var changes = new List<TextChange>();

            foreach (var (family, accessor, isGetter) in file)
            {
                var syntax = Find(root, accessor);

                if (family.Aliases.Contains(Id(accessor.Method)))
                {
                    changes.Add(new TextChange(syntax.FullSpan, ""));
                }
                else if (isGetter)
                {
                    var setter = family.Setters.FirstOrDefault(candidate => Id(candidate.Method.ContainingType) == Id(accessor.Method.ContainingType));
                    var setterSyntax = setter is null ? null : Find(root, setter);
                    changes.Add(new TextChange(syntax.Span, PropertyText(family, accessor, syntax, setter, setterSyntax, source, endOfLine)));
                }
                else
                {
                    changes.Add(new TextChange(syntax.FullSpan, ""));
                }
            }

            await SourceFiles.WriteAsync(file.Key, source.WithChanges(changes.OrderBy(change => change.Span.Start)).ToString());
        }

        var report = new StringBuilder();
        report.AppendLine("# accessor methods converted to properties (old -> new), then those refused");

        foreach (var family in accepted)
        {
            var type = family.Getters[0].Method.ContainingType.ToDisplayString();
            var setter = family.Setters.Count > 0 ? $" / {family.Setters[0].Method.Name}" : "";
            var alias = family.Aliases.Count > 0 ? "\t(uses the existing member)" : "";
            report.AppendLine($"{type}\t{family.Getters[0].Method.Name}{setter}\t{family.PropertyName}{alias}");
        }

        foreach (var line in refused)
        {
            report.AppendLine($"# refused\t{line}");
        }

        await File.WriteAllTextAsync(reportPath, report.ToString());
        Console.WriteLine($"{accepted.Count} converted ({accepted.Sum(family => family.Setters.Count > 0 ? 1 : 0)} with setters), {refused.Count} refused; see {reportPath}.");

        return 0;
    }

    private static string Id(ISymbol symbol) => symbol.OriginalDefinition.GetDocumentationCommentId() ?? symbol.ToDisplayString();

    private static string PropertyName(string method) => method.StartsWith("Get", StringComparison.Ordinal) ? method[3..] : method;

    private static bool IsGetterShape(IMethodSymbol method) =>
        Prefixes.Any(prefix => method.Name.Length > prefix.Length && method.Name.StartsWith(prefix, StringComparison.Ordinal) && char.IsUpper(method.Name[prefix.Length]))
        && method.Parameters.Length == 0 && !method.ReturnsVoid && !method.ReturnsByRef && !method.ReturnsByRefReadonly && method.TypeParameters.Length == 0
        && !method.IsAsync && !method.IsExtern && method.MethodKind is MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation
        && (!method.Name.StartsWith("Is", StringComparison.Ordinal) && !method.Name.StartsWith("Has", StringComparison.Ordinal) || method.ReturnType.SpecialType == SpecialType.System_Boolean)
        && PropertyName(method.Name) is not ("HashCode" or "Type" or "Enumerator");

    private static bool IsSetterShape(IMethodSymbol method) =>
        method.Name.Length > 3 && method.Name.StartsWith("Set", StringComparison.Ordinal) && char.IsUpper(method.Name[3])
        && method.Parameters.Length == 1 && method.Parameters[0].RefKind == RefKind.None && !method.Parameters[0].IsOptional && !method.Parameters[0].IsParams
        && method.ReturnsVoid && method.TypeParameters.Length == 0 && !method.IsAsync && !method.IsExtern
        && method.MethodKind is MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation;

    private static async Task<List<Accessor>> CollectAsync(Solution solution)
    {
        var results = new List<Accessor>();

        foreach (var document in Commands.SourceDocuments(solution))
        {
            var model = (await document.GetSemanticModelAsync())!;
            var root = (await document.GetSyntaxRootAsync())!;

            foreach (var syntax in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(syntax) is { } method && (IsGetterShape(method) || IsSetterShape(method)))
                {
                    results.Add(new Accessor(method, syntax, document));
                }
            }
        }

        return results;
    }

    /// <summary>The method with everything that must change with it: what it overrides and implements, and their overrides and implementations.</summary>
    private static async Task<List<IMethodSymbol>> FamilyOfAsync(Solution solution, IMethodSymbol start)
    {
        var members = new Dictionary<string, IMethodSymbol>(StringComparer.Ordinal);
        var queue = new Queue<IMethodSymbol>([start.OriginalDefinition]);

        while (queue.Count > 0)
        {
            var method = queue.Dequeue();

            if (!members.TryAdd(Id(method), method))
            {
                continue;
            }

            var related = new List<IMethodSymbol>();

            if (method.OverriddenMethod is { } overridden)
            {
                related.Add(overridden);
            }

            related.AddRange(method.ExplicitInterfaceImplementations);

            foreach (var interfaceType in method.ContainingType.AllInterfaces)
            {
                foreach (var member in interfaceType.GetMembers().OfType<IMethodSymbol>())
                {
                    if (SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method))
                    {
                        related.Add(member);
                    }
                }
            }

            related.AddRange((await SymbolFinder.FindOverridesAsync(method, solution)).OfType<IMethodSymbol>());

            if (method.ContainingType.TypeKind == TypeKind.Interface)
            {
                related.AddRange((await SymbolFinder.FindImplementationsAsync(method, solution)).OfType<IMethodSymbol>());
            }

            foreach (var other in related)
            {
                queue.Enqueue(other.OriginalDefinition);
            }
        }

        return [.. members.Values];
    }

    /// <summary>Why the getter isn't a property (null: it is one).</summary>
    private static string? GetterProblem(Accessor getter)
    {
        var syntax = getter.Syntax;

        if (syntax.AttributeLists.Count > 0)
        {
            return "has attributes";
        }

        if (syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return "is partial";
        }

        if (syntax.Body is null && syntax.ExpressionBody is null)
        {
            return null; // abstract or an interface member: decided by its implementations
        }

        var expression = syntax.ExpressionBody?.Expression
            ?? (syntax.Body!.Statements is [ReturnStatementSyntax { Expression: { } returned }] ? returned : null);

        if (expression is null)
        {
            return "isn't a single expression";
        }

        if (expression.DescendantNodesAndSelf().Any(node => node is InvocationExpressionSyntax or ObjectCreationExpressionSyntax
                or ImplicitObjectCreationExpressionSyntax or ArrayCreationExpressionSyntax or CollectionExpressionSyntax
                or LambdaExpressionSyntax or AssignmentExpressionSyntax or PostfixUnaryExpressionSyntax
                or PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression }
                or ThrowExpressionSyntax or AwaitExpressionSyntax or QueryExpressionSyntax or SwitchExpressionSyntax))
        {
            return "computes (calls, creates or assigns)";
        }

        return null;
    }

    /// <summary>Finds the setters for the family's getters; null when that worked (or there are none).</summary>
    private static async Task<string?> PairSettersAsync(Solution solution, Family family, List<Accessor> accessors, Dictionary<string, Accessor> byMethod)
    {
        var name = $"Set{family.PropertyName}";

        if (family.PropertyName.StartsWith("Is", StringComparison.Ordinal) || family.PropertyName.StartsWith("Has", StringComparison.Ordinal))
        {
            return null; // SetIsX isn't a thing here; IsX stays get-only
        }

        var candidates = family.Getters
            .Select(getter => accessors.FirstOrDefault(accessor => accessor.Method.Name == name && IsSetterShape(accessor.Method)
                && Id(accessor.Method.ContainingType) == Id(getter.Method.ContainingType)))
            .Where(setter => setter is not null).Select(setter => setter!).ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        var members = await FamilyOfAsync(solution, candidates[0].Method);

        if (members.Any(member => !byMethod.ContainsKey(Id(member))))
        {
            return "has an override or implementation that isn't converted source";
        }

        var setters = members.Select(member => byMethod[Id(member)]).ToList();

        foreach (var setter in setters)
        {
            var getter = family.Getters.FirstOrDefault(candidate => Id(candidate.Method.ContainingType) == Id(setter.Method.ContainingType));

            if (getter is null)
            {
                return $"in {setter.Method.ContainingType.Name} has no getter there";
            }

            if (!SymbolEqualityComparer.Default.Equals(setter.Method.Parameters[0].Type, getter.Method.ReturnType))
            {
                return "takes a different type from what the getter returns";
            }

            if (setter.Method.IsStatic != getter.Method.IsStatic || setter.Method.IsVirtual != getter.Method.IsVirtual
                || setter.Method.IsAbstract != getter.Method.IsAbstract || setter.Method.IsOverride != getter.Method.IsOverride
                || setter.Method.IsSealed != getter.Method.IsSealed || setter.Method.MethodKind != getter.Method.MethodKind)
            {
                return "differs from the getter in kind (static, virtual, abstract, override, sealed or explicit)";
            }

            if (Rank(setter.Method.DeclaredAccessibility) > Rank(getter.Method.DeclaredAccessibility))
            {
                return "is more visible than the getter";
            }

            if (setter.Syntax.AttributeLists.Count > 0 || setter.Syntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return "has attributes or is partial";
            }

            if (setter.Method.ContainingType.GetMembers(name).Length > 1)
            {
                return "is overloaded";
            }

            // 'value' must be free for the setter's parameter.
            if (setter.Method.Parameters[0].Name != "value" && setter.Syntax.DescendantTokens().Any(token => token.IsKind(SyntaxKind.IdentifierToken) && token.ValueText == "value"))
            {
                return "already uses the name 'value'";
            }
        }

        if (family.Getters.Any(getter => !setters.Any(setter => Id(setter.Method.ContainingType) == Id(getter.Method.ContainingType)))
            && setters.Any(setter => setter.Method.IsAbstract || setter.Method.ContainingType.TypeKind == TypeKind.Interface))
        {
            return "is abstract but not every getter has one";
        }

        family.Setters = setters;

        return null;
    }

    private static int Rank(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Private => 0,
        Accessibility.ProtectedAndInternal => 1,
        Accessibility.Protected or Accessibility.Internal => 2,
        Accessibility.ProtectedOrInternal => 3,
        _ => 4,
    };

    /// <summary>Edits every use of the family's methods; a problem when one can't be written as a property use.</summary>
    private static async Task<string?> ReferenceEditsAsync(Solution solution, Family family, Dictionary<DocumentId, List<TextChange>> edits)
    {
        void Add(Document document, TextSpan span, string text)
        {
            if (!edits.TryGetValue(document.Id, out var list))
            {
                edits[document.Id] = list = [];
            }

            list.Add(new TextChange(span, text));
        }

        foreach (var (accessors, isGetter) in new[] { (family.Getters, true), (family.Setters, false) })
        {
            foreach (var accessor in accessors)
            {
                foreach (var referenced in await SymbolFinder.FindReferencesAsync(accessor.Method, solution))
                {
                    if (Id(referenced.Definition) != Id(accessor.Method))
                    {
                        continue;
                    }

                    foreach (var location in referenced.Locations.Where(location => !location.IsImplicit))
                    {
                        var document = location.Document;

                        if (Commands.IsGenerated(document.FilePath ?? ""))
                        {
                            return $"used in generated code ({Path.GetFileName(document.FilePath)})";
                        }

                        var tree = location.Location.SourceTree!;

                        if (tree.FilePath != document.FilePath)
                        {
                            return $"used in {tree.FilePath} (generated?)";
                        }

                        var root = await tree.GetRootAsync();
                        var token = root.FindToken(location.Location.SourceSpan.Start, findInsideTrivia: true);
                        var name = token.Parent as SimpleNameSyntax;
                        var problem = name is null ? $"an unexpected use ({token.Parent?.Kind()} in {token.Parent?.Parent?.Kind()})" : isGetter ? GetterUse(document, name, family.PropertyName, Add) : SetterUse(document, name, family.PropertyName, Add);

                        if (problem is not null)
                        {
                            var line = (await document.GetTextAsync()).Lines.GetLineFromPosition(token.SpanStart).LineNumber + 1;
                            return $"{problem} at {Path.GetFileName(document.FilePath)}:{line}";
                        }
                    }
                }
            }
        }

        // The setter's parameter is the property's 'value'.
        foreach (var setter in family.Setters)
        {
            var parameter = setter.Method.Parameters[0];

            if (parameter.Name == "value")
            {
                continue;
            }

            var model = (await setter.Document.GetSemanticModelAsync())!;

            foreach (var identifier in setter.Syntax.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier).Symbol, parameter))
                {
                    Add(setter.Document, identifier.Identifier.Span, "value");
                }
            }

            // <paramref name="x"/> in its documentation.
            foreach (var attribute in setter.Syntax.GetLeadingTrivia().Select(trivia => trivia.GetStructure()).OfType<DocumentationCommentTriviaSyntax>()
                .SelectMany(comment => comment.DescendantNodes()).OfType<XmlNameAttributeSyntax>().Where(nameAttribute => nameAttribute.Identifier.Identifier.ValueText == parameter.Name))
            {
                Add(setter.Document, attribute.Identifier.Span, "value");
            }
        }

        return null;
    }

    private static string? GetterUse(Document document, SimpleNameSyntax name, string property, Action<Document, TextSpan, string> add)
    {
        if (name.Ancestors().OfType<CrefSyntax>().FirstOrDefault() is { } cref)
        {
            add(document, name.Identifier.Span, property);

            if (cref is NameMemberCrefSyntax { Parameters: { } parameters })
            {
                add(document, parameters.Span, "");
            }
            else if (cref is QualifiedCrefSyntax { Member: NameMemberCrefSyntax { Parameters: { } qualified } })
            {
                add(document, qualified.Span, "");
            }

            return null;
        }

        var invoked = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access
            : name.Parent is MemberBindingExpressionSyntax binding ? binding
            : (ExpressionSyntax)name;

        if (invoked.Parent is not InvocationExpressionSyntax invocation || invocation.Expression != invoked || invocation.ArgumentList.Arguments.Count > 0)
        {
            return "used other than by a call (a delegate or nameof)";
        }

        add(document, name.Identifier.Span, property);
        add(document, invocation.ArgumentList.Span, "");

        return null;
    }

    private static string? SetterUse(Document document, SimpleNameSyntax name, string property, Action<Document, TextSpan, string> add)
    {
        if (name.Ancestors().OfType<CrefSyntax>().FirstOrDefault() is { } cref)
        {
            add(document, name.Identifier.Span, property);

            if (cref is NameMemberCrefSyntax { Parameters: { } parameters })
            {
                add(document, parameters.Span, "");
            }
            else if (cref is QualifiedCrefSyntax { Member: NameMemberCrefSyntax { Parameters: { } qualified } })
            {
                add(document, qualified.Span, "");
            }

            return null;
        }

        var invoked = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access
            : name.Parent is MemberBindingExpressionSyntax binding ? binding
            : (ExpressionSyntax)name;

        if (invoked.Parent is not InvocationExpressionSyntax invocation || invocation.Expression != invoked
            || invocation.ArgumentList.Arguments is not [{ NameColon: null, RefKindKeyword.RawKind: 0 }])
        {
            return "used other than by a call";
        }

        // The whole call: itself, or the conditional access it ends (a?.SetX(v)).
        ExpressionSyntax call = invocation;

        while (call.Parent is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull == call)
        {
            call = conditional;
        }

        var lambda = false;

        switch (call.Parent)
        {
            case ExpressionStatementSyntax:
                break;
            case ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax method } when method.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword }:
                break;
            case ArrowExpressionClauseSyntax { Parent: LocalFunctionStatementSyntax function } when function.ReturnType is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword }:
                break;
            case LambdaExpressionSyntax body when body.ExpressionBody == call:
                lambda = true;
                break;
            default:
                return "its call is used as a value";
        }

        var open = invocation.ArgumentList.OpenParenToken;
        var close = invocation.ArgumentList.CloseParenToken;

        if (lambda)
        {
            // () => SetX(v)  ->  () => { X = v; }  (an assignment lambda could pick a Func overload).
            add(document, new TextSpan(call.SpanStart, 0), "{ ");
        }

        add(document, name.Identifier.Span, property);
        add(document, TextSpan.FromBounds(name.Identifier.Span.End, open.Span.End), " = ");
        add(document, close.Span, lambda ? "; }" : "");

        return null;
    }

    /// <summary>A problem when the property's name would mean something else somewhere, or something would come to mean the property.</summary>
    private static async Task<string?> ConflictAsync(Solution solution, Family family, List<Family> all)
    {
        var name = family.PropertyName;
        var ours = family.Getters.Concat(family.Setters).Select(accessor => Id(accessor.Method)).ToHashSet(StringComparer.Ordinal);

        foreach (var getter in family.Getters)
        {
            // The type, its bases and its derived types: no other member of that name.
            var types = new List<INamedTypeSymbol>();

            for (var type = getter.Method.ContainingType; type is not null; type = type.BaseType)
            {
                types.Add(type);
            }

            types.AddRange(getter.Method.ContainingType.AllInterfaces);
            types.AddRange(getter.Method.ContainingType.TypeKind == TypeKind.Interface
                ? (await SymbolFinder.FindImplementationsAsync(getter.Method.ContainingType, solution)).OfType<INamedTypeSymbol>()
                : await SymbolFinder.FindDerivedClassesAsync(getter.Method.ContainingType, solution));

            foreach (var type in types)
            {
                var clash = type.GetMembers(name).FirstOrDefault(member => !ours.Contains(Id(member)) && !family.AliasMembers.Contains(Id(member)));

                if (clash is not null && await AliasAsync(family, type, clash) is { } aliasProblem)
                {
                    return $"{type.Name} already has {clash.Kind.ToString().ToLowerInvariant()} {name} ({aliasProblem})";
                }

                if (clash is not null)
                {
                    foreach (var alias in family.AliasMembers)
                    {
                        ours.Add(alias);
                    }
                }

                if (type.GetTypeMembers(name).Length > 0)
                {
                    return $"{type.Name} has a nested type {name}";
                }
            }

            // Inside the type and its derived types, an unqualified 'name' that means something else would be captured.
            foreach (var type in types.Where(type => Id(type) == Id(getter.Method.ContainingType)
                || type.BaseType is not null && InheritsFrom(type, getter.Method.ContainingType)))
            {
                foreach (var reference in type.DeclaringSyntaxReferences)
                {
                    var node = await reference.GetSyntaxAsync();
                    var document = solution.GetDocument(node.SyntaxTree);

                    if (document is null)
                    {
                        continue;
                    }

                    var model = (await document.GetSemanticModelAsync())!;

                    foreach (var identifier in node.DescendantNodes().OfType<IdentifierNameSyntax>().Where(identifier => identifier.Identifier.ValueText == name))
                    {
                        if (identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier
                            || identifier.Parent is MemberBindingExpressionSyntax || identifier.Parent is QualifiedNameSyntax qualified && qualified.Right == identifier
                            || identifier.Ancestors().OfType<CrefSyntax>().Any())
                        {
                            continue;
                        }

                        var bound = model.GetSymbolInfo(identifier).Symbol;

                        // Inside a nested type, its own members are found first, before and after.
                        var innermost = identifier.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();

                        if (innermost is not null && innermost != node && bound?.ContainingType is { } owner
                            && Id(owner) == Id(model.GetDeclaredSymbol(innermost)!))
                        {
                            continue;
                        }

                        if (bound is not null && !ours.Contains(Id(bound)) && !IsPropertyType(bound, getter))
                        {
                            var line = (await document.GetTextAsync()).Lines.GetLineFromPosition(identifier.SpanStart).LineNumber + 1;
                            return $"'{name}' already means {bound.ToDisplayString()} at {Path.GetFileName(document.FilePath)}:{line}";
                        }
                    }
                }
            }
        }

        // Unqualified calls outside those types (e.g. in a nested type) where the name means something else.
        foreach (var accessor in family.Getters.Concat(family.Setters))
        {
            foreach (var referenced in await SymbolFinder.FindReferencesAsync(accessor.Method, solution))
            {
                foreach (var location in referenced.Locations.Where(location => !location.IsImplicit))
                {
                    var root = (await location.Document.GetSyntaxRootAsync())!;
                    var token = root.FindToken(location.Location.SourceSpan.Start, findInsideTrivia: true);

                    if (token.Parent is IdentifierNameSyntax identifier && identifier.Parent is not (MemberAccessExpressionSyntax or MemberBindingExpressionSyntax)
                        && !identifier.Ancestors().OfType<CrefSyntax>().Any())
                    {
                        var model = (await location.Document.GetSemanticModelAsync())!;
                        var visible = model.LookupSymbols(identifier.SpanStart, name: name)
                            .Where(symbol => !ours.Contains(Id(symbol)) && !IsPropertyType(symbol, family.Getters[0])).ToList();

                        if (visible.Count > 0)
                        {
                            return $"'{name}' already means {visible[0].ToDisplayString()} at {Path.GetFileName(location.Document.FilePath)}";
                        }
                    }
                }
            }
        }

        // Two families becoming the same property in one type.
        if (all.Any(other => other != family && other.PropertyName == name
            && other.Getters.Any(otherGetter => family.Getters.Any(getter => Id(getter.Method.ContainingType) == Id(otherGetter.Method.ContainingType)))))
        {
            return $"another method in the type also becomes {name}";
        }

        return null;
    }

    /// <summary>
    /// When <paramref name="type"/>'s accessors only read and write <paramref name="member"/> (already named like
    /// the property), they can simply go: their calls use the member. Null when that works, else why not.
    /// </summary>
    private static async Task<string?> AliasAsync(Family family, INamedTypeSymbol type, ISymbol member)
    {
        var getter = family.Getters.FirstOrDefault(candidate => Id(candidate.Method.ContainingType) == Id(type));
        var setter = family.Setters.FirstOrDefault(candidate => Id(candidate.Method.ContainingType) == Id(type));

        if (getter is null)
        {
            return "in another type of the hierarchy";
        }

        var (memberType, readable, writable) = member switch
        {
            IFieldSymbol field => (field.Type, field.DeclaredAccessibility, field.IsReadOnly || field.IsConst ? (Accessibility?)null : field.DeclaredAccessibility),
            IPropertySymbol property when property.GetMethod is not null => (property.Type, property.GetMethod.DeclaredAccessibility, property.SetMethod is { IsInitOnly: false } set ? set.DeclaredAccessibility : (Accessibility?)null),
            _ => ((ITypeSymbol?)null, Accessibility.NotApplicable, (Accessibility?)null),
        };

        if (memberType is null || !SymbolEqualityComparer.Default.Equals(memberType, getter.Method.ReturnType) || member.IsStatic != getter.Method.IsStatic)
        {
            return "of another kind or type";
        }

        if (Rank(readable) < Rank(getter.Method.DeclaredAccessibility) || setter is not null && (writable is null || Rank(writable.Value) < Rank(setter.Method.DeclaredAccessibility)))
        {
            return "less visible than its accessors";
        }

        var single = family.Getters.Count == 1 && !getter.Method.IsVirtual && !getter.Method.IsAbstract && !getter.Method.IsOverride;
        var implementsInterface = member is IPropertySymbol && readable == Accessibility.Public && !getter.Method.IsVirtual && !getter.Method.IsOverride
            && family.Getters.Any(candidate => candidate.Method.ContainingType.TypeKind == TypeKind.Interface)
            && (setter is null || writable == Accessibility.Public);

        if (!single && !implementsInterface)
        {
            return "the accessors are virtual or overridden";
        }

        if (!await ReadsAsync(getter, member) || setter is not null && !await WritesAsync(setter, member))
        {
            return "the accessors do more than read and write it";
        }

        family.Aliases.Add(Id(getter.Method));
        family.AliasMembers.Add(Id(member));

        if (setter is not null)
        {
            family.Aliases.Add(Id(setter.Method));
        }

        return null;
    }

    private static async Task<bool> ReadsAsync(Accessor getter, ISymbol member)
    {
        var expression = getter.Syntax.ExpressionBody?.Expression ?? (getter.Syntax.Body?.Statements is [ReturnStatementSyntax { Expression: { } returned }] ? returned : null);

        if (expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }))
        {
            return false;
        }

        var model = (await getter.Document.GetSemanticModelAsync())!;

        return model.GetSymbolInfo(expression).Symbol is { } bound && Id(bound) == Id(member);
    }

    private static async Task<bool> WritesAsync(Accessor setter, ISymbol member)
    {
        var statement = setter.Syntax.ExpressionBody?.Expression ?? (setter.Syntax.Body?.Statements is [ExpressionStatementSyntax { Expression: { } only }] ? only : null);

        if (statement is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment)
        {
            return false;
        }

        var model = (await setter.Document.GetSemanticModelAsync())!;

        return model.GetSymbolInfo(assignment.Left).Symbol is { } target && Id(target) == Id(member)
            && model.GetSymbolInfo(assignment.Right).Symbol is IParameterSymbol parameter && SymbolEqualityComparer.Default.Equals(parameter, setter.Method.Parameters[0]);
    }

    /// <summary>
    /// The property's own type, named like it (<c>Font Font</c>): C# tells them apart (a type name looks up only
    /// types, and <c>Font.Member</c> works either way), so it doesn't conflict.
    /// </summary>
    private static bool IsPropertyType(ISymbol symbol, Accessor getter) =>
        symbol is ITypeSymbol type && type.OriginalDefinition.ToDisplayString() == getter.Method.ReturnType.OriginalDefinition.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();

    private static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (Id(current.OriginalDefinition) == Id(baseType.OriginalDefinition))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The accessor's declaration in the rewritten file (found by type, name and arity).</summary>
    private static MethodDeclarationSyntax Find(SyntaxNode root, Accessor accessor)
    {
        var typeName = accessor.Method.ContainingType.Name;
        var matches = root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Where(method => method.Identifier.ValueText == accessor.Method.Name && method.ParameterList.Parameters.Count == accessor.Method.Parameters.Length
                && method.Parent is BaseTypeDeclarationSyntax type && type.Identifier.ValueText == typeName
                && (accessor.Method.MethodKind != MethodKind.ExplicitInterfaceImplementation) == (method.ExplicitInterfaceSpecifier is null))
            .ToList();

        return matches.Count == 1 ? matches[0] : throw new InvalidOperationException($"{typeName}.{accessor.Method.Name}: {matches.Count} declarations after the reference pass");
    }

    private static string PropertyText(Family family, Accessor getter, MethodDeclarationSyntax syntax, Accessor? setter, MethodDeclarationSyntax? setterSyntax,
        SourceText source, string endOfLine)
    {
        var indent = Indentation(source, syntax.SpanStart);
        var modifiers = syntax.Modifiers.Count > 0 ? $"{syntax.Modifiers} " : "";
        var header = $"{modifiers}{syntax.ReturnType} {syntax.ExplicitInterfaceSpecifier?.ToString() ?? ""}{family.PropertyName}";
        var expression = syntax.ExpressionBody?.Expression ?? (syntax.Body?.Statements.FirstOrDefault() as ReturnStatementSyntax)?.Expression;
        var bodiless = expression is null;

        // The getter's documentation, or the setter's when the getter has none (added before the property).
        var documentation = "";

        if (setterSyntax is not null && !HasDocumentation(syntax) && HasDocumentation(setterSyntax))
        {
            documentation = DocumentationText(setterSyntax, indent);
        }

        if (setterSyntax is null)
        {
            return bodiless ? $"{documentation}{header} {{ get; }}" : $"{documentation}{header} => {expression!.ToFullString().Trim()};";
        }

        var setterAccess = AccessorModifier(setter!.Method.DeclaredAccessibility, getter.Method.DeclaredAccessibility, setterSyntax);
        var inner = $"{indent}    ";
        var text = new StringBuilder();
        text.Append(documentation).Append(header).Append(endOfLine).Append(indent).Append('{').Append(endOfLine);

        if (bodiless)
        {
            text.Append(inner).Append("get;").Append(endOfLine).Append(inner).Append(setterAccess).Append("set;").Append(endOfLine);
        }
        else
        {
            text.Append(inner).Append("get => ").Append(expression!.ToFullString().Trim()).Append(';').Append(endOfLine);
            text.Append(inner).Append(setterAccess).Append("set");

            if (setterSyntax.ExpressionBody is { } arrow)
            {
                text.Append(" => ").Append(arrow.Expression.ToFullString().Trim()).Append(';').Append(endOfLine);
            }
            else
            {
                text.Append(endOfLine);
                var block = setterSyntax.Body!.ToFullString().TrimEnd();
                var lines = block.Replace("\r\n", "\n").Split('\n');

                // The block's own lines, four spaces deeper (its first line is the opening brace).
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = i == 0 ? $"{indent}{lines[i].TrimStart()}" : lines[i];
                    text.Append(line.Length > 0 ? $"    {line}" : line).Append(endOfLine);
                }
            }
        }

        text.Append(indent).Append('}');

        return text.ToString();
    }

    private static string AccessorModifier(Accessibility setter, Accessibility getter, MethodDeclarationSyntax setterSyntax)
    {
        if (setter == getter)
        {
            return "";
        }

        var words = setterSyntax.Modifiers.Where(modifier => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.PrivateKeyword
            or SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword).Select(modifier => modifier.Text);

        return $"{string.Join(" ", words)} ";
    }

    private static bool HasDocumentation(MethodDeclarationSyntax syntax) =>
        syntax.GetLeadingTrivia().Any(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia));

    private static string DocumentationText(MethodDeclarationSyntax syntax, string indent)
    {
        var text = new StringBuilder();

        foreach (var trivia in syntax.GetLeadingTrivia().Where(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)))
        {
            text.Append(trivia.ToFullString().TrimStart()).Append(indent);
        }

        return text.ToString();
    }

    private static string Indentation(SourceText source, int position)
    {
        var line = source.Lines.GetLineFromPosition(position);
        var text = source.ToString(TextSpan.FromBounds(line.Start, position));

        return text.Length - text.TrimStart().Length == text.Length ? text : "";
    }
}
