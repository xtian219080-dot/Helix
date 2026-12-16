using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Helix.Core.Models;

namespace Helix.Core.Nexus;

public sealed record ChatStreamResult(
    bool Success,
    string FullText,
    bool PartialPreserved,
    string? ErrorMessage);

public sealed record ProactiveAiDecision(
    bool ShouldAsk,
    string Question,
    string Detail);

/// <summary>
/// Streaming OpenAI-compatible Chat Completions client with robust SSE delta parsing,
/// multimodal image support, partial-response preservation on disconnect, and AI proactive assessment.
/// </summary>
public sealed class NexusChatClient : IDisposable
{
    private readonly HttpClient _http;

    public NexusChatClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
    }

    public static bool IsValidEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return false;
        if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme == Uri.UriSchemeHttps) return !string.IsNullOrWhiteSpace(uri.Host);
        // Allow localhost / 127.0.0.1 HTTP for local Ollama / LM Studio
        if (uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)))
            return true;
        return false;
    }

    public async Task<ChatStreamResult> StreamChatAsync(
        string endpoint,
        string apiKey,
        string model,
        string systemPrompt,
        IReadOnlyList<StrandMessage> history,
        string userPrompt,
        IReadOnlyList<InputAttachment>? attachments,
        Action<string> onDelta,
        CancellationToken ct)
    {
        if (!IsValidEndpoint(endpoint))
            return new ChatStreamResult(false, "", false, "接口地址无效，请填写完整的 HTTPS 地址（或本地 http://127.0.0.1 地址）。");
        if (string.IsNullOrWhiteSpace(model))
            return new ChatStreamResult(false, "", false, "请先在「··· 设置中心 → 智能」中填写模型 ID。");

        string payload = BuildChatRequestJson(model, systemPrompt, history, userPrompt, attachments, stream: true);
        using var req = new HttpRequestMessage(HttpMethod.Post, endpoint.Trim());
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(apiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        req.Headers.UserAgent.ParseAdd("Helix/0.15.0");

        var accumulated = new StringBuilder();
        try
        {
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode)
            {
                string errText = await ReadFriendlyHttpErrorAsync(resp, ct);
                return new ChatStreamResult(false, "", false, errText);
            }

            string? mediaType = resp.Content.Headers.ContentType?.MediaType;
            using var stream = await resp.Content.ReadAsStreamAsync();

            if (mediaType is not null && mediaType.ContainsIgnoreCase("application/json"))
            {
                // Non-streaming JSON fallback
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string body = await reader.ReadToEndAsync();
                string? content = ExtractNonStreamContent(body);
                if (!string.IsNullOrEmpty(content))
                {
                    accumulated.Append(content);
                    onDelta(content);
                    return new ChatStreamResult(true, accumulated.ToString(), false, null);
                }
                return new ChatStreamResult(false, "", false, "接口未返回有效文本内容，请检查模型兼容性。");
            }

            using var sseReader = new StreamReader(stream, Encoding.UTF8);
            string? line;
            while ((line = await sseReader.ReadLineAsync()) is not null)
            {
                ct.ThrowIfCancellationRequested();
                if (line.Length == 0 || line.StartsWith(":")) continue;

                // Handle servers that return raw JSON without SSE "data:" prefix
                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && line.TrimStart().StartsWith("{"))
                {
                    string? full = ExtractNonStreamContent(line);
                    if (!string.IsNullOrEmpty(full))
                    {
                        accumulated.Append(full);
                        onDelta(full);
                    }
                    continue;
                }

                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
                string data = line[5..].Trim();
                if (data == "[DONE]") break;
                if (data.Length == 0) continue;

                string? delta = ExtractSseDelta(data);
                if (!string.IsNullOrEmpty(delta))
                {
                    accumulated.Append(delta);
                    onDelta(delta);
                }
            }

            if (accumulated.Length == 0)
                return new ChatStreamResult(false, "", false, "模型未返回文字内容，请检查接口与模型 ID。");

            return new ChatStreamResult(true, accumulated.ToString(), false, null);
        }
        catch (OperationCanceledException)
        {
            string partial = accumulated.ToString();
            return new ChatStreamResult(false, partial, partial.Length > 0, partial.Length > 0 ? "已停止生成，已保留部分回答。" : "已取消生成。");
        }
        catch (Exception ex)
        {
            string partial = accumulated.ToString();
            string msg = partial.Length > 0
                ? $"连接中断，已保留已收到的部分回答（{ex.Message}）。"
                : $"连接失败，请检查网络、HTTPS 接口地址或代理设置（{ex.Message}）。";
            return new ChatStreamResult(false, partial, partial.Length > 0, msg);
        }
    }

    public async Task<(bool Ok, string Message)> TestConnectionAsync(
        string endpoint,
        string apiKey,
        string model,
        CancellationToken ct)
    {
        if (!IsValidEndpoint(endpoint))
            return (false, "接口地址格式不正确，请使用完整 HTTPS 地址。");
        if (string.IsNullOrWhiteSpace(model))
            return (false, "请填写模型 ID。");

        string reply = "";
        var res = await StreamChatAsync(
            endpoint,
            apiKey,
            model,
            "You are a connectivity check endpoint. Reply only OK.",
            [],
            "Reply only OK",
            null,
            d => reply += d,
            ct);

        if (res.Success)
            return (true, $"连接成功！模型返回：{res.FullText.Trim()}");
        return (false, res.ErrorMessage ?? "连接测试失败。");
    }

    public async Task<ProactiveAiDecision?> AssessProactiveAsync(
        string endpoint,
        string apiKey,
        string model,
        string candidateKind,
        string summaryFacts,
        CancellationToken ct)
    {
        if (!IsValidEndpoint(endpoint) || string.IsNullOrWhiteSpace(model)) return null;

        string sys =
            "你是 Helix 的主动介入判断器（Nexus）。请根据本地感知事件，判断是否值得轻声询问用户。" +
            "要求：极度克制、自然、不打扰。仅返回严格 JSON：{\"ask\":true/false,\"question\":\"25字以内的自然中文询问\",\"detail\":\"20字以内补充说明\"}。";

        var result = await StreamChatAsync(
            endpoint, apiKey, model, sys, [],
            $"候选事件类型：{candidateKind}\n摘要：{summaryFacts}",
            null, _ => { }, ct);

        if (!result.Success) return null;
        return ParseProactiveJson(result.FullText);
    }

    public async Task<Helix.Core.Prime.PrimeDecision?> AssessPrimeDecisionAsync(
        string endpoint,
        string apiKey,
        string model,
        HelixState state,
        string observationsSummary,
        string focusState,
        double interruptionCost,
        CancellationToken ct)
    {
        if (!IsValidEndpoint(endpoint) || string.IsNullOrWhiteSpace(model)) return null;

        string sys =
            "你是 Helix Prime 自适应交互决策核心。你必须根据客观观察与当前打扰成本决定交互层级（0=L0安静, 1=L1微提示, 2=L2轻提示, 3=L3主动操作气泡）。" +
            "用户专注时优先选择 silent(0) 或 hint(1)。严禁虚构未观察到的信息，严禁生成任意命令行。" +
            "仅返回严格 JSON：{\"observations\":[],\"inferred_intent\":\"\",\"confidence\":0.75,\"additional_input_needed\":false,\"requested_inputs\":[],\"decision\":\"silent|hint|suggest|prepare|ask\",\"output_type\":\"none|dna_hint|whisper|action_bubble\",\"interaction_level\":0,\"interruption_cost\":0.3,\"expected_value\":0.7,\"message\":\"25字以内\",\"detail\":\"20字以内\",\"actions\":[],\"expires_in\":45}。";

        string prompt = $"当前专注状态：{focusState}（打扰成本 {interruptionCost:0.00}）\n客观观察：{observationsSummary}";
        var result = await StreamChatAsync(endpoint, apiKey, model, sys, [], prompt, null, _ => { }, ct);
        if (!result.Success) return null;
        return Helix.Core.Prime.PrimeDecisionEngine.ParseAndValidateDecisionJson(result.FullText, state, DateTimeOffset.UtcNow);
    }

    public static ProactiveAiDecision? ParseProactiveJson(string text)
    {
        try
        {
            int start = text.IndexOf('{');
            int end = text.LastIndexOf('}');
            if (start < 0 || end <= start) return null;
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            var root = doc.RootElement;
            bool ask = root.TryGetProperty("ask", out var a) && a.ValueKind == JsonValueKind.True;
            string q = root.TryGetProperty("question", out var qp) && qp.ValueKind == JsonValueKind.String ? qp.GetString() ?? "" : "";
            string d = root.TryGetProperty("detail", out var dp) && dp.ValueKind == JsonValueKind.String ? dp.GetString() ?? "" : "";
            return new ProactiveAiDecision(ask, q.Trim(), d.Trim());
        }
        catch
        {
            return null;
        }
    }

    public static string BuildChatRequestJson(
        string model,
        string systemPrompt,
        IReadOnlyList<StrandMessage> history,
        string userPrompt,
        IReadOnlyList<InputAttachment>? attachments,
        bool stream)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("model", model.Trim());
            w.WriteBoolean("stream", stream);
            w.WritePropertyName("messages");
            w.WriteStartArray();

            if (!string.IsNullOrWhiteSpace(systemPrompt))
            {
                w.WriteStartObject();
                w.WriteString("role", "system");
                w.WriteString("content", systemPrompt);
                w.WriteEndObject();
            }

            // Include recent 12 turns for rich continuity while staying compact
            foreach (var m in history.TakeLastCompat(12))
            {
                if (string.IsNullOrWhiteSpace(m.Content)) continue;
                w.WriteStartObject();
                w.WriteString("role", m.Role == "assistant" ? "assistant" : "user");
                w.WriteString("content", m.Content);
                w.WriteEndObject();
            }

            var images = attachments?
                .Where(a => !string.IsNullOrWhiteSpace(a.Base64ImageData))
                .ToList() ?? [];

            w.WriteStartObject();
            w.WriteString("role", "user");
            if (images.Count == 0)
            {
                w.WriteString("content", userPrompt);
            }
            else
            {
                w.WritePropertyName("content");
                w.WriteStartArray();

                w.WriteStartObject();
                w.WriteString("type", "text");
                w.WriteString("text", string.IsNullOrWhiteSpace(userPrompt) ? "请帮我分析这张图片。" : userPrompt);
                w.WriteEndObject();

                foreach (var img in images)
                {
                    string mime = string.IsNullOrWhiteSpace(img.MimeType) ? "image/png" : img.MimeType!;
                    w.WriteStartObject();
                    w.WriteString("type", "image_url");
                    w.WritePropertyName("image_url");
                    w.WriteStartObject();
                    w.WriteString("url", $"data:{mime};base64,{img.Base64ImageData}");
                    w.WriteEndObject();
                    w.WriteEndObject();
                }

                w.WriteEndArray();
            }
            w.WriteEndObject();

            w.WriteEndArray();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    public static string? ExtractSseDelta(string jsonData)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonData);
            if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                return null;
            var first = choices[0];
            if (first.TryGetProperty("delta", out var delta) && delta.ValueKind == JsonValueKind.Object)
            {
                if (delta.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                    return c.GetString();
            }
            if (first.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.Object)
            {
                if (msg.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                    return c.GetString();
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    public static string? ExtractNonStreamContent(string jsonData)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonData);
            if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
                return null;
            var first = choices[0];
            if (first.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                return c.GetString();
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string> ReadFriendlyHttpErrorAsync(HttpResponseMessage resp, CancellationToken ct)
    {
        int code = (int)resp.StatusCode;
        string raw = "";
        try { raw = await resp.Content.ReadAsStringAsync(); } catch { }
        string prefix = code switch
        {
            401 or 403 => "认证失败（401/403），请检查 API 密钥和模型权限。",
            404 => "接口或模型不存在（404），请检查完整端点路径与模型 ID。",
            400 => "请求参数不兼容（400），请确认该接口支持 Chat Completions 格式。",
            429 => "请求触发频率或额度限制（429），请检查余额或稍后再试。",
            >= 500 => $"服务端暂时不可用（{code}），请稍后重试。",
            _ => $"请求失败（HTTP {code}）。"
        };
        if (!string.IsNullOrWhiteSpace(raw) && raw.Length < 180)
            return $"{prefix} {raw}";
        return prefix;
    }

    public void Dispose() => _http.Dispose();
}
