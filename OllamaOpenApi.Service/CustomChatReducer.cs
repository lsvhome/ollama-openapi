using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Shared.DiagnosticIds;
using Microsoft.Shared.Diagnostics;
using Microsoft.Extensions.AI;
using OllamaOpenApi.Dto;
using OllamaOpenApi.Service.Helpers;

namespace OllamaOpenApi.Service;

public class CustomChatReducer : IChatReducer
{

#pragma warning disable MEAI001

    private readonly Session _session;
    private readonly SummarizingChatReducer _summarizingChatReducer;

    public CustomChatReducer(
        Session session,
        SummarizingChatReducer summarizingChatReducer)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _summarizingChatReducer = summarizingChatReducer ?? throw new ArgumentNullException(nameof(summarizingChatReducer));
    }

#pragma warning restore MEAI001

    public async Task<IEnumerable<ChatMessage>> ReduceAsync(IEnumerable<ChatMessage> messages, CancellationToken cancellationToken)
    {
        foreach (var completedPrompt in _session.UserPrompts.Where(p => p.Status == UserPromptStatus.Completed && !p.ChatMessages.Any(m => m.IsSummaryMessage())))
        {
            var userInitialMessage = completedPrompt.ChatMessages.FirstOrDefault(p => p.Role == ChatRole.User && !string.IsNullOrWhiteSpace(p.Text));
            var assistantResponseMessage = completedPrompt.ChatMessages.FirstOrDefault(p => p.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(p.Text));
            completedPrompt.ChatMessages = (await _summarizingChatReducer.ReduceAsync(completedPrompt.ChatMessages, cancellationToken)).ToList();

            if (userInitialMessage != null && assistantResponseMessage != null)
            {
                completedPrompt.ChatMessages.Insert(0, userInitialMessage);
                completedPrompt.ChatMessages.Insert(1, assistantResponseMessage);
            }
        }

        foreach (var inprogressPrompt in _session.UserPrompts.Where(p => p.Status == UserPromptStatus.InProgress))
        {
            inprogressPrompt.ChatMessages = (await _summarizingChatReducer.ReduceAsync(inprogressPrompt.ChatMessages, cancellationToken)).ToList();
        }

        return _session.UserPrompts.SelectMany(p => p.ChatMessages);
    }
}