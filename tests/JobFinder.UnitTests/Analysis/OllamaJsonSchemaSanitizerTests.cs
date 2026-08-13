using System.Text.Json.Nodes;
using JobFinder.Infrastructure.Analysis;
using JobFinder.Infrastructure.Analysis.Models;

namespace JobFinder.UnitTests.Analysis;

public sealed class OllamaJsonSchemaSanitizerTests
{
    private static JsonObject BuildSchema() =>
        (JsonObject)OllamaJsonSchemaSanitizer.BuildSchema<JobOpportunityAnalysisResponse>();

    [Fact]
    public void BuildSchema_ContainsNoTypeArrays()
    {
        // O motor de grammar do Ollama rejeita "type" como array (ver documentação da classe);
        // percorre o schema inteiro garantindo que nenhum nó regrediu para esse formato.
        var schema = BuildSchema();

        AssertNoTypeArrays(schema);
    }

    private static void AssertNoTypeArrays(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj.TryGetPropertyValue("type", out var type))
                {
                    Assert.False(type is JsonArray, $"Nó não deveria ter 'type' como array: {obj.ToJsonString()}");
                }

                foreach (var (_, value) in obj)
                {
                    AssertNoTypeArrays(value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    AssertNoTypeArrays(item);
                }

                break;
        }
    }

    [Fact]
    public void BuildSchema_MarksAllTopLevelPropertiesAsRequired()
    {
        var schema = BuildSchema();
        var properties = (JsonObject)schema["properties"]!;
        var required = schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet();

        foreach (var propertyName in properties.Select(p => p.Key))
        {
            Assert.Contains(propertyName, required);
        }

        Assert.Equal(properties.Count, required.Count);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("primaryStack")]
    [InlineData("minimumYearsExperience")]
    public void BuildSchema_ScalarOptionalFields_AllowNullViaAnyOf(string propertyName)
    {
        var schema = BuildSchema();
        var property = (JsonObject)schema["properties"]![propertyName]!;

        Assert.True(property.ContainsKey("anyOf"), $"'{propertyName}' deveria expressar nullability via 'anyOf'.");

        var branches = property["anyOf"]!.AsArray();
        var branchTypes = branches.Select(b => (string)b!["type"]!).ToList();

        Assert.Contains("null", branchTypes);
        Assert.Contains(branchTypes, t => t != "null");
    }

    [Theory]
    [InlineData("requiredSkills")]
    [InlineData("preferredSkills")]
    [InlineData("potentialMismatches")]
    public void BuildSchema_ListFields_AreNeverNullable(string propertyName)
    {
        // Ausência de itens é representada por lista vazia, nunca por null — arrays não
        // precisam (e não devem) ganhar o tratamento "anyOf" aplicado aos campos escalares.
        var schema = BuildSchema();
        var property = (JsonObject)schema["properties"]![propertyName]!;

        Assert.False(property.ContainsKey("anyOf"));
        Assert.Equal("array", (string)property["type"]!);
    }

    [Fact]
    public void BuildSchema_IsJobOpportunity_IsPlainRequiredBoolean()
    {
        var schema = BuildSchema();
        var property = (JsonObject)schema["properties"]!["isJobOpportunity"]!;

        Assert.Equal("boolean", (string)property["type"]!);
        Assert.False(property.ContainsKey("anyOf"));
    }

    [Fact]
    public void BuildSchema_EnumFields_HaveNoTypeKeyword()
    {
        // Seniority/WorkMode/BrazilEligibility já têm um valor "Unknown" — não precisam de null.
        var schema = BuildSchema();

        foreach (var propertyName in new[] { "seniority", "workMode", "brazilEligibility" })
        {
            var property = (JsonObject)schema["properties"]![propertyName]!;
            Assert.True(property.ContainsKey("enum"));
            Assert.False(property.ContainsKey("anyOf"));
        }
    }

    [Fact]
    public void BuildSchema_ContainsNoPatternKeyword()
    {
        var schema = BuildSchema();

        AssertNoPattern(schema);
    }

    private static void AssertNoPattern(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                Assert.False(obj.ContainsKey("pattern"), $"Nó não deveria conter 'pattern': {obj.ToJsonString()}");
                foreach (var (_, value) in obj)
                {
                    AssertNoPattern(value);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    AssertNoPattern(item);
                }

                break;
        }
    }

    [Fact]
    public void BuildSchema_IsDeterministic()
    {
        var first = OllamaJsonSchemaSanitizer.BuildSchema<JobOpportunityAnalysisResponse>().ToJsonString();
        var second = OllamaJsonSchemaSanitizer.BuildSchema<JobOpportunityAnalysisResponse>().ToJsonString();

        Assert.Equal(first, second);
    }
}
