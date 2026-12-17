using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.AI;
using OllamaSharp.Models.Chat;

namespace OllamaOpenApi.Dto
{
    public class UserPrompt
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string UserPromptText { get; set; } = string.Empty;
        public ChatFinishReason? FinishReason { get; set; }
        //public List<Message> Messages { get; set; } = new List<Message>();
        //public List<ChatMessage> ChatMessages { get; set; } = new List<ChatMessage>();
        public List<Message> Thoughts { get; set; } = new List<Message>();
        public List<UserPromptAttachment> Attachments { get; set; } = new List<UserPromptAttachment>();
        public string Response { get; set; } = string.Empty;
        public DateTime CreatedTimestamp { get; set; } = DateTime.UtcNow;
        public DateTime? SentTimestamp { get; set; }
        public DateTime? CompletedTimestamp { get; set; }
        public UserPromptStatus Status { get; set; } = UserPromptStatus.Draft;
        public List<ChatResponse> ChatResponses { get; set; } = new List<ChatResponse>();

        private ChatMessage? _userInitialChatMessage;
        public ChatMessage GetUserInitialChatMessage()
        {
            _userInitialChatMessage = new ChatMessage(Microsoft.Extensions.AI.ChatRole.User, UserPromptText) { CreatedAt = DateTime.Now, MessageId = Id.ToString() };
            return _userInitialChatMessage;
        }
    }
}
