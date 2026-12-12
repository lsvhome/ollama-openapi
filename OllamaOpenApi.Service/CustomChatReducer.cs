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

    private readonly ILogger<CustomChatReducer> _logger;
    private readonly Session _session;
    private readonly SummarizingChatReducer _summarizingChatReducer;

    public CustomChatReducer(
        ILogger<CustomChatReducer> logger,
        Session session,
        SummarizingChatReducer summarizingChatReducer)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _summarizingChatReducer = summarizingChatReducer ?? throw new ArgumentNullException(nameof(summarizingChatReducer));
    }

#pragma warning restore MEAI001

    public async Task<IEnumerable<ChatMessage>> ReduceAsync(IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        _logger.LogDebug("ReduceAsync begin");
        try
        {

            foreach (var completedPrompt in _session.UserPrompts.Where(p =>
                         p.Status == UserPromptStatus.Completed && !p.ChatMessages.Any(m => m.IsSummaryMessage())))
            {
                _logger.LogDebug("ReduceAsync completedPrompt {completedPromptId}", completedPrompt.Id);
                var userInitialMessage = completedPrompt.ChatMessages.FirstOrDefault(p =>
                    p.Role == ChatRole.User && !string.IsNullOrWhiteSpace(p.Text));
                var assistantResponseMessage = completedPrompt.ChatMessages.FirstOrDefault(p =>
                    p.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(p.Text));

                if (userInitialMessage != null && !string.IsNullOrWhiteSpace(assistantResponseMessage?.Text) && completedPrompt.ChatMessages.Count > 2)
                {
                    completedPrompt.ChatMessages.Clear();
                    completedPrompt.ChatMessages.Insert(0, userInitialMessage);
                    completedPrompt.ChatMessages.Insert(1, assistantResponseMessage);
                    completedPrompt.ChatMessages = completedPrompt.ChatMessages.DistinctBy(m => m.MessageId).ToList();
                    _logger.LogDebug(
                        "Userprompt id {promptId} has been reduced: usermessageId:{usermessageId}, assistantrsponsemessageid:{assistantrsponsemessageid}",
                        completedPrompt.Id, userInitialMessage.MessageId, assistantResponseMessage.MessageId);
                }
                else
                {
                    _logger.LogDebug("Userprompt id {promptId} has been skept. messages count is {msgcount}", completedPrompt.Id, completedPrompt.ChatMessages.Count);
                }
            }

            foreach (var inprogressPrompt in _session.UserPrompts.Where(p => p.Status == UserPromptStatus.InProgress))
            {
                _logger.LogDebug("ReduceAsync inprogressPrompt {inprogressPrompt}", inprogressPrompt.Id);
                var reducedList =
                    (await _summarizingChatReducer.ReduceAsync(inprogressPrompt.ChatMessages, cancellationToken))
                    .DistinctBy(m => m.MessageId).ToList();
                _logger.LogDebug(
                    "For inprogress userprompt id {inprogressId} chat messages left ({before}/{after}): [{messageids}] ",
                    inprogressPrompt.Id, inprogressPrompt.ChatMessages.Count, reducedList.Count,
                    string.Join(",", reducedList.Select(p => p.MessageId)));
                inprogressPrompt.ChatMessages = reducedList;
            }

            var ret = _session.UserPrompts.SelectMany(p => p.ChatMessages).ToList();
            foreach (var chatMessage in ret.Where(m => string.IsNullOrWhiteSpace(m.MessageId)))
            {
                _logger.LogDebug("chatMessage without id found: [ {@msg} ]", chatMessage);
                chatMessage.MessageId = Guid.NewGuid().ToString();
            }

            ret = ret.DistinctBy(m => m.MessageId).ToList();

            _logger.LogDebug("ReduceAsync returns {count} messages : [{ids}]", ret.Count,
                string.Join(",", ret.Select(p => p.MessageId)));

            _logger.LogDebug("ReduceAsync end");
            return ret;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Error reducing message list");
            return messages;
        }
    }
}