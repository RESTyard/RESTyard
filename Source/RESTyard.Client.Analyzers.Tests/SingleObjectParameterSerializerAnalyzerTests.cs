using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace RESTyard.Client.Analyzers.Tests;

public class SingleObjectParameterSerializerAnalyzerTests : VerifyAnalyzer
{
    public SingleObjectParameterSerializerAnalyzerTests() : base()
    {
    }

    [Theory]
    [InlineData("NewtonsoftJson")]
    [InlineData("SystemTextJson")]
    public async Task ReplacesObsoleteSerializer(string library)
    {
        var code = $$"""
            using RESTyard.Client.Builder;
            using RESTyard.Client.Extensions.{{library}};

            public class Test
            {
                public IHypermediaResolverBuilder Configure(IHypermediaResolverBuilder builder)
                    => builder.WithSingle{{library}}ObjectParameterSerializer();
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics =>
            {
                var diagnostic = diagnostics.Should().ContainSingle().Subject;
                diagnostic.Id.Should().Be(SingleObjectParameterSerializerAnalyzer.DiagnosticId);
                code.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length)
                    .Should().Be($"WithSingle{library}ObjectParameterSerializer");
                diagnostic.GetMessage().Should().Contain($"Use With{library}ObjectParameterSerializer");
            },
            callingMethod: $"{nameof(ReplacesObsoleteSerializer)}_{library}");
    }

    [Theory]
    [InlineData("NewtonsoftJson", "formatting: Newtonsoft.Json.Formatting.Indented")]
    [InlineData("SystemTextJson", "options: default")]
    public async Task PreservesArgumentsAndTrivia(string library, string argument)
    {
        var code = $$"""
            using RESTyard.Client.Builder;
            using RESTyard.Client.Extensions.{{library}};

            public class Test
            {
                public IHypermediaResolverBuilder Configure(IHypermediaResolverBuilder builder)
                    => builder./* serializer */ WithSingle{{library}}ObjectParameterSerializer /* options */ ({{argument}});
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics => diagnostics.Should().ContainSingle().Which.Id.Should().Be(SingleObjectParameterSerializerAnalyzer.DiagnosticId),
            callingMethod: $"{nameof(PreservesArgumentsAndTrivia)}_{library}");
    }

    [Theory]
    [InlineData("NewtonsoftJson", "Static")]
    [InlineData("SystemTextJson", "Static")]
    [InlineData("NewtonsoftJson", "UsingStatic")]
    [InlineData("SystemTextJson", "UsingStatic")]
    [InlineData("NewtonsoftJson", "Conditional")]
    [InlineData("SystemTextJson", "Conditional")]
    public async Task ReplacesOtherInvocationForms(string library, string form)
    {
        var method = $"WithSingle{library}ObjectParameterSerializer";
        var invocation = form switch
        {
            "Static" => $"{library}Extensions.{method}(builder: builder)",
            "UsingStatic" => $"builder.{method}()",
            _ => $"builder?.{method}()",
        };
        var code = $$"""
            using RESTyard.Client.Builder;
            using static RESTyard.Client.Extensions.{{library}}.{{library}}Extensions;
            using {{library}}Extensions = RESTyard.Client.Extensions.{{library}}.{{library}}Extensions;

            public class Test
            {
                public IHypermediaResolverBuilder Configure(IHypermediaResolverBuilder builder)
                    => {{invocation}};
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics => diagnostics.Should().ContainSingle().Which.Id.Should().Be(SingleObjectParameterSerializerAnalyzer.DiagnosticId),
            callingMethod: $"{nameof(ReplacesOtherInvocationForms)}_{library}_{form}");
    }

    [Fact]
    public async Task DoesNotReportReplacementMethodsOrUnrelatedMethods()
    {
        var code = """
            using RESTyard.Client.Builder;
            using RESTyard.Client.Extensions.NewtonsoftJson;
            using RESTyard.Client.Extensions.SystemTextJson;

            public class Test
            {
                public void Configure(IHypermediaResolverBuilder builder)
                {
                    builder.WithNewtonsoftJsonObjectParameterSerializer();
                    builder.WithSystemTextJsonObjectParameterSerializer();
                    WithSingleNewtonsoftJsonObjectParameterSerializer();
                    this.WithSingleSystemTextJsonObjectParameterSerializer();
                }

                public void WithSingleNewtonsoftJsonObjectParameterSerializer() { }
                public void WithSingleSystemTextJsonObjectParameterSerializer() { }
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics => diagnostics.Should().BeEmpty());
    }

    [Fact]
    public async Task ReportsWriterOptionsWithoutOfferingInvalidRename()
    {
        var code = """
            using System.Text.Json;
            using RESTyard.Client.Builder;
            using RESTyard.Client.Extensions.SystemTextJson;

            public class Test
            {
                public IHypermediaResolverBuilder Configure(IHypermediaResolverBuilder builder, JsonWriterOptions options)
                    => builder.WithSingleSystemTextJsonObjectParameterSerializer(options);
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics => diagnostics.Should().ContainSingle().Which.Id.Should().Be(SingleObjectParameterSerializerAnalyzer.DiagnosticId),
            expectCodeFix: false);
    }

    [Fact]
    public async Task DoesNotOfferReplacementForImplicitlyConvertedWriterOptions()
    {
        var code = """
            using System.Text.Json;
            using RESTyard.Client.Builder;
            using RESTyard.Client.Extensions.SystemTextJson;

            public readonly struct CustomOptions
            {
                public static implicit operator JsonWriterOptions(CustomOptions options) => default;
            }

            public class Test
            {
                public IHypermediaResolverBuilder Configure(IHypermediaResolverBuilder builder, CustomOptions options)
                    => builder.WithSingleSystemTextJsonObjectParameterSerializer(options);
            }
            """;

        await Verify(
            code,
            new SingleObjectParameterSerializerAnalyzer(),
            new SingleObjectParameterSerializerCodeFixProvider(),
            diagnostics => diagnostics.Should().ContainSingle().Which.Id.Should().Be(SingleObjectParameterSerializerAnalyzer.DiagnosticId),
            expectCodeFix: false);
    }
}
