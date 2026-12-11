using Microsoft.Extensions.AI;

namespace OllamaOpenApi.Service.Helpers;

public static class ChatMessageListExtensions
{
    public static bool AddUnique(this List<ChatMessage> list, ChatMessage item)
    {
        if (string.IsNullOrWhiteSpace(item.MessageId))
        {
            item.MessageId = Guid.NewGuid().ToString();
            //TODO: throw new ArgumentException("ChatMessage.MessageId should not be null or empty");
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
}