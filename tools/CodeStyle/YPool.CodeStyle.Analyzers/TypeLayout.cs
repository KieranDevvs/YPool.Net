using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace YPool.CodeStyle;

/// <summary>YP0002 and YP0003: one top-level type per file, in a file named after it.</summary>
public static class TypeLayout
{
    /// <summary>The top-level types of <paramref name="root"/> that need their own file ('file' types stay).</summary>
    public static IReadOnlyList<MemberDeclarationSyntax> TopLevelTypes(CompilationUnitSyntax root) =>
        root.DescendantNodes(node => node is CompilationUnitSyntax || node is BaseNamespaceDeclarationSyntax)
            .OfType<MemberDeclarationSyntax>()
            .Where(member => member is BaseTypeDeclarationSyntax || member is DelegateDeclarationSyntax)
            .Where(member => !member.Modifiers.Any(SyntaxKind.FileKeyword))
            .ToList();

    public static string NameOf(MemberDeclarationSyntax type) => type switch
    {
        BaseTypeDeclarationSyntax declaration => declaration.Identifier.ValueText,
        DelegateDeclarationSyntax declaration => declaration.Identifier.ValueText,
        _ => throw new ArgumentException($"Not a type: {type.Kind()}", nameof(type)),
    };

    /// <summary>The name a file holding <paramref name="type"/> should have (without .cs).</summary>
    public static string FileNameFor(MemberDeclarationSyntax type) => NameOf(type);

    /// <summary>The file name (without .cs) fits the type: <c>Name.cs</c>, or <c>Name.Part.cs</c> for a partial type.</summary>
    public static bool FileNameFits(string filePath, MemberDeclarationSyntax type)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var name = NameOf(type);

        return fileName == name
            || (type.Modifiers.Any(SyntaxKind.PartialKeyword) && fileName.StartsWith($"{name}.", StringComparison.Ordinal));
    }

    /// <summary>
    /// The type that keeps the file: the one the file is named after, else the first. The others are the ones to
    /// move (YP0002).
    /// </summary>
    public static MemberDeclarationSyntax Primary(string filePath, IReadOnlyList<MemberDeclarationSyntax> types) =>
        types.FirstOrDefault(type => FileNameFits(filePath, type)) ?? types[0];
}
