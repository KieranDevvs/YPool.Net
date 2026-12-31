using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.ProofTranslator;

/// <summary>
/// Translates the kernel (static functions over plain structs, src/Common/Pool/Kernel) to Dafny, for the proofs.
/// <para>Every C# function becomes a Dafny function with the same meaning, so a proof about one is about the other. Whole
/// numbers become mathematical ones, and every operation that could leave its type's range, divide by zero or shift too
/// far becomes a call that requires that it doesn't: Dafny refuses the translation until that is proved. What this doesn't
/// know, it refuses (<see cref="NotInSubset"/>): it never guesses.</para>
/// <para>Comments starting <c>//@</c> are passed on: <c>requires</c>, <c>ensures</c>, <c>decreases</c> before a method, <c>invariant</c>,
/// <c>decreases</c> and <c>ensures</c> before a loop. <c>opaque</c> before a method keeps its body out of proofs that don't ask for it.</para>
/// </summary>
public sealed class Translator
{
    private static readonly HashSet<string> Reserved =
    [
        "abstract", "allocated", "as", "assert", "assume", "bool", "break", "by", "calc", "case", "char", "class", "codatatype", "const", "constructor",
        "continue", "datatype", "decreases", "else", "ensures", "exists", "expect", "export", "extends", "false", "forall", "fresh", "function", "ghost",
        "if", "imap", "import", "in", "include", "int", "invariant", "is", "iset", "iterator", "label", "lemma", "map", "match", "method", "modifies",
        "modify", "module", "multiset", "nameonly", "nat", "new", "newtype", "null", "object", "old", "opaque", "opened", "ORDINAL", "predicate", "print",
        "reads", "real", "refines", "requires", "return", "returns", "reveal", "seq", "set", "static", "string", "then", "this", "trait", "true", "twostate",
        "type", "unchanged", "var", "while", "yield", "yields",
    ];

    private readonly CSharpCompilation _compilation;
    private readonly StringBuilder _types = new();
    private readonly Dictionary<string, StringBuilder> _modules = [];
    private readonly Dictionary<string, HashSet<string>> _uses = [];
    private SemanticModel _model = null!;
    private string _module = "";

    // The method being translated.
    private string _method = "";
    private string _resultType = "";
    private List<IParameterSymbol> _outputs = [];
    private bool _returnsValue;
    private int _loops;
    private List<string> _lifted = [];

    /// <summary>The kernel's static classes: a module that only names one in an annotation imports it too.</summary>
    private List<string> _classes = [];

    public Translator(CSharpCompilation compilation) => _compilation = compilation;

    public static Exception NotInSubset(SyntaxNode node, string why)
    {
        var at = node.GetLocation().GetLineSpan();
        return new InvalidOperationException($"{Path.GetFileName(at.Path)}({at.StartLinePosition.Line + 1}): {why}: {node.ToString().Split('\n')[0].Trim()}");
    }

    public string Translate()
    {
        _classes = [.. _compilation.SyntaxTrees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()).Select(@class => @class.Identifier.Text)];

        foreach (var tree in _compilation.SyntaxTrees)
        {
            _model = _compilation.GetSemanticModel(tree);

            foreach (var type in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
            {
                switch (type)
                {
                    case EnumDeclarationSyntax @enum:
                        TranslateEnum(@enum);
                        break;
                    case RecordDeclarationSyntax record when record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword):
                        TranslateRecord(record);
                        break;
                    case StructDeclarationSyntax @struct when IsInlineArray(_model.GetDeclaredSymbol(@struct)!, out var length):
                        var item = ((FieldDeclarationSyntax)@struct.Members.Single()).Declaration.Type;
                        _types.Append($"\n  type {@struct.Identifier.Text} = items: seq<{TypeName(_model.GetTypeInfo(item).Type!, @struct)}> | |items| == {length} witness *\n");
                        break;
                    case ClassDeclarationSyntax @class when @class.Modifiers.Any(SyntaxKind.StaticKeyword):
                        TranslateClass(@class);
                        break;
                    default:
                        throw NotInSubset(type, "only enums, record structs, inline arrays and static classes");
                }
            }
        }

        var output = new StringBuilder();
        output.Append("// Made from the C# kernel by YPool.ProofTranslator (README.md says how). Don't edit: change the C# and run it again.\n");
        output.Append("include \"Arithmetic.dfy\"\n");
        output.Append(Prelude);
        output.Append("\nmodule KernelTypes {\n  import opened CSharp\n").Append(_types).Append("}\n");
        var done = new HashSet<string>();

        while (done.Count < _modules.Count)
        {
            var next = _modules.Keys.Where(name => !done.Contains(name) && _uses[name].All(done.Contains)).Order(StringComparer.Ordinal).FirstOrDefault()
                ?? throw new InvalidOperationException($"The kernel's classes call each other in a circle: {string.Join(", ", _modules.Keys.Except(done))}");
            output.Append("\nmodule ").Append(next).Append(" {\n  import opened CSharp\n  import opened Arithmetic\n  import opened KernelTypes\n");

            foreach (var used in _uses[next].Order(StringComparer.Ordinal))
            {
                output.Append("  import ").Append(used).Append('\n');
            }

            output.Append(_modules[next]).Append("}\n");
            done.Add(next);
        }

