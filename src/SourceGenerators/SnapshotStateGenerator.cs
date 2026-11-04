using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.SourceGenerators;

/// <summary>
/// Writes the pool snapshot's walk over a type's state (<c>[SnapshotState]</c>): every instance field and
/// auto-property backing field, base type first, each in declaration order, with the code to capture and restore
/// it. Members marked <c>[SnapshotIgnore]</c> are not state; <c>[SnapshotFormerName]</c> gives a member's earlier
/// name, for files saved before a rename. A member of a type the snapshot can't hold is a compile error, so
/// nothing is left out silently. Value objects (<c>Kind</c> set) also get a constructor that runs no logic, and
/// the factory the walk restores them with.
/// </summary>
[Generator]
public sealed class SnapshotStateGenerator : IIncrementalGenerator
{
    private const string Namespace = "YPool.Common.Pool";
    private const string StateAttribute = Namespace + ".SnapshotStateAttribute";
    private const string IgnoreAttribute = Namespace + ".SnapshotIgnoreAttribute";
    private const string FormerNameAttribute = Namespace + ".SnapshotFormerNameAttribute";

    private static readonly DiagnosticDescriptor NotPartial = new(
        "YPG001", "Snapshot state types must be partial", "'{0}' must be partial for its snapshot walk to be generated", "Snapshot",
        DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor Unsupported = new(
        "YPG002", "The snapshot can't hold this member", "'{0}.{1}' is a {2}, which the snapshot can't capture: mark it [SnapshotIgnore] if it isn't state",
        "Snapshot", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NotWritable = new(
        "YPG003", "Snapshot state must be writable", "'{0}.{1}' must be writable (not readonly, init-only or get-only) to be restored: {2}",
        "Snapshot", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor IgnoredInValue = new(
        "YPG004", "Value objects are state in full", "'{0}.{1}': a snapshot value object is restored as a fresh object, so every member must be state",
        "Snapshot", DiagnosticSeverity.Error, isEnabledByDefault: true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var types = context.SyntaxProvider.ForAttributeWithMetadataName(
            StateAttribute,
            static (node, _) => node is ClassDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);

        // Symbols are compared by the compilation anyway: regenerate from the whole set, which is small.
        context.RegisterSourceOutput(types.Collect(), static (output, symbols) => Generate(output, symbols.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToImmutableArray()));
    }

    private static void Generate(SourceProductionContext output, ImmutableArray<INamedTypeSymbol> types)
    {
        var values = new List<(int Kind, INamedTypeSymbol Type)>();

        foreach (var type in types)
        {
            var kind = KindOf(type);

            if (kind >= 0)
            {
                values.Add((kind, type));
            }

            if (!type.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is ClassDeclarationSyntax syntax
                && syntax.Modifiers.Any(modifier => modifier.Text == "partial")))
            {
                output.ReportDiagnostic(Diagnostic.Create(NotPartial, type.Locations.FirstOrDefault(), type.Name));
                continue;
            }

            output.AddSource($"{type.ToDisplayString().Replace('<', '_').Replace('>', '_')}.Snapshot.g.cs", TypeSource(output, type, kind));
        }

        output.AddSource("SnapshotValueFactory.g.cs", FactorySource(values));
    }

    /// <summary>The value-object kind from <c>[SnapshotState(Kind = n)]</c>, or -1 (not a value object).</summary>
    private static int KindOf(ITypeSymbol type)
    {
        var attribute = type.GetAttributes().FirstOrDefault(data => data.AttributeClass?.ToDisplayString() == StateAttribute);

        if (attribute is null)
        {
            return -1;
        }

        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == "Kind" && argument.Value.Value is int kind)
            {
                return kind;
            }
        }

        return -1;
    }

    private static bool IsState(ITypeSymbol? type) =>
        type is not null && type.GetAttributes().Any(data => data.AttributeClass?.ToDisplayString() == StateAttribute);

    private static INamedTypeSymbol? StateBase(INamedTypeSymbol type)
    {
        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (IsState(baseType))
            {
                return baseType;
            }
        }

