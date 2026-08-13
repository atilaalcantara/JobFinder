using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace JobFinder.Infrastructure.LinkedIn.Models;

/// <summary>
/// Desserializa <see cref="LinkedInScrapedPayload"/> de forma tolerante: em vez de
/// mapear "sections" e "references" diretamente para dicionários estritos (o que
/// falharia diante de qualquer valor inesperado), varre cada entrada manualmente e
/// ignora silenciosamente as que não têm o formato esperado.
///
/// Isso cobre tanto anotações de documentação presentes nos fixtures sanitizados de
/// teste (ex.: chave "_field_notes" com um objeto em vez de string/array) quanto uma
/// eventual mudança de formato do MCP comunitário — nenhum dos dois casos deve
/// derrubar o parsing dos itens válidos ao redor.
/// </summary>
public sealed class LinkedInScrapedPayloadJsonConverter : JsonConverter<LinkedInScrapedPayload>
{
    public override LinkedInScrapedPayload? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var root = JsonNode.Parse(ref reader) as JsonObject;
        if (root is null)
        {
            return null;
        }

        var payload = new LinkedInScrapedPayload
        {
            Url = root["url"]?.GetValueKind() == JsonValueKind.String ? root["url"]!.GetValue<string>() : null,
            Sections = ReadStringSections(root["sections"] as JsonObject),
            JobIds = ReadStringArray(root["job_ids"]),
            References = ReadReferenceSections(root["references"] as JsonObject, options),
        };

        return payload;
    }

    public override void Write(Utf8JsonWriter writer, LinkedInScrapedPayload value, JsonSerializerOptions options)
        => throw new NotSupportedException(
            $"{nameof(LinkedInScrapedPayload)} é somente para leitura de respostas do LinkedIn MCP.");

    private static Dictionary<string, string>? ReadStringSections(JsonObject? sections)
    {
        if (sections is null)
        {
            return null;
        }

        Dictionary<string, string> result = [];
        foreach (var (key, value) in sections)
        {
            if (value?.GetValueKind() == JsonValueKind.String)
            {
                result[key] = value.GetValue<string>();
            }
            // Entradas que não são string (ex: "_field_notes": {...}) são ignoradas de propósito.
        }

        return result;
    }

    private static Dictionary<string, List<LinkedInReference>>? ReadReferenceSections(
        JsonObject? references, JsonSerializerOptions options)
    {
        if (references is null)
        {
            return null;
        }

        Dictionary<string, List<LinkedInReference>> result = [];
        foreach (var (key, value) in references)
        {
            if (value is not JsonArray array)
            {
                // Entradas que não são array (ex: "_field_notes": {...}) são ignoradas de propósito.
                continue;
            }

            List<LinkedInReference> items = [];
            foreach (var element in array)
            {
                if (element is null)
                {
                    continue;
                }

                try
                {
                    var reference = element.Deserialize<LinkedInReference>(options);
                    if (reference is not null)
                    {
                        items.Add(reference);
                    }
                }
                catch (JsonException)
                {
                    // Elemento malformado — ignorado individualmente, não derruba o resto da lista.
                }
            }

            result[key] = items;
        }

        return result;
    }

    private static List<string>? ReadStringArray(JsonNode? node)
    {
        if (node is not JsonArray array)
        {
            return null;
        }

        List<string> result = [];
        foreach (var element in array)
        {
            if (element?.GetValueKind() == JsonValueKind.String)
            {
                result.Add(element.GetValue<string>());
            }
        }

        return result;
    }
}
