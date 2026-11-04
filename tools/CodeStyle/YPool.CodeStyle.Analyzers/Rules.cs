using Microsoft.CodeAnalysis;

namespace YPool.CodeStyle;

/// <summary>
/// The repository's code-style rules. They report warnings, which the build treats as errors. Fix them with
/// <c>dotnet run --project tools/CodeStyle/YPool.CodeStyle -- fix</c> (YP0001-YP0005, YP0007) or by hand (YP0006: choose
/// the full name, or add a reviewed line to <c>tools/CodeStyle/renames.tsv</c> and run <c>rename</c>).
/// </summary>
public static class Rules
{
    private const string Category = "YPool.Style";

    public static readonly DiagnosticDescriptor UseInterpolation = new(
        "YP0001",
        "Use string interpolation",
        "Build this string with interpolation ($\"...\") instead of concatenation",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Strings are built with interpolation, not '+' or string.Concat. Concatenations of constants only "
            + "(a long literal split over lines) and code inside expression trees are left alone.");

    public static readonly DiagnosticDescriptor OneTypePerFile = new(
        "YP0002",
        "One type per file",
        "Move '{0}' to its own file, {0}.cs",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Each file holds one top-level type. Types only that file uses can stay, declared 'file'; nested "
            + "types belong to their containing type.");

    public static readonly DiagnosticDescriptor FileNameMatchesType = new(
        "YP0003",
        "File name matches its type",
        "The file holding '{0}' is named {0}.cs (or {0}.<part>.cs for a partial part)",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor BlankLineAroundBlock = new(
        "YP0004",
        "Blank line around blocks",
        "Leave a blank line before this {0}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Statements that span several lines (if, loops, switch, try, using, lock, blocks) are separated "
            + "from the statements around them by a blank line, and so are members that span several lines.");

    public static readonly DiagnosticDescriptor BlankLineBeforeJump = new(
        "YP0005",
        "Blank line before return, throw, break and continue",
        "Leave a blank line before this {0} statement",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A jump statement that follows other statements in its block is set apart by a blank line. "
            + "Switch sections and blocks of two statements are exempt.");

    public static readonly DiagnosticDescriptor FullWords = new(
        "YP0006",
        "Names are full words",
        "'{0}' is not a full word{1}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Variables, parameters, fields, properties and methods are named with full words: 'column', not "
            + "'col'. Allowed short names: i, j and k as loop counters, x, y and z (and x1, y2...) as coordinates, "
            + "and the words listed in tools/CodeStyle/abbreviations.txt as allowed.");

    public static readonly DiagnosticDescriptor OneVariablePerDeclaration = new(
        "YP0007",
        "One variable per declaration",
        "Declare '{0}' in a declaration of its own",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A local, field or event declaration declares one variable: 'int x = 0; int y = 0;', not "
            + "'int x = 0, y = 0;'. A for loop's own declaration and a using or fixed statement's resources are exempt.");
}
