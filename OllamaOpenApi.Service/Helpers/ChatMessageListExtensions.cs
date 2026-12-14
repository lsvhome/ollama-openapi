using Microsoft.Extensions.AI;

namespace OllamaOpenApi.Service.Helpers;

public static class ChatMessageListExtensions
{
    public static bool AddUnique(this List<ChatMessage> list, ChatMessage item)
    {
        if (string.IsNullOrWhiteSpace(item.MessageId))
        {
            item.MessageId = Guid.NewGuid().ToString();
            // TODO: throw new ArgumentException("ChatMessage.MessageId should not be null or empty");
        }

        if (!item.CreatedAt.HasValue)
        {
            item.CreatedAt = DateTimeOffset.Now;
            // TODO: throw new ArgumentException("ChatMessage.CreatedAt should not be null or empty");
        }

        if (!list.Exists(m => m.MessageId == item.MessageId))
        {
            list.Add(item);
            return true;
        }

        return false;
    }

    public static void AddRangeUnique(this List<ChatMessage> list, IEnumerable<ChatMessage> items)
    {
        foreach (var item in items)
        {
            list.AddUnique(item);
        }
    }

    public static bool InsertUnique(this List<ChatMessage> list, int index, ChatMessage item)
    {
        if (string.IsNullOrWhiteSpace(item.MessageId))
        {
            item.MessageId = Guid.NewGuid().ToString();
            // TODO: throw new ArgumentException("ChatMessage.MessageId should not be null or empty");
        }

        if (!item.CreatedAt.HasValue)
        {
            item.CreatedAt = DateTimeOffset.Now;
            // TODO: throw new ArgumentException("ChatMessage.CreatedAt should not be null or empty");
        }

        if (!list.Exists(m => m.MessageId == item.MessageId))
        {
            list.Insert(0, item);
            return true;
        }

        return false;
    }

    public static void InsertRangeUnique(this List<ChatMessage> list, int index, IEnumerable<ChatMessage> items)
    {
        foreach (var item in items)
        {
            list.InsertUnique(index, item);
            index++;
        }
    }

    private const string summaryKey = "__summary__"; // Microsoft.Extensions.AI.SummarizingChatReducer.SummaryKey
    public static bool IsSummaryMessage(this ChatMessage message)
    {
        return message.AdditionalProperties?.TryGetValue<string>(summaryKey, out var summaryValue) == true;
    }

    public static bool IsReasoningMessage(this ChatMessage message)
    {
        return message.Contents.OfType<TextReasoningContent>().Any();
    }

    public static string SummaryMessage(this ChatMessage message)
    {
        if (message.IsSummaryMessage())
        {
            if (message.AdditionalProperties?.TryGetValue<string>(summaryKey, out string? summaryValue) == true)
            {
                return summaryValue ?? string.Empty;
            }
        }

        return string.Empty;
    }
}