        return null;
    }

    private static string TypeSource(SourceProductionContext output, INamedTypeSymbol type, int kind)
    {
        var stateBase = StateBase(type);
        var root = stateBase is null;
        var modifier = root ? (type.IsSealed ? "" : "virtual ") : "override ";
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("#nullable enable");
        source.AppendLine("#pragma warning disable");
        source.AppendLine();
        source.AppendLine($"namespace {type.ContainingNamespace.ToDisplayString()};");
        source.AppendLine();
        source.AppendLine($"partial class {type.Name}{(root ? $" : global::{Namespace}.ISnapshotState" : "")}");
        source.AppendLine("{");

        if (root)
        {
            source.AppendLine($"    void global::{Namespace}.ISnapshotState.WalkSnapshot(global::{Namespace}.SnapshotWalker walker, string path) => WalkSnapshot(walker, path);");
            source.AppendLine();
            source.AppendLine($"    int global::{Namespace}.ISnapshotState.SnapshotKind => SnapshotKind;");
            source.AppendLine();
        }

        // The kind: a value object's own; -1 for the rest (balls, pockets: never value objects themselves).
        if (root || kind != KindOf(stateBase!))
        {
            source.AppendLine($"    internal {modifier}int SnapshotKind => {kind};");
            source.AppendLine();
        }

        if (kind >= 0)
        {
            const string access = "internal";
            var chain = stateBase is not null && KindOf(stateBase) >= 0 ? " : base(blank)" : "";
            source.AppendLine("    /// <summary>For the snapshot: an object whose state the walk then sets in full.</summary>");
            source.AppendLine($"    {access} {type.Name}(global::{Namespace}.SnapshotBlank blank){chain}");
            source.AppendLine("    {");
            source.AppendLine("    }");
            source.AppendLine();
        }

        source.AppendLine($"    internal {modifier}void WalkSnapshot(global::{Namespace}.SnapshotWalker walker, string path)");
        source.AppendLine("    {");

        if (!root)
        {
            source.AppendLine("        base.WalkSnapshot(walker, path);");
        }

        foreach (var member in type.GetMembers())
        {
            if (member is not IFieldSymbol { IsStatic: false, IsConst: false } field)
            {
                continue;
            }

            // An auto-property's backing field is the property's state, under the property's name.
            var property = field.AssociatedSymbol as IPropertySymbol;
            ISymbol declared = property is not null ? property : field;

            if (field.IsImplicitlyDeclared && property is null)
            {
                continue;
            }

            if (HasAttribute(declared, IgnoreAttribute))
            {
                if (kind >= 0)
                {
                    output.ReportDiagnostic(Diagnostic.Create(IgnoredInValue, declared.Locations.FirstOrDefault(), type.Name, declared.Name));
                }

                continue;
            }

            var code = MemberCode(declared.Name, field.Type);

            if (code is null)
            {
                output.ReportDiagnostic(Diagnostic.Create(Unsupported, declared.Locations.FirstOrDefault(), type.Name, declared.Name, field.Type.ToDisplayString()));
                continue;
            }

            var problem = property is not null ? PropertyWriteProblem(property) : field.IsReadOnly ? "remove readonly" : null;

            if (problem is not null)
            {
                output.ReportDiagnostic(Diagnostic.Create(NotWritable, declared.Locations.FirstOrDefault(), type.Name, declared.Name, problem));
                continue;
            }

            var former = declared.GetAttributes().FirstOrDefault(data => data.AttributeClass?.ToDisplayString() == FormerNameAttribute)?.ConstructorArguments[0].Value as string;
            source.AppendLine("        {");
            source.AppendLine($"            var fieldPath = walker.Enter(path, \"{declared.Name}\", {(former is null ? "null" : $"\"{former}\"")});");

            foreach (var line in code)
            {
                source.AppendLine($"            {line}");
            }

            source.AppendLine("        }");
        }

        source.AppendLine("    }");
        source.AppendLine("}");

        return source.ToString();
    }

    private static bool HasAttribute(ISymbol symbol, string name) => symbol.GetAttributes().Any(data => data.AttributeClass?.ToDisplayString() == name);

    /// <summary>Why the property can't be restored through (null: it's an auto-property with a plain setter).</summary>
    private static string? PropertyWriteProblem(IPropertySymbol property)
    {
        if (property.SetMethod is null)
        {
            return "give it a (private) setter";
        }

        if (property.SetMethod.IsInitOnly)
        {
            return "use set instead of init";
        }

        foreach (var reference in property.SetMethod.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is AccessorDeclarationSyntax accessor && (accessor.Body is not null || accessor.ExpressionBody is not null))
            {
                return "its setter must not run code";
            }
        }

        return null;
    }

    /// <summary>The statements that capture or restore a member, or null when the snapshot can't hold its type.</summary>
    private static string[]? MemberCode(string name, ITypeSymbol type)
    {
        var scalar = Scalar(type);

        if (scalar is not null)
        {
            return
            [
                $"var value = walker.Value(fieldPath, {scalar.Value.ToLong(name)});",
                "if (walker.Restoring)",
                "{",
                $"    {name} = {scalar.Value.FromLong("value")};",
                "}",
            ];
        }

        var display = type.ToDisplayString();
        var referenceKind = ReferenceKind(type);

        if (referenceKind is not null)
        {
            return
            [
                $"var value = walker.Reference(fieldPath, {name}, {referenceKind});",
                $"if (walker.Restoring && !ReferenceEquals(value, {name}))",
                "{",
                $"    {name} = ({display})value!;",
                "}",
            ];
        }

        if (type is IArrayTypeSymbol { Rank: 1 } array)
        {
            string call;

            if (array.ElementType.ToDisplayString() == Namespace + ".PoolBall")
            {
                call = $"walker.BallArray(fieldPath, {name})";
            }
            else if (Scalar(array.ElementType) is { } element)
            {
                call = $"walker.ScalarArray(fieldPath, {name}, static item => {element.ToLong("item")}, static value => {element.FromLong("value")})";
            }
            else if (ReferenceKind(array.ElementType) is { } elementKind && elementKind != "-1")
            {
                call = $"walker.ObjectArray(fieldPath, {name}, {elementKind})";
            }
            else
            {
                return null;
            }

            return
            [
                $"var value = {call};",
                $"if (walker.Restoring && !ReferenceEquals(value, {name}))",
                "{",
                $"    {name} = value!;",
                "}",
            ];
        }

        if (display is "System.Collections.Generic.List<" + Namespace + ".PoolBall>")
        {
            return [$"walker.BallList(fieldPath, {name});"];
        }

        return null;
    }

    /// <summary>
    /// A member held as a reference: the declared value-object kind, or "-1" for the game's balls, pockets and
    /// obstacles (stored as their index); null for anything else.
    /// </summary>
    private static string? ReferenceKind(ITypeSymbol type)
    {
        var display = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString();

        if (display is Namespace + ".PoolBall" or Namespace + ".Pocket" or Namespace + ".Obstacle")
        {
            return "-1";
        }

        var kind = KindOf(type);

        return kind >= 0 ? kind.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    private readonly struct ScalarCode(System.Func<string, string> toLong, System.Func<string, string> fromLong)
    {
        public System.Func<string, string> ToLong { get; } = toLong;

        public System.Func<string, string> FromLong { get; } = fromLong;
    }

    /// <summary>
    /// How a scalar is stored as a long: integers as their value, booleans as 0 or 1, floating point as its bits,
    /// enums as their value, fixed point as its raw value.
    /// </summary>
    private static ScalarCode? Scalar(ITypeSymbol type)
    {
        var display = type.ToDisplayString();

        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
                return new ScalarCode(name => $"{name} ? 1L : 0L", value => $"{value} != 0");
            case SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Int16 or SpecialType.System_SByte
                or SpecialType.System_Byte or SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_Char:
                return new ScalarCode(name => $"(long){name}", value => $"({display}){value}");
            case SpecialType.System_Single:
                return new ScalarCode(name => $"global::System.BitConverter.SingleToInt32Bits({name})", value => $"global::System.BitConverter.Int32BitsToSingle((int){value})");
            case SpecialType.System_Double:
                return new ScalarCode(name => $"global::System.BitConverter.DoubleToInt64Bits({name})", value => $"global::System.BitConverter.Int64BitsToDouble({value})");
        }

        if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum, EnumUnderlyingType: { } underlying } && underlying.SpecialType != SpecialType.System_UInt64)
        {
            return new ScalarCode(name => $"(long){name}", value => $"({display}){value}");
        }

        return display switch
        {
            "YPool.Common.Numerics.Fixed" => new ScalarCode(name => $"(long){name}.Raw", value => $"global::YPool.Common.Numerics.Fixed.FromRaw((int){value})"),
            "YPool.Common.Numerics.Fixed64" => new ScalarCode(name => $"{name}.Raw", value => $"new global::YPool.Common.Numerics.Fixed64({value})"),
            _ => null,
        };
    }

    private static string FactorySource(List<(int Kind, INamedTypeSymbol Type)> values)
    {
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("#nullable enable");
        source.AppendLine();
        source.AppendLine($"namespace {Namespace};");
        source.AppendLine();
        source.AppendLine("internal static class SnapshotValueFactory");
        source.AppendLine("{");
        source.AppendLine($"    public const int Count = {(values.Count == 0 ? 0 : values.Max(value => value.Kind) + 1)};");
        source.AppendLine();
        source.AppendLine("    /// <summary>A fresh value object of the kind, its state not yet set (or null: no such kind).</summary>");
        source.AppendLine("    public static ISnapshotState? Create(int kind) => kind switch");
        source.AppendLine("    {");

        foreach (var (kind, type) in values.OrderBy(value => value.Kind))
        {
            source.AppendLine($"        {kind} => new global::{type.ToDisplayString()}(SnapshotBlank.Instance),");
        }

        source.AppendLine("        _ => null,");
        source.AppendLine("    };");
        source.AppendLine("}");

        return source.ToString();
    }
}
