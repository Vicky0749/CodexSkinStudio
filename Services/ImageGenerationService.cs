using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CodexSkinStudio.Models;
using Windows.Storage;

namespace CodexSkinStudio.Services;

public sealed class ImageGenerationService
{
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromMinutes(6) };

    public async Task<GeneratedImageResult> GenerateAsync(
        AppSettings settings,
        string apiKey,
        SkinTarget target,
        string userPrompt,
        string? referenceImagePath,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("请先在设置中填写 API 密钥。");
        }

        var definition = SkinTargetCatalog.Get(target);
        var prompt = BuildPrompt(definition, userPrompt, referenceImagePath is not null);
        var endpoint = BuildEndpoint(settings.BaseUrl, referenceImagePath is null ? "images/generations" : "images/edits");

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());

        FileStream? imageStream = null;
        try
        {
            if (referenceImagePath is not null)
            {
                var multipart = new MultipartFormDataContent();
                multipart.Add(new StringContent(settings.Model.Trim()), "model");
                multipart.Add(new StringContent(prompt), "prompt");
                multipart.Add(new StringContent(definition.Size.Replace(" x ", "x")), "size");
                multipart.Add(new StringContent("1"), "n");
                if (!string.Equals(settings.Quality, "auto", StringComparison.OrdinalIgnoreCase))
                {
                    multipart.Add(new StringContent(settings.Quality), "quality");
                }

                imageStream = File.OpenRead(referenceImagePath);
                var imageContent = new StreamContent(imageStream);
                imageContent.Headers.ContentType = new MediaTypeHeaderValue(GetMimeType(referenceImagePath));
                multipart.Add(imageContent, "image", Path.GetFileName(referenceImagePath));
                request.Content = multipart;
            }
            else
            {
                var payload = new Dictionary<string, object?>
                {
                    ["model"] = settings.Model.Trim(),
                    ["prompt"] = prompt,
                    ["size"] = definition.Size.Replace(" x ", "x"),
                    ["n"] = 1
                };
                if (!string.Equals(settings.Quality, "auto", StringComparison.OrdinalIgnoreCase))
                {
                    payload["quality"] = settings.Quality;
                }

                request.Content = new StringContent(
                    JsonSerializer.Serialize(payload),
                    Encoding.UTF8,
                    "application/json");
            }

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(ExtractError(responseText, response.StatusCode));
            }

            return await SaveResultAsync(responseText, cancellationToken);
        }
        finally
        {
            imageStream?.Dispose();
        }
    }

    private async Task<GeneratedImageResult> SaveResultAsync(string responseText, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(responseText);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.GetArrayLength() == 0)
        {
            throw new InvalidOperationException("生图服务没有返回图片数据。");
        }

        var first = data[0];
        var revisedPrompt = first.TryGetProperty("revised_prompt", out var revised) ? revised.GetString() : null;
        byte[] bytes;

        if (first.TryGetProperty("b64_json", out var base64Node) && !string.IsNullOrWhiteSpace(base64Node.GetString()))
        {
            bytes = Convert.FromBase64String(base64Node.GetString()!);
        }
        else if (first.TryGetProperty("url", out var urlNode) && Uri.TryCreate(urlNode.GetString(), UriKind.Absolute, out var uri))
        {
            bytes = await _httpClient.GetByteArrayAsync(uri, cancellationToken);
        }
        else
        {
            throw new InvalidOperationException("生图服务返回了无法识别的图片格式。");
        }

        var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync(
            "Generated",
            CreationCollisionOption.OpenIfExists);
        var file = await folder.CreateFileAsync(
            $"skin-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.png",
            CreationCollisionOption.GenerateUniqueName);
        await FileIO.WriteBytesAsync(file, bytes);
        return new GeneratedImageResult(file.Path, revisedPrompt);
    }

    private static string BuildPrompt(SkinTargetDefinition definition, string userPrompt, bool hasReference)
    {
        var referenceInstruction = hasReference
            ? " Preserve the identity, outfit cues, and defining visual traits of the uploaded reference while changing the pose and composition."
            : string.Empty;
        var userInstruction = string.IsNullOrWhiteSpace(userPrompt) ? string.Empty : $" Art direction: {userPrompt.Trim()}";
        return definition.PromptTemplate + referenceInstruction + userInstruction;
    }

    private static Uri BuildEndpoint(string baseUrl, string path)
    {
        var normalized = baseUrl.Trim().TrimEnd('/') + "/";
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var baseUri))
        {
            throw new InvalidOperationException("API 地址格式不正确。");
        }

        return new Uri(baseUri, path);
    }

    private static string ExtractError(string responseText, System.Net.HttpStatusCode statusCode)
    {
        try
        {
            using var document = JsonDocument.Parse(responseText);
            if (document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message))
                {
                    return $"生图失败 ({(int)statusCode})：{message.GetString()}";
                }
                if (error.ValueKind == JsonValueKind.String)
                {
                    return $"生图失败 ({(int)statusCode})：{error.GetString()}";
                }
            }
        }
        catch
        {
        }

        var compact = responseText.Length > 500 ? responseText[..500] : responseText;
        return $"生图失败 ({(int)statusCode})：{compact}";
    }

    private static string GetMimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        _ => "image/png"
    };
}
