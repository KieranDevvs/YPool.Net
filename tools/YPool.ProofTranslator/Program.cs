using System;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using YPool.ProofTranslator;

// YPool.ProofTranslator <kernel folder> <output.dfy>: exit code 1 if the kernel uses anything the proofs don't know.
if (args.Length != 2)
{
    Console.Error.WriteLine("usage: YPool.ProofTranslator <kernel folder> <output.dfy>");
    return 2;
}

var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
var trees = Directory.GetFiles(args[0], "*.cs").Order(StringComparer.Ordinal).Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file));
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
    .Select(path => MetadataReference.CreateFromFile(path));
var compilation = CSharpCompilation.Create("Kernel", trees, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();

if (errors.Count != 0)
{
    errors.ForEach(error => Console.Error.WriteLine(error));
    return 1;
}

try
{
    File.WriteAllText(args[1], new Translator(compilation).Translate().ReplaceLineEndings("\n"));
    return 0;
}
catch (InvalidOperationException refused)
{
    Console.Error.WriteLine(refused.Message);
    return 1;
}