        return output.ToString();
    }

    private void TranslateEnum(EnumDeclarationSyntax @enum)
    {
        var symbol = _model.GetDeclaredSymbol(@enum)!;
        var members = symbol.GetMembers().OfType<IFieldSymbol>().ToList();

        if (members.Select(member => member.ConstantValue).Distinct().Count() != members.Count)
        {
            throw NotInSubset(@enum, "an enum with two names for one value");
        }

        _types.Append($"\n  datatype {symbol.Name} = {string.Join(" | ", members.Select(member => Name(member.Name)))}\n");
        _types.Append($"  function {symbol.Name}_ToInt(value: {symbol.Name}): int32 {{\n    match value\n");

        foreach (var member in members)
        {
            _types.Append($"    case {Name(member.Name)} => {Convert.ToInt64(member.ConstantValue, CultureInfo.InvariantCulture)}\n");
        }

        _types.Append("  }\n");
    }

    private void TranslateRecord(RecordDeclarationSyntax record)
    {
        var symbol = _model.GetDeclaredSymbol(record)!;

        if (record.ParameterList is null || record.Members.Any(member => member is not PropertyDeclarationSyntax { ExpressionBody: not null }))
        {
            throw NotInSubset(record, "a record struct has its values in its header and nothing else but computed properties");
        }

        var fields = record.ParameterList.Parameters.Select(parameter => $"{Name(parameter.Identifier.Text)}: {TypeName(_model.GetTypeInfo(parameter.Type!).Type!, parameter)}");
        _types.Append($"\n  datatype {symbol.Name} = {symbol.Name}({string.Join(", ", fields)})");
        var properties = record.Members.OfType<PropertyDeclarationSyntax>().ToList();

        if (properties.Count == 0)
        {
            _types.Append('\n');
            return;
        }

        _types.Append(" {\n");

        foreach (var property in properties)
        {
            foreach (var line in Annotations(property))
            {
                throw NotInSubset(property, $"annotations on a property: {line}");
            }

            _types.Append($"    function {Name(property.Identifier.Text)}(): {TypeName(_model.GetTypeInfo(property.Type).Type!, property)} {{ {Expression(property.ExpressionBody!.Expression)} }}\n");
        }

        _types.Append("  }\n");
    }

    private void TranslateClass(ClassDeclarationSyntax @class)
    {
        _module = _model.GetDeclaredSymbol(@class)!.Name;
        _modules[_module] = new StringBuilder();
        _uses[_module] = [];

        foreach (var member in @class.Members)
        {
            switch (member)
            {
                case FieldDeclarationSyntax field:
                    foreach (var variable in field.Declaration.Variables)
                    {
                        var symbol = (IFieldSymbol)_model.GetDeclaredSymbol(variable)!;

                        if (!symbol.IsConst && !(symbol.IsStatic && symbol.IsReadOnly))
                        {
                            throw NotInSubset(field, "a value that can change");
                        }

                        var value = symbol.IsConst ? Literal(symbol.ConstantValue, symbol.Type, field) : Expression(variable.Initializer!.Value);
                        _modules[_module].Append($"\n  const {Name(symbol.Name)}: {TypeName(symbol.Type, field)} := {value}\n");
                    }

                    break;
                case PropertyDeclarationSyntax { ExpressionBody: { } body } property when IsTable(_model.GetTypeInfo(property.Type).Type!, out var element):
                    if (body.Expression is not CollectionExpressionSyntax table)
                    {
                        throw NotInSubset(property, "a table is a list of numbers");
                    }

                    // As a function that halves its way to the number asked for: the proof tool can go through that, not through a long list.
                    var items = table.Elements.Select(item => Expression(((ExpressionElementSyntax)item).Expression)).ToList();
                    _modules[_module].Append($"\n  function {Name(property.Identifier.Text)}(place: int): {TypeName(element!, property)}\n    requires 0 <= place < {items.Count}\n  {{\n{Halves(items, 0, items.Count, 4)}\n  }}\n");
                    break;
                case MethodDeclarationSyntax method:
                    TranslateMethod(method);
                    break;
                default:
                    throw NotInSubset(member, "only constants, tables and methods");
            }
        }
    }

    private static string Halves(List<string> items, int from, int to, int by)
    {
        var middle = (from + to) / 2;
        var space = new string(' ', by);

        return to - from == 1 ? $"{space}{items[from]}" : $"{space}if place < {middle} then\n{Halves(items, from, middle, by + 2)}\n{space}else\n{Halves(items, middle, to, by + 2)}";
    }

    private void TranslateMethod(MethodDeclarationSyntax method)
    {
        var symbol = _model.GetDeclaredSymbol(method)!;

        if (symbol.IsGenericMethod || symbol.IsAsync || !symbol.IsStatic)
        {
            throw NotInSubset(method, "only plain static methods");
        }

        _method = Name(symbol.Name);
        _loops = 0;
        _lifted = [];
        _outputs = symbol.Parameters.Where(parameter => parameter.RefKind == RefKind.Ref).ToList();
        _returnsValue = !symbol.ReturnsVoid;

        if (symbol.Parameters.Any(parameter => parameter.RefKind == RefKind.Out) || (!_returnsValue && _outputs.Count == 0))
        {
            throw NotInSubset(method, "a method gives a value back, or changes a ref one");
        }

        var results = new List<string>();

        if (_returnsValue)
        {
            results.Add(TypeName(symbol.ReturnType, method));
        }

        results.AddRange(_outputs.Select(output => TypeName(output.Type, method)));
        _resultType = Tuple(results);
        var scope = symbol.Parameters.Select(parameter => (parameter.Name, TypeName(parameter.Type, method))).ToList();
        string body;

        if (method.ExpressionBody is not null)
        {
            body = Return(method.ExpressionBody.Expression);
        }
        else
        {
            body = Statements([.. method.Body!.Statements], new Scope(scope, null, null), () => End(method));
        }

        var text = _modules[_module];

        foreach (var lifted in _lifted)
        {
            text.Append(lifted);
        }

        AppendFunction(text, _method, scope, Annotations(method), body);
    }

    private static bool IsGhost(string annotation) =>
        annotation.StartsWith("ghost ", StringComparison.Ordinal)
        || annotation.StartsWith("opaque ghost ", StringComparison.Ordinal)
        || annotation.StartsWith("lemma ", StringComparison.Ordinal);

    private void AppendFunction(StringBuilder text, string name, List<(string Name, string Type)> parameters, List<string> annotations, string body)
    {
        // Definitions for the proofs alone, a line each, go into the module as they are.
        foreach (var ghost in annotations.Where(IsGhost).ToList())
        {
            text.Append("\n  ").Append(ghost).Append('\n');
        }

        foreach (var used in _classes.Where(used => used != _module && annotations.Any(annotation => Regex.IsMatch(annotation, $@"\b{used}\."))))
        {
            _uses[_module].Add(used);
        }

        annotations.RemoveAll(IsGhost);
        var hints = Hints(annotations);
        text.Append($"\n  {(annotations.Remove("opaque") ? "opaque " : "")}function {(annotations.Remove("isolate") ? "{:isolate_assertions} " : "")}{name}({string.Join(", ", parameters.Select(parameter => $"{Name(parameter.Name)}: {parameter.Type}"))}): (result: {_resultType})\n");

        foreach (var annotation in annotations)
        {
            text.Append("    ").Append(annotation.StartsWith("invariant ", StringComparison.Ordinal) ? $"requires {annotation["invariant ".Length..]}" : annotation).Append('\n');
        }

        text.Append("  {\n").Append(Indent($"{hints}{body}", 4)).Append("\n  }\n");
    }

    /// <summary>Takes the hints out of the annotations: <c>by Lemma(...)</c>, <c>reveal ...</c>, <c>hide ...</c> and <c>assert ...</c>, facts for the proof that change nothing.</summary>
    private static string Hints(List<string> annotations)
    {
        var hints = annotations.Where(annotation => annotation.StartsWith("by ", StringComparison.Ordinal) || annotation.StartsWith("assert ", StringComparison.Ordinal)
            || annotation.StartsWith("reveal ", StringComparison.Ordinal) || annotation.StartsWith("hide ", StringComparison.Ordinal)).ToList();
        annotations.RemoveAll(hints.Contains);

        return string.Concat(hints.Select(hint => $"{(hint.StartsWith("by ", StringComparison.Ordinal) ? hint["by ".Length..] : hint)};\n"));
    }

    /// <summary>What is in scope, and where <c>break</c> and <c>continue</c> go.</summary>
    private sealed record Scope(List<(string Name, string Type)> Variables, Func<string>? Break, Func<string>? Continue)
    {
        public Scope With(string name, string type) => this with { Variables = [.. Variables.Where(variable => variable.Name != name), (name, type)] };
    }

    private string End(SyntaxNode method) => _returnsValue
        ? throw NotInSubset(method, "a path that gives nothing back")
        : Tuple(_outputs.Select(output => Name(output.Name)).ToList());

    private string Return(ExpressionSyntax? value)
    {
        var results = new List<string>();
        var before = "";

        if (value is not null && CallsWithRef(value, out var call))
        {
            // return F(ref x): the result and what it left in x.
            before = $"{CallWithRef(call!, "returned")}\n";
            results.Add("returned");
        }
        else if (value is not null)
        {
            results.Add(Expression(value));
        }

        results.AddRange(_outputs.Select(output => Name(output.Name)));

        return $"{before}{Tuple(results)}";
    }

    /// <summary>The statements, as one expression; <paramref name="rest"/> is what follows them.</summary>
    private string Statements(IReadOnlyList<StatementSyntax> statements, Scope scope, Func<string> rest)
    {
        if (statements.Count == 0)
        {
            return rest();
        }

        var statement = statements[0];
        var hints = statement is WhileStatementSyntax or ForStatementSyntax or BlockSyntax ? "" : Hints(Annotations(statement));

        return $"{hints}{Statement(statement, [.. statements.Skip(1)], scope, rest)}";
    }

    private string Statement(StatementSyntax statement, IReadOnlyList<StatementSyntax> after, Scope scope, Func<string> rest)
    {
        switch (statement)
        {
            case BlockSyntax block:
                // C# has no two locals of one name where both could be meant, so a block's need no hiding after it.
                return Statements([.. block.Statements, .. after], scope, rest);
            case ReturnStatementSyntax @return:
                return Return(@return.Expression);
            case BreakStatementSyntax:
                return (scope.Break ?? throw NotInSubset(statement, "break outside a loop"))();
            case ContinueStatementSyntax:
                return (scope.Continue ?? throw NotInSubset(statement, "continue outside a loop"))();
            case LocalDeclarationStatementSyntax local:
            {
                var lines = new StringBuilder();

                foreach (var variable in local.Declaration.Variables)
                {
                    var type = ((ILocalSymbol)_model.GetDeclaredSymbol(variable)!).Type;
                    var value = variable.Initializer?.Value ?? throw NotInSubset(local, "a local with no first value");
                    lines.Append(Assign(Name(variable.Identifier.Text), value));
                    scope = scope.With(variable.Identifier.Text, TypeName(type, local));
                }

                return $"{lines}{Statements(after, scope, rest)}";
            }

            case ExpressionStatementSyntax { Expression: var expression }:
                return $"{Effect(expression, ref scope)}{Statements(after, scope, rest)}";
            case IfStatementSyntax @if:
            {
                var condition = Expression(@if.Condition);
                IReadOnlyList<StatementSyntax> then = [@if.Statement];
                IReadOnlyList<StatementSyntax> otherwise = @if.Else is null ? [] : [@if.Else.Statement];

                if (!Leaves(@if.Statement) && (@if.Else is null || !Leaves(@if.Else.Statement)))
                {
                    // Neither way leaves: the values it changes, then what follows once.
                    var changed = Changed(@if).Where(name => scope.Variables.Any(variable => variable.Name == name)).Select(Name).ToList();

                    if (changed.Count == 0)
                    {
                        throw NotInSubset(@if, "an if that does nothing");
                    }

                    var values = Tuple(changed);
                    var first = Statements(then, scope, () => values);
                    var second = Statements(otherwise, scope, () => values);

                    return $"var {values} :=\n  if {condition} then\n{Indent(first, 4)}\n  else\n{Indent(second, 4)};\n{Statements(after, scope, rest)}";
                }

                var both = scope;

                return $"if {condition} then\n{Indent(Statements([.. then, .. after], both, rest), 2)}\nelse\n{Indent(Statements([.. otherwise, .. after], both, rest), 2)}";
            }

            case WhileStatementSyntax @while:
                return Loop(@while, @while.Condition, [@while.Statement], [], scope, () => Statements(after, scope, rest), after);
            case ForStatementSyntax @for:
            {
                var lines = new StringBuilder();

                if (@for.Declaration is not null)
                {
                    foreach (var variable in @for.Declaration.Variables)
                    {
                        lines.Append(Assign(Name(variable.Identifier.Text), variable.Initializer!.Value));
                        scope = scope.With(variable.Identifier.Text, TypeName(((ILocalSymbol)_model.GetDeclaredSymbol(variable)!).Type, @for));
                    }
                }

                var inner = scope;

                return $"{lines}{(Loop(@for, @for.Condition ?? throw NotInSubset(@for, "a loop with no end"), [@for.Statement], [.. @for.Incrementors], inner, () => Statements(after, inner, rest), after))}";
            }

            case EmptyStatementSyntax:
                return Statements(after, scope, rest);
            default:
                throw NotInSubset(statement, "a statement the proofs don't know");
        }
    }

    /// <summary>A loop is a function that calls itself for the next time round, and goes on with what follows it at the end.</summary>
    private string Loop(StatementSyntax loop, ExpressionSyntax condition, IReadOnlyList<StatementSyntax> body, IReadOnlyList<ExpressionSyntax> step, Scope scope, Func<string> rest, IReadOnlyList<StatementSyntax> after)
    {
        var name = $"{_method}_Loop{++_loops}";
        var parameters = scope.Variables.ToList();
        var call = $"{name}({string.Join(", ", parameters.Select(parameter => Name(parameter.Name)))})";

        string Next()
        {
            var inner = scope;
            var lines = string.Concat(step.Select(expression => Effect(expression, ref inner)));

            return $"{lines}{call}";
        }

        var again = Statements(body, scope with { Break = rest, Continue = Next }, Next);
        var text = new StringBuilder();
        AppendFunction(text, name, parameters, Annotations(loop), $"if {Expression(condition)} then\n{Indent(again, 2)}\nelse\n{Indent(rest(), 2)}");
        _lifted.Add(text.ToString());

        return call;
    }

    /// <summary>Whether a statement can return, or leave or restart the loop it is in, or is a loop itself.</summary>
    private static bool Leaves(StatementSyntax statement) => statement.DescendantNodesAndSelf().Any(node =>
        node is ReturnStatementSyntax or BreakStatementSyntax or ContinueStatementSyntax or WhileStatementSyntax or ForStatementSyntax);

    private static List<string> Changed(StatementSyntax statement)
    {
        var names = new List<string>();

        void Add(ExpressionSyntax target)
        {
            switch (target)
            {
                case IdentifierNameSyntax identifier:
                    if (!names.Contains(identifier.Identifier.Text))
                    {
                        names.Add(identifier.Identifier.Text);
                    }

                    break;
                case TupleExpressionSyntax tuple:
                    foreach (var argument in tuple.Arguments)
                    {
                        Add(argument.Expression);
                    }

                    break;
                case ElementAccessExpressionSyntax element:
                    Add(element.Expression);
                    break;
                case DeclarationExpressionSyntax:
                    break;
                default:
                    throw NotInSubset(target, "a place to put a value the proofs don't know");
            }
        }

        foreach (var node in statement.DescendantNodesAndSelf())
        {
            switch (node)
            {
                case AssignmentExpressionSyntax assignment:
                    if (assignment.Parent is not InitializerExpressionSyntax)
                    {
                        Add(assignment.Left);
                    }

                    break;
                case PostfixUnaryExpressionSyntax postfix when !postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression):
                    Add(postfix.Operand);
                    break;
                case PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression):
                    Add(prefix.Operand);
                    break;
                case ArgumentSyntax argument when argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword):
                    Add(argument.Expression);
                    break;
            }
        }

        return names;
    }

    private string Assign(string target, ExpressionSyntax value) => CallsWithRef(value, out var call)
        ? $"{CallWithRef(call!, target)}\n"
        : $"var {target} := {Expression(value)};\n";

    /// <summary>An expression used for what it changes.</summary>
    private string Effect(ExpressionSyntax expression, ref Scope scope)
    {
        switch (expression)
        {
            case AssignmentExpressionSyntax { Left: TupleExpressionSyntax tuple } assignment when assignment.IsKind(SyntaxKind.SimpleAssignmentExpression):
            {
                var names = new List<string>();

                foreach (var argument in tuple.Arguments)
                {
                    names.Add(argument.Expression switch
                    {
                        IdentifierNameSyntax identifier => Name(identifier.Identifier.Text),
                        DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax single } => Name(single.Identifier.Text),
                        _ => throw NotInSubset(argument, "a tuple of plain names only"),
                    });
                }

                scope = AddDeclared(assignment.Left, scope);

                return Assign(Tuple(names), assignment.Right);
            }

            case AssignmentExpressionSyntax { Left: DeclarationExpressionSyntax { Designation: ParenthesizedVariableDesignationSyntax designation } } assignment:
            {
                var names = designation.Variables.Select(variable => variable is SingleVariableDesignationSyntax single ? Name(single.Identifier.Text) : "_").ToList();
                scope = AddDeclared(assignment.Left, scope);

                return Assign(Tuple(names), assignment.Right);
            }

            case AssignmentExpressionSyntax assignment:
            {
                var type = _model.GetTypeInfo(assignment.Left).Type!;
                var value = assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                    ? null
                    : Operation(assignment, OperatorOf(assignment), Expression(assignment.Left), Expression(assignment.Right), type, _model.GetTypeInfo(assignment.Right).Type!);

                return Store(assignment.Left, value, assignment.Right);
            }

            case PostfixUnaryExpressionSyntax postfix:
                return Store(postfix.Operand, Operation(postfix, postfix.IsKind(SyntaxKind.PostIncrementExpression) ? "+" : "-", Expression(postfix.Operand), "1", _model.GetTypeInfo(postfix.Operand).Type!, null), null);
            case PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression):
                return Store(prefix.Operand, Operation(prefix, prefix.IsKind(SyntaxKind.PreIncrementExpression) ? "+" : "-", Expression(prefix.Operand), "1", _model.GetTypeInfo(prefix.Operand).Type!, null), null);
            case InvocationExpressionSyntax invocation when CallsWithRef(invocation, out _):
                return $"{CallWithRef(invocation, null)}\n";
            default:
                throw NotInSubset(expression, "an expression used as a statement");
        }
    }

    private Scope AddDeclared(ExpressionSyntax left, Scope scope)
    {
        foreach (var single in left.DescendantNodesAndSelf().OfType<SingleVariableDesignationSyntax>())
        {
            scope = scope.With(single.Identifier.Text, TypeName(((ILocalSymbol)_model.GetDeclaredSymbol(single)!).Type, left));
        }

        return scope;
    }

    private string Store(ExpressionSyntax target, string? value, ExpressionSyntax? source)
    {
        switch (target)
        {
            case IdentifierNameSyntax identifier:
                return value is null ? Assign(Name(identifier.Identifier.Text), source!) : $"var {Name(identifier.Identifier.Text)} := {value};\n";
            case ElementAccessExpressionSyntax { Expression: IdentifierNameSyntax array } element:
                var name = Name(array.Identifier.Text);
                return $"var {name} := {name}[{Expression(element.ArgumentList.Arguments[0].Expression)} := {value ?? Expression(source!)}];\n";
            default:
                throw NotInSubset(target, "a place to put a value the proofs don't know");
        }
    }

    private bool CallsWithRef(ExpressionSyntax expression, out InvocationExpressionSyntax? call)
    {
        call = expression as InvocationExpressionSyntax;
        return call is not null && call.ArgumentList.Arguments.Any(argument => argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword));
    }

    private string CallWithRef(InvocationExpressionSyntax call, string? target)
    {
        var symbol = (IMethodSymbol)_model.GetSymbolInfo(call).Symbol!;
        var names = new List<string>();

        if (!symbol.ReturnsVoid)
        {
            names.Add(target ?? "_");
        }

        foreach (var argument in call.ArgumentList.Arguments.Where(argument => argument.RefKindKeyword.IsKind(SyntaxKind.RefKeyword)))
        {
            names.Add(argument.Expression is IdentifierNameSyntax identifier ? Name(identifier.Identifier.Text) : throw NotInSubset(argument, "ref to a plain name only"));
        }

        return $"var {Tuple(names)} := {Invocation(call, true)};";
    }

    private string Expression(ExpressionSyntax expression)
    {
        // A constant is its value, whatever its form (int.MaxValue, 1 << 16, a const of another class).
        var constant = _model.GetConstantValue(expression);
        var type = _model.GetTypeInfo(expression).Type;

        if (constant.HasValue && type is not null && expression is not IdentifierNameSyntax)
        {
            return Literal(constant.Value, type, expression);
        }

        var converted = _model.GetTypeInfo(expression).ConvertedType;
        var text = Bare(expression);

        // int to long says nothing new in whole numbers; int to uint or the like isn't implicit in C#.
        if (type is not null && converted is not null && !SymbolEqualityComparer.Default.Equals(type, converted) && !(IsWhole(type) && IsWhole(converted)) && !type.IsTupleType
            && !IsTable(converted, out _))
        {
            throw NotInSubset(expression, $"an implicit conversion from {type} to {converted}");
        }

        return text;
    }

    private string Bare(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return $"({Expression(parenthesized.Expression)})";
            case IdentifierNameSyntax identifier:
                return Identifier(identifier, _model.GetSymbolInfo(identifier).Symbol!);
            case LiteralExpressionSyntax nothing when nothing.IsKind(SyntaxKind.DefaultLiteralExpression):
                return Default(_model.GetTypeInfo(expression).ConvertedType!, expression);
            case LiteralExpressionSyntax literal:
                return Literal(literal.Token.Value, _model.GetTypeInfo(literal).Type!, literal);
            case BinaryExpressionSyntax binary:
                return Operation(binary, OperatorOf(binary), Expression(binary.Left), Expression(binary.Right), _model.GetTypeInfo(binary).Type!, _model.GetTypeInfo(binary.Right).Type, _model.GetTypeInfo(binary.Left).Type);
            case PrefixUnaryExpressionSyntax prefix:
                var operand = Expression(prefix.Operand);
                var kind = _model.GetTypeInfo(prefix).Type!;
                return prefix.Kind() switch
                {
                    SyntaxKind.LogicalNotExpression => $"!({operand})",
                    SyntaxKind.UnaryMinusExpression when IsWhole(kind) => $"Neg{Bits(kind)}({operand})",
                    SyntaxKind.BitwiseNotExpression when kind.SpecialType == SpecialType.System_UInt32 => $"!({operand})",
                    _ => throw NotInSubset(prefix, "an operator the proofs don't know"),
                };
            case ConditionalExpressionSyntax conditional:
                return $"(if {Expression(conditional.Condition)} then {Expression(conditional.WhenTrue)} else {Expression(conditional.WhenFalse)})";
            case CastExpressionSyntax cast:
                return Cast(cast);
            case DefaultExpressionSyntax:
                return Default(_model.GetTypeInfo(expression).ConvertedType!, expression);
            case MemberAccessExpressionSyntax member:
                return Member(member);
            case InvocationExpressionSyntax invocation:
                return Invocation(invocation, false);
            case ObjectCreationExpressionSyntax creation when _model.GetTypeInfo(creation).Type is INamedTypeSymbol { IsRecord: true } created:
                return Construct(creation, created, creation.ArgumentList!);
            case ImplicitObjectCreationExpressionSyntax creation when _model.GetTypeInfo(creation).Type is INamedTypeSymbol { IsRecord: true } created:
                return Construct(creation, created, creation.ArgumentList);
            case WithExpressionSyntax with:
                var updates = with.Initializer.Expressions.Cast<AssignmentExpressionSyntax>().Select(assignment => $"{Name(((IdentifierNameSyntax)assignment.Left).Identifier.Text)} := {Expression(assignment.Right)}");
                return $"{Expression(with.Expression)}.({string.Join(", ", updates)})";
            case TupleExpressionSyntax tuple:
                return Tuple(tuple.Arguments.Select(argument => Expression(argument.Expression)).ToList());
            case ElementAccessExpressionSyntax { Expression: var list } number when _model.GetSymbolInfo(list).Symbol is IPropertySymbol { IsStatic: true } property && IsTable(property.Type, out _):
                return $"{Qualified(property)}({Expression(number.ArgumentList.Arguments[0].Expression)})";
            case ElementAccessExpressionSyntax element:
                return $"{Expression(element.Expression)}[{Expression(element.ArgumentList.Arguments[0].Expression)}]";
            case SwitchExpressionSyntax @switch:
                return Switch(@switch);
            default:
                throw NotInSubset(expression, "an expression the proofs don't know");
        }
    }

    private string Switch(SwitchExpressionSyntax @switch)
    {
        var value = Expression(@switch.GoverningExpression);
        var text = new StringBuilder("(");

        for (var i = 0; i < @switch.Arms.Count; i++)
        {
            var arm = @switch.Arms[i];
            var result = Expression(arm.Expression);

            if (arm.WhenClause is not null)
            {
                throw NotInSubset(arm, "a switch arm with a when");
            }

            if (arm.Pattern is DiscardPatternSyntax)
            {
                return i == @switch.Arms.Count - 1 ? text.Append(result).Append(')').ToString() : throw NotInSubset(arm, "the arm for the rest comes last");
            }

            text.Append($"if {Pattern(value, arm.Pattern)} then {result} else ");
        }

        throw NotInSubset(@switch, "a switch needs an arm for the rest");
    }

    private string Pattern(string value, PatternSyntax pattern) => pattern switch
    {
        ConstantPatternSyntax constant => $"{value} == {Expression(constant.Expression)}",
        BinaryPatternSyntax binary when binary.IsKind(SyntaxKind.OrPattern) => $"({Pattern(value, binary.Left)} || {Pattern(value, binary.Right)})",
        _ => throw NotInSubset(pattern, "a pattern the proofs don't know"),
    };

    private string Construct(ExpressionSyntax node, INamedTypeSymbol type, ArgumentListSyntax arguments)
    {
        var constructor = (IMethodSymbol)_model.GetSymbolInfo(node).Symbol!;

        if (arguments.Arguments.Count != constructor.Parameters.Length)
        {
            throw NotInSubset(node, "every value of a record is given");
        }

        // Dafny needs the type's name as well when an enum has a member of the same name.
        var name = type.ContainingNamespace.GetTypeMembers().Any(other => other.TypeKind == TypeKind.Enum && !other.GetMembers(type.Name).IsEmpty) ? $"{type.Name}.{type.Name}" : type.Name;

        return $"{name}({string.Join(", ", Ordered(arguments, constructor))})";
    }

    private IEnumerable<string> Ordered(ArgumentListSyntax arguments, IMethodSymbol method)
    {
        var values = new string?[method.Parameters.Length];

        for (var i = 0; i < arguments.Arguments.Count; i++)
        {
            var argument = arguments.Arguments[i];
            var at = argument.NameColon is null ? i : method.Parameters.Single(parameter => parameter.Name == argument.NameColon.Name.Identifier.Text).Ordinal;
            values[at] = Expression(argument.Expression);
        }

        return values.Select(value => value ?? throw NotInSubset(arguments, "every argument is given"));
    }

    private string Invocation(InvocationExpressionSyntax call, bool refAllowed)
    {
        if (!refAllowed && CallsWithRef(call, out _))
        {
            throw NotInSubset(call, "a call that changes a ref value stands alone");
        }

        var symbol = (IMethodSymbol?)_model.GetSymbolInfo(call).Symbol ?? throw NotInSubset(call, "an unknown call");

        if (!symbol.IsStatic && call.Expression is MemberAccessExpressionSyntax member && (IsCollection(symbol.IsExtensionMethod ? _model.GetTypeInfo(member.Expression).Type! : symbol.ContainingType, out var kind, out _)))
        {
            return CollectionCall(call, member, symbol, kind);
        }

        if (!symbol.IsStatic || !symbol.ContainingType.Locations[0].IsInSource)
        {
            throw NotInSubset(call, "a call out of the kernel");
        }

        return $"{Qualified(symbol)}({string.Join(", ", Ordered(call.ArgumentList, symbol))})";
    }

    private string Qualified(ISymbol symbol)
    {
        if (symbol.ContainingType.Name == _module)
        {
            return Name(symbol.Name);
        }

        _uses[_module].Add(symbol.ContainingType.Name);

        return $"{symbol.ContainingType.Name}.{Name(symbol.Name)}";
    }

    private string Identifier(IdentifierNameSyntax node, ISymbol symbol) => symbol switch
    {
        ILocalSymbol or IParameterSymbol => Name(symbol.Name),
        IFieldSymbol { IsStatic: true } => Qualified(symbol),
        IPropertySymbol { IsStatic: true } => Qualified(symbol),
        // Inside a record's own property.
        IPropertySymbol property => IsComputed(property) ? $"{Name(symbol.Name)}()" : Name(symbol.Name),
        _ => throw NotInSubset(node, "a name the proofs don't know"),
    };

    private string Member(MemberAccessExpressionSyntax member)
    {
        var symbol = _model.GetSymbolInfo(member).Symbol!;

        if (symbol is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } value)
        {
            return $"{value.ContainingType.Name}.{Name(value.Name)}";
        }

        if (symbol.ContainingType is { } holder && IsCollection(holder, out var kind, out _))
        {
            var none = kind switch { "seq" => "[]", "set" => "{}", _ => "map[]" };

            return symbol.Name switch
            {
                "Empty" => none,
                "IsEmpty" => $"({Expression(member.Expression)} == {none})",
                _ => throw NotInSubset(member, "something the proofs can't ask a collection"),
            };
        }

        if (symbol is IFieldSymbol { IsStatic: true } or IPropertySymbol { IsStatic: true })
        {
            return Qualified(symbol);
        }

        if (symbol is IFieldSymbol { ContainingType.IsTupleType: true } item)
        {
            var at = item.ContainingType.TupleElements.IndexOf(item.ContainingType.TupleElements.First(element => element.Name == item.Name || element.CorrespondingTupleField!.Name == item.Name));
            return $"{Expression(member.Expression)}.{at}";
        }

        if (symbol is IPropertySymbol { ContainingType: { IsRecord: true, IsValueType: true } } property)
        {
            return $"{Expression(member.Expression)}.{Name(property.Name)}{(IsComputed(property) ? "()" : "")}";
        }

        throw NotInSubset(member, "a member the proofs don't know");
    }

    private static bool IsComputed(IPropertySymbol property) => property.DeclaringSyntaxReferences[0].GetSyntax() is PropertyDeclarationSyntax;

    private string Cast(CastExpressionSyntax cast)
    {
        var from = _model.GetTypeInfo(cast.Expression).Type!;
        var to = _model.GetTypeInfo(cast.Type).Type!;

        // (long)Math.Sqrt(value): a first guess at a whole root. The proofs aren't told anything about it but its type.
        if (to.SpecialType == SpecialType.System_Int64 && cast.Expression is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var square }] } root
            && _model.GetSymbolInfo(root).Symbol is IMethodSymbol { Name: "Sqrt", ContainingType: { Name: "Math", ContainingNamespace.Name: "System" } }
            && _model.GetTypeInfo(square).Type is { SpecialType: SpecialType.System_Int64 })
        {
            return $"RootGuess({Bare(square)})";
        }

        var value = Expression(cast.Expression);

        if (IsWhole(from) && IsWhole(to))
        {
            return Bits(to) >= Bits(from) ? $"({value})" : $"To{Bits(to)}({value})";
        }

        if (from.TypeKind == TypeKind.Enum && to.SpecialType == SpecialType.System_Int32)
        {
            return $"{from.Name}_ToInt({value})";
        }

        throw NotInSubset(cast, $"a cast from {from} to {to}");
    }

    private static string OperatorOf(ExpressionSyntax expression) => expression.Kind() switch
    {
        SyntaxKind.AddExpression or SyntaxKind.AddAssignmentExpression => "+",
        SyntaxKind.SubtractExpression or SyntaxKind.SubtractAssignmentExpression => "-",
        SyntaxKind.MultiplyExpression or SyntaxKind.MultiplyAssignmentExpression => "*",
        SyntaxKind.DivideExpression or SyntaxKind.DivideAssignmentExpression => "/",
        SyntaxKind.ModuloExpression or SyntaxKind.ModuloAssignmentExpression => "%",
        SyntaxKind.LeftShiftExpression or SyntaxKind.LeftShiftAssignmentExpression => "<<",
        SyntaxKind.RightShiftExpression or SyntaxKind.RightShiftAssignmentExpression => ">>",
        SyntaxKind.BitwiseAndExpression or SyntaxKind.AndAssignmentExpression => "&",
        SyntaxKind.BitwiseOrExpression or SyntaxKind.OrAssignmentExpression => "|",
        SyntaxKind.ExclusiveOrExpression or SyntaxKind.ExclusiveOrAssignmentExpression => "^",
        SyntaxKind.LogicalAndExpression => "&&",
        SyntaxKind.LogicalOrExpression => "||",
        SyntaxKind.EqualsExpression => "==",
        SyntaxKind.NotEqualsExpression => "!=",
        SyntaxKind.LessThanExpression => "<",
        SyntaxKind.LessThanOrEqualExpression => "<=",
        SyntaxKind.GreaterThanExpression => ">",
        SyntaxKind.GreaterThanOrEqualExpression => ">=",
        _ => throw NotInSubset(expression, "an operator the proofs don't know"),
    };

    private static string Operation(SyntaxNode node, string sign, string left, string right, ITypeSymbol type, ITypeSymbol? rightType, ITypeSymbol? leftType = null)
    {
        switch (sign)
        {
            case "&&" or "||":
                return $"({left} {sign} {right})";
            case "==" or "!=" or "<" or "<=" or ">" or ">=":
                if (leftType is not null && (leftType.SpecialType == SpecialType.System_UInt32) != (rightType!.SpecialType == SpecialType.System_UInt32))
                {
                    throw NotInSubset(node, "comparing a uint with something else");
                }

                if (leftType is not null && HoldsCollection(leftType))
                {
                    throw NotInSubset(node, "comparing two collections, or records with one in them");
                }

                return $"({left} {sign} {right})";
        }

        if (type.SpecialType == SpecialType.System_Boolean)
        {
            return sign switch
            {
                "|" => $"({left} || {right})",
                "&" => $"({left} && {right})",
                "^" => $"({left} != {right})",
                _ => throw NotInSubset(node, "an operator the proofs don't know"),
            };
        }

        if (type.SpecialType == SpecialType.System_UInt32)
        {
            return sign switch
            {
                // Bits wrap round in C# and in Dafny alike.
                "&" or "|" or "^" or "+" or "-" => $"({left} {sign} {right})",
                "<<" => $"ShiftLeft({left}, {right})",
                ">>" => $"ShiftRight({left}, {right})",
                _ => throw NotInSubset(node, "multiplying or dividing bits"),
            };
        }

        if (!IsWhole(type))
        {
            throw NotInSubset(node, "arithmetic on something else than int, long or uint");
        }

        var name = sign switch
        {
            "+" => "Add", "-" => "Sub", "*" => "Mul", "/" => "Div", "%" => "Rem", "<<" => "Shl", ">>" => "Shr",
            _ => throw NotInSubset(node, "bit operations on a signed number"),
        };

        // Shifting by a fixed number is dividing, rounded down, by a power of two (or multiplying by it).
        if (sign is ">>" or "<<" && int.TryParse(right, NumberStyles.None, CultureInfo.InvariantCulture, out var places) && places < Bits(type))
        {
            var power = (1UL << places).ToString(CultureInfo.InvariantCulture);
            return sign == ">>" ? $"({left} / {power})" : $"Mul{Bits(type)}({left}, {power})";
        }

        return $"{name}{Bits(type)}({left}, {right})";
    }

    private static bool IsWhole(ITypeSymbol type) => type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 || IsInt128(type);

    private static bool IsInt128(ITypeSymbol type) => type is { Name: "Int128", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    private static int Bits(ITypeSymbol type) => IsInt128(type) ? 128 : type.SpecialType == SpecialType.System_Int64 ? 64 : 32;

    private static string Literal(object? value, ITypeSymbol type, SyntaxNode node) => value switch
    {
        bool flag => flag ? "true" : "false",
        uint bits => $"(0x{bits:X} as bv32)",
        int or long when type.TypeKind == TypeKind.Enum => $"{type.Name}.{Name(type.GetMembers().OfType<IFieldSymbol>().First(member => Equals(member.ConstantValue, value)).Name)}",
        int number => number < 0 ? $"({number.ToString(CultureInfo.InvariantCulture)})" : number.ToString(CultureInfo.InvariantCulture),
        long number => number < 0 ? $"({number.ToString(CultureInfo.InvariantCulture)})" : number.ToString(CultureInfo.InvariantCulture),
        _ => throw NotInSubset(node, "a value of another kind"),
    };

    private static bool IsInlineArray(ITypeSymbol type, out int length)
    {
        var attribute = type.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.Name == "InlineArrayAttribute");
        length = attribute is null ? 0 : (int)attribute.ConstructorArguments[0].Value!;

        return attribute is not null;
    }

    /// <summary>What C# puts where nothing has been put yet: 0 everywhere.</summary>
    private static string Default(ITypeSymbol type, SyntaxNode node)
    {
        if (IsInlineArray(type, out var length))
        {
            return $"seq({length}, _ => {Default(type.GetMembers().OfType<IFieldSymbol>().Single().Type, node)})";
        }

        if (type is INamedTypeSymbol { IsRecord: true, IsValueType: true } record)
        {
            var parameters = record.InstanceConstructors.Single(constructor => constructor.Parameters.Length > 0).Parameters;
            return $"{record.Name}.{record.Name}({string.Join(", ", parameters.Select(parameter => Default(parameter.Type, node)))})";
        }

        return type.SpecialType switch
        {
            SpecialType.System_Boolean => "false",
            SpecialType.System_Int32 or SpecialType.System_Int64 => "0",
            SpecialType.System_UInt32 => "(0 as bv32)",
            _ => throw NotInSubset(node, "a default of this type"),
        };
    }

    private static bool IsTable(ITypeSymbol type, out ITypeSymbol? element)
    {
        element = type is INamedTypeSymbol { Name: "ReadOnlySpan" } span ? span.TypeArguments[0] : null;
        return element is not null;
    }

    /// <summary>A list, set or dictionary that never changes: Dafny's seq, set or map.</summary>
    private static bool IsCollection(ITypeSymbol type, out string kind, out ImmutableArray<ITypeSymbol> parts)
    {
        var named = type as INamedTypeSymbol;
        kind = named is { ContainingNamespace: { Name: "Immutable", ContainingNamespace.Name: "Collections" } }
            ? named.Name switch { "ImmutableArray" => "seq", "ImmutableHashSet" => "set", "ImmutableDictionary" => "map", _ => "" }
            : "";
        parts = kind.Length == 0 ? [] : named!.TypeArguments;

        return kind.Length != 0;
    }

    /// <summary>C# compares two collections by where they are kept, not by what is in them, so the proofs would be about something else.</summary>
    private static bool HoldsCollection(ITypeSymbol type) =>
        IsCollection(type, out _, out _)
        || (type is INamedTypeSymbol { IsRecord: true } && type.GetMembers().OfType<IPropertySymbol>().Any(property => !property.IsStatic && HoldsCollection(property.Type)));

    private string CollectionCall(InvocationExpressionSyntax call, MemberAccessExpressionSyntax member, IMethodSymbol symbol, string kind)
    {
        // The collection itself, even where C# would take it as something it can be read through.
        var on = Bare(member.Expression);
        var values = Ordered(call.ArgumentList, symbol).ToList();

        return (kind, symbol.Name, values.Count) switch
        {
            (_, "Contains", 1) when kind != "map" => $"({values[0]} in {on})",
            ("map", "ContainsKey", 1) => $"({values[0]} in {on})",
            ("seq", "Add", 1) => $"({on} + [{values[0]}])",
            ("seq", "ToImmutableHashSet", 0) => $"(set it | it in {on})",
            ("seq", "Remove", 1) => $"WithoutFirst({on}, {values[0]})",
            ("set", "Add", 1) => $"({on} + {{{values[0]}}})",
            ("set", "Remove", 1) or ("map", "Remove", 1) => $"({on} - {{{values[0]}}})",
            ("map", "SetItem", 2) => $"{on}[{values[0]} := {values[1]}]",
            _ => throw NotInSubset(call, "something the proofs can't do to a collection"),
        };
    }

    private static string TypeName(ITypeSymbol type, SyntaxNode node)
    {
        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
                return "bool";
            case SpecialType.System_Int32:
                return "int32";
            case SpecialType.System_Int64:
                return "int64";
            case SpecialType.System_UInt32:
                return "bv32";
        }

        if (IsInt128(type))
        {
            return "int128";
        }

        if (type is INamedTypeSymbol { IsTupleType: true } tuple)
        {
            return Tuple(tuple.TupleElements.Select(element => TypeName(element.Type, node)).ToList());
        }

        if (IsInlineArray(type, out _))
        {
            return type.Name;
        }

        if (IsTable(type, out var item))
        {
            return $"seq<{TypeName(item!, node)}>";
        }

        if (IsCollection(type, out var kind, out var parts))
        {
            return $"{kind}<{string.Join(", ", parts.Select(part => TypeName(part, node)))}>";
        }

        if (type.TypeKind == TypeKind.Enum || type is INamedTypeSymbol { IsRecord: true, IsValueType: true })
        {
            return type.Name;
        }

        throw NotInSubset(node, $"a value of type {type}");
    }

    /// <summary>The <c>//@</c> lines before a method or loop.</summary>
    private static List<string> Annotations(SyntaxNode node) => [.. node.GetLeadingTrivia()
        .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && trivia.ToString().StartsWith("//@", StringComparison.Ordinal))
        .Select(trivia => trivia.ToString()[3..].Trim())];

    private static string Tuple(IReadOnlyList<string> values) => values.Count == 1 ? values[0] : $"({string.Join(", ", values)})";

    private static string Name(string name) => Reserved.Contains(name) || name == "result" ? $"{name}_" : name;

    private static string Indent(string text, int by) => string.Join('\n', text.Split('\n').Select(line => line.Length == 0 ? line : $"{new string(' ', by)}{line}"));

    private const string Prelude = """
        module CSharp {
          import Arithmetic
          // C#'s int and long as whole numbers that stay in range, and its operators: each requires that nothing overflows.
          type int32 = x: int | -0x8000_0000 <= x < 0x8000_0000
          type int64 = x: int | -0x8000_0000_0000_0000 <= x < 0x8000_0000_0000_0000
          type int128 = x: int | -0x8000_0000_0000_0000_0000_0000_0000_0000 <= x < 0x8000_0000_0000_0000_0000_0000_0000_0000
          predicate In32(x: int) { -0x8000_0000 <= x < 0x8000_0000 }
          predicate In64(x: int) { -0x8000_0000_0000_0000 <= x < 0x8000_0000_0000_0000 }

          function Add32(a: int, b: int): int32 requires In32(a + b) { a + b }
          function Sub32(a: int, b: int): int32 requires In32(a - b) { a - b }
          function Mul32(a: int, b: int): int32 requires In32(a * b) { a * b }
          function Neg32(a: int): int32 requires In32(-a) { -a }
          function Div32(a: int, b: int): int32 requires b != 0 && In32(Truncated(a, b)) { Truncated(a, b) }
          function Rem32(a: int, b: int): int32 requires b != 0 && In32(Truncated(a, b)) && In32(a - Truncated(a, b) * b) { a - Truncated(a, b) * b }
          function To32(a: int): int32 requires In32(a) { a }
          function Add64(a: int, b: int): int64 requires In64(a + b) { a + b }
          function Sub64(a: int, b: int): int64 requires In64(a - b) { a - b }
          function Mul64(a: int, b: int): int64 requires In64(a * b) { a * b }
          function Neg64(a: int): int64 requires In64(-a) { -a }
          predicate In128(x: int) { -0x8000_0000_0000_0000_0000_0000_0000_0000 <= x < 0x8000_0000_0000_0000_0000_0000_0000_0000 }
          function Add128(a: int, b: int): int128 requires In128(a + b) { a + b }
          function Sub128(a: int, b: int): int128 requires In128(a - b) { a - b }
          function Mul128(a: int, b: int): int128 requires In128(a * b) { a * b }
          function Div64(a: int, b: int): int64 requires b != 0 && In64(Truncated(a, b)) { Truncated(a, b) }
          function Rem64(a: int, b: int): int64 requires b != 0 && In64(Truncated(a, b)) && In64(a - Truncated(a, b) * b) { a - Truncated(a, b) * b }

          // C#'s / rounds towards zero; Dafny's rounds down when b > 0.
          function Truncated(a: int, b: int): int requires b != 0 { Arithmetic.Cut(a, b) }

          function Power2(n: int): (p: int) requires 0 <= n ensures p > 0 decreases n { if n == 0 then 1 else 2 * Power2(n - 1) }
          function Shr32(a: int, n: int): int32 requires 0 <= n < 32 && In32(a / Power2(n)) { a / Power2(n) }
          function Shr64(a: int, n: int): int64 requires 0 <= n < 64 && In64(a / Power2(n)) { a / Power2(n) }
          function Shl32(a: int, n: int): int32 requires 0 <= n < 32 && In32(a * Power2(n)) { a * Power2(n) }
          function Shl64(a: int, n: int): int64 requires 0 <= n < 64 && In64(a * Power2(n)) { a * Power2(n) }

          // What C#'s double gives as a whole number's root, where the search for the exact root starts. Opaque and with no
          // promise on it, so nothing proved here depends on a double being right.
          opaque function RootGuess(value: int): int64 { if value <= 0 then 0 else Halved(value, 0, 0x8000_0000) }
          function Halved(value: int, low: int, high: int): int64
            requires 0 <= low < high <= 0x8000_0000
            decreases high - low
          {
            if high - low == 1 then low else if ((low + high) / 2) * ((low + high) / 2) <= value then Halved(value, (low + high) / 2, high) else Halved(value, low, (low + high) / 2)
          }

          // ImmutableArray's Remove: the first of them goes, and the rest close up.
          function WithoutFirst<T(==)>(items: seq<T>, item: T): seq<T> { if items == [] then [] else if items[0] == item then items[1..] else [items[0]] + WithoutFirst(items[1..], item) }

          // uint, for sets of balls.
          function ShiftLeft(a: bv32, n: int): bv32 requires 0 <= n < 32 { a << n }
          function ShiftRight(a: bv32, n: int): bv32 requires 0 <= n < 32 { a >> n }
        }
        """;
}
