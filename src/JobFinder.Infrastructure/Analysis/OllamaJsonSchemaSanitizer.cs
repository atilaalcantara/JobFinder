using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace JobFinder.Infrastructure.Analysis;

/// <summary>
/// Simplifica o JSON Schema gerado por <see cref="System.Text.Json.Schema.JsonSchemaExporter"/>
/// para um subconjunto compatível com o conversor JSON-Schema→GBNF usado pelo Ollama/llama.cpp
/// para "structured output"/grammar-constrained decoding.
///
/// Três comportamentos reais foram confirmados via testes manuais (curl direto ao Ollama,
/// com o modelo/config de produção — gemma4:e2b-it-qat, think=false, temperature=0):
///
/// 1. O schema "idiomático" gerado pelo System.Text.Json para propriedades anuláveis usa
///    uniões de tipo no formato <c>"type": ["string", "null"]</c> (um ARRAY como valor de
///    "type"). Esse formato específico faz o motor de grammar do Ollama falhar com
///    <c>"Failed to initialize samplers: failed to parse grammar"</c>. Para <c>double?</c>,
///    o STJ ainda soma "string" à união (<c>"type": ["string", "number", "null"]</c>, para
///    acomodar NaN/Infinity como string) — sempre preferimos "number" nesse caso.
///
/// 2. Sem uma lista "required", nada obriga o modelo a emitir TODAS as propriedades — com um
///    system prompt grande (regras anti-alucinação), o modelo às vezes emitia só
///    "summary"/"potentialMismatches" e omitia "isJobOpportunity" por completo, que então
///    desserializava silenciosamente como <see langword="false"/> (default de bool). Marcar
///    todas as propriedades como obrigatórias (padrão também usado por "strict mode" de outros
///    provedores de Structured Output) resolve isso.
///
/// 3. Marcar TUDO como obrigatório (item 2) tem um efeito colateral perigoso combinado com a
///    remoção ingênua de "null" (item 1): campos onde ausência de informação é um estado real
///    (ex.: "MinimumYearsExperience" quando a vaga não menciona anos) deixavam de poder ser
///    <see langword="null"/> — o modelo era forçado a inventar um valor só para satisfazer o
///    schema. A forma <c>"type": [...]</c> não aceita null nesse grammar, mas
///    <c>"anyOf": [{"type": "..."}, {"type": "null"}]</c> É aceita E permite o modelo responder
///    null de verdade mesmo com a propriedade marcada como "required" (required exige que a
///    CHAVE esteja presente no JSON, não que o valor seja não-nulo). Isso é aplicado apenas a
///    campos escalares (string/number/boolean) — coleções (array) nunca precisam ser nulas no
///    Domain, pois ausência já é representada por lista vazia.
/// </summary>
public static class OllamaJsonSchemaSanitizer
{
    /// <summary>
    /// Opções usadas tanto para gerar o schema quanto para desserializar a resposta do modelo —
    /// uma única fonte de verdade, para que os dois nunca fiquem dessincronizados.
    /// </summary>
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    /// <summary>Gera o Structured Output schema de <typeparamref name="T"/> já sanitizado (ver <see cref="Simplify"/>).</summary>
    public static JsonNode BuildSchema<T>() =>
        SerializerOptions.GetJsonSchemaAsNode(typeof(T), new JsonSchemaExporterOptions { TransformSchemaNode = Simplify });

    public static JsonNode Simplify(JsonSchemaExporterContext context, JsonNode node)
    {
        if (node is not JsonObject obj)
        {
            return node;
        }

        if (obj.TryGetPropertyValue("type", out var typeNode) && typeNode is JsonArray typeArray)
        {
            var allTypes = typeArray.Select(n => n?.GetValue<string>()).Where(t => t is not null).Select(t => t!).ToList();
            var isNullable = allTypes.Contains("null");
            var remaining = allTypes.Where(t => t != "null").ToList();

            // "number" é sempre preferível a "string" quando ambos aparecem (caso de tipos
            // de ponto flutuante, cuja união com string existe só para NaN/Infinity — não usados aqui).
            if (remaining.Contains("number"))
            {
                remaining = ["number"];
            }

            obj.Remove("type");

            // "pattern" só aparecia combinado com a união string/number acima (ex.: decimal); sem a
            // união, o pattern deixa de fazer sentido e alguns conversores de grammar não o suportam.
            obj.Remove("pattern");

            if (isNullable && remaining.Count == 1 && remaining[0] is "string" or "number" or "boolean")
            {
                obj["anyOf"] = new JsonArray(
                    new JsonObject { ["type"] = remaining[0] },
                    new JsonObject { ["type"] = "null" });
            }
            else if (remaining.Count == 1)
            {
                obj["type"] = remaining[0];
            }
            else if (remaining.Count > 1)
            {
                obj["type"] = new JsonArray([.. remaining.Select(r => (JsonNode)r)]);
            }
        }

        // Força a presença de todas as propriedades no JSON gerado (ver item 2 acima). Campos
        // opcionais continuam podendo valer null (ver item 3) — o mapper normaliza o restante.
        if (obj.TryGetPropertyValue("properties", out var propertiesNode) && propertiesNode is JsonObject properties)
        {
            obj["required"] = new JsonArray([.. properties.Select(p => (JsonNode)p.Key)]);
        }

        return obj;
    }
}
