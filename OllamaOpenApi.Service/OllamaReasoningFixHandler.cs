namespace OllamaOpenApi.Service;

using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using Microsoft.Extensions.AI;
using OpenAI;

public sealed class OllamaReasoningFixHandler : DelegatingHandler
{
    private readonly ILogger _logger;
    public OllamaReasoningFixHandler(ILogger logger) : base(new HttpClientHandler()) { _logger = logger; }
    public OllamaReasoningFixHandler(ILogger logger, HttpMessageHandler innerHandler) : base(innerHandler) { _logger = logger; }


    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
#if DEBUG
        if (request.Content is not null)
        {
            var log = await request.Content.ReadAsStringAsync();
            _logger.LogTrace("request: {request}", log);
        }
#endif
        var response = await base.SendAsync(request, cancellationToken);

        if (response.Content is not null)
        {
            var originalContent = response.Content;
            response.Content = new ReasoningRewriteHttpContent(originalContent);
#if DEBUG            
            var log = await originalContent.ReadAsStringAsync();
            log = await response.Content.ReadAsStringAsync();
            _logger.LogTrace("response: {response}", log);
#endif
        }

        return response;
    }

    private sealed class ReasoningRewriteHttpContent : HttpContent
    {
        private readonly HttpContent _inner;

        public ReasoningRewriteHttpContent(HttpContent inner)
        {
            _inner = inner;
            foreach (var header in inner.Headers)
            {
                // Skip Content-Length because replacing "reasoning" with "reasoning_content" grows the byte count
                if (!header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                {
                    Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await using var sourceStream = await _inner.ReadAsStreamAsync();
            using var reader = new StreamReader(sourceStream, Encoding.UTF8);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true);

            // SSE chunks arrive as individual newline-delimited "data: {...}" lines
            while (await reader.ReadLineAsync() is { } line)
            {
                if (line.Contains("\"reasoning\":", StringComparison.Ordinal))
                {
                    line = line.Replace("\"reasoning\":", "\"reasoning_content\":", StringComparison.Ordinal);
                }

                await writer.WriteLineAsync(line);
                await writer.FlushAsync(); // Flush immediately so streaming tokens are not delayed
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = -1; // Force chunked transfer since byte length changes
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
