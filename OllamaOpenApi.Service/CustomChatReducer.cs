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
            var debug = messages.Where(m =>
                (m.Role == ChatRole.User)
            ).ToList();

            var debug1 = messages.Where(m =>
                (m.Role == ChatRole.System)
            ).ToList();

            var ret = messages.Where(m =>
                (m.Role == ChatRole.System && !string.IsNullOrWhiteSpace(m.Text))
                || (m.Role == ChatRole.User && !string.IsNullOrWhiteSpace(m.Text))
                || (m.Role == ChatRole.Assistant && (m.IsSummaryMessage() || m.IsReasoningMessage() || !string.IsNullOrWhiteSpace(m.Text)))
            ).ToList();

            var canTake = targetCount - ret.Count;
            var skipCount = messages.Count() - canTake;

            var messagesToAdd = messages.Except(ret).Skip(skipCount).ToList();

            foreach (var m in messagesToAdd.SkipLast(10))
            {
                // cleanup
                m.Contents = m.Contents.Where(c =>
                    (c is TextReasoningContent trc && !string.IsNullOrWhiteSpace(trc.Text))
                    ||
                    (c is TextContent txt && !string.IsNullOrWhiteSpace(txt.Text))
                    ).ToList();

                m.MessageId ??= Guid.NewGuid().ToString();
            }

            ret.AddRangeUnique(messagesToAdd.Where(m=> m.Contents.Any()));

            ret = ret.DistinctBy(m => m.MessageId).ToList();

            _logger.LogDebug("ReduceAsync returns {count}/{inputcount} messages : [{ids}]",
                ret.Count,
                messages.Count(),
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