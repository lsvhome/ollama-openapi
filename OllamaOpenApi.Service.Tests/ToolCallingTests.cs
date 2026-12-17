using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OllamaOpenApi.Dto;
using OllamaOpenApi.Service.Services;
using OllamaOpenApi.Service.Tools;
using OllamaSharp.MicrosoftAi;
using OllamaSharp.Tools;
using Xunit;

namespace OllamaOpenApi.Service.Tests;

public class ToolCallingTests
{
    [Fact]
    public async Task GetAvailableTools_ShouldReturnExpectedTools()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "ollama_host", "http://localhost:11434" },
                { "OLLAMA_MODEL", "llama3" },
                { "allow-local-tools", "true" }
            })
            .Build();

        var logger = new NullLogger<OllamaAgentService>();
        IExternalSource s = new ExternalSourceEmail(new NullLogger<ExternalSourceEmail>());

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddHttpClient();
        var serviceProvider = serviceCollection.BuildServiceProvider();
        var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();

        var service = new OllamaAgentService(configuration, s, logger, serviceProvider, httpClientFactory);

        // Act
        var tools = await service.GetAvailableToolsAsync();

        // Assert
        Assert.NotEmpty(tools);
        // We expect the tools from ToolConsole.Tools.FileSystem.cs if they are in the same assembly
        // Wait, ToolConsole.Tools.FileSystem.cs defines methods with [OllamaTool], 
        // they are not classes inheriting from Tool.
        // The source generator should have created classes that inherit from Tool.
    }

    [Fact]
    public void GeneratedTool_InvokeMethodWithNullFunctionOnError_ShouldNotThrowNullReference()
    {
        // Arrange
        var existingExceptionFiles = Directory.GetFiles(".", "Exception_*.txt").ToHashSet();
        var tool = new FileReadTool { Function = null };

        // Act
        var result = ((IInvokableTool)tool).InvokeMethod(new Dictionary<string, object?>());

        // Assert
        Assert.NotNull(result);
        Assert.Contains("Result = False", result.ToString());

        foreach (var file in Directory.GetFiles(".", "Exception_*.txt").Where(f => !existingExceptionFiles.Contains(f)))
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task MockOllamaAgentService_GetSessionAsync_UnknownId_ReturnsNull()
    {
        // Arrange
        var mockService = new MockOllamaAgentService();

        // Act
        var session = await mockService.GetSessionAsync(Guid.NewGuid());

        // Assert
        Assert.Null(session);
    }

    [Fact]
    public async Task MicrosoftAiChat_SendAsyncWithoutTools_ShouldStreamResponse()
    {
        // Arrange
        var chatClientMock = new Mock<IChatClient>();
        chatClientMock
            .Setup(c => c.GetStreamingResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(),
                It.IsAny<ChatOptions?>(),
                It.IsAny<CancellationToken>()))
            .Returns(StreamResponses("Hello", " world"));

        var chat = new MicrosoftAiChat(chatClientMock.Object);
        var chunks = new List<string>();

        // Act
        await foreach (var chunk in chat.SendAsync("Hi"))
        {
            chunks.Add(chunk);
        }

        // Assert
        Assert.Equal("Hello world", string.Concat(chunks));
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> StreamResponses(
        params string[] parts)
    {
        foreach (var part in parts)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(Microsoft.Extensions.AI.ChatRole.Assistant, part);
        }
    }
}
