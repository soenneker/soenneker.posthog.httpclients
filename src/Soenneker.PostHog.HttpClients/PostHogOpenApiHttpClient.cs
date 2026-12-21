using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Extensions.Configuration;
using Soenneker.PostHog.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.PostHog.HttpClients;

/// <inheritdoc cref="IPostHogOpenApiHttpClient" />
public sealed class PostHogOpenApiHttpClient : IPostHogOpenApiHttpClient
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly IConfiguration _config;
    private readonly string _cacheKey = CreateCacheKey();

    public PostHogOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration config)
    {
        _httpClientCache = httpClientCache;
        _config = config;
    }

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(_cacheKey, (config: _config, baseUrl: _config.GetStringStrict("PostHog:ClientBaseUrl")),
            static state =>
            {
                var apiKey = state.config.GetStringStrict("PostHog:ApiKey");
                string authHeaderName = state.config["PostHog:AuthHeaderName"] ?? "Authorization";
                string? template = state.config["PostHog:AuthHeaderValueTemplate"];
                string authHeaderValue = template is null ? "Bearer " + apiKey : template.Replace("{token}", apiKey, StringComparison.Ordinal);

                return new HttpClientOptions
                {
                    BaseAddress = new Uri(state.baseUrl),
                    DefaultRequestHeaders = new Dictionary<string, string>
                    {
                        { authHeaderName, authHeaderValue },
                    }
                };
            }, cancellationToken);
    }

    private static string CreateCacheKey()
    {
        Span<byte> bytes = stackalloc byte[16];
        Guid.NewGuid().TryWriteBytes(bytes);
        return System.Buffers.Text.Base64Url.EncodeToString(bytes);
    }

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_cacheKey);
    }

    public ValueTask DisposeAsync()
    {
        return _httpClientCache.Remove(_cacheKey);
    }
}
