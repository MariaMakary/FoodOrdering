using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Client.Web.Options;
using Microsoft.Extensions.Options;

namespace Client.Web.Services;

public class AiService(HttpClient http, IOptions<AiOptions> options, ILogger<AiService> logger) : IAiService
{
    public const string ApiKeyHeader = "x-goog-api-key";
    private const int MaxErrorLength = 300;

    public async Task<IReadOnlyList<string>> SuggestDishesAsync(
        IReadOnlyList<string> pastDishes,
        IReadOnlyList<AiMenuDish> menu,
        int count,
        CancellationToken ct = default)
    {
        AiOptions ai = options.Value;
        if (!ai.IsConfigured || pastDishes.Count == 0 || menu.Count == 0 || count <= 0)
        {
            return [];
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ai.Timeout);

        try
        {
            using HttpRequestMessage request = NewRequest(ai, Prompt(pastDishes, menu, count));
            using HttpResponseMessage response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync(timeout.Token);
                logger.LogWarning("The AI recommendation call failed with {StatusCode}: {Error}",
                    (int)response.StatusCode, error.Length > MaxErrorLength ? error[..MaxErrorLength] : error);
                return [];
            }

            GenerateContentResponse? body = await response.Content.ReadFromJsonAsync<GenerateContentResponse>(timeout.Token);
            string? text = body?.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                logger.LogWarning("The AI recommendation call returned no text");
                return [];
            }

            string[] names = JsonSerializer.Deserialize<string[]>(text) ?? [];
            return names
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(count)
                .ToList();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("The AI recommendation call took longer than {Timeout} and was stopped", ai.Timeout);
            return [];
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "The AI recommendation call could not reach the AI service");
            return [];
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "The AI recommendation call returned an answer that is not a JSON list of names");
            return [];
        }
    }

    private static HttpRequestMessage NewRequest(AiOptions ai, string prompt)
    {
        var url = new Uri(new Uri(ai.BaseUrl.TrimEnd('/') + "/"), $"models/{Uri.EscapeDataString(ai.Model)}:generateContent");
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new
                {
                    parts = new[]
                    {
                        new { text = "You recommend dishes from one restaurant's menu to a returning customer. Only ever answer with dish names copied exactly from the menu." }
                    }
                },
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
                generationConfig = new
                {
                    temperature = 0.4,
                    responseMimeType = "application/json",
                    responseSchema = new { type = "ARRAY", items = new { type = "STRING" } }
                }
            })
        };
        request.Headers.Add(ApiKeyHeader, ai.ApiKey);
        return request;
    }

    private static string Prompt(IReadOnlyList<string> pastDishes, IReadOnlyList<AiMenuDish> menu, int count)
    {
        var prompt = new StringBuilder();
        prompt.AppendLine("The customer's recent orders (dish, times ordered):");
        foreach (var dish in pastDishes.GroupBy(d => d).OrderByDescending(g => g.Count()).ThenBy(g => g.Key))
        {
            prompt.AppendLine($"- {dish.Key}: {dish.Count()}");
        }

        prompt.AppendLine();
        prompt.AppendLine("The menu (dish, category):");
        foreach (AiMenuDish dish in menu)
        {
            prompt.AppendLine($"- {dish.Name}: {dish.Category}");
        }

        prompt.AppendLine();
        prompt.Append($"Pick exactly {count} dishes from the menu that this customer will probably enjoy. ");
        prompt.Append("Prefer dishes they have not ordered yet that match their taste, and mix categories when it makes sense. ");
        prompt.Append($"Answer with a JSON array of {count} dish names, written exactly as in the menu.");
        return prompt.ToString();
    }

    private sealed record GenerateContentResponse(List<Candidate>? Candidates);

    private sealed record Candidate(CandidateContent? Content);

    private sealed record CandidateContent(List<ContentPart>? Parts);

    private sealed record ContentPart(string? Text);
}
