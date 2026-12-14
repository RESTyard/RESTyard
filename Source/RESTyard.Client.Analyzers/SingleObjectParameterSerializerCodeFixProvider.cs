using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;

namespace RESTyard.Client.Analyzers;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(SingleObjectParameterSerializerCodeFixProvider)), Shared]
public class SingleObjectParameterSerializerCodeFixProvider : CodeFixProvider
{
    public sealed override ImmutableArray<string> FixableDiagnosticIds { get; } = [SingleObjectParameterSerializerAnalyzer.DiagnosticId];

    public override FixAllProvider? GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var diagnostic = context.Diagnostics.First();
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var name = root?.FindNode(diagnostic.Location.SourceSpan) as SimpleNameSyntax;
        var invocation = name?.FirstAncestorOrSelf<InvocationExpressionSyntax>();
        if (root is null || name is null || invocation is null)
        {
            return;
        }

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel?.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || SingleObjectParameterSerializerAnalyzer.GetReplacementName(method) is not { } replacementName)
        {
            return;
        }

        // JsonWriterOptions cannot be passed to the replacement's JsonSerializerOptions parameter.
        if (method.Name == "WithSingleSystemTextJsonObjectParameterSerializer"
            && invocation.ArgumentList.Arguments.Any(argument =>
                !argument.Expression.IsKind(SyntaxKind.DefaultLiteralExpression)
                && semanticModel.GetTypeInfo(argument.Expression, context.CancellationToken).ConvertedType?.ToDisplayString()
                    == "System.Text.Json.JsonWriterOptions"))
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title: $"Use {replacementName}",
                equivalenceKey: SingleObjectParameterSerializerAnalyzer.DiagnosticId,
                createChangedDocument: cancellationToken => UseObjectParameterSerializerAsync(context.Document, name, replacementName, cancellationToken)),
            diagnostic);
    }

    private static async Task<Document> UseObjectParameterSerializerAsync(
        Document document,
        SimpleNameSyntax name,
        string replacementName,
        CancellationToken cancellationToken)
    {
        var replacement = SyntaxFactory.IdentifierName(replacementName).WithTriviaFrom(name);
        var editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
        editor.ReplaceNode(name, replacement);
        return editor.GetChangedDocument();
    }
}
