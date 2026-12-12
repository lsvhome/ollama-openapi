using System;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OllamaOpenApi.Dto;
using OllamaOpenApi.Service.Helpers;
using OllamaSharp;
using OllamaSharp.MicrosoftAi;
using OllamaSharp.Models;
using OllamaSharp.Models.Chat;
using OllamaSharp.Tools;
using ChatRole = Microsoft.Extensions.AI.ChatRole;

namespace OllamaOpenApi.Service.Services;

/// <summary>
/// An implementation of <see cref="IChat"/> using <see cref="IChatClient"/> from Microsoft.Extensions.AI.
/// </summary>
public class MicrosoftAiChat
{
    private readonly ILogger<MicrosoftAiChat> _logger;
    private readonly IChatClient _client;
    private readonly Session _session;
    private readonly JsonSerializerOptions _serializerOptions;
    private readonly IConfiguration _configuration;

    public MicrosoftAiChat(ILogger<MicrosoftAiChat> logger, IConfiguration configuration, IChatClient client,
        Session session,
        JsonSerializerOptions? serializerOptions = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _serializerOptions = serializerOptions ?? JsonSerializerOptions.Default;

        foreach (var completedPrompt in session.UserPrompts.Where(p => p.Status == UserPromptStatus.Completed))
        {
            var userInitialMessage = completedPrompt.ChatMessages.FirstOrDefault(p => p.Role == ChatRole.User && !string.IsNullOrWhiteSpace(p.Text));
            /*
            var assistantResponseMessage = completedPrompt.ChatResponses.LastOrDefault().Messages.LastOrDefault(p => p.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(p.Text));
            */
            var assistantResponseMessage = completedPrompt.ChatMessages.FirstOrDefault(p => p.Role == ChatRole.Assistant && !string.IsNullOrWhiteSpace(p.Text));
            if (userInitialMessage != null && assistantResponseMessage != null)
            {
                ChatMessages.Add(userInitialMessage);
                ChatMessages.Add(assistantResponseMessage);
                _logger.LogDebug("Userprompt id {promptId} has been reduced: usermessageId:{usermessageId}, assistantrsponsemessageid:{assistantrsponsemessageid}", completedPrompt.Id, userInitialMessage.MessageId, assistantResponseMessage.MessageId);
            }
        }

        var inprogressUserPrompts = session.UserPrompts.Where(p => p.Status == UserPromptStatus.InProgress);
        if (inprogressUserPrompts.Any())
        {
            foreach (var inprogressPrompt in inprogressUserPrompts)
            {
                _logger.LogDebug("For inprogress userprompt id {inprogressId} chat messages added: [{messageids}] ", inprogressPrompt.Id, string.Join(",", inprogressPrompt.ChatMessages.Select(p => p.MessageId)));
                ChatMessages.AddRange(inprogressPrompt.ChatMessages);
            }
        }
        else
        {
            _logger.LogDebug("There are no inprogress userprompts.");
        }
    }

    public event EventHandler<MessageEventArgs>? OnBeforeSend;
    public event EventHandler<ChatEventArgs>? OnThink;
    public event EventHandler<ChatEventArgs>? OnThought;
    public event EventHandler<ToolCallEventArgs>? OnToolCall;
    public event EventHandler<ToolResultEventArgs>? OnToolResult;
    public event EventHandler<MessageEventArgs>? OnMessage;
    public event EventHandler<ChatMessageEventArgs>? OnChatMessage;
    public event EventHandler<ChatResponseEventArgs>? OnChatResponse;
    public event EventHandler<ToolApprovalRequestContentEventArgs> OnToolApprovalRequest;

    private List<Message> Messages { get; set; } = new List<Message>();
    private List<ChatMessage> ChatMessages { get; set; } = new List<ChatMessage>();
    public string Model { get; set; } = string.Empty;
    public RequestOptions? Options { get; set; }
    public IToolInvoker ToolInvoker { get; set; } = new DefaultToolInvoker();
    public ThinkValue? Think { get; set; }
    public bool AllowRecursiveToolCalls { get; set; } = true;

