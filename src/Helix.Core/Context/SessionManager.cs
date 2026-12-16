using Helix.Core.Models;

namespace Helix.Core.Context;

/// <summary>
/// Multi-session conversation manager.
/// Keeps every conversation topic clean &amp; isolated in its own StrandSession while preserving
/// zero-loss backwards migration from earlier single-stream messages and supporting user-editable titles.
/// </summary>
public static class SessionManager
{
    public const string DefaultSessionTitle = "新对话";

    /// <summary>
    /// Ensures HelixState always has at least one active StrandSession and migrates any legacy
    /// messages without a SessionId into an archived session without losing a single message.
    /// </summary>
    public static StrandSession EnsureSessionsInitialized(HelixState state)
    {
        if (state.Sessions.Count == 0)
        {
            if (state.Messages.Count > 0)
            {
                string firstUserText = state.Messages.FirstOrDefault(m => m.Role == "user" && !string.IsNullOrWhiteSpace(m.Content))?.Content ?? "";
                string autoTitle = GenerateAutoTitle(firstUserText, fallback: "历史对话归档");
                var archived = new StrandSession
                {
                    Title = autoTitle,
                    TitleCustomized = false,
                    MatterId = state.Messages[^1].MatterId ?? state.ActiveMatterId,
                    CreatedAtUtc = state.Messages[0].TimestampUtc,
                    UpdatedAtUtc = state.Messages[^1].TimestampUtc,
                    Preview = TruncatePreview(state.Messages[^1].Content)
                };
                foreach (var msg in state.Messages)
                    msg.SessionId = archived.Id;
                state.Sessions.Add(archived);
                state.ActiveSessionId = archived.Id;
                return archived;
            }

            var initial = CreateSession(state, DefaultSessionTitle, state.ActiveMatterId, customized: false);
            return initial;
        }

        // Attach any orphan messages (from older builds) to the first session
        var fallbackSession = state.Sessions.FirstOrDefault(s => s.Id == state.ActiveSessionId) ?? state.Sessions[0];
        foreach (var msg in state.Messages)
        {
            if (string.IsNullOrWhiteSpace(msg.SessionId))
                msg.SessionId = fallbackSession.Id;
        }

        if (string.IsNullOrWhiteSpace(state.ActiveSessionId) || !state.Sessions.Any(s => s.Id == state.ActiveSessionId))
            state.ActiveSessionId = fallbackSession.Id;

        return state.Sessions.First(s => s.Id == state.ActiveSessionId);
    }

    public static StrandSession CreateSession(
        HelixState state,
        string? title = null,
        string? matterId = null,
        bool customized = false)
    {
        var now = DateTimeOffset.UtcNow;
        var session = new StrandSession
        {
            Title = string.IsNullOrWhiteSpace(title) ? DefaultSessionTitle : SanitizeTitle(title),
            TitleCustomized = customized && !string.IsNullOrWhiteSpace(title),
            MatterId = matterId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Preview = ""
        };
        state.Sessions.Insert(0, session);
        state.ActiveSessionId = session.Id;
        return session;
    }

    public static StrandSession? SwitchSession(HelixState state, string sessionId)
    {
        var target = state.Sessions.FirstOrDefault(s => s.Id == sessionId);
        if (target is null) return null;
        state.ActiveSessionId = target.Id;
        return target;
    }

    public static StrandSession? RenameSession(HelixState state, string sessionId, string newTitle)
    {
        var target = state.Sessions.FirstOrDefault(s => s.Id == sessionId);
        if (target is null) return null;
        string cleaned = SanitizeTitle(newTitle);
        if (string.IsNullOrWhiteSpace(cleaned)) return target;
        target.Title = cleaned;
        target.TitleCustomized = true;
        target.UpdatedAtUtc = DateTimeOffset.UtcNow;
        return target;
    }

    public static StrandSession DeleteSession(HelixState state, string sessionId)
    {
        state.Sessions.RemoveAll(s => s.Id == sessionId);
        state.Messages.RemoveAll(m => m.SessionId == sessionId);

        if (state.Sessions.Count == 0)
            return CreateSession(state, DefaultSessionTitle, state.ActiveMatterId, customized: false);

        if (state.ActiveSessionId == sessionId || !state.Sessions.Any(s => s.Id == state.ActiveSessionId))
        {
            var next = state.Sessions.OrderByDescending(s => s.UpdatedAtUtc).First();
            state.ActiveSessionId = next.Id;
            return next;
        }
        return state.Sessions.First(s => s.Id == state.ActiveSessionId);
    }

    public static List<StrandMessage> GetMessagesForSession(HelixState state, string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) return new List<StrandMessage>();
        return state.Messages.Where(m => m.SessionId == sessionId).ToList();
    }

    private static readonly HashSet<string> GreetingPhrases = new(StringComparer.OrdinalIgnoreCase)
    {
        "你好", "您好", "嗨", "哈喽", "在吗", "在么", "hi", "hello", "hey", "早", "早上好", "上午好", "下午好", "晚上好", "测试", "test", "?", "？", "嗯", "好的", "ok"
    };

    public static bool IsGreetingOnly(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        string trimmed = text.Trim().TrimEnd('!', '！', '?', '？', '.', '。', '~', '～');
        return trimmed.Length == 0 || GreetingPhrases.Contains(trimmed);
    }

    public static void TouchSessionOnTurn(
        HelixState state,
        StrandSession session,
        string userText,
        string? assistantPreview = null,
        string? matterId = null)
    {
        session.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(matterId))
            session.MatterId = matterId;

        // Auto-generate a crisp title from the first SUBSTANTIVE user prompt (never freeze on "你好"!)
        if (!session.TitleCustomized &&
            (string.IsNullOrWhiteSpace(session.Title) ||
             session.Title == DefaultSessionTitle ||
             IsGreetingOnly(session.Title)) &&
            !IsGreetingOnly(userText))
        {
            session.Title = GenerateAutoTitle(userText, DefaultSessionTitle);
        }

        string previewSrc = !string.IsNullOrWhiteSpace(assistantPreview) ? assistantPreview! : userText;
        if (!string.IsNullOrWhiteSpace(previewSrc))
            session.Preview = TruncatePreview(previewSrc);

        // Keep most recently updated session near top
        state.Sessions.Remove(session);
        state.Sessions.Insert(0, session);
    }

    public static string GenerateAutoTitle(string? text, string fallback = DefaultSessionTitle)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        string cleaned = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        while (cleaned.Contains("  ")) cleaned = cleaned.Replace("  ", " ");
        cleaned = cleaned.TrimStart('请', '帮', '我', '问', '下', '一', '个', '：', ':', ' ');
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = text.Trim();
        return cleaned.Length > 18 ? cleaned[..18] + "…" : cleaned;
    }

    public static string SanitizeTitle(string raw)
    {
        string cleaned = (raw ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return cleaned.Length > 40 ? cleaned[..40] : cleaned;
    }

    private static string TruncatePreview(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string cleaned = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return cleaned.Length > 48 ? cleaned[..48] + "…" : cleaned;
    }
}
