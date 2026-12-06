using System;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OllamaOpenApi.Dto;
using OllamaSharp;
using OllamaSharp.MicrosoftAi;
using OllamaSharp.Models;
using OllamaSharp.Models.Chat;
using OllamaSharp.Tools;
using ChatRole = OllamaSharp.Models.Chat.ChatRole;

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
    }

    public event EventHandler<MessageEventArgs>? OnBeforeSend;
    public event EventHandler<ChatEventArgs>? OnThink;
    public event EventHandler<ChatEventArgs>? OnThought;
    public event EventHandler<ToolCallEventArgs>? OnToolCall;
    public event EventHandler<ToolResultEventArgs>? OnToolResult;
    public event EventHandler<MessageEventArgs>? OnMessage;
    public event EventHandler<ChatMessageEventArgs>? OnChatMessage;

    public List<Message> Messages { get; set; } = [];
    public List<ChatMessage> ChatMessages { get; set; } = [];
    public string Model { get; set; } = string.Empty;
    public RequestOptions? Options { get; set; }
    public IToolInvoker ToolInvoker { get; set; } = new DefaultToolInvoker();
    public ThinkValue? Think { get; set; }
    public bool AllowRecursiveToolCalls { get; set; } = true;

    public IAsyncEnumerable<string> SendAsync(string message, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, state: state, cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsync(string message, IEnumerable<IEnumerable<byte>>? imagesAsBytes,
        object? state = null, CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, imagesAsBytes: imagesAsBytes, state: state,
            cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsync(string message, IEnumerable<string>? imagesAsBase64, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, imagesAsBase64: imagesAsBase64, state: state,
            cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsync(string message, IEnumerable<object>? tools,
        IEnumerable<string>? imagesAsBase64 = null, object? format = null, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(ChatRole.User, message, tools: tools, imagesAsBase64: imagesAsBase64, format: format,
            state: state, cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsAsync(ChatRole role, string message, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, tools: null, imagesAsBase64: null, state: state,
            cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsAsync(ChatRole role, string message,
        IEnumerable<IEnumerable<byte>>? imagesAsBytes, object? state = null,
        CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, imagesAsBase64: imagesAsBytes?.Select(b => Convert.ToBase64String(b.ToArray())),
            state: state, cancellationToken: cancellationToken);

    public IAsyncEnumerable<string> SendAsAsync(ChatRole role, string message, IEnumerable<string>? imagesAsBase64,
        object? state = null, CancellationToken cancellationToken = default)
        => SendAsAsync(role, message, tools: null, imagesAsBase64: imagesAsBase64, state: state,
            cancellationToken: cancellationToken);

    private readonly JsonSerializerOptions optionsIgnoreNull = new JsonSerializerOptions(AIJsonUtilities.DefaultOptions)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async IAsyncEnumerable<string> SendAsAsync(ChatRole role, string message, IEnumerable<object>? tools,
        IEnumerable<string>? imagesAsBase64 = null, object? format = null, object? state = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var inputMessage = new Message(role, message, imagesAsBase64?.ToArray());
        OnBeforeSend?.Invoke(this, new MessageEventArgs { Message = inputMessage, State = state });

        Messages.Add(inputMessage);
        OnMessage?.Invoke(this, new MessageEventArgs { Message = inputMessage, State = state });

        var chatMessages = Messages.Select(AbstractionMapper.ToChatMessage).ToList();
        var options = new ChatOptions
        {
            Instructions = _session.SystemPrompt,
            Reasoning = new ReasoningOptions { Effort = (ReasoningEffort)this.Think, Output = ReasoningOutput.Full },
            Tools = tools?.Select(t => (AITool)t).ToArray()
        };

        if (_configuration.GetValue<bool>("streaming"))
        {
            List<ChatResponseUpdate> chatResponseUpdates = new List<ChatResponseUpdate>();
            var responseStream = _client.GetStreamingResponseAsync(chatMessages, options, cancellationToken);

            var messageBuilder = new MessageBuilder();
            var thoughtBuilder = new MessageBuilder();

            await foreach (var update in responseStream.ConfigureAwait(false))
            {
                if (update?.Contents == null || update.Contents.Count == 0)
                {
                    continue;
                }

                chatResponseUpdates.Add(update);

                _logger.LogDebug("Update:{ln}[ {@update} ]", System.Environment.NewLine,
                    JsonSerializer.Serialize(update, optionsIgnoreNull));

                messageBuilder.Role = update.Role;
                thoughtBuilder.Role = update.Role;

                foreach (var content in update.Contents)
                {
                    if (content is TextReasoningContent reasoning)
                    {
                        if ((bool?)Think == true)
                        {
                            OnThink?.Invoke(this, new ChatEventArgs { Text = reasoning.Text, State = state });
                            thoughtBuilder.AppendThinking(reasoning.Text);
                        }
                    }
                    else if (content is TextContent text)
                    {
                        yield return text.Text;
                        messageBuilder.AppendText(text.Text);
                    }
                    else if (content is FunctionCallContent functionCall)
                    {
                        messageBuilder.AppendToolCall(new Message.ToolCall
                        {
                            Function = new Message.Function
                            {
                                Name = functionCall.Name,
                                Arguments = functionCall.Arguments
                            }
                        });
                    }
                }
            }

            if (thoughtBuilder.HasValue)
            {
                OnThought?.Invoke(this, new ChatEventArgs { Text = thoughtBuilder.ToMessage().Content, State = state });
            }

            if (messageBuilder.HasValue)
            {
                var answerMessage = messageBuilder.ToMessage();
                Messages.Add(answerMessage);
                OnMessage?.Invoke(this, new MessageEventArgs { Message = answerMessage, State = state });
            }
        }
        else
        {
            var response = await _client.GetResponseAsync(chatMessages, options, cancellationToken);
            ChatMessages.AddRange(response.Messages);

            var thoughts = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<TextReasoningContent>()
                .Select(r => r.Text);

            var thoughtLine = string.Join(Environment.NewLine, thoughts);

            if (!string.IsNullOrWhiteSpace(thoughtLine))
            {
                OnThink?.Invoke(this, new ChatEventArgs { Text = thoughtLine, State = state });
                OnThought?.Invoke(this, new ChatEventArgs { Text = thoughtLine, State = state });
            }

            foreach (var responseMessage in response.Messages)
            {
                OnChatMessage?.Invoke(this, new ChatMessageEventArgs { ChatMessage = responseMessage, State = state });
            }

            var texts = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<TextReasoningContent>()
                .Select(r => r.Text);

            var textLine = string.Join(Environment.NewLine, texts);

            yield return textLine;
        }
    }
}