    public Task<ChatResponse> SendAsync(string message, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, state: state, cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsync(string message, IEnumerable<IEnumerable<byte>>? imagesAsBytes,
        object? state = null, CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, imagesAsBytes: imagesAsBytes, state: state,
            cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsync(string message, IEnumerable<string>? imagesAsBase64, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, imagesAsBase64: imagesAsBase64, state: state,
            cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsync(string message, IEnumerable<object>? tools,
        IEnumerable<string>? imagesAsBase64 = null, object? format = null, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, tools: tools, imagesAsBase64: imagesAsBase64, format: format,
            state: state, cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsAsync(ChatRole role, string message, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, tools: null, imagesAsBase64: null, state: state,
            cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsAsync(ChatRole role, string message,
        IEnumerable<IEnumerable<byte>>? imagesAsBytes, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, imagesAsBase64: imagesAsBytes?.Select(b => Convert.ToBase64String(b.ToArray())),
            state: state, cancellationToken: cancellationToken);

    public Task<ChatResponse> SendAsAsync(ChatRole role, string message, IEnumerable<string>? imagesAsBase64,
        object? state = null, CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, tools: null, imagesAsBase64: imagesAsBase64, state: state,
            cancellationToken: cancellationToken);

    private readonly JsonSerializerOptions optionsIgnoreNull = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<ChatResponse> SendAsAsync(ChatRole role, string message, IEnumerable<object>? tools,
        IEnumerable<string>? imagesAsBase64 = null, object? format = null, object? state = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var options = new ChatOptions
        {
            Instructions = _session.SystemPrompt,
            Reasoning = new ReasoningOptions { Effort = (ReasoningEffort)this.Think, Output = ReasoningOutput.Full },
            Tools = tools?.Select(t => (AITool)t).ToArray()
        };

        if (!ChatMessages.Exists(m => m.Role == Microsoft.Extensions.AI.ChatRole.User && m.Text == message))
        {
            var userInitialMessage = new ChatMessage(Microsoft.Extensions.AI.ChatRole.User, message) { CreatedAt = DateTime.Now, MessageId = Guid.NewGuid().ToString() };
            if (this.ChatMessages.AddUnique(userInitialMessage))
            {
                OnChatMessage?.Invoke(this,
                    new ChatMessageEventArgs { ChatMessage = userInitialMessage, State = state });
            }
        }

        while (true)
        {
            ApproveUnansweredApprovals(this.ChatMessages, state);
            try
            {
                var response = await _client.GetResponseAsync(this.ChatMessages, options, cancellationToken);

                ChatMessages.AddRangeUnique(response.Messages);
                OnChatResponse?.Invoke(this, new ChatResponseEventArgs { ChatResponse = response, State = state });

                var pendingApprovals = FindUnansweredApprovals(ChatMessages);

                if (!pendingApprovals.Any())
                {
                    _logger.LogDebug("pendingApprovals didn't found - it is final response");
                    return response;
                }
                else
                {
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        _logger.LogDebug("pendingApprovals available in assistant response - call OnToolApprovalRequest");
                        OnToolApprovalRequest?.Invoke(this, new ToolApprovalRequestContentEventArgs { State = state, ToolApprovalRequestContents = pendingApprovals });
                        _logger.LogDebug("OnToolApprovalRequest called - continue.");
                        continue;
                    }
                    else
                    {
                        _logger.LogDebug("Going to call cancellationToken.ThrowIfCancellationRequested()");
                        cancellationToken.ThrowIfCancellationRequested();
                        _logger.LogDebug("cancellationToken.ThrowIfCancellationRequested() didn't cancel process.");
                    }
                }
            }
            catch (OperationCanceledException e)
            {
                _logger.LogError(e, "pass through OperationCanceledException");
                throw;
            }
            catch (Exception e)
            {
                _logger.LogError(e, "pass through Exception");
                Console.WriteLine(e);
                throw;
            }
        }
    }

    /*
    public async IAsyncEnumerable<string> SendStreamingAsync(ChatRole role, string message, IEnumerable<object>? tools,
        IEnumerable<string>? imagesAsBase64 = null, object? format = null, object? state = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var options = new ChatOptions
        {
            Instructions = _session.SystemPrompt,
            Reasoning = new ReasoningOptions { Effort = (ReasoningEffort)this.Think, Output = ReasoningOutput.Full },
            Tools = tools?.Select(t => (AITool)t).ToArray()
        };

        var streamingResponse = _client.GetStreamingResponseAsync(this.ChatMessages, options, cancellationToken);

        await foreach (var response in streamingResponse)
        {
            yield return response.Text;
        }
    }
    */

#pragma warning disable MEAI001
    private List<ToolApprovalRequestContent> FindUnansweredApprovals(List<ChatMessage> history)
    {
        var approvalRquests000 = history
            .SelectMany(m => m.Contents.OfType<ToolApprovalRequestContent>())
            .ToList();

        var approvalRquests00 = approvalRquests000
            .Select(x => x.RequestId)
            .ToList();

        var approvalResponses00 = history
            .SelectMany(m => m.Contents.OfType<ToolApprovalResponseContent>())
            .Select(x => x.RequestId)
            .ToList();

        _logger.LogDebug("FindUnansweredApprovals: requests/responses: {requestsCount}/{responsesCount}", approvalRquests00.Count, approvalResponses00.Count);

        var unApprovedRequests = approvalRquests00.Except(approvalResponses00).ToList();

        _logger.LogDebug("FindUnansweredApprovals: unapprovedRequestsCount {unapprovedRequestsCount}", unApprovedRequests.Count);


        var ret = approvalRquests000
            .Where(m => unApprovedRequests.Contains(m.RequestId))
            .ToList();

        _logger.LogDebug("FindUnansweredApprovals: ret {unapprovedRequestsCount}", ret.Count);

        return ret;

        /*
        var approvalResponses = history
            .SelectMany(m => m.Contents.OfType<ToolApprovalResponseContent>())
            .ToList();


        var approvalRquests = history
            .SelectMany(m => m.Contents.OfType<ToolApprovalRequestContent>())
            .Where(r => r.RequiresConfirmation)
            .Where(r => !approvalResponses.Exists(x => x.ToolCall.CallId == r.ToolCall.CallId))
            .ToList();

        return approvalRquests;
        */
    }
#pragma warning restore MEAI001

    private void ApproveUnansweredApprovals(List<ChatMessage> history, object state)
    {
        var approvals = FindUnansweredApprovals(history)
            .Select(req => (AIContent)req.CreateResponse(approved: true))
            .ToList();

        if (approvals.Any())
        {
            var approvalMessage = new ChatMessage(Microsoft.Extensions.AI.ChatRole.User, approvals) { CreatedAt = DateTime.Now };
            history.Add(approvalMessage);
            OnChatMessage?.Invoke(this, new ChatMessageEventArgs { ChatMessage = approvalMessage, State = state });
        }
    }
}