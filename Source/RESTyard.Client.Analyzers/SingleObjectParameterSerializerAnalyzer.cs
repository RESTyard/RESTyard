using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RESTyard.Client.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class SingleObjectParameterSerializerAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "RYC002";

    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Use the object parameter serializer",
        messageFormat: "Use {0} instead of the obsolete {1}",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name,
            MemberBindingExpressionSyntax binding => binding.Name,
            SimpleNameSyntax simpleName => simpleName,
            _ => null,
        };

        if (name?.Identifier.ValueText is not ("WithSingleNewtonsoftJsonObjectParameterSerializer" or "WithSingleSystemTextJsonObjectParameterSerializer")
            || context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method
            || GetReplacementName(method) is not { } replacementName)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, name.GetLocation(), replacementName, method.Name));
    }

    internal static string? GetReplacementName(IMethodSymbol method) =>
        (method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), method.Name) switch
        {
            ("global::RESTyard.Client.Extensions.NewtonsoftJson.NewtonsoftJsonExtensions", "WithSingleNewtonsoftJsonObjectParameterSerializer")
                => "WithNewtonsoftJsonObjectParameterSerializer",
            ("global::RESTyard.Client.Extensions.SystemTextJson.SystemTextJsonExtensions", "WithSingleSystemTextJsonObjectParameterSerializer")
                => "WithSystemTextJsonObjectParameterSerializer",
            _ => null,
        };
}
