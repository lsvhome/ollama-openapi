using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Xunit;
using OllamaOpenApi.Dto;
using ChatRole = Microsoft.Extensions.AI.ChatRole;

namespace OllamaOpenApi.Service.Tests
{
    public class UserPromptSerializationTests
    {
        [Fact]
        public void UserPrompt_SerializationDeserialization_ShouldMaintainDataIntegrity()
        {
            // Arrange
            var originalPrompt = new UserPrompt
            {
                Id = Guid.NewGuid(),
                UserPromptText = "What is the capital of France?",
                FinishReason = ChatFinishReason.Stop,
                Response = "The capital of France is Paris.",
                CreatedTimestamp = DateTime.UtcNow,
                SentTimestamp = DateTime.UtcNow.AddMinutes(1),
                CompletedTimestamp = DateTime.UtcNow.AddMinutes(2),
                Status = UserPromptStatus.Completed,
                ChatResponses = new List<ChatResponse>
                {
                    new ChatResponse(new ChatMessage
                    {
                        MessageId = Guid.NewGuid().ToString(),
                        Role = ChatRole.Assistant,
                        CreatedAt = DateTimeOffset.UtcNow,
                        Contents = new List<AIContent>
                        {
                            new TextReasoningContent("thinking001"),
                            new FunctionCallContent("toolcall001", "func001"),
                            new TextContent("test001")
                        }
                    })
                    {
                        ResponseId = Guid.NewGuid().ToString(),
                        FinishReason = ChatFinishReason.Stop,
                    }
                }
            };

            // Act
            string json = JsonSerializer.Serialize(originalPrompt);
            var deserializedPrompt = JsonSerializer.Deserialize<UserPrompt>(json);

            // Assert
            Assert.NotNull(deserializedPrompt);
            Assert.Equal(originalPrompt.Id, deserializedPrompt.Id);
            Assert.Equal(originalPrompt.UserPromptText, deserializedPrompt.UserPromptText);
            Assert.Equal(originalPrompt.FinishReason, deserializedPrompt.FinishReason);
            Assert.Equal(originalPrompt.Response, deserializedPrompt.Response);
            Assert.Equal(originalPrompt.Status, deserializedPrompt.Status);

            // Compare timestamps with a small tolerance or just check if they are not default
            Assert.Equal(originalPrompt.CreatedTimestamp, deserializedPrompt.CreatedTimestamp);
            Assert.Equal(originalPrompt.SentTimestamp, deserializedPrompt.SentTimestamp);
            Assert.Equal(originalPrompt.CompletedTimestamp, deserializedPrompt.CompletedTimestamp);

            Assert.Equal(originalPrompt.ChatResponses.Count, deserializedPrompt.ChatResponses.Count);
            for (int i = 0; i < originalPrompt.ChatResponses.Count; i++)
            {
                var origResp = originalPrompt.ChatResponses[i];
                var deserResp = deserializedPrompt.ChatResponses[i];
                Assert.Equal(origResp.ResponseId, deserResp.ResponseId);
                Assert.Equal(origResp.FinishReason, deserResp.FinishReason);
                Assert.Equal(origResp.Messages.Count, deserResp.Messages.Count);
                for (int j = 0; j < origResp.Messages.Count; j++)
                {
                    var origMsg = origResp.Messages[j];
                    var deserMsg = deserResp.Messages[j];
                    Assert.Equal(origMsg.MessageId, deserMsg.MessageId);
                    Assert.Equal(origMsg.Role, deserMsg.Role);
                    Assert.Equal(origMsg.CreatedAt, deserMsg.CreatedAt);
                    Assert.Equal(origMsg.Text, deserMsg.Text);
                    Assert.Equal(origMsg.Contents.Count, deserMsg.Contents.Count);

                    var origReasoning = Assert.IsType<TextReasoningContent>(origMsg.Contents[0]);
                    var deserReasoning = Assert.IsType<TextReasoningContent>(deserMsg.Contents[0]);
                    Assert.Equal(origReasoning.Text, deserReasoning.Text);

                    var origCall = Assert.IsType<FunctionCallContent>(origMsg.Contents[1]);
                    var deserCall = Assert.IsType<FunctionCallContent>(deserMsg.Contents[1]);
                    Assert.Equal(origCall.CallId, deserCall.CallId);
                    Assert.Equal(origCall.Name, deserCall.Name);

                    var origText = Assert.IsType<TextContent>(origMsg.Contents[2]);
                    var deserText = Assert.IsType<TextContent>(deserMsg.Contents[2]);
                    Assert.Equal(origText.Text, deserText.Text);
                }
            }
        }
    }
}
