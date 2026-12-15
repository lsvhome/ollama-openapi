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

    public CustomChatReducer(ILogger<CustomChatReducer> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

#pragma warning restore MEAI001

    public async Task<IEnumerable<ChatMessage>> ReduceAsync(IEnumerable<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        _logger.LogDebug("ReduceAsync begin");
        int targetCount = 50;

        try
        {
            var executedToolCallsQuery =
                from m1 in messages
                from c1 in m1.Contents.OfType<ToolApprovalRequestContent>()
                from m2 in messages
                from respContent in m2.Contents.OfType<ToolApprovalResponseContent>()
                from m3 in messages
                from c3 in m3.Contents.OfType<FunctionResultContent>()
                where c1.RequestId == respContent.RequestId && c1.ToolCall.CallId == c3.CallId
                select new { req = m1, reqContent = c1, resp = m2, c2 = respContent, toolCall = m3 };

            var executedToolCalls = executedToolCallsQuery.ToList();

            foreach (var each in executedToolCalls)
            {
                each.req.Contents.Remove(each.reqContent);
                each.resp.Contents.Remove(each.c2);
            }

            return messages;

            /*
             cleanup tool calls content which already was passed to llm and llm has thought after that

            // this request-response can be deleted, bacause toll is already called and result is already returned, so we can remove the request and response messages from the chat history
            var forExclude = executedToolCalls.SelectMany(m => new ChatMessage[] { m.req, m.resp });

            var cleanedMessages = messages.Except(forExclude);

            _logger.LogDebug("forExclude count {forExcludeCount}", forExclude.Count());

            var ret = new List<ChatMessage>();

            ret.AddRangeUnique(cleanedMessages.Where(m =>
                (m.Role == ChatRole.System && !string.IsNullOrWhiteSpace(m.Text))
                || (m.Role == ChatRole.User && !string.IsNullOrWhiteSpace(m.Text))
                || (m.Role == ChatRole.Assistant && (m.IsSummaryMessage() || m.IsReasoningMessage() || !string.IsNullOrWhiteSpace(m.Text)))
            ));
            ret.AddRangeUnique(cleanedMessages.TakeLast(10));
            ret.AddRangeUnique(cleanedMessages.Where(m => m.Contents.OfType<ToolApprovalRequestContent>().Any()));
            ret.AddRangeUnique(cleanedMessages.Where(m => m.Contents.OfType<ToolApprovalResponseContent>().Any()));

            ret = ret.DistinctBy(m => m.MessageId).OrderBy(m => m.CreatedAt).ToList();

            _logger.LogDebug("ReduceAsync returns {count}/{inputcount} messages : [{ids}]",
                ret.Count,
                messages.Count(),
                string.Join(",", ret.Select(p => p.MessageId)));

            _logger.LogDebug("ReduceAsync end");
            return ret;
            */
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Error reducing message list");
            return messages;
        }
    }
}